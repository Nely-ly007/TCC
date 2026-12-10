using UnityEngine;
using System.Collections;
using PopAdventure.Fase1;   // DNRig / DNAnim (rig procedural da Donna)

public class BossDonna : MonoBehaviour, IDamageable
{
    // ── STATS ─────────────────────────────────────────────────────
    [Header("Stats")]
    [SerializeField] private int maxHP             = 300;
    [SerializeField] private int phase2HPThreshold = 150;

    // ── MÚSICA / RITMO ────────────────────────────────────────────
    [Header("Música / Ritmo")]
    [SerializeField] private float phase1Bpm = 120f;
    [SerializeField] private float phase2Bpm = 140f;

    // ── ANIMAÇÃO (DNRig) ──────────────────────────────────────────
    [Header("Animação (DNRig)")]
    [Tooltip("Deixe vazio: o script acha o DNRig no filho 'Visual'.")]
    [SerializeField] private DNRig rig;
    [Tooltip("Batidas de preparação antes de soltar o patins. Os patins saem 0.25 batida depois: 0.75 = saem EXATAMENTE na batida seguinte ao ataque.")]
    [SerializeField] private float skateWindBeats    = 0.75f;
    [SerializeField] private float skateThrowBeats   = 1f;
    [SerializeField] private float skateRecoverBeats = 1f;
    [Tooltip("Segundos até o boss sumir depois de morrer (ela fica deitada no chão nesse tempo).")]
    [SerializeField] private float destroyDelay = 3f;

    // ── PROJÉTEIS ─────────────────────────────────────────────────
    [Header("Projéteis")]
    [SerializeField] private GameObject skateProjectilePrefab;
    [SerializeField] private int        skateDamage     = 15;
    [SerializeField] private float      skateSpeed      = 6f;
    [SerializeField] private Transform  skateSpawnPoint;

    // ── DROPS DE CURA ─────────────────────────────────────────────
    [Header("Drops de Cura")]
    [SerializeField] private GameObject musicNoteHealPrefab;
    [SerializeField] private int        maxHealDrops = 2;

    // ── RECOMPENSA ────────────────────────────────────────────────
    [Header("Fragmento")]
    [SerializeField] private GameObject goldenDiscFragmentPrefab;

    // ── EFEITOS ───────────────────────────────────────────────────
    [Header("Efeitos")]
    [SerializeField] private AudioClip phase1Music;
    [SerializeField] private AudioClip phase2Music;
    [SerializeField] private AudioClip attackSFX;
    [SerializeField] private AudioClip hurtSFX;
    [SerializeField] private AudioClip deathSFX;
    [SerializeField] private AudioClip phase2SFX;
    [SerializeField] private ParticleSystem phase2Effect;

    // ── BOSS HP BAR ───────────────────────────────────────────────
    [Header("HP Bar (UI Toolkit)")]
    [Tooltip("Arraste o GameObject BossHPUI aqui")]
    [SerializeField] private BossHPUIToolkit bossHPUI;

    // ── DAMAGE FLASH ──────────────────────────────────────────────
    [Header("Damage Flash")]
    [SerializeField] private Color flashColor    = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private float flashDuration = 0.12f;

    // ── ESTADO ───────────────────────────────────────────────────
    private int  currentHP;
    private bool isDead;
    private bool isPhase2;
    private bool isBossActive = false;
    private bool introDone    = false;   // ataques só começam depois da Intro
    private bool isPhaseChanging = false; // sem ataques durante a animação de mudança de fase
    private int  healDropCount = 0;
    private int  attackPattern = 0;
    private bool isHurt        = false;
    private bool isFlashing    = false;
    private Coroutine hurtCoroutine;

    // ── RELÓGIO DE BATIDAS DO RIG ────────────────────────────────
    // O DNRig mede tudo em BATIDAS. Aqui o relógio anda sozinho no BPM da fase e é "puxado" para a batida
    // real a cada evento do RhythmManager (assim a dança fica colada na música sem depender da API dele).
    private double beatPos;
    private bool   clockRunning;

    // ── COMPONENTES ───────────────────────────────────────────────
    private AudioSource      audioSource;
    private SpriteRenderer[] bodyParts;
    private Color[]          originalColors;
    private Transform        player;

    // ── EVENTS ───────────────────────────────────────────────────
    public System.Action<int, int> OnHealthChanged;
    public System.Action           OnBossDefeated;

    private float CurrentBpm   { get { return isPhase2 ? phase2Bpm : phase1Bpm; } }
    private float BeatSeconds  { get { return 60f / Mathf.Max(1f, CurrentBpm); } }

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        currentHP   = maxHP;

        // OBS: "obj?.Metodo()" NÃO funciona com objetos da Unity (um componente que não existe é um "null falso"
        // e o ?. chama o método mesmo assim => MissingComponentException). Por isso tudo aqui usa "if (x != null)".
        if (rig == null) rig = GetComponentInChildren<DNRig>(true);
        if (rig == null)
            Debug.LogError("[BossDonna] DNRig não encontrado nos filhos de '" + name + "'. Use o menu Pop Adventure > Fase 1 > Colocar Donna no objeto selecionado.", this);
        else
            rig.SkateReleased += OnSkateReleased;

        bodyParts      = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[bodyParts.Length];
        for (int i = 0; i < bodyParts.Length; i++)
        {
            if (bodyParts[i] != null)
                originalColors[i] = bodyParts[i].color;
        }

        if (bossHPUI == null)
            bossHPUI = FindObjectOfType<BossHPUIToolkit>();
    }

    void Start()
    {
        if (PlayerController.Instance != null)
            player = PlayerController.Instance.transform;

        // Oculta a UI de HP ao carregar a cena
        if (bossHPUI != null) bossHPUI.Hide();

        // Antes da luta: parada, cabeça baixa
        if (rig != null) rig.PlayDormant();
    }

    void Update()
    {
        if (clockRunning)
            beatPos += Time.deltaTime * CurrentBpm / 60.0;
    }

    void OnEnable()  { RhythmManager.OnBeatNumberStatic += OnBeat; }
    void OnDisable() { RhythmManager.OnBeatNumberStatic -= OnBeat; }

    void OnDestroy()
    {
        if (rig != null) rig.SkateReleased -= OnSkateReleased;
    }

    // ── ATIVAÇÃO ─────────────────────────────────────────────────
    public void ActivateBoss()
    {
        if (isBossActive) return;

        isBossActive = true;
        Debug.Log("[BossDonna] Boss Ativado com sucesso!");
        if (bossHPUI != null) bossHPUI.Show(currentHP, maxHP);

        if (phase1Music != null && RhythmManager.Instance != null)
            RhythmManager.Instance.StartMusic(phase1Music, phase1Bpm);

        // liga o relógio de batidas e começa a Intro (8 batidas; os ataques só começam quando ela termina)
        beatPos = 0.0;
        clockRunning = true;
        if (rig != null) rig.BeatSourceOverride = RigBeat;
        StartCoroutine(IntroRoutine());
    }

    private double RigBeat() { return beatPos; }

    // puxa o relógio para a batida real (suave; se estiver muito fora, encaixa de uma vez)
    private void SyncRigClock()
    {
        if (!clockRunning) return;
        double err = System.Math.Round(beatPos) - beatPos;
        beatPos += (System.Math.Abs(err) > 0.2) ? err : err * 0.25;
    }

    private IEnumerator IntroRoutine()
    {
        introDone = false;
        if (rig != null)
        {
            rig.PlayIntro();
            float timeout = Time.time + 8f * BeatSeconds * 1.5f + 1f;   // trava de segurança
            while (rig != null && rig.Current == DNAnim.Intro && !isDead && Time.time < timeout)
                yield return null;
        }
        introDone = true;
    }

    private void OnBeat(int beatNumber)
    {
        SyncRigClock();

        if (!isBossActive || isDead) return;
        if (!introDone || isPhaseChanging) return;

        if (beatNumber == 0)
        {
            ExecuteAttackPattern();
        }
        else if (beatNumber == 2 && isPhase2)
        {
            // Na Fase 2, realiza um ataque rápido extra no beat 2 (se ela já não estiver lançando)
            if (rig == null || rig.Current != DNAnim.SkateThrow)
                StartSkateAttack();
        }
    }

    private void ExecuteAttackPattern()
    {
        if (isDead || isHurt) return;

        if (isPhase2 && attackPattern % 2 == 1)
        {
            StartCoroutine(DoubleSkateCoroutine());
        }
        else
        {
            StartSkateAttack();
        }

        attackPattern++;
    }

    // Preparação -> lançamento -> recuperação. Os patins saem no evento SkateReleased do rig (OnSkateReleased).
    private void StartSkateAttack()
    {
        if (isDead || isPhaseChanging) return;

        if (rig != null)
        {
            rig.PlaySkateSequence(skateWindBeats, skateThrowBeats, skateRecoverBeats);
        }
        else
        {
            // sem rig: comportamento antigo (solta direto)
            OnSkateReleased();
        }
    }

    private IEnumerator DoubleSkateCoroutine()
    {
        StartSkateAttack();
        yield return new WaitForSeconds(BeatSeconds * 1.5f);
        StartSkateAttack();
    }

    private void OnSkateReleased()
    {
        if (isDead) return;
        PlaySFX(attackSFX);
        SpawnSkateEvent();
    }

    public void SpawnSkateEvent()
    {
        if (isDead) return;
        if (skateProjectilePrefab == null) return;

        if (player == null && PlayerController.Instance != null)
            player = PlayerController.Instance.transform;

        // A Donna olha para a ESQUERDA (o player chega pela esquerda): sem player, os patins vão para a esquerda
        Vector2 dir = Vector2.left;
        if (player != null)
        {
            dir = (player.position - transform.position).normalized;
            dir.y = 0f;
            if (dir == Vector2.zero) dir = Vector2.left;
        }

        Vector3 spawnPos;
        if (skateSpawnPoint != null)  spawnPos = skateSpawnPoint.position;
        else if (rig != null)         spawnPos = rig.SkateSpawn.position;
        else                          spawnPos = transform.position + Vector3.left;

        GameObject obj = Instantiate(skateProjectilePrefab, spawnPos, Quaternion.identity);

        SkateProjectile skateScript = obj.GetComponent<SkateProjectile>();
        if (skateScript != null)
        {
            skateScript.Init(dir, skateSpeed, skateDamage);
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead || !isBossActive) return;

        currentHP -= damage;
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);

        if (OnHealthChanged != null) OnHealthChanged.Invoke(currentHP, maxHP);
        if (bossHPUI != null) bossHPUI.UpdateHP(currentHP, maxHP);

        if (!isFlashing)
            StartCoroutine(DamageFlashCoroutine());

        if (currentHP <= 0)
        {
            Die();
            return;
        }

        if (!isPhase2 && currentHP <= phase2HPThreshold)
        {
            EnterPhase2();
        }
        else
        {
            if (hurtCoroutine != null) StopCoroutine(hurtCoroutine);
            hurtCoroutine = StartCoroutine(HurtCoroutine());
        }
    }

    private void EnterPhase2()
    {
        isPhase2 = true;
        PlaySFX(phase2SFX);
        if (phase2Effect != null) phase2Effect.Play();

        if (phase2Music != null && RhythmManager.Instance != null)
            RhythmManager.Instance.StartMusic(phase2Music, phase2Bpm);

        StartCoroutine(PhaseChangeRoutine());
    }

    private IEnumerator PhaseChangeRoutine()
    {
        isPhaseChanging = true;
        if (rig != null)
        {
            rig.SetPhase(2);          // dança mais intensa daqui para frente
            rig.PlayPhaseChange();    // 4 batidas
            float timeout = Time.time + 4f * BeatSeconds * 1.5f + 0.5f;   // trava de segurança
            while (rig != null && rig.Current == DNAnim.PhaseChange && !isDead && Time.time < timeout)
                yield return null;
        }
        isPhaseChanging = false;
    }

    private IEnumerator HurtCoroutine()
    {
        isHurt = true;

        if (rig != null) rig.Hurt();   // recuo sobreposto à animação atual
        PlaySFX(hurtSFX);

        yield return new WaitForSeconds(0.35f);

        isHurt = false;
    }

    // mantido para compatibilidade (era chamado por Animation Event do Animator antigo)
    public void OnHurtAnimationEnd()
    {
        isHurt = false;
    }

    private IEnumerator DamageFlashCoroutine()
    {
        isFlashing = true;

        for (int i = 0; i < bodyParts.Length; i++)
        {
            if (bodyParts[i] != null)
                bodyParts[i].color = flashColor;
        }

        yield return new WaitForSeconds(flashDuration);

        for (int i = 0; i < bodyParts.Length; i++)
        {
            if (bodyParts[i] != null)
                bodyParts[i].color = originalColors[i];
        }

        isFlashing = false;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log("[BossDonna] Boss derrotado! Notificando a PhaseExit...");

        if (OnBossDefeated != null) OnBossDefeated.Invoke();

        if (bossHPUI != null) bossHPUI.Hide();

        if (rig != null) rig.PlayDie();   // cambaleia, cai para trás e fica no chão

        PlaySFX(deathSFX);

        if (goldenDiscFragmentPrefab != null)
        {
            Instantiate(goldenDiscFragmentPrefab, transform.position, Quaternion.identity);
        }

        StartCoroutine(DieSequence());
    }

    private IEnumerator DieSequence()
    {
        var colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.enabled = false;
        }

        yield return new WaitForSeconds(destroyDelay);
        Destroy(gameObject);
    }

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null && audioSource != null)
            audioSource.PlayOneShot(clip);
    }
}

using UnityEngine;
using System.Collections;
using PopAdventure.Fase1;   // DNRig / DNAnim (rig procedural da Donna)

public class BossDonna : MonoBehaviour, IDamageable
{
    private enum SkateAim { Esquerda, Frente, LadoDoPlayer }

    // ── STATS ─────────────────────────────────────────────────────
    [Header("Stats")]
    [SerializeField] private int maxHP = 300;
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
    [SerializeField] private float skateWindBeats = 0.75f;
    [SerializeField] private float skateThrowBeats = 1f;
    [SerializeField] private float skateRecoverBeats = 1f;
    [Tooltip("Segundos até o boss sumir depois de morrer (ela fica deitada no chão nesse tempo).")]
    [SerializeField] private float destroyDelay = 3f;

    // ── DIAGNÓSTICO ───────────────────────────────────────────────
    [Header("Diagnóstico")]
    [Tooltip("Escreve no Console cada passo importante (ativação, dano, patins). Desligue quando tudo estiver funcionando.")]
    [SerializeField] private bool debugLogs = true;
    [Tooltip("Se o boss NÃO tiver nenhum Collider2D (nem nos filhos), cria um BoxCollider2D do tamanho do corpo da Donna.")]
    [SerializeField] private bool autoCollider = true;
    [Tooltip("O collider criado automaticamente é Trigger (o player atravessa o boss; as notas musicais acertam do mesmo jeito).")]
    [SerializeField] private bool autoColliderIsTrigger = true;
    [Tooltip("Marque se os patins saírem para o lado ERRADO. A direção já é calculada do boss para o player; esta caixa só inverte o resultado.")]
    [SerializeField] private bool invertSkateDirection = false;
    [Tooltip("Ao iniciar, força a Donna a olhar para a ESQUERDA (corrige Scale X positivo no 'Visual'). Mantenha marcado.")]
    [SerializeField] private bool forceFaceLeft = true;
    [Tooltip("Esquerda (padrão) = os patins SEMPRE andam para a esquerda, de onde o player chega. "
           + "Frente = os patins saem para o lado em que a Donna está virada (o lado do 'SkateSpawn'), sempre coerente com o desenho. "
           + "Lado Do Player = para o lado onde o player está, como na versão antiga.")]
    [SerializeField] private SkateAim skateAim = SkateAim.Esquerda;

    // ── PROJÉTEIS ─────────────────────────────────────────────────
    [Header("Projéteis")]
    [SerializeField] private GameObject skateProjectilePrefab;
    [SerializeField] private int skateDamage = 15;
    [SerializeField] private float skateSpeed = 6f;
    [SerializeField] private Transform skateSpawnPoint;

    // ── DROPS DE CURA ─────────────────────────────────────────────
    [Header("Drops de Cura")]
    [SerializeField] private GameObject musicNoteHealPrefab;
    [SerializeField] private int maxHealDrops = 2;

    // ── RECOMPENSA ────────────────────────────────────────────────
    [Header("Fragmento")]
    [SerializeField] private GameObject goldenDiscFragmentPrefab;
    [Tooltip("Número da fase que este fragmento libera (Donna = Fase 1 -> 1). Vale mais que o 'Phase Index' salvo no prefab.")]
    [SerializeField] private int fragmentPhaseIndex = 1;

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
    [SerializeField] private Color flashColor = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private float flashDuration = 0.12f;

    // ── ESTADO ───────────────────────────────────────────────────
    private int currentHP;
    private bool isDead;
    private bool isPhase2;
    private bool isBossActive = false;
    private bool introDone = false;   // ataques só começam depois da Intro
    private bool isPhaseChanging = false; // sem ataques durante a animação de mudança de fase
    private int healDropCount = 0;
    private int attackPattern = 0;
    private bool isHurt = false;
    private bool isFlashing = false;
    private Coroutine hurtCoroutine;

    // ── RELÓGIO DE BATIDAS DO RIG ────────────────────────────────
    // O DNRig mede tudo em BATIDAS. Aqui o relógio anda sozinho no BPM da fase e é "puxado" para a batida
    // real a cada evento do RhythmManager (assim a dança fica colada na música sem depender da API dele).
    private double beatPos;
    private bool clockRunning;

    // ── COMPONENTES ───────────────────────────────────────────────
    private AudioSource audioSource;
    private SpriteRenderer[] bodyParts;
    private Color[] originalColors;
    private Transform player;

    // ── EVENTS ───────────────────────────────────────────────────
    public System.Action<int, int> OnHealthChanged;
    public System.Action OnBossDefeated;

    private float CurrentBpm { get { return isPhase2 ? phase2Bpm : phase1Bpm; } }
    private float BeatSeconds { get { return 60f / Mathf.Max(1f, CurrentBpm); } }

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        currentHP = maxHP;

        // OBS: "obj?.Metodo()" NÃO funciona com objetos da Unity (um componente que não existe é um "null falso"
        // e o ?. chama o método mesmo assim => MissingComponentException). Por isso tudo aqui usa "if (x != null)".
        if (rig == null) rig = GetComponentInChildren<DNRig>(true);
        if (rig == null)
            Debug.LogError("[BossDonna] DNRig não encontrado nos filhos de '" + name + "'. Use o menu Pop Adventure > Fase 1 > Colocar Donna no objeto selecionado.", this);
        else
            rig.SkateReleased += OnSkateReleased;

        bodyParts = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[bodyParts.Length];
        for (int i = 0; i < bodyParts.Length; i++)
        {
            if (bodyParts[i] != null)
                originalColors[i] = bodyParts[i].color;
        }

        if (bossHPUI == null)
            bossHPUI = FindObjectOfType<BossHPUIToolkit>();

        EnsureCollider();
    }

    // A Donna deve olhar para a ESQUERDA: o SkateSpawn (na frente dela) precisa ficar à esquerda da raiz do boss.
    // Se ficar à direita, o objeto 'Visual' está com Scale X POSITIVO (acontece ao digitar a escala no Inspector).
    private void CheckFacing()
    {
        Transform sp = skateSpawnPoint != null ? skateSpawnPoint : (rig != null ? rig.SkateSpawn : null);
        if (sp == null) return;
        float side = sp.position.x - (rig != null ? rig.transform.position.x : transform.position.x);
        if (side > 0.01f)
            Debug.LogWarning("[BossDonna] A Donna está olhando para a DIREITA (o SkateSpawn está " + side.ToString("F1") + " à direita do boss). "
                + "Ela deve olhar para a ESQUERDA: ponha Scale X NEGATIVO no objeto 'Visual' (ex.: -1, 1, 1; com escala 2: -2, 2, 2).", this);
        else
            Log("Donna olhando para a ESQUERDA (SkateSpawn " + (-side).ToString("F1") + " à esquerda do boss) - ok");
    }

    private void Log(string msg)
    {
        if (debugLogs) Debug.Log("[BossDonna] " + msg, this);
    }

    // O rig NÃO tem collider. Se o collider do boss estava no sprite antigo (e ele foi removido/desligado), ninguém consegue acertá-lo.
    private void EnsureCollider()
    {
        Collider2D existing = GetComponentInChildren<Collider2D>();   // só objetos ativos
        if (existing != null)
        {
            Log("Collider2D encontrado: '" + existing.name + "' (" + existing.GetType().Name + ", trigger=" + existing.isTrigger + ", layer=" + LayerMask.LayerToName(existing.gameObject.layer) + ")");
            return;
        }
        if (!autoCollider)
        {
            Debug.LogWarning("[BossDonna] Nenhum Collider2D no boss: nada vai conseguir acertá-lo. Adicione um BoxCollider2D ou marque 'Auto Collider'.", this);
            return;
        }

        bool has = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        for (int i = 0; i < bodyParts.Length; i++)
        {
            if (bodyParts[i] == null || bodyParts[i].sprite == null) continue;
            if (!has) { b = bodyParts[i].bounds; has = true; }
            else b.Encapsulate(bodyParts[i].bounds);
        }
        if (!has) { Debug.LogWarning("[BossDonna] Sem sprites para medir o collider automático.", this); return; }

        Vector3 ls = transform.lossyScale;
        BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = autoColliderIsTrigger;
        box.offset = (Vector2)transform.InverseTransformPoint(b.center);
        box.size = new Vector2(b.size.x * 0.8f / Mathf.Max(0.01f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(0.01f, Mathf.Abs(ls.y)));
        Log("Nenhum Collider2D encontrado: criei um BoxCollider2D automático (offset=" + box.offset + ", size=" + box.size + ", trigger=" + box.isTrigger + ").");
    }

    void Start()
    {
        if (PlayerController.Instance != null)
            player = PlayerController.Instance.transform;

        // Oculta a UI de HP ao carregar a cena
        if (bossHPUI != null) bossHPUI.Hide();

        // Antes da luta: parada, cabeça baixa
        if (rig != null) rig.PlayDormant();

        Log("Start: rig=" + (rig != null) + ", skatePrefab=" + (skateProjectilePrefab != null) + ", skateSpawn=" + (skateSpawnPoint != null)
            + ", bossHPUI=" + (bossHPUI != null) + ", player=" + (player != null) + ", RhythmManager=" + (RhythmManager.Instance != null));
        if (skateProjectilePrefab == null) Debug.LogWarning("[BossDonna] 'Skate Projectile Prefab' está vazio: os patins não vão aparecer.", this);
        if (forceFaceLeft && rig != null && rig.transform.lossyScale.x > 0f)
        {
            rig.SetFacing(-1);
            Log("Donna estava olhando para a DIREITA (Scale X positivo): virei para a ESQUERDA. Para fixar, ponha Scale X negativo no 'Visual' do prefab.");
        }
        CheckFacing();
        if (bossHPUI == null) Debug.LogWarning("[BossDonna] 'Boss HP UI' não encontrado na cena: a barra de vida do boss não vai atualizar.", this);
    }

    void Update()
    {
        if (clockRunning)
            beatPos += Time.deltaTime * CurrentBpm / 60.0;
    }

    void OnEnable() { RhythmManager.OnBeatNumberStatic += OnBeat; }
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
        Log("HP " + currentHP + "/" + maxHP + " | bossHPUI=" + (bossHPUI != null));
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
        Log("Ataque de patins: começou a preparação");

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
        Log("Patins soltos (evento do rig)");
        PlaySFX(attackSFX);
        SpawnSkateEvent();
    }

    public void SpawnSkateEvent()
    {
        if (isDead) return;
        if (skateProjectilePrefab == null)
        {
            Debug.LogWarning("[BossDonna] SpawnSkateEvent: 'Skate Projectile Prefab' está vazio.", this);
            return;
        }

        if (player == null && PlayerController.Instance != null)
            player = PlayerController.Instance.transform;

        Vector3 spawnPos;
        if (skateSpawnPoint != null) spawnPos = skateSpawnPoint.position;
        else if (rig != null) spawnPos = rig.SkateSpawn.position;
        else spawnPos = transform.position + Vector3.left;

        // Direção dos patins. Padrão (Frente): para o lado em que a Donna está virada = o lado do SkateSpawn em relação ao boss.
        // Assim os patins SEMPRE saem pela frente dela e andam para longe do corpo, qualquer que seja o lado do player.
        Vector2 dir = Vector2.left;   // a Donna olha para a ESQUERDA (o player chega pela esquerda)
        float refX = rig != null ? rig.transform.position.x : transform.position.x;   // centro do DESENHO (a raiz do boss pode estar deslocada)
        float side = spawnPos.x - refX;
        if (skateAim == SkateAim.Esquerda)
        {
            // sempre para a esquerda, a partir do SkateSpawn (que já está na frente da Donna)
        }
        else if (skateAim == SkateAim.Frente)
        {
            if (Mathf.Abs(side) > 0.01f) dir = side > 0f ? Vector2.right : Vector2.left;
        }
        else if (player != null)
        {
            dir = (player.position - new Vector3(refX, transform.position.y, 0f)).normalized;
            dir.y = 0f;
            if (dir == Vector2.zero) dir = Vector2.left;
        }

        if (invertSkateDirection) dir = -dir;

        GameObject obj = Instantiate(skateProjectilePrefab, spawnPos, Quaternion.identity);

        SkateProjectile skateScript = obj.GetComponent<SkateProjectile>();
        if (skateScript != null)
        {
            skateScript.Init(dir, skateSpeed, skateDamage);
        }
        else
        {
            Debug.LogWarning("[BossDonna] O prefab dos patins não tem o script SkateProjectile: ele vai ficar parado.", this);
        }
        Log("Patins criados em " + spawnPos + " | direção " + dir + " (boss.x=" + transform.position.x.ToString("F1")
            + (player != null ? ", player.x=" + player.position.x.ToString("F1") : ", sem player")
            + ", mira=" + skateAim + ", invertido=" + invertSkateDirection + ") | velocidade " + skateSpeed + " | dano " + skateDamage);
    }

    public void TakeDamage(int damage)
    {
        if (isDead || !isBossActive)
        {
            Log("TakeDamage(" + damage + ") IGNORADO: isDead=" + isDead + ", isBossActive=" + isBossActive + " (o BossTrigger precisa chamar ActivateBoss)");
            return;
        }

        currentHP -= damage;
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);
        Log("Dano " + damage + " -> HP " + currentHP + "/" + maxHP + " | bossHPUI=" + (bossHPUI != null));

        // try/catch: se a HUD/um assinante der erro, o boss continua levando dano e pode morrer normalmente
        try { if (OnHealthChanged != null) OnHealthChanged.Invoke(currentHP, maxHP); }
        catch (System.Exception e) { Debug.LogException(e, this); }
        try { if (bossHPUI != null) bossHPUI.UpdateHP(currentHP, maxHP); }
        catch (System.Exception e) { Debug.LogError("[BossDonna] ERRO dentro de BossHPUIToolkit.UpdateHP (é por isso que a barra não mexe):", this); Debug.LogException(e, this); }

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

        Debug.Log("[BossDonna] Boss derrotado! Criando o fragmento e notificando a PhaseExit...");

        // 1) O FRAGMENTO VEM PRIMEIRO: nada que dê erro depois (HUD, PhaseExit, animação) pode impedir o drop.
        DropGoldenDiscFragment();

        // 2) o resto, cada um isolado
        try { if (OnBossDefeated != null) OnBossDefeated.Invoke(); }
        catch (System.Exception e) { Debug.LogError("[BossDonna] ERRO num assinante de OnBossDefeated (PhaseExit?):", this); Debug.LogException(e, this); }

        try { if (bossHPUI != null) bossHPUI.Hide(); }
        catch (System.Exception e) { Debug.LogError("[BossDonna] ERRO em BossHPUIToolkit.Hide:", this); Debug.LogException(e, this); }

        try { if (rig != null) rig.PlayDie(); }   // cambaleia, cai para trás e fica no chão
        catch (System.Exception e) { Debug.LogException(e, this); }

        PlaySFX(deathSFX);

        StartCoroutine(DieSequence());
    }

    private void DropGoldenDiscFragment()
    {
        if (goldenDiscFragmentPrefab == null)
        {
            Debug.LogError("[BossDonna] 'Golden Disc Fragment Prefab' está VAZIO no Inspector: o disco dourado não pode cair. Arraste o prefab do fragmento para esse campo.", this);
            return;
        }

        // sobe um pouco: o boss cai no chão e o fragmento não pode nascer enterrado
        Vector3 dropPos = transform.position + Vector3.up * 1.0f;
        GameObject frag = Instantiate(goldenDiscFragmentPrefab, dropPos, Quaternion.identity);
        if (frag != null && !frag.activeSelf) frag.SetActive(true);

        CollectibleDiscFragment collectible = frag != null ? frag.GetComponentInChildren<CollectibleDiscFragment>() : null;
        if (collectible != null)
            collectible.SetPhaseIndex(fragmentPhaseIndex);
        else
            Debug.LogWarning("[BossDonna] O prefab do fragmento não tem o script CollectibleDiscFragment.", this);
        Log("Fragmento do Disco Dourado criado: '" + (frag != null ? frag.name : "?") + "' em " + dropPos);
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

    // Botão direito no componente "Boss Donna" (em Play) > "Diagnóstico": escreve o estado completo no Console
    [ContextMenu("Diagnóstico")]
    private void Diagnostico()
    {
        Debug.Log("[BossDonna] DIAGNÓSTICO | ativo=" + isBossActive + " intro=" + introDone + " morto=" + isDead + " fase2=" + isPhase2 + " HP=" + currentHP + "/" + maxHP
            + "\n rig=" + (rig != null) + " skatePrefab=" + (skateProjectilePrefab != null) + " skateSpawn=" + (skateSpawnPoint != null) + " bossHPUI=" + (bossHPUI != null)
            + "\n RhythmManager=" + (RhythmManager.Instance != null) + " player=" + (player != null) + " Time.timeScale=" + Time.timeScale, this);
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
            Debug.Log("[BossDonna]  collider '" + c.name + "' " + c.GetType().Name + " enabled=" + c.enabled + " trigger=" + c.isTrigger + " layer=" + LayerMask.LayerToName(c.gameObject.layer) + " bounds=" + c.bounds, c);
    }

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null && audioSource != null)
            audioSource.PlayOneShot(clip);
    }
}
using UnityEngine;
using System.Collections;

/// <summary>
/// POP ADVENTURE - CollectibleDiscFragment (v2, à prova de falha)
/// Ao ser coletado, registra o fragmento, atualiza a HUD, salva o jogo e abre a saída da fase.
///
/// Coleta por DOIS caminhos (qualquer um basta):
///  1) Trigger: o player encosta no Collider2D do fragmento (o script cria/ajusta o collider sozinho).
///  2) Proximidade: o player chegou a "Pickup Radius" de distância (não depende de collider nem de tag).
/// </summary>
public class CollectibleDiscFragment : MonoBehaviour
{
    [Header("Fragment")]
    [Tooltip("Informe o número da fase correspondente (Ex: 1 para Fase 1, 2 para Fase 2)")]
    [SerializeField] private int phaseIndex = 1;

    [Header("Coleta")]
    [Tooltip("Distância (em unidades) do player para coletar mesmo sem colisão. 0 desliga.")]
    [SerializeField] private float pickupRadius = 1.3f;
    [Tooltip("Mostra no Console cada etapa da coleta. Desligue quando estiver tudo certo.")]
    [SerializeField] private bool debugLogs = true;

    [Header("Audio")]
    [SerializeField] private AudioClip collectSFX;

    [Header("Effect")]
    [SerializeField] private ParticleSystem collectEffect;

    [Header("Animation")]
    [SerializeField] private float rotationSpeed = 60f;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private float pulseAmount = 0.05f;

    private bool isCollected;
    private SpriteRenderer spriteRenderer;
    private Vector3 originalScale;

    private void Awake()
    {
        EnsureTriggerCollider();
        ValidatePhaseIndex();
    }

    /// <summary>Quem cria o fragmento (ex.: BossDonna) define a fase. Vale mais que o valor salvo no prefab.</summary>
    public void SetPhaseIndex(int index)
    {
        phaseIndex = index;
        Log("Fase do fragmento definida por código: " + phaseIndex);
    }

    // phaseIndex 0 (ou negativo) não registra nada no GameManager: a HUD não acende e a próxima fase não abre.
    private void ValidatePhaseIndex()
    {
        if (phaseIndex >= 1) return;
        Debug.LogWarning("[CollectibleDiscFragment] 'Phase Index' está " + phaseIndex + " no prefab. O mínimo é 1 (Fase 1). Usando 1 - corrija o valor no Inspector do prefab.", this);
        phaseIndex = 1;
    }

    private void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        originalScale = transform.localScale;

        Log("Fragmento da Fase " + phaseIndex + " criado em " + transform.position
            + " | pickupRadius=" + pickupRadius + " | player=" + (PlayerController.Instance != null));

        StartCoroutine(GoldenEffect());
    }

    // Garante que existe um Collider2D e que ele é Trigger (senão o player atravessa/bate e nada acontece).
    private void EnsureTriggerCollider()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) col = GetComponentInChildren<Collider2D>();

        if (col == null)
        {
            CircleCollider2D circle = gameObject.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            float r = 0.6f;
            if (sr != null && sr.sprite != null)
            {
                Vector3 ls = transform.lossyScale;
                float s = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y)));
                r = Mathf.Max(sr.bounds.extents.x, sr.bounds.extents.y) / s;
            }
            circle.radius = r * 1.3f;
            Log("Sem Collider2D no prefab: criei um CircleCollider2D trigger (raio " + circle.radius + ").");
        }
        else if (!col.isTrigger)
        {
            col.isTrigger = true;
            Log("O Collider2D do fragmento NÃO era Trigger: marquei Is Trigger.");
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider2D other)
    {
        if (isCollected || other == null) return;

        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null;
        if (!isPlayer) return;

        Log("Player encostou no fragmento (trigger).");
        StartCoroutine(Collect());
    }

    private void Update()
    {
        if (isCollected || pickupRadius <= 0f) return;

        PlayerController p = PlayerController.Instance;
        if (p == null) return;

        // distância em 2D, do centro do fragmento ao centro do player
        if (Vector2.Distance(p.transform.position, transform.position) <= pickupRadius)
        {
            Log("Player a " + Vector2.Distance(p.transform.position, transform.position).ToString("F2") + " do fragmento (proximidade).");
            StartCoroutine(Collect());
        }
    }

    private IEnumerator Collect()
    {
        if (isCollected) yield break;
        isCollected = true;

        // Efeito visual
        if (collectEffect != null)
        {
            ParticleSystem fx = Instantiate(
                collectEffect,
                transform.position,
                Quaternion.identity
            );

            Destroy(fx.gameObject, 3f);
        }

        // Som
        if (collectSFX != null)
        {
            AudioSource.PlayClipAtPoint(
                collectSFX,
                transform.position
            );
        }

        // Pequeno efeito de câmera lenta
        Time.timeScale = 0.3f;

        yield return new WaitForSecondsRealtime(0.5f);

        Time.timeScale = 1f;

        Debug.Log("[CollectibleDiscFragment] Coletado fragmento da Fase " + phaseIndex + "!");

        // Registra o fragmento e desbloqueia a próxima fase no GameManager (cada etapa isolada: um erro não trava as outras)
        if (GameManager.Instance != null)
        {
            try { GameManager.Instance.CollectFragment(phaseIndex); }
            catch (System.Exception e) { Debug.LogError("[CollectibleDiscFragment] ERRO em GameManager.CollectFragment:", this); Debug.LogException(e, this); }

            try { GameManager.Instance.SaveGame(); }
            catch (System.Exception e) { Debug.LogError("[CollectibleDiscFragment] ERRO em GameManager.SaveGame:", this); Debug.LogException(e, this); }

            Log("GameManager.FragmentsCollected = " + GameManager.Instance.FragmentsCollected);
        }
        else
        {
            Debug.LogError("[CollectibleDiscFragment] GameManager.Instance é NULL: o fragmento não foi registrado. Em Play direto na cena, o GameManager precisa existir na cena (ou comece pelo MainMenu).", this);
        }

        // Atualiza a HUD à força (não depende do evento OnFragmentCollected)
        if (HUDUIToolkit.Instance != null && GameManager.Instance != null)
        {
            try { HUDUIToolkit.Instance.UpdateFragments(GameManager.Instance.FragmentsCollected); }
            catch (System.Exception e) { Debug.LogException(e, this); }
        }
        else
        {
            Debug.LogWarning("[CollectibleDiscFragment] HUDUIToolkit.Instance não encontrado: a HUD não foi atualizada à mão.", this);
        }

        // Abre a porta de saída
        PhaseExit exit = FindFirstObjectByType<PhaseExit>();
        if (exit != null)
        {
            try { exit.Open(); }
            catch (System.Exception e) { Debug.LogError("[CollectibleDiscFragment] ERRO em PhaseExit.Open:", this); Debug.LogException(e, this); }
        }
        else
        {
            Debug.LogWarning("[CollectibleDiscFragment] Nenhuma PhaseExit na cena: não há porta para abrir.", this);
        }

        Destroy(gameObject);
    }

    private void Log(string msg)
    {
        if (debugLogs) Debug.Log("[CollectibleDiscFragment] " + msg, this);
    }

    private IEnumerator GoldenEffect()
    {
        float time = 0f;

        while (!isCollected)
        {
            time += Time.deltaTime;

            // Rotação
            transform.Rotate(
                Vector3.forward,
                rotationSpeed * Time.deltaTime
            );

            // Pulsação
            float scale =
                1f + Mathf.Sin(time * pulseSpeed) * pulseAmount;

            transform.localScale =
                originalScale * scale;

            // Brilho
            if (spriteRenderer != null)
            {
                float brightness =
                    1f + Mathf.Sin(time * 6f) * 0.2f;

                spriteRenderer.color = new Color(
                    brightness,
                    brightness * 0.85f,
                    0f
                );
            }

            yield return null;
        }
    }
}
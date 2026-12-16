using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Nota (cura), Vinil (moeda) ou Fragmento do Disco Dourado (fim da fase).
    /// Coleta: qualquer colisor do Player (MTPlayerHook OU tag Player). Vinil -> MTLevelController.NotifyVinyl + ponte com o seu GameManager.
    /// O balanço usa a posição LOCAL, então funciona com qualquer pai (cada vinil fica onde foi colocado).
    /// </summary>
    public class MTPickup : MonoBehaviour
    {
        public enum PickupKind { Note, Vinyl, Fragment }

        public PickupKind kind = PickupKind.Vinyl;
        public float healAmount = 15f;
        public int value = 1;
        [Tooltip("Opcional: ligue aqui mais algum método seu (o UnityEvent roda DEPOIS da ponte automática).")]
        public UnityEvent onCollected = new UnityEvent();
        public AudioClip collectSound;
        public float bobHeight = 0.12f;
        public float bobSpeed = 2f;
        public float spinSpeed = 0f;

        Vector3 baseLocal;
        float phase;
        bool taken;
        static bool warnedNoHook;

        void Start()
        {
            baseLocal = transform.localPosition;
            phase = transform.position.x * 0.7f;
        }

        void Update()
        {
            if (taken) return;
            if (bobHeight > 0f) transform.localPosition = baseLocal + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
            if (spinSpeed != 0f) transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }

        void OnTriggerEnter2D(Collider2D other) { TryCollect(other); }
        void OnTriggerStay2D(Collider2D other) { TryCollect(other); }

        void TryCollect(Collider2D other)
        {
            if (taken || !MTUtil.IsPlayer(other)) return;
            taken = true;

            switch (kind)
            {
                case PickupKind.Note:
                    {
                        MTPlayerHook hook = other.GetComponentInParent<MTPlayerHook>();
                        if (hook == null) hook = MTPlayerHook.Instance;
                        if (hook != null) hook.Heal(healAmount);
                        else if (!warnedNoHook)
                        {
                            warnedNoHook = true;
                            Debug.LogWarning("[MT] Nota coletada, mas o Player não tem MTPlayerHook: ligue a cura à mão (onCollected) ou rode POP ADVENTURE > Mayhem Theatre > Tags, Layers e Player.");
                        }
                        break;
                    }
                case PickupKind.Vinyl:
                    {
                        if (MTLevelController.Instance != null) MTLevelController.Instance.NotifyVinyl(value);
                        else MTGameBridge.AddVinyls(value);
                        break;
                    }
                case PickupKind.Fragment:
                    {
                        if (MTLevelController.Instance != null) MTLevelController.Instance.NotifyFragment();
                        else MTGameBridge.AddFragment();
                        if (MTLevelController.Instance != null) MTLevelController.Instance.CompleteLevel();
                        break;
                    }
            }

            if (collectSound != null) AudioSource.PlayClipAtPoint(collectSound, transform.position);
            onCollected.Invoke();

            Collider2D[] cs = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < cs.Length; i++) cs[i].enabled = false;
            StartCoroutine(PopAndDie());
        }

        IEnumerator PopAndDie()
        {
            SpriteRenderer[] rs = GetComponentsInChildren<SpriteRenderer>();
            Vector3 s0 = transform.localScale;
            float t = 0f;
            const float dur = 0.16f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                transform.localScale = s0 * (1f + 0.6f * k);
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null) continue;
                    Color c = rs[i].color;
                    c.a = 1f - k;
                    rs[i].color = c;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}

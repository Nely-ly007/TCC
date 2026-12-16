using System;
using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>Os 5 momentos musicais/seções da Fase 4.</summary>
    public enum MTMoment
    {
        Fase1 = 0,         // Disco Fever (reprise)
        Fase2 = 1,         // The Hive (reprise)
        Fase3 = 2,         // Graveyard Groove (reprise)
        Fase4 = 3,         // Mayhem Theatre (tema próprio)
        MixHarmonico = 4   // Luta final contra a Lady in Red
    }

    /// <summary>Tudo que leva dano do Player (inimigos, boss) implementa isto.</summary>
    public interface IMTDamageable
    {
        bool IsDead { get; }
        void TakeDamage(float amount, Vector2 hitPoint);
    }

    /// <summary>
    /// Rig/animação PROCEDURAL (sem Animator). O MTBossController e o MTEnemy procuram (GetComponentInChildren)
    /// um componente que implemente isto no prefab e repassam os mesmos parâmetros que mandariam ao Animator.
    ///
    /// BOSS (MTBossController):
    ///   Trigger: Intro, Telegraph, Attack, Hurt, Transform, Die
    ///   Int:     AttackId (0 patins, 1 holofotes, 2 enxame, 3 cortina, 4 mãos, 5 máscaras), Form (1..3)
    ///   Bool:    Vulnerable (janela de ataque aberta: o boss desce e fica ao alcance do Player)
    /// INIMIGO (MTEnemy):
    ///   Trigger: Spawn, Attack (início do bote), Hurt, Die
    ///   Float:   Speed (|velocidade horizontal| em un/s), VelY (velocidade vertical)
    ///   Bool:    Grounded, Lunging
    /// </summary>
    public interface IMTAnimSink
    {
        void AnimTrigger(string name);
        void AnimInt(string name, int value);
        void AnimBool(string name, bool value);
        void AnimFloat(string name, float value);
    }

    /// <summary>Configuração de um momento musical (usada pelo MTMusicDirector).</summary>
    [Serializable]
    public class MTMomentConfig
    {
        public MTMoment moment;
        public string label;
        public AudioClip clip;
        public float bpm = 64f;
        public bool loop = true;
        [Range(0f, 1f)] public float volume = 1f;
        public Color backgroundColor = Color.black;
    }

    /// <summary>Evita contar o mesmo projétil várias vezes (callback + varredura de sobreposição).</summary>
    public class MTHitGate
    {
        readonly int[] ids = new int[6];
        readonly float[] times = new float[6];
        int next;
        public float window = 0.35f;

        public bool Allow(int id)
        {
            float now = Time.time;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == id && now - times[i] < window) return false;
            ids[next] = id;
            times[next] = now;
            next = (next + 1) % ids.Length;
            return true;
        }

        public static int IdOf(Collider2D c)
        {
            UnityEngine.Object o = c.attachedRigidbody != null ? (UnityEngine.Object)c.attachedRigidbody : c;
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
    }

    public static class MTDamage
    {
        public const float DefaultPlayerShotDamage = 10f;

        static readonly System.Collections.Generic.Dictionary<Type, bool> typeCache = new System.Collections.Generic.Dictionary<Type, bool>();
        static readonly System.Collections.Generic.HashSet<string> reported = new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// Lê o dano de um projétil/ataque do Player. Ordem: componente MTDamageSource; tag/layer "PlayerShot";
        /// palavras-chave (MTSettings.shotKeywords) no nome do objeto, na tag ou no nome de um script do objeto
        /// (ex.: "MusicProjectile"). Objetos da própria Fase 4 (inimigos, tiros do boss, pickups, Player) nunca contam.
        /// </summary>
        public static bool TryReadPlayerShot(Collider2D other, out float damage)
        {
            damage = 0f;
            if (other == null) return false;
            if (IsOurs(other)) return false;

            MTDamageSource src = other.GetComponentInParent<MTDamageSource>();
            if (src != null)
            {
                damage = src.damage;
                src.NotifyHit();
                return true;
            }

            MTSettings st = MTSettings.Get();
            GameObject go = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;

            bool shot = false;
            if (!string.IsNullOrEmpty(st.tagPlayerShot) && go.tag == st.tagPlayerShot) shot = true;
            if (!shot && !string.IsNullOrEmpty(st.layerPlayerShot))
            {
                int l = LayerMask.NameToLayer(st.layerPlayerShot);
                if (l >= 0 && go.layer == l) shot = true;
            }
            if (!shot) shot = HasKeyword(go.name, st) || HasKeyword(other.gameObject.name, st) || HasKeyword(go.tag, st) || ScriptNameMatches(go, st);

            if (!shot) { ReportUnknown(other, go); return false; }

            damage = st.defaultShotDamage > 0f ? st.defaultShotDamage : DefaultPlayerShotDamage;
            return true;
        }

        static bool IsOurs(Collider2D other)
        {
            if (other.GetComponentInParent<MTPlayerHook>() != null) return true;
            if (other.GetComponentInParent<MTEnemy>() != null) return true;
            if (other.GetComponentInParent<MTShot>() != null) return true;
            if (other.GetComponentInParent<MTContactDamage>() != null) return true;
            if (other.GetComponentInParent<MTPickup>() != null) return true;
            if (other.GetComponentInParent<MTBossBody>() != null) return true;
            if (other.GetComponentInParent<MTTimedHazard>() != null) return true;
            if (other.GetComponentInParent<MTBeatHazard>() != null) return true;
            if (other.GetComponentInParent<MTMovingPlatform>() != null) return true;
            if (other.GetComponentInParent<MTBeatPlatform>() != null) return true;
            if (other.GetComponentInParent<MTSpinner>() != null) return true;
            if (other.CompareTag("Player")) return true;
            return false;
        }

        static bool HasKeyword(string text, MTSettings st)
        {
            if (string.IsNullOrEmpty(text) || st.shotKeywords == null) return false;
            for (int i = 0; i < st.shotKeywords.Length; i++)
            {
                string k = st.shotKeywords[i];
                if (!string.IsNullOrEmpty(k) && text.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        static bool ScriptNameMatches(GameObject go, MTSettings st)
        {
            MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbs.Length; i++)
            {
                if (mbs[i] == null) continue;
                Type t = mbs[i].GetType();
                bool hit;
                if (!typeCache.TryGetValue(t, out hit))
                {
                    hit = HasKeyword(t.Name, st);
                    typeCache[t] = hit;
                }
                if (hit) return true;
            }
            return false;
        }

        /// <summary>Avisa UMA vez por nome quando algo com Rigidbody2D encosta num inimigo e não foi reconhecido como tiro.</summary>
        static void ReportUnknown(Collider2D other, GameObject go)
        {
            if (other.attachedRigidbody == null || other.attachedRigidbody.bodyType == RigidbodyType2D.Static) return;
            if (go.CompareTag("Player")) return;
            string key = go.name;
            if (!reported.Add(key)) return;
            Debug.LogWarning("[MT] O objeto '" + go.name + "' tocou um inimigo/boss da Fase 4 mas NÃO foi reconhecido como tiro do Player. " +
                             "Se for o seu projétil: adicione o componente MTDamageSource ao prefab dele (menu POP ADVENTURE > Mayhem Theatre > Tags, Layers e Player), " +
                             "ou acrescente uma palavra do nome dele em MTSettings > Shot Keywords.");
        }
    }

    public static class MTUtil
    {
        static Sprite whiteSprite;
        static Sprite discSprite;

        /// <summary>Sprite branco 1x1 unidade (para telegraphs, barras, placeholders).</summary>
        public static Sprite WhiteSprite
        {
            get
            {
                if (whiteSprite == null)
                {
                    Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    Color[] px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    t.SetPixels(px);
                    t.filterMode = FilterMode.Point;
                    t.Apply();
                    whiteSprite = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                    whiteSprite.name = "MT_White";
                }
                return whiteSprite;
            }
        }

        /// <summary>Disco/círculo com 1 unidade de diâmetro.</summary>
        public static Sprite DiscSprite
        {
            get
            {
                if (discSprite == null)
                {
                    const int s = 64;
                    Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, false);
                    Color[] px = new Color[s * s];
                    float r = s * 0.5f;
                    for (int y = 0; y < s; y++)
                    {
                        for (int x = 0; x < s; x++)
                        {
                            float dx = x + 0.5f - r;
                            float dy = y + 0.5f - r;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float a = Mathf.Clamp01(r - d);
                            px[y * s + x] = new Color(1f, 1f, 1f, a);
                        }
                    }
                    t.SetPixels(px);
                    t.filterMode = FilterMode.Bilinear;
                    t.Apply();
                    discSprite = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
                    discSprite.name = "MT_Disc";
                }
                return discSprite;
            }
        }

        // Compatível com Unity 2022 (velocity) e Unity 6 (linearVelocity)
        public static void SetVelocity(Rigidbody2D rb, Vector2 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }

        public static Vector2 GetVelocity(Rigidbody2D rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static T FindFirst<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return UnityEngine.Object.FindFirstObjectByType<T>();
#else
            return UnityEngine.Object.FindObjectOfType<T>();
#endif
        }

        public static T[] FindAll<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            return UnityEngine.Object.FindObjectsOfType<T>();
#endif
        }

        public static bool IsPlayer(Collider2D c)
        {
            if (c == null) return false;
            if (c.GetComponentInParent<MTPlayerHook>() != null) return true;
            string tag = MTSettings.Get().tagPlayer;
            if (c.gameObject.tag == tag) return true;
            if (c.attachedRigidbody != null && c.attachedRigidbody.gameObject.tag == tag) return true;
            return c.transform.root.gameObject.tag == tag;
        }

        /// <summary>Transform do Player (MTPlayerHook, ou objeto com a tag Player).</summary>
        public static Transform FindPlayer()
        {
            if (MTPlayerHook.Instance != null) return MTPlayerHook.Instance.transform;
            GameObject go = null;
            try { go = GameObject.FindWithTag(MTSettings.Get().tagPlayer); }
            catch (UnityException) { go = null; }
            return go != null ? go.transform : null;
        }

        /// <summary>Procura um rig procedural (IMTAnimSink) no objeto ou nos filhos.</summary>
        public static IMTAnimSink FindSink(GameObject go)
        {
            if (go == null) return null;
            return go.GetComponentInChildren<IMTAnimSink>(true);
        }

        public static Bounds RendererBounds(GameObject go, out bool found)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            found = false;
            Bounds b = new Bounds(go.transform.position, Vector3.one * 2f);
            for (int i = 0; i < rs.Length; i++)
            {
                if (!found) { b = rs[i].bounds; found = true; }
                else b.Encapsulate(rs[i].bounds);
            }
            return b;
        }

        public static int Mod(int a, int n)
        {
            if (n <= 0) return 0;
            int r = a % n;
            return r < 0 ? r + n : r;
        }
    }

    /// <summary>Cria pickups (nota que cura, vinil, fragmento). Aceita prefab OU sprite; garante MTPickup, trigger, tag e layer.</summary>
    public static class MTPickupFactory
    {
        public static GameObject Create(MTPickup.PickupKind kind, Vector3 position, GameObject prefab, Sprite sprite, Color tint, float diameter)
        {
            GameObject go;
            if (prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
                go.transform.position = position;
                MTPickup pp = go.GetComponent<MTPickup>();
                if (pp == null) pp = go.AddComponent<MTPickup>();
                pp.kind = kind;
                EnsureTrigger(go);
                MTTags.Apply(go, MTRole.Pickup, true);
                return go;
            }

            go = new GameObject("MT_Pickup_" + kind);
            go.transform.position = position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            Sprite s = sprite != null ? sprite : MTUtil.DiscSprite;
            sr.sprite = s;
            sr.color = tint;
            sr.sortingOrder = 4;
            float w = Mathf.Max(0.01f, s.bounds.size.x);
            go.transform.localScale = Vector3.one * (diameter / w);

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = Mathf.Max(0.3f, w * 0.5f);

            MTPickup p = go.AddComponent<MTPickup>();
            p.kind = kind;
            MTTags.Apply(go, MTRole.Pickup, true);
            return go;
        }

        /// <summary>Garante um Collider2D trigger no objeto (cria um círculo se não houver nenhum).</summary>
        public static void EnsureTrigger(GameObject go)
        {
            Collider2D[] cs = go.GetComponentsInChildren<Collider2D>();
            if (cs.Length == 0)
            {
                CircleCollider2D c = go.AddComponent<CircleCollider2D>();
                c.isTrigger = true;
                c.radius = 0.5f;
                return;
            }
            for (int i = 0; i < cs.Length; i++) cs[i].isTrigger = true;
        }
    }
}

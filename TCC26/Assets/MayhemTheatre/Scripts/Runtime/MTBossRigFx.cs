using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Efeitos visuais do boss gerados por código (sem arte extra): brilho suave, pétala e estrela, mais uma piscina
    /// de partículas simples (sem alocação por frame). As partículas simulam em coordenadas de MUNDO e ficam filhas da
    /// raiz do boss (para herdar o SortingGroup). Nenhum objeto de efeito existe no prefab; tudo nasce desligado em Awake.
    /// </summary>
    public sealed class MTBossRigFx
    {
        public const int KindPetal = 0;
        public const int KindStar = 1;
        public const int KindGlow = 2;

        // ------------------------------------------------------------------ sprites gerados
        static Sprite sGlow, sPetal, sStar;

        /// <summary>Disco suave de 1 unidade de diâmetro (alfa cai com o quadrado da distância).</summary>
        public static Sprite Glow
        {
            get
            {
                if (sGlow == null)
                {
                    const int n = 64;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color[] px = new Color[n * n];
                    for (int y = 0; y < n; y++)
                    {
                        for (int x = 0; x < n; x++)
                        {
                            float dx = x + 0.5f - n * 0.5f;
                            float dy = y + 0.5f - n * 0.5f;
                            float r = Mathf.Sqrt(dx * dx + dy * dy) / (n * 0.5f);
                            float a = Mathf.Clamp01(1f - r);
                            px[y * n + x] = new Color(1f, 1f, 1f, a * a);
                        }
                    }
                    t.SetPixels(px);
                    t.wrapMode = TextureWrapMode.Clamp;
                    t.filterMode = FilterMode.Bilinear;
                    t.Apply();
                    sGlow = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 64f);
                    sGlow.name = "MT_BossGlow";
                }
                return sGlow;
            }
        }

        /// <summary>Estrela de 4 pontas (brilho/faísca), 0,75 unidade.</summary>
        public static Sprite Star
        {
            get
            {
                if (sStar == null)
                {
                    const int n = 48;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color[] px = new Color[n * n];
                    for (int y = 0; y < n; y++)
                    {
                        for (int x = 0; x < n; x++)
                        {
                            float dx = Mathf.Abs(x + 0.5f - n * 0.5f) / (n * 0.5f);
                            float dy = Mathf.Abs(y + 0.5f - n * 0.5f) / (n * 0.5f);
                            float s = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);
                            float a = Mathf.Clamp01(Mathf.Clamp01(1f - s * s) * 1.6f);
                            px[y * n + x] = new Color(1f, 1f, 1f, a);
                        }
                    }
                    t.SetPixels(px);
                    t.wrapMode = TextureWrapMode.Clamp;
                    t.filterMode = FilterMode.Bilinear;
                    t.Apply();
                    sStar = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 64f);
                    sStar.name = "MT_BossStar";
                }
                return sStar;
            }
        }

        /// <summary>Pétala de rosa (gota pontuda), 0,375 x 0,625 unidade.</summary>
        public static Sprite Petal
        {
            get
            {
                if (sPetal == null)
                {
                    const int w = 24;
                    const int h = 40;
                    Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    Color[] px = new Color[w * h];
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            float u = (x + 0.5f - w * 0.5f) / (w * 0.5f);
                            float v = Mathf.Clamp01((y + 0.5f) / h);
                            float half = Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.8f)) * 0.95f;
                            float a = Mathf.Clamp01((half - Mathf.Abs(u)) * 6f);
                            px[y * w + x] = new Color(1f, 1f, 1f, a);
                        }
                    }
                    t.SetPixels(px);
                    t.wrapMode = TextureWrapMode.Clamp;
                    t.filterMode = FilterMode.Bilinear;
                    t.Apply();
                    sPetal = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
                    sPetal.name = "MT_BossPetal";
                }
                return sPetal;
            }
        }

        /// <summary>Cria um SpriteRenderer de brilho (desligado) como filho de parent.</summary>
        public static SpriteRenderer CreateGlow(Transform parent, string name, int order, float size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(size, size, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Glow;
            sr.sortingOrder = order;
            sr.color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
            return sr;
        }

        // ------------------------------------------------------------------ piscina de partículas
        readonly int count;
        readonly Transform[] tr;
        readonly SpriteRenderer[] sr;
        readonly bool[] alive;
        readonly float[] px, py, vx, vy, rot, rotV, age, life, s0, s1, grav, drag, wob;
        readonly Color[] c0, c1;
        int next;
        uint rng = 2463534242u;

        public MTBossRigFx(Transform root, int capacity, int frontOrder)
        {
            count = capacity;
            GameObject fx = new GameObject("FxParticles");
            fx.transform.SetParent(root, false);
            tr = new Transform[count];
            sr = new SpriteRenderer[count];
            alive = new bool[count];
            px = new float[count]; py = new float[count]; vx = new float[count]; vy = new float[count];
            rot = new float[count]; rotV = new float[count]; age = new float[count]; life = new float[count];
            s0 = new float[count]; s1 = new float[count]; grav = new float[count]; drag = new float[count]; wob = new float[count];
            c0 = new Color[count]; c1 = new Color[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("p" + i);
                go.transform.SetParent(fx.transform, false);
                sr[i] = go.AddComponent<SpriteRenderer>();
                sr[i].sortingOrder = frontOrder;
                tr[i] = go.transform;
                go.SetActive(false);
            }
        }

        /// <summary>Número pseudo-aleatório determinístico 0..1 (xorshift) para os efeitos.</summary>
        public float Rand()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 16777216f;
        }

        public float Range(float a, float b) { return a + (b - a) * Rand(); }

        /// <summary>Emite uma partícula em coordenadas de mundo.</summary>
        public void Emit(int kind, float x, float y, float vxx, float vyy, float lifeSec, float size0, float size1,
                         Color col0, Color col1, float spin, float gravity, float dragK, int order)
        {
            int i = next;
            next = (next + 1) % count;
            alive[i] = true;
            px[i] = x; py[i] = y; vx[i] = vxx; vy[i] = vyy;
            rot[i] = Range(0f, 360f); rotV[i] = spin; age[i] = 0f; life[i] = Mathf.Max(0.05f, lifeSec);
            s0[i] = size0; s1[i] = size1; grav[i] = gravity; drag[i] = dragK; wob[i] = Range(0f, 6.28f);
            c0[i] = col0; c1[i] = col1;
            sr[i].sprite = kind == KindPetal ? Petal : (kind == KindStar ? Star : Glow);
            sr[i].sortingOrder = order;
            tr[i].gameObject.SetActive(true);
            Apply(i);
        }

        void Apply(int i)
        {
            float u = Mathf.Clamp01(age[i] / life[i]);
            float s = Mathf.Lerp(s0[i], s1[i], u);
            tr[i].position = new Vector3(px[i], py[i], 0f);
            tr[i].localRotation = Quaternion.Euler(0f, 0f, rot[i]);
            tr[i].localScale = new Vector3(s, s, 1f);
            Color c = Color.Lerp(c0[i], c1[i], u);
            float fade = u < 0.15f ? u / 0.15f : 1f - (u - 0.15f) / 0.85f;   // entra rápido, some devagar
            c.a *= Mathf.Clamp01(fade);
            sr[i].color = c;
        }

        public void Update(float dt)
        {
            for (int i = 0; i < count; i++)
            {
                if (!alive[i]) continue;
                age[i] += dt;
                if (age[i] >= life[i])
                {
                    alive[i] = false;
                    tr[i].gameObject.SetActive(false);
                    continue;
                }
                vy[i] -= grav[i] * dt;
                float k = 1f / (1f + drag[i] * dt);
                vx[i] *= k; vy[i] *= k;
                // pétalas balançam de um lado para o outro ao cair
                float sway = Mathf.Sin(age[i] * 4f + wob[i]) * 0.35f * Mathf.Min(1f, drag[i]);
                px[i] += (vx[i] + sway) * dt;
                py[i] += vy[i] * dt;
                rot[i] += rotV[i] * dt;
                Apply(i);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < count; i++)
            {
                alive[i] = false;
                tr[i].gameObject.SetActive(false);
            }
        }
    }
}

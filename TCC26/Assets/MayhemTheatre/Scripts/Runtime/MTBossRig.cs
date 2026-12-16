using System.Collections.Generic;
using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Rig procedural da Lady in Red (sem Animator): liga MTBossRigLayout (ossos) + MTBossRigMotion (poses) + MTBossRigFx (partículas).
    /// Recebe os comandos do MTBossController pela interface IMTAnimSink:
    ///   Triggers: Intro, Telegraph, Attack, Hurt, Transform, Die
    ///   Ints:     AttackId (0 patins, 1 holofotes, 2 enxame, 3 cortina, 4 mãos, 5 máscaras), Form (1..3)
    ///   Bool:     Vulnerable
    /// Tudo é animado em batidas (MTBeatClock; sem relógio usa fallbackBpm). O boss olha para a ESQUERDA; o controller espelha a raiz.
    /// O prefab é montado por: POP ADVENTURE ▸ Mayhem Theatre ▸ Boss - Criar prefab da Lady in Red.
    /// </summary>
    [DisallowMultipleComponent]
    public class MTBossRig : MonoBehaviour, IMTAnimSink
    {
        public enum RigState { Idle, Intro, Telegraph, Attack, Vulnerable, Transform, Die }

        [Header("Ossos (o builder preenche; se estiver vazio o rig procura pelo nome)")]
        public Transform[] bones;
        public SpriteRenderer[] main;
        public SpriteRenderer[] overlay;
        public Transform fxHandL, fxHandR, fxChest, fxFeet, fxEye, fxRose;

        [Header("Ritmo")]
        [Tooltip("Usado só quando não existe MTBeatClock rodando (teste no Editor).")]
        public float fallbackBpm = 64f;

        [Header("Efeitos")]
        public bool particles = true;
        public bool aura = true;
        public int particleCapacity = 96;
        public int fxOrder = 60;

        [Header("Teste no Editor")]
        [Tooltip("Liga um ciclo automático: intro, os 6 ataques, vulnerável, dano, 2 transformações e morte.")]
        public bool demoLoop;

        // ---------------------------------------------------------------- estado
        RigState state = RigState.Idle;
        float stateStart;
        int attackId;
        int form = 1;
        int visForm = 1;
        bool formDirty;
        bool vulnerableFlag;
        float hurtStart = -10f;
        bool burstDone;
        bool hurtBurstPending;
        bool transformBurstDone, dieBurstDone;
        int lastBeatInt = int.MinValue;

        MTBossRigPose outPose, tgtPose, fromPose;
        float blendDur, blendT = 1f;
        Color[] tint;
        MTBossRigFx fx;
        SpriteRenderer auraSr;
        float auraA;
        float petalAcc, emberAcc, trailAcc;
        bool resolved;

        public RigState State { get { return state; } }
        public int Form { get { return form; } }

        // ---------------------------------------------------------------- ciclo de vida
        void Awake()
        {
            Resolve();
            if (fx == null && particles) fx = new MTBossRigFx(transform, Mathf.Max(16, particleCapacity), fxOrder);
            if (aura && auraSr == null && bones != null && bones[(int)MTBone.Rig] != null)
            {
                auraSr = MTBossRigFx.CreateGlow(bones[(int)MTBone.Rig], "Aura", -2, 6.5f);
                auraSr.transform.localPosition = new Vector3(0f, 3.3f, 0f);
            }
        }

        void OnEnable()
        {
            Resolve();
            if (outPose == null)
            {
                outPose = new MTBossRigPose(); tgtPose = new MTBossRigPose(); fromPose = new MTBossRigPose();
            }
            Restart();
        }

        /// <summary>Volta ao Idle, forma 1, tudo limpo (chamado ao ativar e pelo controller ao reiniciar a luta).</summary>
        public void Restart()
        {
            state = RigState.Idle;
            stateStart = Time.time;
            attackId = 0; form = 1; visForm = 1; formDirty = false;
            vulnerableFlag = false; hurtStart = -10f; hurtBurstPending = false;
            blendT = 1f; blendDur = 0f; auraA = 0f;
            petalAcc = emberAcc = trailAcc = 0f;
            if (tint == null || tint.Length != (int)MTBone.Count) tint = new Color[(int)MTBone.Count];
            for (int i = 0; i < tint.Length; i++) tint[i] = Color.white;
            if (fx != null) fx.Clear();
            if (auraSr != null) auraSr.gameObject.SetActive(false);
            demoIdx = -1;
            double beat = CurrentBeat();
            MTBossRigMotion.Idle(outPose, beat);
            ApplyPose(outPose);
            ApplyColors(0f, beat, 0f, 1f);
        }

        void Resolve()
        {
            if (resolved && bones != null && bones.Length == (int)MTBone.Count) return;
            int n = (int)MTBone.Count;
            if (bones == null || bones.Length != n) bones = new Transform[n];
            if (main == null || main.Length != n) main = new SpriteRenderer[n];
            if (overlay == null || overlay.Length != n) overlay = new SpriteRenderer[n];
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < n; i++)
            {
                MTBossRigLayout.Bone lb = MTBossRigLayout.Bones[i];
                if (bones[i] == null) bones[i] = FindByName(all, lb.name);
                if (bones[i] == null) continue;
                if (main[i] == null && lb.sprite != null) main[i] = bones[i].GetComponent<SpriteRenderer>();
                if (overlay[i] == null && lb.white != null)
                {
                    Transform o = bones[i].Find("Overlay");
                    if (o != null) overlay[i] = o.GetComponent<SpriteRenderer>();
                }
            }
            if (fxHandL == null) fxHandL = FindByName(all, "Fx_HandL");
            if (fxHandR == null) fxHandR = FindByName(all, "Fx_HandR");
            if (fxChest == null) fxChest = FindByName(all, "Fx_Chest");
            if (fxFeet == null) fxFeet = FindByName(all, "Fx_Feet");
            if (fxEye == null) fxEye = FindByName(all, "Fx_Eye");
            if (fxRose == null) fxRose = FindByName(all, "Fx_Rose");
            resolved = true;
        }

        static Transform FindByName(Transform[] all, string name)
        {
            for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].name == name) return all[i];
            return null;
        }

        // ---------------------------------------------------------------- IMTAnimSink
        public void AnimTrigger(string name)
        {
            if (string.IsNullOrEmpty(name) || state == RigState.Die) return;
            if (Is(name, "Intro")) { vulnerableFlag = false; Enter(RigState.Intro, 0f); }
            else if (Is(name, "Telegraph")) { Enter(RigState.Telegraph, 0.12f); }
            else if (Is(name, "Attack")) { Enter(RigState.Attack, 0.06f); }
            else if (Is(name, "Transform")) { formDirty = false; transformBurstDone = false; Enter(RigState.Transform, 0.1f); }
            else if (Is(name, "Die")) { vulnerableFlag = false; dieBurstDone = false; Enter(RigState.Die, 0.1f); }
            else if (Is(name, "Hurt"))
            {
                if (Time.time - hurtStart >= MTBossRigMotion.HurtMinInterval)
                {
                    hurtStart = Time.time;
                    hurtBurstPending = true;
                }
            }
        }

        public void AnimInt(string name, int value)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (Is(name, "AttackId")) attackId = Mathf.Clamp(value, 0, 5);
            else if (Is(name, "Form")) { form = Mathf.Clamp(value, 1, 3); formDirty = true; }
        }

        public void AnimBool(string name, bool value)
        {
            if (string.IsNullOrEmpty(name) || !Is(name, "Vulnerable")) return;
            vulnerableFlag = value;
            if (state == RigState.Die) return;
            if (value && (state == RigState.Idle || state == RigState.Attack || state == RigState.Telegraph)) Enter(RigState.Vulnerable, 0.25f);
            else if (!value && state == RigState.Vulnerable) Enter(RigState.Idle, 0.25f);
        }

        public void AnimFloat(string name, float value) { }

        static bool Is(string a, string b) { return string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase); }

        void Enter(RigState s, float blend)
        {
            if (outPose != null && fromPose != null) fromPose.CopyFrom(outPose);
            blendDur = blend;
            blendT = blend <= 0.0001f ? 1f : 0f;
            state = s;
            stateStart = Time.time;
            burstDone = false;
        }

        // ---------------------------------------------------------------- relógio
        static MTBeatClock Clock()
        {
            MTBeatClock c = MTBeatClock.Instance;
            return (c != null && c.Running) ? c : null;
        }

        double CurrentBeat()
        {
            MTBeatClock c = Clock();
            if (c != null) return c.BeatPosition;
            return Time.time * (double)fallbackBpm / 60.0;
        }

        float SecondsPerBeat()
        {
            MTBeatClock c = MTBeatClock.Instance;
            if (c != null) return (float)c.SecondsPerBeat;
            return 60f / Mathf.Max(1f, fallbackBpm);
        }

        // ---------------------------------------------------------------- atualização
        void Update()
        {
            if (outPose == null) return;
            if (Time.timeScale <= 0.0001f) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (demoLoop) RunDemo();

            if (formDirty && state != RigState.Transform) { visForm = form; formDirty = false; }

            double beat = CurrentBeat();
            float spb = SecondsPerBeat();
            float tb = (Time.time - stateStart) / spb;

            // saídas automáticas dos estados com duração fixa
            RigState next = state;
            switch (state)
            {
                case RigState.Intro: if (tb >= MTBossRigMotion.IntroBeats) next = vulnerableFlag ? RigState.Vulnerable : RigState.Idle; break;
                case RigState.Attack: if (tb >= MTBossRigMotion.AttackBeats(attackId) + 0.15f) next = vulnerableFlag ? RigState.Vulnerable : RigState.Idle; break;
                case RigState.Transform: if (tb >= MTBossRigMotion.TransformBeats) next = vulnerableFlag ? RigState.Vulnerable : RigState.Idle; break;
                case RigState.Telegraph: if (tb >= 4f) next = RigState.Idle; break;
            }
            if (next != state)
            {
                if (state == RigState.Transform) { visForm = form; formDirty = false; }
                Enter(next, 0.35f);
                tb = 0f;
            }
            if (state == RigState.Transform && tb >= 1f) { visForm = form; formDirty = false; }

            EvaluateTarget(beat, tb);

            if (blendT < 1f)
            {
                blendT = Mathf.Min(1f, blendT + dt / Mathf.Max(0.0001f, blendDur));
                float e = blendT * blendT * (3f - 2f * blendT);
                MTBossRigPose.Lerp(outPose, fromPose, tgtPose, e);
            }
            else outPose.CopyFrom(tgtPose);

            float hurtT = Time.time - hurtStart;
            float hurtR = 0f, flash = 0f;
            if (state != RigState.Die && hurtT >= 0f && hurtT < MTBossRigMotion.HurtSeconds)
            {
                float r = 1f - hurtT / MTBossRigMotion.HurtSeconds;
                hurtR = r * r * (3f - 2f * r);
                MTBossRigMotion.AddHurt(outPose, hurtR, hurtT);
            }
            if (hurtT >= 0f && hurtT < MTBossRigMotion.HurtFlashSeconds) flash = 1f - hurtT / MTBossRigMotion.HurtFlashSeconds;

            ApplyPose(outPose);

            float deathAlpha = state == RigState.Die ? 1f - Mathf.Clamp01((tb - 3f) / 2.5f) : 1f;
            ApplyColors(flash, beat, tb, deathAlpha);
            UpdateAura(dt, flash, beat, tb, deathAlpha);
            UpdateFx(dt, beat, tb);
        }

        void EvaluateTarget(double beat, float tb)
        {
            switch (state)
            {
                case RigState.Intro: MTBossRigMotion.Intro(tgtPose, beat, tb); break;
                case RigState.Telegraph: MTBossRigMotion.Telegraph(tgtPose, beat, tb, attackId); break;
                case RigState.Attack: MTBossRigMotion.Attack(tgtPose, beat, tb, attackId); break;
                case RigState.Vulnerable: MTBossRigMotion.Vulnerable(tgtPose, beat, tb); break;
                case RigState.Transform: MTBossRigMotion.Transform(tgtPose, beat, tb); break;
                case RigState.Die: MTBossRigMotion.Die(tgtPose, beat, tb); break;
                default: MTBossRigMotion.Idle(tgtPose, beat); break;
            }
        }

        void ApplyPose(MTBossRigPose p)
        {
            int n = (int)MTBone.Count;
            for (int i = 0; i < n; i++)
            {
                Transform t = bones[i];
                if (t == null) continue;
                MTBossRigLayout.Bone lb = MTBossRigLayout.Bones[i];
                int o = i * MTBossRigPose.Stride;
                t.localPosition = new Vector3(lb.x + p.v[o + 1], lb.y + p.v[o + 2], 0f);
                t.localRotation = Quaternion.Euler(0f, 0f, p.v[o]);
                t.localScale = new Vector3(p.v[o + 3], p.v[o + 4], 1f);
            }
        }

        // ---------------------------------------------------------------- cores
        static readonly Color TelegraphColor = new Color(1f, 0.30f, 0.25f, 1f);

        void ApplyColors(float flash, double beat, float tb, float deathAlpha)
        {
            float k = 1f - Mathf.Exp(-6f * Mathf.Max(0.0001f, Time.deltaTime));
            float tele = state == RigState.Telegraph ? MTBossRigMotion.TelegraphGlow(tb) : 0f;
            Color gc = MTBossRigMotion.FormGlowColor(visForm);
            float gAlpha = MTBossRigMotion.FormGlowAlpha(visForm, beat);
            int n = (int)MTBone.Count;
            for (int i = 0; i < n; i++)
            {
                MTBone bone = (MTBone)i;
                if (main[i] != null)
                {
                    tint[i] = Color.Lerp(tint[i], MTBossRigMotion.FormTint(visForm, bone), k);
                    Color c = tint[i];
                    c.a = deathAlpha;
                    main[i].color = c;
                }
                SpriteRenderer ov = overlay[i];
                if (ov == null) continue;
                float ga = gAlpha * MTBossRigMotion.FormGlowWeight(visForm, bone);
                float ta = tele;
                float fa = flash * 0.9f;
                float sum = ga + ta + fa;
                if (sum < 0.004f || deathAlpha <= 0.01f) { if (ov.enabled) ov.enabled = false; continue; }
                Color mix = (gc * ga + TelegraphColor * ta + Color.white * fa) / sum;
                mix.a = Mathf.Min(0.92f, sum) * deathAlpha;
                ov.color = mix;
                if (!ov.enabled) ov.enabled = true;
            }
        }

        void UpdateAura(float dt, float flash, double beat, float tb, float deathAlpha)
        {
            if (auraSr == null) return;
            float a = 0f;
            Color c = MTBossRigMotion.FormGlowColor(visForm);
            if (state == RigState.Telegraph) { a = MTBossRigMotion.TelegraphGlow(tb) * 0.55f; c = TelegraphColor; }
            a = Mathf.Max(a, MTBossRigMotion.FormGlowAlpha(visForm, beat) * 0.55f);
            if (state == RigState.Transform)
            {
                float u = Mathf.Clamp01(tb / MTBossRigMotion.TransformBeats);
                float spike = Mathf.Sin(u * Mathf.PI) * 0.85f;
                if (spike > a) { a = spike; c = new Color(1f, 0.92f, 0.6f, 1f); }
            }
            a = Mathf.Max(a, flash * 0.4f);
            a *= deathAlpha;
            auraA = Mathf.Lerp(auraA, a, 1f - Mathf.Exp(-10f * dt));
            bool on = auraA > 0.01f;
            if (auraSr.gameObject.activeSelf != on) auraSr.gameObject.SetActive(on);
            if (on) auraSr.color = new Color(c.r, c.g, c.b, auraA);
        }

        // ---------------------------------------------------------------- partículas
        static readonly Color PetalA = new Color(0.85f, 0.05f, 0.14f, 1f);
        static readonly Color PetalB = new Color(0.42f, 0.0f, 0.08f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.28f, 1f);
        static readonly Color GoldFade = new Color(1f, 0.5f, 0.1f, 0f);
        static readonly Color Ember = new Color(1f, 0.28f, 0.06f, 0.85f);
        static readonly Color EmberFade = new Color(0.5f, 0.0f, 0.0f, 0f);

        static Vector3 PosOf(Transform t, Transform fallback)
        {
            if (t != null) return t.position;
            return fallback != null ? fallback.position : Vector3.zero;
        }

        void Petal(Vector3 p, float vx, float vy, float life, float size)
        {
            fx.Emit(MTBossRigFx.KindPetal, p.x, p.y, vx, vy, life, size, size * 0.7f, PetalA, PetalB, fx.Range(-160f, 160f), 0.7f, 1.6f, fxOrder);
        }

        void Star(Vector3 p, float vx, float vy, float life, float size, Color a, Color b)
        {
            fx.Emit(MTBossRigFx.KindStar, p.x, p.y, vx, vy, life, size, size * 0.2f, a, b, fx.Range(-300f, 300f), 2.2f, 0.8f, fxOrder + 1);
        }

        void Halo(Vector3 p, float vx, float vy, float life, float s0, float s1, Color a, Color b)
        {
            fx.Emit(MTBossRigFx.KindGlow, p.x, p.y, vx, vy, life, s0, s1, a, b, 0f, 0f, 2f, fxOrder - 1);
        }

        void StarBurst(Vector3 p, int n, float speed, float life, float size, float upBias)
        {
            for (int i = 0; i < n; i++)
            {
                float ang = fx.Range(0f, 6.2832f);
                float sp = speed * fx.Range(0.5f, 1f);
                Star(p, Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp + upBias, life * fx.Range(0.7f, 1.1f), size * fx.Range(0.7f, 1.2f), Gold, GoldFade);
            }
        }

        void PetalBurst(Vector3 p, int n, float speed, float life, float size)
        {
            for (int i = 0; i < n; i++)
            {
                float ang = fx.Range(0f, 6.2832f);
                float sp = speed * fx.Range(0.4f, 1f);
                Petal(p, Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp + 1f, life * fx.Range(0.7f, 1.2f), size * fx.Range(0.8f, 1.2f));
            }
        }

        void UpdateFx(float dt, double beat, float tb)
        {
            if (fx == null) return;
            fx.Update(dt);
            if (!particles) return;

            int bi = (int)System.Math.Floor(beat);
            bool onBeat = bi != lastBeatInt;
            lastBeatInt = bi;

            Vector3 rose = PosOf(fxRose, fxChest);
            Vector3 chest = PosOf(fxChest, transform);
            Vector3 hl = PosOf(fxHandL, fxChest);
            Vector3 hr = PosOf(fxHandR, fxChest);
            Vector3 feet = PosOf(fxFeet, transform);
            Vector3 eye = PosOf(fxEye, fxChest);

            // pétalas caindo da rosa
            if (state != RigState.Die)
            {
                petalAcc += dt * (visForm == 3 ? 3.2f : 1.6f);
                while (petalAcc >= 1f)
                {
                    petalAcc -= 1f;
                    Petal(rose + new Vector3(fx.Range(-0.12f, 0.12f), fx.Range(-0.05f, 0.1f), 0f), fx.Range(-0.5f, 0.5f), fx.Range(-0.1f, 0.5f), 2.3f, 0.34f);
                }
            }

            // brasas na forma 3
            if (visForm == 3 && state != RigState.Die)
            {
                emberAcc += dt * 9f;
                while (emberAcc >= 1f)
                {
                    emberAcc -= 1f;
                    Vector3 p = chest + new Vector3(fx.Range(-0.7f, 0.7f), fx.Range(-1.2f, 0.9f), 0f);
                    fx.Emit(MTBossRigFx.KindGlow, p.x, p.y, fx.Range(-0.2f, 0.2f), fx.Range(1f, 2.2f), fx.Range(0.6f, 1.1f), 0.45f, 0.05f, Ember, EmberFade, 0f, 0f, 0.5f, fxOrder - 1);
                }
            }

            // pulso na batida (formas 2/3) e tontura (vulnerável)
            if (onBeat)
            {
                if (visForm >= 2 && state != RigState.Die)
                {
                    Color gc = MTBossRigMotion.FormGlowColor(visForm); gc.a = 0.45f;
                    Color gf = gc; gf.a = 0f;
                    Halo(chest, 0f, 0f, 0.55f, 1.4f, 3.2f, gc, gf);
                }
                if (state == RigState.Vulnerable)
                    Star(eye + new Vector3(fx.Range(-0.3f, 0.3f), 0.35f, 0f), fx.Range(-0.6f, 0.6f), fx.Range(1.2f, 2f), 0.8f, 0.4f, Gold, GoldFade);
            }

            // dano
            if (hurtBurstPending)
            {
                hurtBurstPending = false;
                StarBurst(chest, 8, 5f, 0.55f, 0.42f, 0.5f);
                PetalBurst(chest, 4, 3f, 1.4f, 0.32f);
            }

            switch (state)
            {
                case RigState.Telegraph:
                    trailAcc += dt * 22f;
                    while (trailAcc >= 1f)
                    {
                        trailAcc -= 1f;
                        Color a = new Color(1f, 0.35f, 0.25f, 0.55f), b = new Color(1f, 0.2f, 0.1f, 0f);
                        Halo(hl, 0f, 0f, 0.22f, 0.5f, 1.3f, a, b);
                        Halo(hr, 0f, 0f, 0.22f, 0.5f, 1.3f, a, b);
                    }
                    break;

                case RigState.Attack:
                    if (!burstDone && tb >= 0.3f)
                    {
                        burstDone = true;
                        switch (attackId)
                        {
                            case 0: StarBurst(feet, 10, 4.5f, 0.7f, 0.45f, 1.5f); break;
                            case 1: for (int i = 0; i < 8; i++) { Star(i % 2 == 0 ? hl : hr, fx.Range(-1.2f, 1.2f), fx.Range(5f, 8f), 0.9f, 0.5f, Gold, GoldFade); } break;
                            case 2: PetalBurst(chest, 16, 5f, 1.8f, 0.36f); break;
                            case 3: StarBurst(hl, 6, 4f, 0.7f, 0.4f, 0f); StarBurst(hr, 6, 4f, 0.7f, 0.4f, 0f); PetalBurst(chest, 6, 3.5f, 1.6f, 0.34f); break;
                            case 4:
                                for (int i = 0; i < 10; i++)
                                    Halo(feet + new Vector3(fx.Range(-1.5f, 1.5f), 0.1f, 0f), fx.Range(-1f, 1f), fx.Range(0.2f, 1.2f), 0.8f, 0.6f, 1.6f, new Color(0.8f, 0.7f, 0.9f, 0.5f), new Color(0.6f, 0.5f, 0.7f, 0f));
                                StarBurst(feet, 6, 4f, 0.6f, 0.4f, 1f);
                                break;
                            default: Halo(eye, 0f, 0f, 0.6f, 0.8f, 2.8f, new Color(1f, 0.9f, 0.5f, 0.7f), new Color(1f, 0.6f, 0.2f, 0f)); StarBurst(eye, 6, 3.5f, 0.6f, 0.4f, 0f); break;
                        }
                    }
                    break;

                case RigState.Transform:
                    if (tb >= 1f && tb <= 3f)
                    {
                        trailAcc += dt * 34f;
                        while (trailAcc >= 1f)
                        {
                            trailAcc -= 1f;
                            float ang = fx.Range(0f, 6.2832f);
                            Vector3 p = chest + new Vector3(Mathf.Cos(ang) * 0.5f, Mathf.Sin(ang) * 0.8f, 0f);
                            if (fx.Rand() < 0.5f) Petal(p, Mathf.Cos(ang) * 3f, Mathf.Sin(ang) * 3f + 1f, 1.4f, 0.34f);
                            else Star(p, Mathf.Cos(ang) * 4f, Mathf.Sin(ang) * 4f, 0.7f, 0.4f, Gold, GoldFade);
                        }
                    }
                    if (!transformBurstDone && tb >= 2f)
                    {
                        transformBurstDone = true;
                        StarBurst(chest, 22, 7f, 0.9f, 0.55f, 0f);
                        Halo(chest, 0f, 0f, 0.7f, 2f, 7f, new Color(1f, 0.9f, 0.6f, 0.8f), new Color(1f, 0.6f, 0.2f, 0f));
                    }
                    break;

                case RigState.Die:
                    if (!dieBurstDone && tb >= 3f)
                    {
                        dieBurstDone = true;
                        StarBurst(chest, 30, 6f, 1.2f, 0.55f, 1f);
                        PetalBurst(chest, 22, 4.5f, 2.4f, 0.4f);
                    }
                    if (tb < 6f)
                    {
                        petalAcc += dt * 5f;
                        while (petalAcc >= 1f)
                        {
                            petalAcc -= 1f;
                            Petal(chest + new Vector3(fx.Range(-0.6f, 0.6f), fx.Range(-1f, 1f), 0f), fx.Range(-1f, 1f), fx.Range(0f, 1.5f), 2.2f, 0.36f);
                        }
                    }
                    break;
            }
        }

        // ---------------------------------------------------------------- teste no Editor (menu de contexto do componente)
        [ContextMenu("Teste/Intro")] void TestIntro() { AnimTrigger("Intro"); }
        [ContextMenu("Teste/Proximo ataque")] void TestAttack() { AnimInt("AttackId", (attackId + 1) % 6); AnimTrigger("Telegraph"); Invoke("TestAttackGo", SecondsPerBeat()); }
        void TestAttackGo() { AnimTrigger("Attack"); }
        [ContextMenu("Teste/Vulneravel liga")] void TestVulnOn() { AnimBool("Vulnerable", true); }
        [ContextMenu("Teste/Vulneravel desliga")] void TestVulnOff() { AnimBool("Vulnerable", false); }
        [ContextMenu("Teste/Dano")] void TestHurt() { AnimTrigger("Hurt"); }
        [ContextMenu("Teste/Proxima forma")] void TestForm() { AnimInt("Form", form % 3 + 1); AnimTrigger("Transform"); }
        [ContextMenu("Teste/Morrer")] void TestDie() { AnimTrigger("Die"); }
        [ContextMenu("Teste/Reiniciar")] void TestRestart() { Restart(); }

        // ciclo automático
        struct DemoStep { public int act; public int arg; public float beats; public DemoStep(int a, int g, float b) { act = a; arg = g; beats = b; } }
        List<DemoStep> demo;
        int demoIdx = -1;
        float demoNext;

        void BuildDemo()
        {
            demo = new List<DemoStep>();
            demo.Add(new DemoStep(0, 0, 0.2f));                                   // reinicia
            demo.Add(new DemoStep(1, 0, MTBossRigMotion.IntroBeats + 0.5f));      // intro
            for (int a = 0; a < 6; a++)
            {
                demo.Add(new DemoStep(2, a, 1f));                                 // aviso
                demo.Add(new DemoStep(3, a, MTBossRigMotion.AttackBeats(a) + 0.8f)); // ataque
                demo.Add(new DemoStep(4, 0, 1.5f));                               // janela vulnerável
                demo.Add(new DemoStep(5, 0, 1.5f));                               // dano
                demo.Add(new DemoStep(6, 0, 0.6f));                               // fecha a janela
                if (a == 1) demo.Add(new DemoStep(7, 2, MTBossRigMotion.TransformBeats + 0.8f));
                if (a == 3) demo.Add(new DemoStep(7, 3, MTBossRigMotion.TransformBeats + 0.8f));
            }
            demo.Add(new DemoStep(8, 0, 8f));                                     // morte
        }

        void RunDemo()
        {
            if (demo == null) BuildDemo();
            if (demoIdx >= 0 && Time.time < demoNext) return;
            demoIdx++;
            if (demoIdx >= demo.Count) demoIdx = 0;
            DemoStep s = demo[demoIdx];
            switch (s.act)
            {
                case 0: Restart(); demoIdx = 0; break;
                case 1: AnimTrigger("Intro"); break;
                case 2: AnimInt("AttackId", s.arg); AnimTrigger("Telegraph"); break;
                case 3: AnimTrigger("Attack"); break;
                case 4: AnimBool("Vulnerable", true); break;
                case 5: AnimTrigger("Hurt"); break;
                case 6: AnimBool("Vulnerable", false); break;
                case 7: AnimInt("Form", s.arg); AnimTrigger("Transform"); break;
                case 8: AnimTrigger("Die"); break;
            }
            demoNext = Time.time + s.beats * SecondsPerBeat();
        }
    }
}


using System.Collections;
using UnityEngine;
using PopAdventure.QueenBee;   // QBRig / QBAnim (rig procedural da Queen Bee)

namespace PopAdventure.Hive
{
    /// <summary>
    /// Rainha Abelha — boss da Fase 2. Todos os ataques saem das batidas/compassos (4/4, 108 BPM).
    ///
    /// ANIMAÇÃO: se o prefab da Rainha tiver o QBRig (rig procedural da Queen Bee), cada ataque toca a animação certa,
    /// sincronizada com a música (HiveBeatDriver.SongBeat). Sem QBRig, tudo funciona como antes.
    ///
    /// MODO FÁCIL (EasyMode, padrão ligado; HiveLevelBootstrap ▸ Boss): projéteis, ondas, chuva e investida
    /// ×SpeedMul de velocidade; leque dispara 1x por compasso (fase 2: 3 ferrões, sem tiro extra); a mira do
    /// mergulho TRAVA na batida 2 (dá tempo de sair do lugar); onda única no chão (sem 2ª onda); chuva de 1 gota
    /// por batida; dano ×StunDamageMul quando ela está atordoada no chão. EasyMode desligado = comportamento original.
    /// </summary>
    public class HiveQueenBoss : MonoBehaviour
    {
        private enum Mode { Intro, Hover, Align, Dive, Grounded, Rise, DashPrep, Dash, Dead }
        private enum Pattern { Volley, SlamPrep, Grounded, Rain, Dash }

        private static readonly Pattern[] Cycle1 = { Pattern.Volley, Pattern.SlamPrep, Pattern.Grounded, Pattern.Rain };
        private static readonly Pattern[] Cycle2 = { Pattern.Volley, Pattern.SlamPrep, Pattern.Grounded, Pattern.Rain, Pattern.Dash };

        private const float BodyRadius = 1.45f;

        public static bool EasyMode = true;
        public static float SpeedMul = 0.75f;
        public static float StunDamageMul = 2f;

        private static float Sp(float v) { return EasyMode ? v * Mathf.Clamp(SpeedMul, 0.4f, 1f) : v; }
        private bool alignFrozen;

        private HiveQueenArena arena;
        private HiveDamageable dmg;
        private HiveContactDamage contact;
        private CircleCollider2D hurt;
        private Transform visual;
        private SpriteRenderer[] visualRenderers;
        private Transform wingA, wingB;
        private Vector3 baseVisualScale = Vector3.one;

        private float minX, maxX, floorY, ceilY, centerX, hoverY, restY;
        private Vector2 pos, vel;
        private Mode mode = Mode.Intro;
        private Pattern pattern = Pattern.Volley;
        private bool armed, phase2, warn, dead;
        private int barCount = -1;
        private int heals;
        private float diveSpeed, dashDir = 1f, dashSpeed, flip = -1f;
        private float squashCur = 1f, squashTarget = 1f;
        private float dashTrail;
        private Vector2 dashStart;

        // ── Rig procedural (QBRig) ──
        private QBRig rig;
        private float visualCenterY;     // quanto descer o Visual (unid. do prefab): o prefab tem a origem nos PÉS; a hitbox é centrada no corpo
        private bool  rigSongClock;      // false = relógio interno (durante a Intro); true = relógio da música (HiveBeatDriver.SongBeat)
        private float rigLockUntil;      // durante a Mudança de Fase nenhum ataque troca a animação

        public void Init(HiveQueenArena a, float x0, float x1, float floor, float ceil, float hp, GameObject prefab = null, Vector3? prefabScale = null)
        {
            arena = a;
            minX = x0; maxX = x1; floorY = floor; ceilY = ceil;
            centerX = (x0 + x1) * 0.5f;
            hoverY = floorY + Mathf.Min(5.2f, (ceilY - floorY) * 0.55f);
            restY = floorY + 1.55f;
            pos = new Vector2(centerX, ceilY + 3.5f);
            transform.position = pos;

            var rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;

            hurt = gameObject.AddComponent<CircleCollider2D>();
            hurt.isTrigger = true;
            hurt.radius = BodyRadius;

            dmg = gameObject.AddComponent<HiveDamageable>();
            dmg.Setup(hp > 0f ? hp : 500f);
            dmg.invulnerable = true;
            dmg.Damaged += OnHurt;
            dmg.Died += OnDied;

            contact = gameObject.AddComponent<HiveContactDamage>();
            contact.damage = 30;
            contact.knockback = 10f;
            contact.active = false;

            if (prefab != null)
            {
                var v = Instantiate(prefab, transform);
                v.name = "Visual";
                v.transform.localPosition = Vector3.zero;
                v.transform.localRotation = Quaternion.identity;
                visual = v.transform;

                Vector3 s = prefabScale ?? Vector3.one;
                baseVisualScale = new Vector3(
                    Mathf.Abs(v.transform.localScale.x * s.x),
                    Mathf.Abs(v.transform.localScale.y * s.y),
                    1f
                );

                visualRenderers = visual.GetComponentsInChildren<SpriteRenderer>(true);

                // Rig procedural: se o prefab tiver QBRig, os ataques passam a animar o corpo
                rig = v.GetComponentInChildren<QBRig>(true);
                if (rig != null)
                {
                    var cfg = HiveBossPrefabConfig.Instance;
                    visualCenterY = cfg != null ? cfg.bossPrefabCenterY : 1.8f;
                    rig.BeatSourceOverride = RigBeat;
                    rig.SetPhase(1);

                    // a Intro dura o mesmo que a descida até o ponto de paira (5 u/s)
                    float descent = (pos - new Vector2(centerX, hoverY)).magnitude / 5f;
                    rig.Play(QBAnim.Intro, Mathf.Clamp(descent / BeatSec(), 3f, 12f));
                }
            }
            else
            {
                var v = new GameObject("Visual");
                v.transform.SetParent(transform, false);
                visual = v.transform;

                var body = v.AddComponent<SpriteRenderer>();
                body.sprite = HiveSpriteFactory.Queen();
                body.sortingOrder = 10;

                wingA = MakeWing(-0.35f, 0.95f, 9, 2.1f);
                wingB = MakeWing(0.15f, 1.05f, 11, 2.3f);

                visualRenderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
            }
        }

        private Transform MakeWing(float x, float y, int order, float scale)
        {
            var w = new GameObject("Wing");
            w.transform.SetParent(visual, false);
            w.transform.localPosition = new Vector3(x, y, 0f);
            w.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = w.AddComponent<SpriteRenderer>();
            sr.sprite = HiveSpriteFactory.Wing();
            sr.sortingOrder = order;

            return w.transform;
        }

        private void SetVisualColor(Color c)
        {
            if (visualRenderers == null) return;

            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null)
                    visualRenderers[i].color = c;
            }
        }

        // ============================================================
        // Rig (QBRig)

        private static float BeatSec()
        {
            float b = (float)HiveBeatDriver.BeatInterval;
            return b > 0.05f ? b : 60f / 108f;
        }

        // relógio de batidas do rig: interno na Intro (a música pode ainda não ter começado); depois, a posição REAL da música
        private double RigBeat()
        {
            if (rigSongClock && HiveBeatDriver.Running)
                return System.Math.Max(0.0, HiveBeatDriver.SongBeat);

            return Time.timeAsDouble * (108.0 / 60.0);
        }

        private bool RigFree()
        {
            return rig != null && !dead && Time.time >= rigLockUntil;
        }

        private void RigPlay(QBAnim anim)
        {
            if (RigFree()) rig.Play(anim);
        }

        private void RigSting(float warnBeats, float diveBeats, float recoverBeats)
        {
            if (RigFree()) rig.PlayStingSequence(warnBeats, diveBeats, recoverBeats);
        }

        private void RigIntroDone()
        {
            if (rig == null) return;
            rigSongClock = true;   // a partir daqui a dança usa a batida real da música
            rig.PlayIdle();
        }

        private void OnEnable() { HiveBeatDriver.OnBeat += HandleBeat; }
        private void OnDisable() { HiveBeatDriver.OnBeat -= HandleBeat; }

        private static Vector2 PlayerPos(Vector2 fallback)
        {
            var p = HiveBridge.Player;
            return p != null ? (Vector2)p.transform.position : fallback;
        }

        // ============================================================
        // Cronograma por batida

        private void HandleBeat(int beat, int inBar)
        {
            if (dead || dmg == null || mode == Mode.Intro) return;

            if (!armed)
            {
                if (inBar != 0) return;
                armed = true;
                barCount = -1;
            }

            if (inBar == 0)
            {
                barCount++;
                Pattern[] cycle = phase2 ? Cycle2 : Cycle1;
                pattern = cycle[barCount % cycle.Length];
            }

            switch (pattern)
            {
                case Pattern.Volley:
                    if (inBar == 0) SetMode(Mode.Hover);

                    // Rajada: carrega e EMPURRA 1 batida depois = quando o leque sai (batida 1; na fase 2 também na batida 3)
                    if (inBar == 0 || (phase2 && inBar == 2))
                        RigPlay(QBAnim.Gust);

                    if (EasyMode)
                    {
                        if (inBar == 1 || (phase2 && inBar == 3))
                            FireFan(3, phase2 ? 16f : 18f, phase2 ? 10f : 8.5f);
                    }
                    else
                    {
                        if (inBar == 1 || inBar == 3)
                            FireFan(phase2 ? 5 : 3, phase2 ? 14f : 18f, phase2 ? 10f : 8.5f);

                        if (phase2 && inBar == 2)
                            FireFan(1, 0f, 12f);
                    }
                    break;

                case Pattern.SlamPrep:
                    if (inBar == 0)
                    {
                        alignFrozen = false;
                        SetMode(Mode.Align);
                        warn = false;
                    }
                    else if (inBar == 1 && EasyMode)
                        alignFrozen = true;
                    else if (inBar == 2)
                    {
                        warn = true;
                        HiveSfx.Play(HiveSfxId.Warn, 0.5f, 0.8f);
                    }
                    else if (inBar == 3)
                        StartDive();

                    // Ferrão: aviso (batidas 1-3) -> mergulho (batida 3 até o impacto na batida 4) -> recuperação
                    if (inBar == 1)
                        RigSting(2f, 1f, 1f);
                    break;

                case Pattern.Grounded:
                    // Enxame: junta as mãos e abre 1 batida depois = quando as abelhas aparecem (batida 3)
                    if (inBar == 1 && arena.AliveBees() < (phase2 ? 4 : 2))
                        RigPlay(QBAnim.Swarm);

                    if (inBar == 0)
                        Impact();
                    else if (inBar == 2)
                        CallBees();
                    else if (inBar == 3)
                    {
                        SetMode(Mode.Rise);
                        dmg.damageMultiplier = 1f;
                    }
                    break;

                case Pattern.Rain:
                    if (inBar == 0) SetMode(Mode.Hover);

                    // Orbs de mel: a mão da frente lança a cada batida (a partir da 1ª do tempo da animação).
                    // Começa com 1 batida de adiantamento para o 1º lançamento cair junto com a 1ª gota.
                    if (inBar == 0 && RigFree())
                        rig.Play(QBAnim.Orbs, 5f, 0, RigBeat() - 1.0);

                    RainDrops(inBar);
                    break;

                case Pattern.Dash:
                    if (inBar == 0)
                    {
                        StartDashPrep();

                        // Investida: aviso (batidas 0-2) -> corpo na horizontal durante a corrida (dura 1.7 batidas; mais no modo fácil)
                        float dashBeats = 1.7f / (EasyMode ? Mathf.Clamp(SpeedMul, 0.4f, 1f) : 1f);
                        RigSting(2f, dashBeats, 1f);
                    }
                    else if (inBar == 1)
                    {
                        warn = true;
                        HiveSfx.Play(HiveSfxId.Warn, 0.5f, 0.7f);
                    }
                    else if (inBar == 2)
                        StartDash();
                    break;
            }
        }

        private void SetMode(Mode m)
        {
            mode = m;
            squashTarget = (m == Mode.DashPrep || m == Mode.Dash) ? 0.72f : 1f;

            if (m != Mode.Grounded)
                dmg.damageMultiplier = 1f;
        }

        // ============================================================
        // Ataques

        private void FireFan(int count, float spreadDeg, float speed)
        {
            speed = Sp(speed);

            Vector2 origin = pos + new Vector2(flip * 1.2f, -0.2f);
            Vector2 target = PlayerPos(pos + Vector2.down) + Vector2.up * 0.4f;

            float baseAng = Mathf.Atan2(target.y - origin.y, target.x - origin.x) * Mathf.Rad2Deg;

            for (int i = 0; i < count; i++)
            {
                float a = baseAng + (i - (count - 1) * 0.5f) * spreadDeg;
                Vector2 dir = new Vector2(
                    Mathf.Cos(a * Mathf.Deg2Rad),
                    Mathf.Sin(a * Mathf.Deg2Rad)
                );

                HiveStinger.Create(origin, dir, speed, 15);
            }

            HiveFx.Burst(origin, HivePalette.Pink, 5, 3f, 0.25f, 0.14f);
        }

        private void StartDive()
        {
            warn = false;
            SetMode(Mode.Dive);

            diveSpeed = Mathf.Max(
                2f,
                (pos.y - restY) / (float)HiveBeatDriver.BeatInterval
            );
        }

        // CORREÇÃO: Impact não provoca mais tremor na câmera.
        private void Impact()
        {
            if (mode != Mode.Dive)
            {
                SetMode(Mode.Hover);
                return;
            }

            pos.y = restY;
            SetMode(Mode.Grounded);

            dmg.damageMultiplier = EasyMode
                ? Mathf.Max(1f, StunDamageMul)
                : 1.5f;

            warn = false;

            Vector2 foot = new Vector2(pos.x, floorY);

            // Removido: HiveBridge.ShakeCamera(0.35f, 0.3f);

            HiveSfx.Play(HiveSfxId.Slam, 1f, 1f);
            HiveFx.Ring(foot, HivePalette.Pink, 4.5f, 0.5f);
            HiveFx.Burst(foot, HivePalette.Gold, 18, 6f, 0.6f, 0.22f, 8f);

            float speed = Sp(6.5f);

            HiveShockwave.Create(foot, 1f, speed, minX - 1f, maxX + 1f, 30);
            HiveShockwave.Create(foot, -1f, speed, minX - 1f, maxX + 1f, 30);

            if (phase2 && !EasyMode)
                StartCoroutine(SecondWave(foot));
        }

        private IEnumerator SecondWave(Vector2 foot)
        {
            yield return new WaitForSeconds((float)HiveBeatDriver.BeatInterval * 0.5f);

            if (dead) yield break;

            HiveSfx.Play(HiveSfxId.Slam, 0.6f, 1.2f);

            HiveShockwave.Create(foot, 1f, 8.5f, minX - 1f, maxX + 1f, 30);
            HiveShockwave.Create(foot, -1f, 8.5f, minX - 1f, maxX + 1f, 30);
        }

        private void CallBees()
        {
            int alive = arena.AliveBees();
            int max = phase2 ? 4 : 2;
            int n = Mathf.Min(2, max - alive);

            for (int i = 0; i < n; i++)
            {
                float x = i % 2 == 0 ? minX + 0.5f : maxX - 0.5f;
                Vector2 at = new Vector2(x, floorY + 5f);

                arena.SpawnBee(at);
                HiveFx.Ring(at, HivePalette.Gold, 1.8f, 0.4f);
            }

            if (n > 0)
                HiveSfx.Play(HiveSfxId.Appear, 0.5f, 0.7f);
        }

        private void RainDrops(int inBar)
        {
            int n = (phase2 && !EasyMode) ? 2 : 1;
            float speed = Sp(phase2 ? 9.5f : 8f);

            for (int i = 0; i < n; i++)
            {
                float x = Random.Range(minX + 1f, maxX - 1f);

                if (inBar == 2 && i == 0)
                    x = Mathf.Clamp(PlayerPos(pos).x, minX + 1f, maxX - 1f);

                Vector2 at = new Vector2(x, ceilY - 0.3f);

                HiveHoneyDrop.Create(at, speed, 15);
                HiveFx.Burst(at, HivePalette.Honey, 3, 2f, 0.25f, 0.12f, 0f, HiveSpriteFactory.Dot());
            }
        }

        private void StartDashPrep()
        {
            warn = false;
            SetMode(Mode.DashPrep);

            bool fromRight = PlayerPos(pos).x < centerX;

            dashStart = new Vector2(
                fromRight ? maxX : minX,
                floorY + 1.1f
            );

            dashDir = fromRight ? -1f : 1f;
        }

        private void StartDash()
        {
            warn = false;
            SetMode(Mode.Dash);

            dashSpeed = Sp(
                (maxX - minX) / ((float)HiveBeatDriver.BeatInterval * 1.7f)
            );

            HiveBridge.ShakeCamera(0.2f, 0.25f);
            HiveSfx.Play(HiveSfxId.BossRoar, 0.7f, 1.3f);
        }

        // ============================================================
        // Eventos de vida

        private void OnHurt(HiveDamageable d, float amount, Vector2 from)
        {
            if (rig != null && !dead) rig.Hurt();   // recuo sobreposto à animação atual

            float n = dmg.Normalized;
            arena.SetBossBar(n);

            if (heals == 0 && n <= 0.66f)
            {
                heals = 1;
                arena.DropHeal();
            }
            else if (heals == 1 && n <= 0.33f)
            {
                heals = 2;
                arena.DropHeal();
            }

            if (!phase2 && !dead && n <= 0.5f && n > 0f)
                EnterPhase2();
        }

        private void EnterPhase2()
        {
            phase2 = true;
            armed = false;
            barCount = -1;
            warn = false;

            SetMode(Mode.Hover);

            if (rig != null)
            {
                // Mudança de fase: dura o mesmo que a RageRoutine (1.2 s) e nenhum ataque troca a animação nesse tempo
                rig.SetPhase(2);
                rig.Play(QBAnim.PhaseChange, 1.2f / BeatSec());
                rigLockUntil = Time.time + 1.2f;
            }

            StartCoroutine(RageRoutine());
        }

        private IEnumerator RageRoutine()
        {
            dmg.invulnerable = true;
            contact.active = false;

            HiveHostile.ClearAll();
            HiveSfx.Play(HiveSfxId.BossRoar, 1f, 0.9f);
            HiveBridge.ShakeCamera(0.4f, 0.8f);
            HiveOverlay.Banner("ROYAL RAGE", "A Rainha enfureceu!", 1.6f);
            HiveOverlay.Flash(HivePalette.Gold, 0.5f, 0.6f);
            HiveFx.Ring(pos, HivePalette.Gold, 7f, 0.8f);

            yield return new WaitForSeconds(1.2f);

            if (dead) yield break;

            arena.SpawnBee(new Vector2(minX + 0.5f, floorY + 5f));
            arena.SpawnBee(new Vector2(maxX - 0.5f, floorY + 5f));

            dmg.invulnerable = false;
            contact.active = true;
        }

        private void OnDied(HiveDamageable d)
        {
            if (dead) return;

            dead = true;
            mode = Mode.Dead;
            if (rig != null) rig.PlayDie();   // cambaleia, cai para trás e fica deitada
            contact.active = false;
            warn = false;

            HiveHostile.ClearAll();
            arena.ClearMinions();
            arena.OnBossDefeated();

            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            HiveSfx.Play(HiveSfxId.BossRoar, 1f, 0.7f);

            float t = 0f, next = 0f;

            while (t < 2.4f)
            {
                t += Time.deltaTime;
                next -= Time.deltaTime;

                if (next <= 0f)
                {
                    next = 0.13f;

                    Vector2 p = pos + Random.insideUnitCircle * 1.8f;

                    HiveFx.Burst(
                        p,
                        Random.value > 0.5f ? HivePalette.Gold : HivePalette.Pink,
                        10, 5f, 0.6f, 0.22f, 4f
                    );

                    HiveFx.Ring(p, HivePalette.Honey, 1.8f, 0.35f);
                    HiveSfx.Play(HiveSfxId.EnemyDie, 0.4f, Random.Range(0.7f, 1.3f));

                    HiveBridge.ShakeCamera(0.2f, 0.15f);
                }

                SetVisualColor(
                    Color.Lerp(
                        Color.white,
                        HivePalette.Pink,
                        Mathf.PingPong(t * 8f, 1f)
                    )
                );

                yield return null;
            }

            HiveFx.Burst(pos, HivePalette.Gold, 60, 11f, 1.1f, 0.3f, 2f);
            HiveFx.Ring(pos, Color.white, 9f, 0.9f);
            HiveSfx.Play(HiveSfxId.Slam, 1f, 0.8f);
            HiveOverlay.Flash(Color.white, 0.8f, 0.7f);

            arena.SpawnFragment(
                new Vector2(centerX, Mathf.Max(pos.y, floorY + 4f))
            );

            Destroy(gameObject);
        }

        // ============================================================
        // Movimento / visual

        private void Update()
        {
            if (dmg == null) return;

            float dt = Time.deltaTime;

            double sb = HiveBeatDriver.Running
                ? System.Math.Max(0.0, HiveBeatDriver.SongBeat)
                : Time.timeAsDouble;

            float halfW = (maxX - minX) * 0.5f;
            Vector2 pp = PlayerPos(pos);

            switch (mode)
            {
                case Mode.Intro:
                    pos = Vector2.MoveTowards(
                        pos,
                        new Vector2(centerX, hoverY),
                        5f * dt
                    );

                    if ((pos - new Vector2(centerX, hoverY)).sqrMagnitude < 0.05f)
                    {
                        mode = Mode.Hover;
                        dmg.invulnerable = false;
                        contact.active = true;
                        HiveFx.Ring(pos, HivePalette.Gold, 6f, 0.6f);
                        RigIntroDone();
                    }
                    break;

                case Mode.Hover:
                    {
                        float tx = centerX + Mathf.Sin((float)(sb * Mathf.PI / 4.0)) * halfW * 0.55f;
                        float ty = hoverY + Mathf.Sin((float)(sb * Mathf.PI)) * 0.3f;

                        pos = Vector2.SmoothDamp(
                            pos,
                            new Vector2(tx, ty),
                            ref vel,
                            0.28f
                        );
                        break;
                    }

                case Mode.Align:
                    {
                        float tx = alignFrozen
                            ? pos.x
                            : Mathf.Clamp(pp.x, minX, maxX);

                        pos = Vector2.SmoothDamp(
                            pos,
                            new Vector2(tx, hoverY + 0.6f),
                            ref vel,
                            0.16f
                        );
                        break;
                    }

                case Mode.Dive:
                    pos.y = Mathf.Max(restY, pos.y - diveSpeed * dt);
                    break;

                case Mode.Grounded:
                    pos.y = restY;
                    break;

                case Mode.Rise:
                    pos = Vector2.SmoothDamp(
                        pos,
                        new Vector2(pos.x, hoverY),
                        ref vel,
                        0.3f
                    );
                    break;

                case Mode.DashPrep:
                    pos = Vector2.SmoothDamp(
                        pos,
                        dashStart,
                        ref vel,
                        0.2f
                    );
                    break;

                case Mode.Dash:
                    pos.x = Mathf.Clamp(
                        pos.x + dashDir * dashSpeed * dt,
                        minX,
                        maxX
                    );

                    dashTrail -= dt;

                    if (dashTrail <= 0f)
                    {
                        dashTrail = 0.04f;
                        HiveFx.Burst(pos, HivePalette.Gold, 2, 1.5f, 0.35f, 0.3f);
                    }
                    break;

                case Mode.Dead:
                    // cai até o chão: a animação de morte do rig deita o corpo rente ao piso
                    pos.y = Mathf.MoveTowards(pos.y, restY, 6f * dt);
                    break;
            }

            transform.position = pos;

            // Orientação
            if (mode == Mode.Dash || mode == Mode.DashPrep)
                flip = dashDir;
            else if (mode != Mode.Dead)
                flip = pp.x >= pos.x ? 1f : -1f;

            squashCur = Mathf.Lerp(squashCur, squashTarget, 10f * dt);

            float pulse = 1f + 0.04f * HiveBeatDriver.Pulse;

            if (visual != null)
            {
                visual.localScale = new Vector3(
                    flip * squashCur * pulse * baseVisualScale.x,
                    squashCur * pulse * baseVisualScale.y,
                    1f
                );

                // o prefab do QBRig tem a origem nos PÉS: desce o Visual para o corpo ficar centrado na hitbox
                if (rig != null)
                    visual.localPosition = new Vector3(0f, -visualCenterY * visual.localScale.y, 0f);
            }

            hurt.radius = BodyRadius * squashCur;

            // Cor
            if (mode != Mode.Dead)
            {
                Color c = phase2
                    ? new Color(1f, 0.88f, 0.82f, 1f)
                    : Color.white;

                if (mode == Mode.Grounded)
                {
                    c = Color.Lerp(
                        c,
                        new Color(0.7f, 0.85f, 1f, 1f),
                        0.6f + 0.4f * Mathf.Sin(Time.time * 10f)
                    );
                }

                if (warn)
                {
                    c = Color.Lerp(
                        c,
                        HivePalette.Pink,
                        0.5f + 0.5f * Mathf.Sin(Time.time * 34f)
                    );
                }

                if (dmg.invulnerable)
                    c.a = 0.55f + 0.25f * Mathf.Sin(Time.time * 20f);

                SetVisualColor(c);
            }

            if (wingA != null && wingB != null)
            {
                float flap = Mathf.Sin(
                    Time.time * (mode == Mode.Grounded ? 20f : 55f)
                ) * 20f;

                wingA.localRotation = Quaternion.Euler(0f, 0f, 30f + flap);
                wingB.localRotation = Quaternion.Euler(0f, 0f, 55f - flap);
            }
        }
    }
}

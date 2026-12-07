using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopAdventure.Fase1
{
    /// <summary>
    /// Animação AUTOMÁTICA da Donna (boss da Fase 1, "Disco Fever"): um rig "cut-out" (peças do desenho presas por juntas) movido 100% por código.
    /// Não precisa de Animator nem de clips. Tudo roda no relógio de batidas (120 BPM da Fase 1):
    ///   • Dormant      parada no chão, cabeça baixa, braços moles (antes da luta)
    ///   • Idle         dança no ritmo (padrão)  +  patinação automática (medida pela velocidade real do boss)
    ///   • Intro / Point / Hustle / Spin / SkateThrow / Glide / PhaseChange / Die — disparados pelo seu script de boss
    ///   • Hurt         recuo sobreposto a qualquer animação
    /// As pernas usam IK de 2 ossos; braços, tronco, cabeça e cabelo são FK. Os números das poses ficam em DNMotion.
    ///
    /// Hierarquia esperada (o menu "Pop Adventure > Fase 1 > Criar Donna (Rig Procedural)" monta tudo):
    ///   Visual (este script + SortingGroup) -> Rig (SkateSpawn) -> Hips -> Torso (Head (Hair), ArmL_*, ArmR_*), Leg*_Thigh -> Calf -> Foot
    /// Cada junta é um GameObject cujo pivô de sprite está exatamente na articulação.
    ///
    /// DIREÇÃO: todos os bosses olham para a ESQUERDA (ficam no fim da fase; o player chega pela esquerda). As peças da Donna foram
    /// espelhadas no arquivo (olham para a DIREITA) e o prefab traz o Visual com Scale X = -1 — na tela ela nasce olhando para a ESQUERDA.
    /// Não mexa nesse Scale X. SetFacing(+1) vira para a direita, SetFacing(-1) volta para a esquerda; "Auto Face" faz isso sozinho.
    ///
    /// TESTE RÁPIDO: arraste o prefab DonnaRig_Visual para uma cena vazia, marque "Demo Loop" e dê Play —
    /// ela passa por todas as animações em sequência (o texto no canto da tela diz qual).
    ///
    /// LIGAR AO SEU BOSS (exemplos):
    ///   DNRig rig = GetComponentInChildren&lt;DNRig&gt;();
    ///   DNRig.BeatSource = () => MeuRelogio.BeatAtual;      // opcional: o MESMO relógio de batidas da sua música (em BATIDAS)
    ///   rig.PlayIntro();   rig.PlayPoint();   rig.PlayHustle();   rig.Hurt();   rig.PlayDie();
    ///   rig.SkateReleased += () => Instantiate(patinsPrefab, rig.SkateSpawn.position, Quaternion.identity);   // patins saem da mão
    ///   rig.PlaySkateThrow();                                // preparação -> lançamento -> recuperação (sequência pronta)
    ///   rig.Play(DNAnim.Spin, 6f);                           // genérico: animação + duração em batidas
    ///   rig.SetFacing(1);                                    // vira para a direita (o padrão dela é a ESQUERDA: SetFacing(-1))
    /// Todos os métodos PlayXxx() sem parâmetros também aparecem no seletor de UnityEvent.
    /// </summary>
    [DisallowMultipleComponent]
    public class DNRig : MonoBehaviour
    {
        [Header("Juntas (preenchidas pelo construtor; ou use o menu de contexto 'Preencher juntas pelos nomes')")]
        [SerializeField] Transform rig;
        [SerializeField] Transform hips;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform hair;
        [SerializeField] Transform armLUpper;
        [SerializeField] Transform armLLower;
        [SerializeField] Transform armRUpper;
        [SerializeField] Transform armRLower;
        [SerializeField] Transform thighL;
        [SerializeField] Transform calfL;
        [SerializeField] Transform footL;
        [SerializeField] Transform thighR;
        [SerializeField] Transform calfR;
        [SerializeField] Transform footR;
        [Tooltip("Ponto (no chão, na frente dela) de onde os patins saem. Opcional — o construtor cria o objeto 'SkateSpawn'.")]
        [SerializeField] Transform skateSpawn;

        [Header("Ritmo")]
        [Tooltip("BPM da música da fase (Fase 1 = 120). Só vale quando NÃO há um relógio seu ligado em DNRig.BeatSource.")]
        [SerializeField] float bpm = 120f;
        [Tooltip("Usa AudioSettings.dspTime (relógio do áudio) em vez do tempo do jogo. Marque se a música começa junto com a cena.")]
        [SerializeField] bool useDspTime = false;
        [Tooltip("Segundos de atraso entre o 'tempo zero' do relógio e a primeira batida da música.")]
        [SerializeField] float beatOffsetSeconds = 0f;

        [Header("Desenho")]
        [Tooltip("Marque se as PEÇAS (PNGs) olhassem para a ESQUERDA. As da Donna foram espelhadas e olham para a DIREITA (padrão: desmarcado). Não confunda: o Visual com Scale X = -1 é o que faz ela olhar para a esquerda na tela.")]
        [SerializeField] bool artFacesLeft = false;
        [Tooltip("Lado em que o joelho dobra: 0 = automático (o do desenho); +1 / -1 = forçar. Só mexa se um joelho dobrar para o lado errado.")]
        [SerializeField] float kneeBendLeft = 0f;
        [SerializeField] float kneeBendRight = 0f;

        [Header("Animação")]
        [Tooltip("Tempo (s) da transição suave entre uma animação e outra.")]
        [SerializeField] float crossfadeSeconds = 0.12f;
        [Tooltip("Velocidade (u/s) em que ela patina inclinada ao máximo. Menor = inclina mais cedo.")]
        [SerializeField] float skateSpeed = 4f;
        [Tooltip("Velocidade mínima (u/s) para começar a patinar.")]
        [SerializeField] float skateThreshold = 0.3f;
        [Tooltip("Objeto que se move de verdade (para medir a velocidade). Vazio = o pai deste objeto.")]
        [SerializeField] Transform motionSource;

        [Header("Virar para o alvo (opcional)")]
        [Tooltip("Se marcado, o Visual vira sozinho (scale.x = ±1) para olhar para o alvo. Deixe desmarcado se o seu script já vira o boss.")]
        [SerializeField] bool autoFace = false;
        [Tooltip("Alvo para onde ela olha quando 'Auto Face' está marcado. Vazio = objeto com a tag Player.")]
        [SerializeField] Transform faceTarget;

        [Header("Teste")]
        [Tooltip("Passa por todas as animações em loop (para ver o rig sem montar a luta). Use com a Donna sozinha na cena.")]
        [SerializeField] bool demoLoop;

        // ---------------------------------------------------------------- relógio de batidas
        /// <summary>
        /// Ligue aqui o relógio de batidas da SUA música (devolve a posição atual em BATIDAS, contínua, ex.: 12.5).
        /// Se ficar null, o rig usa o relógio interno (bpm + dspTime/Time).
        /// </summary>
        public static Func<double> BeatSource;

        /// <summary>Igual a BeatSource, mas só para esta instância (tem prioridade).</summary>
        public Func<double> BeatSourceOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            BeatSource = null;
        }

        /// <summary>Disparado quando uma animação cronometrada (e toda a sua sequência) termina e o rig volta para Idle.</summary>
        public event Action<DNAnim> AnimationFinished;

        /// <summary>Disparado UMA vez por lançamento, no instante em que os patins saem da mão (etapa 1 do SkateThrow). Instancie o projétil aqui.</summary>
        public event Action SkateReleased;

        double Beat()
        {
            if (BeatSourceOverride != null) return BeatSourceOverride();
            if (BeatSource != null) return BeatSource();
            double now = useDspTime ? AudioSettings.dspTime : Time.timeAsDouble;
            return (now - beatOffsetSeconds) * (bpm / 60.0);
        }

        // ---------------------------------------------------------------- estado
        DNRestData restData;
        bool ready;

        DNAnim current = DNAnim.Dormant;
        int sub;
        float duration;
        double startBeat;
        double startTime;
        float energy = 1f;
        bool released;

        DNPose lastPose = DNPose.Rest;
        DNPose fadeFrom = DNPose.Rest;
        float fadeT = 1f;
        float fadeDur = 0.12f;

        double hurtStart = -100.0;

        struct Step
        {
            public DNAnim anim;
            public float beats;
            public int sub;
            public Step(DNAnim a, float b, int s) { anim = a; beats = b; sub = s; }
        }
        readonly List<Step> queue = new List<Step>();

        float lastX;
        bool hasLastX;
        float skateV;        // velocidade "para frente" normalizada e suavizada (-1..1)

        // demo
        int demoIndex = -1;
        double demoNextAt;
        float demoSkate;

        public DNAnim Current { get { return current; } }
        public bool IsDead { get { return current == DNAnim.Die; } }
        /// <summary>True enquanto uma animação cronometrada (ou a sua sequência) está tocando.</summary>
        public bool IsBusy { get { return IsTimed(current) || queue.Count > 0; } }
        public bool ArtFacesLeft { get { return artFacesLeft; } }
        /// <summary>Ponto do mundo de onde os patins saem (objeto 'SkateSpawn'; se não existir, usa o pé da frente).</summary>
        public Transform SkateSpawn { get { return skateSpawn != null ? skateSpawn : (footR != null ? footR : transform); } }

        // ================================================================== API
        /// <summary>Intensidade da dança por fase da luta (1 = calma, 3 = frenética).</summary>
        public void SetPhase(int phase)
        {
            energy = 1f + 0.2f * (Mathf.Clamp(phase, 1, 3) - 1);
        }

        /// <summary>Vira a Donna no mundo: +1 = olha para a direita, -1 = para a esquerda (o padrão dela). Mexe no scale.x do Visual (o prefab nasce com -1).</summary>
        public void SetFacing(int dir)
        {
            Vector3 s = transform.localScale;
            s.x = (dir >= 0 ? 1f : -1f) * Mathf.Abs(s.x);
            transform.localScale = s;
        }

        /// <summary>Vira o desenho para olhar na direção de um ponto do mundo.</summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            float dx = worldPoint.x - transform.position.x;
            if (Mathf.Abs(dx) < 0.05f) return;
            SetFacing(dx >= 0f ? 1 : -1);
        }

        /// <summary>
        /// Toca uma animação. beats = duração em batidas (0 = padrão da animação). subStage só vale para SkateThrow
        /// (0 = preparação, 1 = lançamento, 2 = recuperação). beatStart opcional: batida exata em que a animação "começou".
        /// Ao terminar, volta sozinha para Idle. Die não volta: ela fica no chão.
        /// </summary>
        public void Play(DNAnim anim, float beats = 0f, int subStage = 0, double beatStart = double.NaN)
        {
            if (!ready) return;
            if (current == DNAnim.Die && anim != DNAnim.Dormant) return;
            queue.Clear();
            if (anim == DNAnim.Idle) { GoIdle(crossfadeSeconds); return; }
            if (anim == DNAnim.Dormant) { ResetToDormant(); return; }

            BeginFade(anim == DNAnim.Die ? 0.10f : crossfadeSeconds);
            current = anim;
            sub = subStage;
            released = false;
            duration = beats > 0f ? beats : DNMotion.DefaultBeats(anim, subStage);
            startBeat = double.IsNaN(beatStart) ? Beat() : beatStart;
            startTime = Time.timeAsDouble;
        }

        /// <summary>
        /// Lançamento completo dos patins em sequência: preparação -> lançamento -> recuperação. Durações em batidas.
        /// Os patins saem no evento SkateReleased (DNMotion.SkateReleaseBeat batidas depois do início da etapa de lançamento).
        /// Para controlar cada etapa separadamente use Play(DNAnim.SkateThrow, beats, 0/1/2).
        /// </summary>
        public void PlaySkateSequence(float windBeats, float throwBeats, float recoverBeats)
        {
            if (!ready || current == DNAnim.Die) return;
            Play(DNAnim.SkateThrow, windBeats, 0);
            queue.Add(new Step(DNAnim.SkateThrow, throwBeats, 1));
            queue.Add(new Step(DNAnim.SkateThrow, recoverBeats, 2));
        }

        /// <summary>Recuo de dano (sobreposto à animação atual).</summary>
        public void Hurt()
        {
            if (!ready || current == DNAnim.Die) return;
            double now = Time.timeAsDouble;
            if (now - hurtStart < 0.2) return;
            hurtStart = now;
        }

        /// <summary>Volta para o estado "parada no chão" (antes da luta / depois de reiniciar a luta).</summary>
        public void ResetToDormant()
        {
            if (!ready) return;
            queue.Clear();
            BeginFade(0.35f);
            current = DNAnim.Dormant;
            sub = 0;
            duration = 0f;
            startBeat = Beat();
            startTime = Time.timeAsDouble;
            hurtStart = -100.0;
            energy = 1f;
            skateV = 0f;
        }

        // atalhos sem parâmetros (aparecem no seletor de UnityEvent)
        public void PlayDormant() { Play(DNAnim.Dormant); }
        public void PlayIdle() { Play(DNAnim.Idle); }
        public void PlayIntro() { Play(DNAnim.Intro); }
        public void PlayPoint() { Play(DNAnim.Point); }
        public void PlayHustle() { Play(DNAnim.Hustle); }
        public void PlaySpin() { Play(DNAnim.Spin); }
        public void PlaySkateThrow() { PlaySkateSequence(2f, 1.5f, 2f); }
        public void PlayGlide() { Play(DNAnim.Glide); }
        public void PlayPhaseChange() { Play(DNAnim.PhaseChange); }
        public void PlayDie() { Play(DNAnim.Die); }

        void GoIdle(float fade)
        {
            BeginFade(fade);
            current = DNAnim.Idle;
            sub = 0;
            duration = 0f;
            startBeat = Beat();
            startTime = Time.timeAsDouble;
        }

        void BeginFade(float seconds)
        {
            fadeFrom = lastPose;
            fadeT = 0f;
            fadeDur = Mathf.Max(0.001f, seconds);
        }

        // ================================================================== setup
        void Awake()
        {
            if (rig == null || hips == null) AutoAssignJoints();
            if (!Validate()) { enabled = false; return; }

            CaptureRest();
            if (motionSource == null) motionSource = transform.parent != null ? transform.parent : transform;
            ready = true;
            current = DNAnim.Dormant;
            startBeat = Beat();
            startTime = Time.timeAsDouble;
            ApplyPose(DNMotion.Dormant(startBeat));
        }

        Transform[] AllJoints()
        {
            return new[] { rig, hips, torso, head, hair, armLUpper, armLLower, armRUpper, armRLower,
                           thighL, calfL, footL, thighR, calfR, footR };
        }

        static readonly string[] JointNames =
        {
            "rig", "hips", "torso", "head", "hair", "armLUpper", "armLLower", "armRUpper", "armRLower",
            "thighL", "calfL", "footL", "thighR", "calfR", "footR"
        };

        bool Validate()
        {
            Transform[] all = AllJoints();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null)
                {
                    Debug.LogError("DNRig: junta '" + JointNames[i] + "' não atribuída. Rode Pop Adventure > Fase 1 > Criar Donna (Rig Procedural) "
                                   + "ou use o menu de contexto do componente ('Preencher juntas pelos nomes').", this);
                    return false;
                }
            }
            return true;
        }

        void CaptureRest()
        {
            DNRestData r = new DNRestData();
            r.hipsX = hips.localPosition.x;
            r.hipsY = hips.localPosition.y;
            r.legL = ReadLeg(thighL, calfL, footL, kneeBendLeft);
            r.legR = ReadLeg(thighR, calfR, footR, kneeBendRight);
            restData = r;
        }

        static DNLegRest ReadLeg(Transform thigh, Transform calf, Transform foot, float bend)
        {
            DNLegRest l = new DNLegRest();
            l.hipX = thigh.localPosition.x; l.hipY = thigh.localPosition.y;     // relativo ao Hips
            l.kneeX = calf.localPosition.x; l.kneeY = calf.localPosition.y;     // relativo à coxa
            l.ankleX = foot.localPosition.x; l.ankleY = foot.localPosition.y;   // relativo à canela
            l.bend = bend > 0.5f ? 1f : (bend < -0.5f ? -1f : 0f);
            return l;
        }

        /// <summary>Procura as juntas pelos nomes dos filhos (Rig, Hips, Torso, Head, Hair, ArmL_Upper, ...).</summary>
        [ContextMenu("Preencher juntas pelos nomes")]
        public void AutoAssignJoints()
        {
            rig = FindDeep(transform, "Rig");
            hips = FindDeep(transform, "Hips");
            torso = FindDeep(transform, "Torso");
            head = FindDeep(transform, "Head");
            hair = FindDeep(transform, "Hair");
            armLUpper = FindDeep(transform, "ArmL_Upper");
            armLLower = FindDeep(transform, "ArmL_Lower");
            armRUpper = FindDeep(transform, "ArmR_Upper");
            armRLower = FindDeep(transform, "ArmR_Lower");
            thighL = FindDeep(transform, "LegL_Thigh");
            calfL = FindDeep(transform, "LegL_Calf");
            footL = FindDeep(transform, "LegL_Foot");
            thighR = FindDeep(transform, "LegR_Thigh");
            calfR = FindDeep(transform, "LegR_Calf");
            footR = FindDeep(transform, "LegR_Foot");
            skateSpawn = FindDeep(transform, "SkateSpawn");
        }

        static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == name) return c;
                Transform r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        void Reset()
        {
            AutoAssignJoints();
        }

        // ================================================================== laço principal
        void LateUpdate()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            double beat = Beat();

            UpdateDemo(beat);
            UpdateFacing();
            UpdateLocomotion(dt);

            // fim da animação: próxima etapa da sequência (lançamento dos patins) ou volta para Idle
            if (IsTimed(current) && duration > 0f && beat - startBeat >= duration)
            {
                DNAnim finished = current;
                if (queue.Count > 0)
                {
                    Step s = queue[0];
                    queue.RemoveAt(0);
                    BeginFade(0.04f);
                    startBeat += duration;           // encadeia exatamente na batida em que a anterior acabou
                    startTime = Time.timeAsDouble;
                    current = s.anim;
                    sub = s.sub;
                    released = false;
                    duration = s.beats > 0f ? s.beats : DNMotion.DefaultBeats(s.anim, s.sub);
                }
                else
                {
                    GoIdle(crossfadeSeconds);
                    if (AnimationFinished != null) AnimationFinished(finished);
                }
            }

            // instante em que os patins saem da mão
            if (current == DNAnim.SkateThrow && sub == 1 && !released && beat - startBeat >= DNMotion.SkateReleaseBeat)
            {
                released = true;
                if (SkateReleased != null) SkateReleased();
            }

            DNPose pose = Target(beat);
            if (fadeT < fadeDur)
            {
                fadeT += dt;
                float k = Mathf.Clamp01(fadeT / fadeDur);
                k = k * k * (3f - 2f * k);
                pose = DNPose.Lerp(fadeFrom, pose, k);
            }

            if (current != DNAnim.Die)
            {
                float hs = (float)(Time.timeAsDouble - hurtStart);
                if (hs >= 0f && hs < 0.7f) pose = DNPose.Add(pose, DNMotion.HurtDelta(hs));
            }

            lastPose = pose;
            ApplyPose(pose);
        }

        static bool IsTimed(DNAnim a)
        {
            return a != DNAnim.Dormant && a != DNAnim.Idle && a != DNAnim.Die;
        }

        DNPose Target(double beat)
        {
            switch (current)
            {
                case DNAnim.Dormant:
                    return DNMotion.Dormant(beat);
                case DNAnim.Idle:
                    {
                        DNPose idle = DNMotion.Idle(beat, energy);
                        float a = Mathf.Abs(skateV);
                        if (a > 0.001f)
                        {
                            float w = Mathf.Clamp01(a / 0.35f);
                            w = w * w * (3f - 2f * w);
                            idle = DNPose.Lerp(idle, DNMotion.Skate(beat, energy, skateV), w);
                        }
                        return idle;
                    }
                case DNAnim.Die:
                    return DNMotion.Die((float)(Time.timeAsDouble - startTime));
                default:
                    {
                        float t = Mathf.Max(0f, (float)(beat - startBeat));
                        return DNMotion.Evaluate(current, beat, t, duration, sub, energy);
                    }
            }
        }

        // ---------------------------------------------------------------- patinação pela velocidade real
        void UpdateLocomotion(float dt)
        {
            if (motionSource == null || dt <= 0f) return;
            float x = motionSource.position.x;
            if (!hasLastX) { lastX = x; hasLastX = true; }
            float vx = (x - lastX) / dt;
            lastX = x;

            float vf = vx * Facing();                       // velocidade "para frente" (negativa = indo de costas)
            if (demoLoop && Mathf.Abs(demoSkate) > 0.001f) vf = demoSkate * skateSpeed;
            vf = Mathf.Clamp(vf, -3f * skateSpeed, 3f * skateSpeed);

            float target = Mathf.Abs(vf) > skateThreshold ? Mathf.Clamp(vf / Mathf.Max(0.1f, skateSpeed), -1f, 1f) : 0f;
            skateV = Mathf.MoveTowards(skateV, target, dt * 4f);
        }

        /// <summary>+1 se a Donna está virada para a direita no mundo, -1 para a esquerda.</summary>
        float Facing()
        {
            float artDir = artFacesLeft ? -1f : 1f;
            return transform.lossyScale.x < 0f ? -artDir : artDir;
        }

        void UpdateFacing()
        {
            if (!autoFace || current == DNAnim.Die) return;
            if (faceTarget == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p == null) return;
                faceTarget = p.transform;
            }
            FaceTowards(faceTarget.position);
        }

        // ---------------------------------------------------------------- aplicar nos Transforms
        void ApplyPose(DNPose p)
        {
            DNJoints j = DNSolver.Solve(restData, p);

            rig.localPosition = new Vector3(j.rigX, j.rigY, 0f);
            rig.localRotation = Quaternion.Euler(0f, 0f, j.rigRot);
            rig.localScale = new Vector3(j.rigSX, j.rigSY, 1f);

            hips.localPosition = new Vector3(j.hipsX, j.hipsY, 0f);
            torso.localRotation = Quaternion.Euler(0f, 0f, j.torso);
            head.localRotation = Quaternion.Euler(0f, 0f, j.head);
            hair.localRotation = Quaternion.Euler(0f, 0f, j.hair);

            armLUpper.localRotation = Quaternion.Euler(0f, 0f, j.armLU);
            armLLower.localRotation = Quaternion.Euler(0f, 0f, j.armLL);
            armRUpper.localRotation = Quaternion.Euler(0f, 0f, j.armRU);
            armRLower.localRotation = Quaternion.Euler(0f, 0f, j.armRL);

            thighL.localRotation = Quaternion.Euler(0f, 0f, j.thighL);
            calfL.localRotation = Quaternion.Euler(0f, 0f, j.calfL);
            footL.localRotation = Quaternion.Euler(0f, 0f, j.footL);
            thighR.localRotation = Quaternion.Euler(0f, 0f, j.thighR);
            calfR.localRotation = Quaternion.Euler(0f, 0f, j.calfR);
            footR.localRotation = Quaternion.Euler(0f, 0f, j.footR);
        }

        // ================================================================== demo
        sealed class DemoStep
        {
            public string name;
            public DNAnim anim;
            public float beats;
            public int sub;
            public float skate;
            public bool hurt;
            public DemoStep(string n, DNAnim a, float b, int s, float f, bool h)
            {
                name = n; anim = a; beats = b; sub = s; skate = f; hurt = h;
            }
        }

        static readonly DemoStep[] DemoSteps =
        {
            new DemoStep("Dormant (antes da luta)", DNAnim.Dormant, 3f, 0, 0f, false),
            new DemoStep("Intro (acorda e faz a pose)", DNAnim.Intro, 8f, 0, 0f, false),
            new DemoStep("Idle (dança no ritmo)", DNAnim.Idle, 4f, 0, 0f, false),
            new DemoStep("Patinando para frente", DNAnim.Idle, 4f, 0, 1f, false),
            new DemoStep("Patinando para trás", DNAnim.Idle, 3f, 0, -1f, false),
            new DemoStep("Pose de disco (aponta)", DNAnim.Point, 4f, 0, 0f, false),
            new DemoStep("Hustle", DNAnim.Hustle, 4f, 0, 0f, false),
            new DemoStep("Giro de diva", DNAnim.Spin, 4f, 0, 0f, false),
            new DemoStep("Patins 1/3: preparação", DNAnim.SkateThrow, 2f, 0, 0f, false),
            new DemoStep("Patins 2/3: lançamento", DNAnim.SkateThrow, 1.5f, 1, 0f, false),
            new DemoStep("Patins 3/3: recuperação", DNAnim.SkateThrow, 2f, 2, 0f, false),
            new DemoStep("Deslize de patins", DNAnim.Glide, 3f, 0, 0f, false),
            new DemoStep("Mudança de fase", DNAnim.PhaseChange, 4f, 0, 0f, false),
            new DemoStep("Levando dano", DNAnim.Idle, 3f, 0, 0f, true),
            new DemoStep("Morte", DNAnim.Die, 7f, 0, 0f, false),
        };

        string demoLabel = "";
        double demoHurtAt;

        void UpdateDemo(double beat)
        {
            if (!demoLoop) { demoSkate = 0f; return; }

            if (demoIndex >= 0 && beat < demoNextAt)
            {
                DemoStep cur = DemoSteps[demoIndex];
                if (cur.hurt && beat >= demoHurtAt) { Hurt(); demoHurtAt = beat + 1.0; }
                return;
            }

            demoIndex = (demoIndex + 1) % DemoSteps.Length;
            DemoStep s = DemoSteps[demoIndex];
            demoNextAt = beat + s.beats;
            demoHurtAt = beat + 0.5;
            demoSkate = s.skate;
            demoLabel = (demoIndex + 1) + "/" + DemoSteps.Length + "  " + s.name;

            if (s.anim == DNAnim.Dormant) ResetToDormant();
            else Play(s.anim, s.beats, s.sub, beat);   // Idle -> GoIdle; as outras tocam e voltam sozinhas
        }

        void OnGUI()
        {
            if (!demoLoop || !ready) return;
            GUI.Label(new Rect(12f, 10f, 520f, 26f), "Demo da Donna:  " + demoLabel);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopAdventure.QueenBee
{
    /// <summary>
    /// Animação AUTOMÁTICA da Queen Bee: um rig "cut-out" (peças do desenho presas por juntas) movido 100% por código.
    /// Não precisa de Animator nem de clips. Tudo roda no relógio de batidas (108 BPM da Fase 2):
    ///   • Dormant     parada no chão, cabeça baixa, asas fechadas (antes da luta)
    ///   • Idle        paira dançando no ritmo (padrão)  +  voo automático (medido pela velocidade real do boss)
    ///   • Intro / Sting / Swarm / Gust / Orbs / Twirl / PhaseChange / Die — disparados pelo seu script de boss
    ///   • Hurt        recuo sobreposto a qualquer animação
    /// As pernas usam IK de 2 ossos; braços, asas, cabelo e antenas são FK. Os números das poses ficam em QBMotion.
    ///
    /// Hierarquia esperada (o menu "Pop Adventure > Fase 2 > Criar Queen Bee (Rig Procedural)" monta tudo):
    ///   Visual (este script + SortingGroup) -> Rig -> Hips -> Torso (Head (Hair, Antenna_L/R), ArmL_*, ArmR_*, Wing*), Leg*_Thigh -> Calf -> Foot
    /// Cada junta é um GameObject cujo pivô de sprite está exatamente na articulação.
    ///
    /// TESTE RÁPIDO: arraste o prefab QueenBee_Visual para uma cena vazia, marque "Demo Loop" e dê Play —
    /// ela passa por todas as animações em sequência (o texto no canto da tela diz qual).
    ///
    /// LIGAR AO SEU BOSS (exemplos):
    ///   QBRig rig = GetComponentInChildren&lt;QBRig&gt;();
    ///   QBRig.BeatSource = () => MeuRelogio.BeatAtual;     // opcional: o MESMO relógio de batidas da sua música (em BATIDAS)
    ///   rig.PlayIntro();   rig.PlaySting();   rig.PlaySwarm();   rig.Hurt();   rig.PlayDie();
    ///   rig.Play(QBAnim.Orbs, 6f);                          // genérico: animação + duração em batidas
    ///   rig.SetFacing(-1);                                  // vira para a esquerda (espelha o desenho)
    /// Todos os métodos PlayXxx() sem parâmetros também aparecem no seletor de UnityEvent.
    /// </summary>
    [DisallowMultipleComponent]
    public class QBRig : MonoBehaviour
    {
        [Header("Juntas (preenchidas pelo construtor; ou use o menu de contexto 'Preencher juntas pelos nomes')")]
        [SerializeField] Transform rig;
        [SerializeField] Transform hips;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform hair;
        [SerializeField] Transform antennaL;
        [SerializeField] Transform antennaR;
        [SerializeField] Transform armLUpper;
        [SerializeField] Transform armLLower;
        [SerializeField] Transform armRUpper;
        [SerializeField] Transform armRLower;
        [SerializeField] Transform wingUpperL;
        [SerializeField] Transform wingUpperR;
        [SerializeField] Transform wingLowerL;
        [SerializeField] Transform wingLowerR;
        [SerializeField] Transform thighL;
        [SerializeField] Transform calfL;
        [SerializeField] Transform footL;
        [SerializeField] Transform thighR;
        [SerializeField] Transform calfR;
        [SerializeField] Transform footR;

        [Header("Ritmo")]
        [Tooltip("BPM da música da fase (Fase 2 = 108). Só vale quando NÃO há um relógio seu ligado em QBRig.BeatSource.")]
        [SerializeField] float bpm = 108f;
        [Tooltip("Usa AudioSettings.dspTime (relógio do áudio) em vez do tempo do jogo. Marque se a música começa junto com a cena.")]
        [SerializeField] bool useDspTime = false;
        [Tooltip("Segundos de atraso entre o 'tempo zero' do relógio e a primeira batida da música.")]
        [SerializeField] float beatOffsetSeconds = 0f;

        [Header("Desenho")]
        [Tooltip("Marque se o desenho original olhasse para a ESQUERDA. O desenho da Queen Bee olha para a DIREITA (padrão).")]
        [SerializeField] bool artFacesLeft = false;
        [Tooltip("Lado em que o joelho dobra: 0 = automático (o do desenho); +1 / -1 = forçar. Só mexa se um joelho dobrar para o lado errado.")]
        [SerializeField] float kneeBendLeft = 0f;
        [SerializeField] float kneeBendRight = 0f;

        [Header("Animação")]
        [Tooltip("Tempo (s) da transição suave entre uma animação e outra.")]
        [SerializeField] float crossfadeSeconds = 0.12f;
        [Tooltip("Velocidade (u/s) em que ela se inclina o máximo para voar. Menor = inclina mais cedo.")]
        [SerializeField] float flySpeed = 4f;
        [Tooltip("Velocidade mínima (u/s) para começar a voar inclinada.")]
        [SerializeField] float flyThreshold = 0.3f;
        [Tooltip("Objeto que se move de verdade (para medir a velocidade). Vazio = o pai deste objeto.")]
        [SerializeField] Transform motionSource;

        [Header("Virar para o alvo (opcional)")]
        [Tooltip("Se marcado, o Visual vira sozinho (scale.x = ±1) para olhar para o alvo. Deixe desmarcado se o seu script já vira o boss.")]
        [SerializeField] bool autoFace = false;
        [Tooltip("Alvo para onde ela olha quando 'Auto Face' está marcado. Vazio = objeto com a tag Player.")]
        [SerializeField] Transform faceTarget;

        [Header("Teste")]
        [Tooltip("Passa por todas as animações em loop (para ver o rig sem montar a luta). Use com a Queen Bee sozinha na cena.")]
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
        public event Action<QBAnim> AnimationFinished;

        double Beat()
        {
            if (BeatSourceOverride != null) return BeatSourceOverride();
            if (BeatSource != null) return BeatSource();
            double now = useDspTime ? AudioSettings.dspTime : Time.timeAsDouble;
            return (now - beatOffsetSeconds) * (bpm / 60.0);
        }

        // ---------------------------------------------------------------- estado
        QBRestData restData;
        bool ready;

        QBAnim current = QBAnim.Dormant;
        int sub;
        float duration;
        double startBeat;
        double startTime;
        float energy = 1f;

        QBPose lastPose = QBPose.Rest;
        QBPose fadeFrom = QBPose.Rest;
        float fadeT = 1f;
        float fadeDur = 0.12f;

        double hurtStart = -100.0;

        struct Step
        {
            public QBAnim anim;
            public float beats;
            public int sub;
            public Step(QBAnim a, float b, int s) { anim = a; beats = b; sub = s; }
        }
        readonly List<Step> queue = new List<Step>();

        float lastX;
        bool hasLastX;
        float flyV;          // velocidade "para frente" normalizada e suavizada (-1..1)

        // demo
        int demoIndex = -1;
        double demoNextAt;
        float demoFly;

        public QBAnim Current { get { return current; } }
        public bool IsDead { get { return current == QBAnim.Die; } }
        /// <summary>True enquanto uma animação cronometrada (ou a sua sequência) está tocando.</summary>
        public bool IsBusy { get { return IsTimed(current) || queue.Count > 0; } }
        public bool ArtFacesLeft { get { return artFacesLeft; } }

        // ================================================================== API
        /// <summary>Intensidade da dança por fase da luta (1 = calma, 3 = frenética).</summary>
        public void SetPhase(int phase)
        {
            energy = 1f + 0.2f * (Mathf.Clamp(phase, 1, 3) - 1);
        }

        /// <summary>Vira o desenho: +1 = olha para a direita (como no desenho), -1 = para a esquerda. Espelha o scale.x do Visual.</summary>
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
        /// Toca uma animação. beats = duração em batidas (0 = padrão da animação). subStage só vale para Sting
        /// (0 = aviso, 1 = mergulho, 2 = recuperação). beatStart opcional: batida exata em que a animação "começou".
        /// Ao terminar, volta sozinha para Idle. Die não volta: ela fica no chão.
        /// </summary>
        public void Play(QBAnim anim, float beats = 0f, int subStage = 0, double beatStart = double.NaN)
        {
            if (!ready) return;
            if (current == QBAnim.Die && anim != QBAnim.Dormant) return;
            queue.Clear();
            if (anim == QBAnim.Idle) { GoIdle(crossfadeSeconds); return; }
            if (anim == QBAnim.Dormant) { ResetToDormant(); return; }

            BeginFade(anim == QBAnim.Die ? 0.10f : crossfadeSeconds);
            current = anim;
            sub = subStage;
            duration = beats > 0f ? beats : QBMotion.DefaultBeats(anim);
            startBeat = double.IsNaN(beatStart) ? Beat() : beatStart;
            startTime = Time.timeAsDouble;
        }

        /// <summary>
        /// Mergulho completo do ferrão em sequência: aviso (sobe) -> mergulho -> recuperação. Durações em batidas.
        /// Para controlar cada etapa separadamente (ex.: o mergulho dura o tempo do seu movimento), use Play(QBAnim.Sting, beats, 0/1/2).
        /// </summary>
        public void PlayStingSequence(float warnBeats, float diveBeats, float recoverBeats)
        {
            if (!ready || current == QBAnim.Die) return;
            Play(QBAnim.Sting, warnBeats, 0);
            queue.Add(new Step(QBAnim.Sting, diveBeats, 1));
            queue.Add(new Step(QBAnim.Sting, recoverBeats, 2));
        }

        /// <summary>Recuo de dano (sobreposto à animação atual).</summary>
        public void Hurt()
        {
            if (!ready || current == QBAnim.Die) return;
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
            current = QBAnim.Dormant;
            sub = 0;
            duration = 0f;
            startBeat = Beat();
            startTime = Time.timeAsDouble;
            hurtStart = -100.0;
            energy = 1f;
            flyV = 0f;
        }

        // atalhos sem parâmetros (aparecem no seletor de UnityEvent)
        public void PlayDormant() { Play(QBAnim.Dormant); }
        public void PlayIdle() { Play(QBAnim.Idle); }
        public void PlayIntro() { Play(QBAnim.Intro); }
        public void PlaySting() { PlayStingSequence(2f, 1f, 2f); }
        public void PlaySwarm() { Play(QBAnim.Swarm); }
        public void PlayGust() { Play(QBAnim.Gust); }
        public void PlayOrbs() { Play(QBAnim.Orbs); }
        public void PlayTwirl() { Play(QBAnim.Twirl); }
        public void PlayPhaseChange() { Play(QBAnim.PhaseChange); }
        public void PlayDie() { Play(QBAnim.Die); }

        void GoIdle(float fade)
        {
            BeginFade(fade);
            current = QBAnim.Idle;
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
            current = QBAnim.Dormant;
            startBeat = Beat();
            startTime = Time.timeAsDouble;
            ApplyPose(QBMotion.Dormant(startBeat));
        }

        Transform[] AllJoints()
        {
            return new[] { rig, hips, torso, head, hair, antennaL, antennaR, armLUpper, armLLower, armRUpper, armRLower,
                           wingUpperL, wingUpperR, wingLowerL, wingLowerR, thighL, calfL, footL, thighR, calfR, footR };
        }

        static readonly string[] JointNames =
        {
            "rig", "hips", "torso", "head", "hair", "antennaL", "antennaR", "armLUpper", "armLLower", "armRUpper", "armRLower",
            "wingUpperL", "wingUpperR", "wingLowerL", "wingLowerR", "thighL", "calfL", "footL", "thighR", "calfR", "footR"
        };

        bool Validate()
        {
            Transform[] all = AllJoints();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null)
                {
                    Debug.LogError("QBRig: junta '" + JointNames[i] + "' não atribuída. Rode Pop Adventure > Fase 2 > Criar Queen Bee (Rig Procedural) "
                                   + "ou use o menu de contexto do componente ('Preencher juntas pelos nomes').", this);
                    return false;
                }
            }
            return true;
        }

        void CaptureRest()
        {
            QBRestData r = new QBRestData();
            r.hipsX = hips.localPosition.x;
            r.hipsY = hips.localPosition.y;
            r.legL = ReadLeg(thighL, calfL, footL, kneeBendLeft);
            r.legR = ReadLeg(thighR, calfR, footR, kneeBendRight);
            restData = r;
        }

        static QBLegRest ReadLeg(Transform thigh, Transform calf, Transform foot, float bend)
        {
            QBLegRest l = new QBLegRest();
            l.hipX = thigh.localPosition.x; l.hipY = thigh.localPosition.y;     // relativo ao Hips
            l.kneeX = calf.localPosition.x; l.kneeY = calf.localPosition.y;     // relativo à coxa
            l.ankleX = foot.localPosition.x; l.ankleY = foot.localPosition.y;   // relativo à canela
            l.bend = bend > 0.5f ? 1f : (bend < -0.5f ? -1f : 0f);
            return l;
        }

        /// <summary>Procura as juntas pelos nomes dos filhos (Rig, Hips, Torso, Head, Hair, Antenna_L, ArmL_Upper, ...).</summary>
        [ContextMenu("Preencher juntas pelos nomes")]
        public void AutoAssignJoints()
        {
            rig = FindDeep(transform, "Rig");
            hips = FindDeep(transform, "Hips");
            torso = FindDeep(transform, "Torso");
            head = FindDeep(transform, "Head");
            hair = FindDeep(transform, "Hair");
            antennaL = FindDeep(transform, "Antenna_L");
            antennaR = FindDeep(transform, "Antenna_R");
            armLUpper = FindDeep(transform, "ArmL_Upper");
            armLLower = FindDeep(transform, "ArmL_Lower");
            armRUpper = FindDeep(transform, "ArmR_Upper");
            armRLower = FindDeep(transform, "ArmR_Lower");
            wingUpperL = FindDeep(transform, "WingUpper_L");
            wingUpperR = FindDeep(transform, "WingUpper_R");
            wingLowerL = FindDeep(transform, "WingLower_L");
            wingLowerR = FindDeep(transform, "WingLower_R");
            thighL = FindDeep(transform, "LegL_Thigh");
            calfL = FindDeep(transform, "LegL_Calf");
            footL = FindDeep(transform, "LegL_Foot");
            thighR = FindDeep(transform, "LegR_Thigh");
            calfR = FindDeep(transform, "LegR_Calf");
            footR = FindDeep(transform, "LegR_Foot");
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

            // fim da animação: próxima etapa da sequência (mergulho do ferrão) ou volta para Idle
            if (IsTimed(current) && duration > 0f && beat - startBeat >= duration)
            {
                QBAnim finished = current;
                if (queue.Count > 0)
                {
                    Step s = queue[0];
                    queue.RemoveAt(0);
                    BeginFade(0.04f);
                    startBeat += duration;           // encadeia exatamente na batida em que a anterior acabou
                    startTime = Time.timeAsDouble;
                    current = s.anim;
                    sub = s.sub;
                    duration = s.beats > 0f ? s.beats : QBMotion.DefaultBeats(s.anim);
                }
                else
                {
                    GoIdle(crossfadeSeconds);
                    if (AnimationFinished != null) AnimationFinished(finished);
                }
            }

            QBPose pose = Target(beat);
            if (fadeT < fadeDur)
            {
                fadeT += dt;
                float k = Mathf.Clamp01(fadeT / fadeDur);
                k = k * k * (3f - 2f * k);
                pose = QBPose.Lerp(fadeFrom, pose, k);
            }

            if (current != QBAnim.Die)
            {
                float hs = (float)(Time.timeAsDouble - hurtStart);
                if (hs >= 0f && hs < 0.7f) pose = QBPose.Add(pose, QBMotion.HurtDelta(hs));
            }

            lastPose = pose;
            ApplyPose(pose);
        }

        static bool IsTimed(QBAnim a)
        {
            return a != QBAnim.Dormant && a != QBAnim.Idle && a != QBAnim.Die;
        }

        QBPose Target(double beat)
        {
            switch (current)
            {
                case QBAnim.Dormant:
                    return QBMotion.Dormant(beat);
                case QBAnim.Idle:
                    {
                        QBPose idle = QBMotion.Idle(beat, energy);
                        float a = Mathf.Abs(flyV);
                        if (a > 0.001f)
                        {
                            float w = Mathf.Clamp01(a / 0.35f);
                            w = w * w * (3f - 2f * w);
                            idle = QBPose.Lerp(idle, QBMotion.Fly(beat, energy, flyV), w);
                        }
                        return idle;
                    }
                case QBAnim.Die:
                    return QBMotion.Die((float)(Time.timeAsDouble - startTime));
                default:
                    {
                        float t = Mathf.Max(0f, (float)(beat - startBeat));
                        return QBMotion.Evaluate(current, beat, t, duration, sub, energy);
                    }
            }
        }

        // ---------------------------------------------------------------- voo pela velocidade real
        void UpdateLocomotion(float dt)
        {
            if (motionSource == null || dt <= 0f) return;
            float x = motionSource.position.x;
            if (!hasLastX) { lastX = x; hasLastX = true; }
            float vx = (x - lastX) / dt;
            lastX = x;

            float vf = vx * Facing();                       // velocidade "para frente" (negativa = indo de costas)
            if (demoLoop && Mathf.Abs(demoFly) > 0.001f) vf = demoFly * flySpeed;
            vf = Mathf.Clamp(vf, -3f * flySpeed, 3f * flySpeed);

            float target = Mathf.Abs(vf) > flyThreshold ? Mathf.Clamp(vf / Mathf.Max(0.1f, flySpeed), -1f, 1f) : 0f;
            flyV = Mathf.MoveTowards(flyV, target, dt * 4f);
        }

        /// <summary>+1 se a Queen Bee está virada para a direita no mundo, -1 para a esquerda.</summary>
        float Facing()
        {
            float artDir = artFacesLeft ? -1f : 1f;
            return transform.lossyScale.x < 0f ? -artDir : artDir;
        }

        void UpdateFacing()
        {
            if (!autoFace || current == QBAnim.Die) return;
            if (faceTarget == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p == null) return;
                faceTarget = p.transform;
            }
            FaceTowards(faceTarget.position);
        }

        // ---------------------------------------------------------------- aplicar nos Transforms
        void ApplyPose(QBPose p)
        {
            QBJoints j = QBSolver.Solve(restData, p);

            rig.localPosition = new Vector3(j.rigX, j.rigY, 0f);
            rig.localRotation = Quaternion.Euler(0f, 0f, j.rigRot);
            rig.localScale = new Vector3(j.rigSX, j.rigSY, 1f);

            hips.localPosition = new Vector3(j.hipsX, j.hipsY, 0f);
            torso.localRotation = Quaternion.Euler(0f, 0f, j.torso);
            head.localRotation = Quaternion.Euler(0f, 0f, j.head);
            hair.localRotation = Quaternion.Euler(0f, 0f, j.hair);
            antennaL.localRotation = Quaternion.Euler(0f, 0f, j.antL);
            antennaR.localRotation = Quaternion.Euler(0f, 0f, j.antR);

            armLUpper.localRotation = Quaternion.Euler(0f, 0f, j.armLU);
            armLLower.localRotation = Quaternion.Euler(0f, 0f, j.armLL);
            armRUpper.localRotation = Quaternion.Euler(0f, 0f, j.armRU);
            armRLower.localRotation = Quaternion.Euler(0f, 0f, j.armRL);

            wingUpperL.localRotation = Quaternion.Euler(0f, 0f, j.wingUL);
            wingUpperR.localRotation = Quaternion.Euler(0f, 0f, j.wingUR);
            wingLowerL.localRotation = Quaternion.Euler(0f, 0f, j.wingLL);
            wingLowerR.localRotation = Quaternion.Euler(0f, 0f, j.wingLR);
            wingUpperL.localScale = new Vector3(j.wingSU, 1f, 1f);
            wingUpperR.localScale = new Vector3(j.wingSU, 1f, 1f);
            wingLowerL.localScale = new Vector3(j.wingSL, 1f, 1f);
            wingLowerR.localScale = new Vector3(j.wingSL, 1f, 1f);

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
            public QBAnim anim;
            public float beats;
            public int sub;
            public float fly;
            public bool hurt;
            public DemoStep(string n, QBAnim a, float b, int s, float f, bool h)
            {
                name = n; anim = a; beats = b; sub = s; fly = f; hurt = h;
            }
        }

        static readonly DemoStep[] DemoSteps =
        {
            new DemoStep("Dormant (antes da luta)", QBAnim.Dormant, 3f, 0, 0f, false),
            new DemoStep("Intro (acorda e abre as asas)", QBAnim.Intro, 8f, 0, 0f, false),
            new DemoStep("Idle (paira dançando)", QBAnim.Idle, 4f, 0, 0f, false),
            new DemoStep("Voando para frente", QBAnim.Idle, 4f, 0, 1f, false),
            new DemoStep("Voando para trás", QBAnim.Idle, 3f, 0, -1f, false),
            new DemoStep("Ferrão 1/3: aviso (sobe)", QBAnim.Sting, 2f, 0, 0f, false),
            new DemoStep("Ferrão 2/3: mergulho", QBAnim.Sting, 1f, 1, 0f, false),
            new DemoStep("Ferrão 3/3: recuperação", QBAnim.Sting, 2f, 2, 0f, false),
            new DemoStep("Enxame (invoca as abelhas)", QBAnim.Swarm, 4f, 0, 0f, false),
            new DemoStep("Rajada de vento", QBAnim.Gust, 3f, 0, 0f, false),
            new DemoStep("Orbs de mel", QBAnim.Orbs, 5f, 0, 0f, false),
            new DemoStep("Giro de diva", QBAnim.Twirl, 4f, 0, 0f, false),
            new DemoStep("Mudança de fase", QBAnim.PhaseChange, 4f, 0, 0f, false),
            new DemoStep("Levando dano", QBAnim.Idle, 3f, 0, 0f, true),
            new DemoStep("Morte", QBAnim.Die, 7f, 0, 0f, false),
        };

        string demoLabel = "";
        double demoHurtAt;

        void UpdateDemo(double beat)
        {
            if (!demoLoop) { demoFly = 0f; return; }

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
            demoFly = s.fly;
            demoLabel = (demoIndex + 1) + "/" + DemoSteps.Length + "  " + s.name;

            if (s.anim == QBAnim.Dormant) ResetToDormant();
            else Play(s.anim, s.beats, s.sub, beat);   // Idle -> GoIdle; as outras tocam e voltam sozinhas
        }

        void OnGUI()
        {
            if (!demoLoop || !ready) return;
            GUI.Label(new Rect(12f, 10f, 520f, 26f), "Demo da Queen Bee:  " + demoLabel);
        }
    }
}

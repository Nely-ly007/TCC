using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Ossos do rig da Lady in Red. A ORDEM é a mesma de MTBossRigLayout.Bones (pai sempre antes do filho).
    /// </summary>
    public enum MTBone
    {
        Rig, Hips, Cape1, Cape2, Cape3, Skirt, ThighL, CalfL, ThighR, CalfR,
        Torso, Head, HairLow, ArmL_Upper, ArmL_Fore, ArmL_Hand, ArmR_Upper, ArmR_Fore, ArmR_Hand,
        Count
    }

    /// <summary>
    /// Uma pose = por osso: rotação (graus, anti-horário positivo), deslocamento x/y (unidades, no quadro do pai)
    /// e escala x/y. Tudo em arrays fixos (sem alocação por frame). Os valores são DELTAS sobre a posição de repouso
    /// (que é a arte montada), então "tudo zero / escala 1" = o desenho original.
    /// </summary>
    public sealed class MTBossRigPose
    {
        public const int Stride = 5; // rot, x, y, sx, sy
        public readonly float[] v = new float[(int)MTBone.Count * Stride];

        public MTBossRigPose() { Identity(); }

        public void Identity()
        {
            for (int i = 0; i < (int)MTBone.Count; i++)
            {
                int o = i * Stride;
                v[o] = 0f; v[o + 1] = 0f; v[o + 2] = 0f; v[o + 3] = 1f; v[o + 4] = 1f;
            }
        }

        public void CopyFrom(MTBossRigPose other) { System.Array.Copy(other.v, v, v.Length); }

        public static void Lerp(MTBossRigPose result, MTBossRigPose a, MTBossRigPose b, float t)
        {
            for (int i = 0; i < result.v.Length; i++) result.v[i] = a.v[i] + (b.v[i] - a.v[i]) * t;
        }

        public float Rot(MTBone b) { return v[(int)b * Stride]; }
        public void SetRot(MTBone b, float deg) { v[(int)b * Stride] = deg; }
        public void AddRot(MTBone b, float deg) { v[(int)b * Stride] += deg; }
        public void AddPos(MTBone b, float x, float y) { int o = (int)b * Stride; v[o + 1] += x; v[o + 2] += y; }
        public void MulScale(MTBone b, float sx, float sy) { int o = (int)b * Stride; v[o + 3] *= sx; v[o + 4] *= sy; }
    }

    /// <summary>
    /// Poses e números de TODAS as animações da Lady in Red (nenhum número de animação fica fora deste arquivo).
    ///
    /// Convenções:
    ///  - O boss olha para a ESQUERDA (-x local). O MTBossController espelha a raiz; aqui sempre se anima no espaço local.
    ///  - "Braço L" = braço da frente (lado esquerdo da imagem, segura a rosa). "Braço R" = braço de trás.
    ///  - Braços são escritos com ângulos ABSOLUTOS no quadro do tronco: 0 = direita, 90 = cima, 180 = esquerda, 270 = baixo
    ///    (ombro -> cotovelo, cotovelo -> pulso, eixo da mão). Internamente viram deltas sobre o desenho de repouso.
    ///  - Tempo em BATIDAS (64 BPM, 1 batida = 0,9375 s). Os ciclos contínuos usam a posição global da batida,
    ///    então o balanço trava no ritmo; os gestos usam o tempo desde o início do estado (Attack começa na batida).
    ///  - Rotação positiva = anti-horário = inclinar o corpo PARA A FRENTE (para a esquerda), cauda/cabelo seguem para trás (+x).
    /// </summary>
    public static class MTBossRigMotion
    {
        // ------------------------------------------------------------------ durações (batidas)
        public const float IntroBeats = 8f;
        public const float TelegraphBeats = 1f;
        public const float TransformBeats = 4f;
        public const float DieBeats = 4f;
        public const float HurtSeconds = 0.42f;
        public const float HurtFlashSeconds = 0.14f;
        public const float HurtMinInterval = 0.2f;

        /// <summary>Duração do gesto de cada ataque (batidas). O controller interrompe antes se abrir a janela vulnerável.</summary>
        public static float AttackBeats(int id)
        {
            switch (id)
            {
                case 0: return 4f;
                case 1: return 6.2f;
                case 2: return 2.6f;
                case 3: return 4.4f;
                case 4: return 6.2f;
                default: return 2.6f;
            }
        }

        // ------------------------------------------------------------------ direções de repouso (vêm do layout)
        static float Dir(MTBone child)
        {
            MTBossRigLayout.Bone b = MTBossRigLayout.Bones[(int)child];
            return Mathf.Atan2(b.y, b.x) * Mathf.Rad2Deg;
        }
        static readonly float U0L = Dir(MTBone.ArmL_Fore);   // ombro -> cotovelo (esquerdo)
        static readonly float F0L = Dir(MTBone.ArmL_Hand);   // cotovelo -> pulso
        static readonly float H0L = 77f;                      // eixo da mão no desenho (dedos/rosa para cima)
        static readonly float U0R = Dir(MTBone.ArmR_Fore);
        static readonly float F0R = Dir(MTBone.ArmR_Hand);
        static readonly float H0R = 156f;                     // dedos apontam para cima-esquerda

        // ------------------------------------------------------------------ chave de pose
        /// <summary>Quadro-chave: tempo (batidas), curva de entrada e os valores do corpo.</summary>
        public struct Key
        {
            public float t;
            public int ease;                         // 0 suave, 1 saída rápida, 2 entrada, 3 linear, 4 com overshoot (golpe)
            public float lu, lf, lh, ru, rf, rh;     // braços: delta sobre o repouso (graus)
            public float torso, head, hips, hipsX, hipsY;
            public float rigX, rigY, rigRot, rigSx;
            public float thL, clL, thR, clR;         // pernas (delta graus)
            public float hair, cape, skirt;          // viés dos secundários (graus)
            public float idle;                       // peso do balanço de repouso somado por cima (0..1)

            public static Key At(float t)
            {
                Key k = new Key();
                k.t = t; k.rigSx = 1f; k.idle = 1f;
                return k;
            }
            public Key Ease(int e) { Key k = this; k.ease = e; return k; }
            public Key L(float u, float f, float h)
            {
                Key k = this;
                k.lu = Mathf.DeltaAngle(U0L, u);
                k.lf = Mathf.DeltaAngle(F0L - U0L, f - u);
                k.lh = Mathf.DeltaAngle(H0L - F0L, h - f);
                return k;
            }
            public Key R(float u, float f, float h)
            {
                Key k = this;
                k.ru = Mathf.DeltaAngle(U0R, u);
                k.rf = Mathf.DeltaAngle(F0R - U0R, f - u);
                k.rh = Mathf.DeltaAngle(H0R - F0R, h - f);
                return k;
            }
            public Key Body(float torso, float head, float hips, float hipsY)
            {
                Key k = this; k.torso = torso; k.head = head; k.hips = hips; k.hipsY = hipsY; return k;
            }
            public Key HipsX(float x) { Key k = this; k.hipsX = x; return k; }
            public Key Legs(float thL, float clL, float thR, float clR)
            {
                Key k = this; k.thL = thL; k.clL = clL; k.thR = thR; k.clR = clR; return k;
            }
            public Key Root(float x, float y, float rot, float sx)
            {
                Key k = this; k.rigX = x; k.rigY = y; k.rigRot = rot; k.rigSx = sx; return k;
            }
            public Key Sec(float hair, float cape, float skirt)
            {
                Key k = this; k.hair = hair; k.cape = cape; k.skirt = skirt; return k;
            }
            public Key Idle(float w) { Key k = this; k.idle = w; return k; }
        }

        static float EaseF(int e, float u)
        {
            u = Mathf.Clamp01(u);
            switch (e)
            {
                case 1: { float q = 1f - u; return 1f - q * q * q; }
                case 2: return u * u * u;
                case 3: return u;
                case 4: { float q = u - 1f; return 1f + 2.70158f * q * q * q + 1.70158f * q * q; }
                default: return u * u * (3f - 2f * u);
            }
        }

        static Key Mix(Key a, Key b, float u)
        {
            Key k = new Key();
            k.t = a.t + (b.t - a.t) * u;
            k.lu = Mathf.LerpUnclamped(a.lu, b.lu, u); k.lf = Mathf.LerpUnclamped(a.lf, b.lf, u); k.lh = Mathf.LerpUnclamped(a.lh, b.lh, u);
            k.ru = Mathf.LerpUnclamped(a.ru, b.ru, u); k.rf = Mathf.LerpUnclamped(a.rf, b.rf, u); k.rh = Mathf.LerpUnclamped(a.rh, b.rh, u);
            k.torso = Mathf.LerpUnclamped(a.torso, b.torso, u); k.head = Mathf.LerpUnclamped(a.head, b.head, u);
            k.hips = Mathf.LerpUnclamped(a.hips, b.hips, u); k.hipsX = Mathf.LerpUnclamped(a.hipsX, b.hipsX, u); k.hipsY = Mathf.LerpUnclamped(a.hipsY, b.hipsY, u);
            k.rigX = Mathf.LerpUnclamped(a.rigX, b.rigX, u); k.rigY = Mathf.LerpUnclamped(a.rigY, b.rigY, u);
            k.rigRot = Mathf.LerpUnclamped(a.rigRot, b.rigRot, u); k.rigSx = Mathf.LerpUnclamped(a.rigSx, b.rigSx, u);
            k.thL = Mathf.LerpUnclamped(a.thL, b.thL, u); k.clL = Mathf.LerpUnclamped(a.clL, b.clL, u);
            k.thR = Mathf.LerpUnclamped(a.thR, b.thR, u); k.clR = Mathf.LerpUnclamped(a.clR, b.clR, u);
            k.hair = Mathf.LerpUnclamped(a.hair, b.hair, u); k.cape = Mathf.LerpUnclamped(a.cape, b.cape, u); k.skirt = Mathf.LerpUnclamped(a.skirt, b.skirt, u);
            k.idle = Mathf.LerpUnclamped(a.idle, b.idle, u);
            return k;
        }

        /// <summary>Amostra uma sequência de quadros-chave no tempo t (a curva de cada trecho é a do quadro de chegada).</summary>
        public static Key Sample(Key[] ks, float t)
        {
            int n = ks.Length;
            if (t <= ks[0].t) return ks[0];
            if (t >= ks[n - 1].t) return ks[n - 1];
            int i = 1;
            while (i < n - 1 && t > ks[i].t) i++;
            Key a = ks[i - 1];
            Key b = ks[i];
            float u = (t - a.t) / Mathf.Max(0.0001f, b.t - a.t);
            return Mix(a, b, EaseF(b.ease, u));
        }

        static Key K(float t) { return Key.At(t); }

        // =====================================================================================
        //  QUADROS-CHAVE (todos os números de pose estão aqui)
        // =====================================================================================

        // ---- Repouso/Idle: a própria arte; o movimento vem de AddIdle.
        static readonly Key[] IdleKeys = { Key.At(0f) };

        // ---- Intro (8 batidas): queda encolhida -> abre os braços -> reverência -> sobe e olha o Player -> assenta
        static readonly Key[] IntroKeys =
        {
            K(0f).L(246,150,100).R(298,100,170).Body(8, 14, 0, 0.05f).Legs(10, -6, 6, -4).Sec(0, 6, 4).Idle(0.2f),
            K(1.4f).Ease(3).L(248,152,100).R(296,98,170).Body(8, 14, 0, 0.05f).Legs(10, -6, 6, -4).Sec(0, 6, 4).Idle(0.2f),
            K(2.4f).Ease(4).L(186,180,172).R(358,4,12).Body(-7, -9, 0, 0.14f).Legs(-3, -4, 3, 2).Sec(0, -3, 2).Idle(0.5f),
            K(3.5f).Ease(0).L(188,182,174).R(356,6,14).Body(-5, -6, 0, 0.1f).Legs(-2, -2, 2, 2).Idle(0.7f),
            K(4.4f).Ease(0).L(262,236,214).R(338,24,20).Body(17, 13, 2, -0.22f).Legs(14, -26, 10, -22).Sec(0, 8, 4).Idle(0.15f),
            K(5.3f).Ease(3).L(260,234,212).R(340,26,22).Body(17, 13, 2, -0.22f).Legs(14, -26, 10, -22).Idle(0.15f),
            K(6.1f).Ease(0).L(168,112,84).R(340,60,150).Body(-3, -8, -1, 0.04f).Legs(-2, -3, 2, 3).Sec(0, -2, 0).Idle(0.5f),
            K(7.0f).Ease(0).L(168,112,86).R(334,62,150).Body(-2, -4, 0, 0.02f).Idle(0.8f),
            K(8.0f).Ease(0).Idle(1f),
        };

        // ---- Telegraph: pose de "carregar" (chega em 0,85 batida) por ataque
        static Key[] Wind(Key target)
        {
            target.t = 0.85f; target.ease = 1;
            return new Key[] { Key.At(0f), target };
        }
        static readonly Key[][] TelegraphKeys =
        {
            Wind(K(0).L(290,326,332).R(352,20,10).Body(9, 6, 3, -0.1f).Legs(6, -4, -4, 4).Sec(0, 6, 3).Idle(0.3f)),      // 0 patins: braço atrás, varrida baixa
            Wind(K(0).L(150,124,108).R(40,62,82).Body(-5, -5, 0, 0.06f).Legs(-3, -2, 3, 2).Sec(0, -3, 0).Idle(0.3f)),    // 1 holofotes: braços sobem
            Wind(K(0).L(236,136,120).R(300,70,120).Body(7, 5, 0, -0.06f).Legs(4, -4, -2, 4).Sec(0, 3, 2).Idle(0.3f)),    // 2 enxame: encolhe junto ao peito
            Wind(K(0).L(205,96,84).R(340,84,150).Body(-2, -3, 0, 0.0f).Legs(0, 0, 0, 0).Sec(0, 0, 0).Idle(0.3f)),        // 3 cortina: cotovelos abertos
            Wind(K(0).L(126,106,100).R(54,74,90).Body(-9, -7, 0, 0.12f).Legs(-4, -6, 4, 6).Sec(0, -6, 0).Idle(0.3f)),    // 4 mãos: tudo para o alto
            Wind(K(0).L(258,150,116).R(4,352,20).Body(4, 3, 0, -0.04f).Legs(2, -2, -2, 2).Sec(0, 4, 2).Idle(0.3f)),      // 5 máscaras: rosa junto ao queixo
        };

        // ---- Ataques (tempo desde o trigger Attack, que chega NA batida)
        // 0 patins: varrida baixa a cada batida (laço de 1 batida)
        static readonly Key[] Atk0Loop =
        {
            K(0f).L(290,326,332).R(352,20,10).Body(9, 6, 3, -0.1f).Legs(6, -4, -4, 4).Sec(0, 6, 3).Idle(0.3f),
            K(0.13f).Ease(4).L(196,200,206).R(22,48,40).Body(16, 9, -3, -0.14f).Legs(12, -8, -10, 8).Sec(0, 10, 5).Idle(0.2f),
            K(0.5f).Ease(0).L(204,208,214).R(26,52,50).Body(13, 8, -2, -0.1f).Legs(8, -6, -6, 6).Sec(0, 6, 3).Idle(0.3f),
            K(1f).Ease(0).L(290,326,332).R(352,20,10).Body(9, 6, 3, -0.1f).Legs(6, -4, -4, 4).Sec(0, 6, 3).Idle(0.3f),
        };
        // 1 holofotes: braços e dedos para o teto, pulso a cada batida
        static readonly Key[] Atk1Keys =
        {
            K(0f).L(150,124,108).R(40,62,82).Body(-5, -5, 0, 0.06f).Legs(-3, -2, 3, 2).Sec(0, -3, 0).Idle(0.3f),
            K(0.28f).Ease(4).L(112,98,92).R(68,82,92).Body(-8, -10, 0, 0.14f).Legs(-5, -3, 5, 3).Sec(0, -8, -2).Idle(0.25f),
            K(5.6f).Ease(3).L(110,97,92).R(70,83,92).Body(-8, -10, 0, 0.14f).Legs(-5, -3, 5, 3).Sec(0, -8, -2).Idle(0.25f),
            K(6.2f).Ease(0).L(200,140,100).R(310,60,150).Body(0, 0, 0, 0.02f).Idle(0.8f),
        };
        // 2 enxame: mãos juntas à frente e abrem em leque
        static readonly Key[] Atk2Keys =
        {
            K(0f).L(236,136,120).R(300,70,120).Body(7, 5, 0, -0.06f).Legs(4, -4, -2, 4).Sec(0, 3, 2).Idle(0.3f),
            K(0.12f).Ease(4).L(194,190,186).R(214,204,198).Body(10, 6, -1, -0.04f).Legs(8, -4, -6, 6).Sec(0, 8, 4).Idle(0.2f),
            K(0.6f).Ease(1).L(148,134,124).R(252,264,272).Body(4, 2, 0, 0.0f).Legs(3, -2, -3, 2).Sec(0, 4, 2).Idle(0.2f),
            K(1.7f).Ease(3).L(146,132,122).R(254,266,274).Body(4, 2, 0, 0.0f).Legs(3, -2, -3, 2).Idle(0.25f),
            K(2.6f).Ease(0).L(206,150,120).R(304,60,150).Body(0, 0, 0, 0.0f).Idle(0.8f),
        };
        // 3 cortina: braços bem abertos, depois descem juntos (queda da cortina na batida 2)
        static readonly Key[] Atk3Keys =
        {
            K(0f).L(205,96,84).R(340,84,150).Body(-2, -3, 0, 0.0f).Idle(0.3f),
            K(0.45f).Ease(1).L(188,182,174).R(358,2,12).Body(-7, -7, 0, 0.14f).Legs(-3, -3, 3, 3).Sec(0, -5, 2).Idle(0.3f),
            K(1.9f).Ease(3).L(186,180,172).R(0,4,14).Body(-8, -8, 0, 0.16f).Legs(-3, -3, 3, 3).Sec(0, -5, 2).Idle(0.3f),
            K(2.2f).Ease(4).L(262,266,268).R(278,274,272).Body(15, 13, -2, -0.2f).Legs(10, -14, 8, -12).Sec(0, 12, 6).Idle(0.2f),
            K(3.3f).Ease(3).L(258,262,264).R(282,278,274).Body(12, 10, -1, -0.16f).Legs(8, -10, 6, -8).Sec(0, 8, 4).Idle(0.3f),
            K(4.4f).Ease(0).L(232,112,86).R(306,70,150).Body(0, 0, 0, 0.0f).Idle(0.8f),
        };
        // 4 mãos: bate as duas mãos para baixo NA batida (laço de 1 batida)
        static readonly Key[] Atk4Loop =
        {
            K(0f).L(126,106,100).R(54,74,90).Body(-9, -7, 0, 0.12f).Legs(-4, -6, 4, 6).Sec(0, -6, 0).Idle(0.2f),
            K(0.14f).Ease(4).L(262,258,262).R(280,284,280).Body(15, 13, -2, -0.2f).Legs(10, -14, 8, -12).Sec(0, 12, 6).Idle(0.1f),
            K(0.45f).Ease(0).L(258,254,258).R(284,288,284).Body(12, 10, -1, -0.16f).Legs(8, -10, 6, -8).Sec(0, 8, 4).Idle(0.15f),
            K(1f).Ease(0).L(126,106,100).R(54,74,90).Body(-9, -7, 0, 0.12f).Legs(-4, -6, 4, 6).Sec(0, -6, 0).Idle(0.2f),
        };
        static readonly Key[] Atk4End =
        {
            K(0f).L(258,254,258).R(284,288,284).Body(12, 10, -1, -0.16f).Idle(0.2f),
            K(1f).Ease(0).Idle(0.8f),
        };
        // 5 máscaras: braço da frente estala/arremessa com a rosa na mão
        static readonly Key[] Atk5Keys =
        {
            K(0f).L(258,150,116).R(4,352,20).Body(4, 3, 0, -0.04f).Legs(2, -2, -2, 2).Sec(0, 4, 2).Idle(0.3f),
            K(0.12f).Ease(4).L(176,172,158).R(12,356,22).Body(9, 6, -1, -0.02f).Legs(6, -4, -4, 4).Sec(0, 9, 4).Idle(0.2f),
            K(0.55f).Ease(1).L(180,176,186).R(14,358,26).Body(7, 4, 0, 0.0f).Legs(4, -3, -3, 3).Idle(0.3f),
            K(1.2f).Ease(0).L(182,180,176).R(10,354,20).Body(5, 3, 0, 0.02f).Idle(0.35f),
            K(2.6f).Ease(0).L(216,140,110).R(330,40,120).Body(0, 0, 0, 0.0f).Idle(0.8f),
        };

        // ---- Vulnerável: baixa, ofegante, mão no peito, cabeça inclinada
        static readonly Key[] VulnKeys =
        {
            K(0f).L(240,126,112).R(292,304,330).Body(6, 10, 1, -0.15f).Legs(8, -14, -8, 16).Sec(0, 5, 3).Idle(0.35f),
        };

        // ---- Transformação (4 batidas): junta energia, sobe, rodopia, pousa em pose vitoriosa
        static readonly Key[] TransformKeys =
        {
            K(0f).Idle(1f),
            K(0.5f).Ease(2).L(250,142,122).R(292,62,150).Body(11, 9, 0, -0.26f).Legs(10, -20, -10, 20).Sec(0, 10, 6).Idle(0.1f),
            K(1.1f).Ease(4).L(186,180,172).R(358,2,12).Body(-9, -15, 0, 0.16f).Legs(-4, -4, 4, 4).Root(0, 0.5f, 0, 1).Sec(0, -10, -4).Idle(0.1f),
            K(1.6f).Ease(0).L(122,102,96).R(60,80,94).Body(-5, -6, 0, 0.1f).Legs(-5, -3, 5, 3).Root(0, 0.62f, 0, 1).Sec(0, -6, -3).Idle(0.1f),
            K(2.7f).Ease(0).L(122,102,96).R(60,80,94).Body(-5, -6, 0, 0.1f).Legs(-5, -3, 5, 3).Root(0, 0.62f, 0, 1).Sec(0, -6, -3).Idle(0.1f),
            K(3.15f).Ease(2).L(156,122,100).R(36,66,96).Body(-7, -9, 0, -0.12f).Legs(6, -8, -6, 8).Root(0, 0.05f, 0, 1).Sec(0, 8, 4).Idle(0.2f),
            K(3.6f).Ease(1).L(160,124,100).R(34,66,96).Body(-6, -7, 0, 0.04f).Legs(-1, -2, 1, 2).Root(0, 0, 0, 1).Idle(0.4f),
            K(4.0f).Ease(0).Idle(0.9f),
        };

        // ---- Morte (4 batidas): cambaleia, braço ao alto, ajoelha, cai de costas (a dissolução é feita no rig)
        static readonly Key[] DieKeys =
        {
            K(0f).Idle(1f),
            K(0.25f).Ease(1).L(152,122,110).R(40,60,100).Body(-14, -22, -5, 0.0f).Root(0.2f, 0, 0, 1).Legs(-6, -4, 6, 4).Sec(0, -10, -4).Idle(0.1f),
            K(1.0f).Ease(0).L(238,128,110).R(78,70,96).Body(7, 15, 2, -0.2f).Root(0.06f, 0, 0, 1).Legs(-6, 8, 4, 10).Sec(0, 6, 4).Idle(0.1f),
            K(1.6f).Ease(0).L(236,126,108).R(82,72,96).Body(12, 21, 2, -0.5f).Root(0.04f, 0, 0, 1).Legs(-42, 78, -28, 58).Sec(0, 8, 6).Idle(0f),
            K(2.15f).Ease(2).L(190,170,150).R(60,50,60).Body(-20, -10, -3, -0.5f).Root(0.12f, -0.05f, -10, 1).Legs(-30, 60, -18, 44).Sec(0, -4, -2).Idle(0f),
            K(3.1f).Ease(2).L(300,285,280).R(238,244,244).Body(-6, -4, 0, -0.5f).Root(0.4f, 1.0f, -90, 1).Legs(-4, 14, 6, 6).Sec(0, 0, 0).Idle(0f),
            K(3.4f).Ease(1).L(302,287,282).R(236,242,242).Body(-6, -4, 0, -0.5f).Root(0.4f, 1.07f, -86, 1).Legs(-4, 14, 6, 6).Idle(0f),
            K(4.0f).Ease(0).L(301,286,281).R(237,243,243).Body(-6, -4, 0, -0.5f).Root(0.4f, 1.03f, -89, 1).Legs(-4, 14, 6, 6).Idle(0f),
        };

        // =====================================================================================
        //  AVALIAÇÃO
        // =====================================================================================

        public static float Osc(double beat, float periodBeats, float phase)
        {
            double ph = beat / periodBeats + phase;
            ph -= System.Math.Floor(ph);
            return Mathf.Sin((float)ph * 2f * Mathf.PI);
        }

        /// <summary>1 exatamente na batida, decai rápido (acento rítmico).</summary>
        public static float Pulse(double beat)
        {
            double f = beat - System.Math.Floor(beat);
            return Mathf.Exp(-6f * (float)f);
        }

        static void ApplyKey(MTBossRigPose p, ref Key k)
        {
            p.SetRot(MTBone.ArmL_Upper, k.lu); p.SetRot(MTBone.ArmL_Fore, k.lf); p.SetRot(MTBone.ArmL_Hand, k.lh);
            p.SetRot(MTBone.ArmR_Upper, k.ru); p.SetRot(MTBone.ArmR_Fore, k.rf); p.SetRot(MTBone.ArmR_Hand, k.rh);
            p.SetRot(MTBone.Torso, k.torso);
            p.SetRot(MTBone.Head, k.head);
            p.SetRot(MTBone.Hips, k.hips);
            p.AddPos(MTBone.Hips, k.hipsX, k.hipsY);
            p.AddPos(MTBone.Rig, k.rigX, k.rigY);
            p.SetRot(MTBone.Rig, k.rigRot);
            p.MulScale(MTBone.Rig, k.rigSx, 1f);
            p.SetRot(MTBone.ThighL, k.thL); p.SetRot(MTBone.CalfL, k.clL);
            p.SetRot(MTBone.ThighR, k.thR); p.SetRot(MTBone.CalfR, k.clR);
            p.SetRot(MTBone.HairLow, k.hair);
            p.SetRot(MTBone.Cape1, k.cape * 0.5f); p.SetRot(MTBone.Cape2, k.cape * 0.8f); p.SetRot(MTBone.Cape3, k.cape);
            p.SetRot(MTBone.Skirt, k.skirt);
        }

        /// <summary>Balanço contínuo travado na batida (flutuar 1 ciclo a cada 2 batidas, respirar/balançar 1 ciclo por compasso).</summary>
        public static void AddIdle(MTBossRigPose p, double beat, float w)
        {
            if (w <= 0f) return;
            float s2 = Osc(beat, 2f, 0f);
            float s4 = Osc(beat, 4f, 0f);
            float pulse = Pulse(beat);
            float breath = Osc(beat, 4f, -0.25f);

            p.AddPos(MTBone.Hips, 0f, w * 0.075f * s2);
            p.AddRot(MTBone.Hips, w * 1.3f * s4);
            p.AddRot(MTBone.Torso, w * (-1.0f * s4 + 0.8f * pulse));
            p.MulScale(MTBone.Torso, 1f, 1f + w * (0.011f * breath + 0.006f * pulse));
            p.AddRot(MTBone.Head, w * (2.6f * Osc(beat, 4f, -0.14f) + 1.6f * pulse));
            p.AddRot(MTBone.HairLow, w * (2.6f * Osc(beat, 4f, -0.1f) - 1.2f * pulse));

            p.AddRot(MTBone.ArmL_Upper, w * 3.0f * Osc(beat, 4f, 0.05f));
            p.AddRot(MTBone.ArmL_Fore, w * 4.5f * Osc(beat, 4f, 0.22f));
            p.AddRot(MTBone.ArmL_Hand, w * 7.0f * Osc(beat, 2f, 0.4f));
            p.AddRot(MTBone.ArmR_Upper, w * -3.5f * Osc(beat, 4f, 0.3f));
            p.AddRot(MTBone.ArmR_Fore, w * -4.5f * Osc(beat, 4f, 0.5f));
            p.AddRot(MTBone.ArmR_Hand, w * 8.0f * Osc(beat, 2f, 0.1f));

            p.AddRot(MTBone.ThighL, w * 3.5f * Osc(beat, 2f, 0.05f));
            p.AddRot(MTBone.CalfL, w * 6.0f * Osc(beat, 2f, -0.1f));
            p.AddRot(MTBone.ThighR, w * -3.5f * Osc(beat, 2f, 0.05f));
            p.AddRot(MTBone.CalfR, w * -6.0f * Osc(beat, 2f, -0.1f));

            p.AddRot(MTBone.Cape1, w * 2.0f * Osc(beat, 4f, 0f));
            p.AddRot(MTBone.Cape2, w * 3.0f * Osc(beat, 4f, -0.15f));
            p.AddRot(MTBone.Cape3, w * 4.0f * Osc(beat, 4f, -0.3f));
            p.AddRot(MTBone.Skirt, w * 1.6f * Osc(beat, 4f, 0.5f));
            p.MulScale(MTBone.Skirt, 1f + w * (0.012f * s2 + 0.02f * pulse), 1f);
        }

        public static void Idle(MTBossRigPose p, double beat)
        {
            p.Identity();
            Key k = Sample(IdleKeys, 0f);
            ApplyKey(p, ref k);
            AddIdle(p, beat, 1f);
        }

        public static void Intro(MTBossRigPose p, double beat, float tb)
        {
            p.Identity();
            Key k = Sample(IntroKeys, tb);
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);
            // queda: braços e cabeça tremem com o vento; reverência pulsa
            if (tb < 2.4f)
            {
                float f = Mathf.Clamp01(1f - tb / 2.4f);
                p.AddRot(MTBone.Cape2, 5f * f * Osc(beat, 0.5f, 0f));
                p.AddRot(MTBone.Cape3, 8f * f * Osc(beat, 0.5f, 0.2f));
                p.AddRot(MTBone.HairLow, 6f * f * Osc(beat, 0.5f, 0.1f));
            }
        }

        public static void Telegraph(MTBossRigPose p, double beat, float tb, int atk)
        {
            p.Identity();
            Key k = Sample(TelegraphKeys[Mathf.Clamp(atk, 0, 5)], tb);
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);
            float trem = Mathf.Clamp01(tb / 0.85f) * 1.6f;
            p.AddRot(MTBone.ArmL_Upper, trem * Osc(beat, 0.125f, 0f));
            p.AddRot(MTBone.ArmR_Upper, -trem * Osc(beat, 0.125f, 0.3f));
            p.AddRot(MTBone.Torso, trem * 0.5f * Osc(beat, 0.125f, 0.6f));
        }

        public static void Attack(MTBossRigPose p, double beat, float tb, int atk)
        {
            p.Identity();
            Key k;
            float pulse = Pulse(beat);
            switch (atk)
            {
                case 0: k = Sample(Atk0Loop, Mathf.Repeat(tb, 1f)); break;
                case 1: k = Sample(Atk1Keys, tb); break;
                case 2: k = Sample(Atk2Keys, tb); break;
                case 3: k = Sample(Atk3Keys, tb); break;
                case 4:
                    k = tb < AttackBeats(4) - 1f ? Sample(Atk4Loop, Mathf.Repeat(tb, 1f)) : Sample(Atk4End, tb - (AttackBeats(4) - 1f));
                    break;
                default: k = Sample(Atk5Keys, tb); break;
            }
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);

            // extras por ataque
            if (atk == 1 && tb > 0.28f)
            {   // dedos esticam para o teto a cada batida
                p.AddRot(MTBone.ArmL_Hand, 5f * pulse); p.AddRot(MTBone.ArmR_Hand, -5f * pulse);
                p.AddPos(MTBone.Hips, 0f, 0.03f * pulse);
                p.AddRot(MTBone.ArmL_Upper, 2.5f * Osc(beat, 0.25f, 0f)); p.AddRot(MTBone.ArmR_Upper, -2.5f * Osc(beat, 0.25f, 0.5f));
            }
            if (atk == 2 && tb > 0.5f)
            {   // leque pulsa abrindo mais
                p.AddRot(MTBone.ArmL_Upper, -4f * pulse); p.AddRot(MTBone.ArmR_Upper, 4f * pulse);
            }
            if (atk == 3 && tb > 0.45f && tb < 2.1f)
            {   // cortina: tremor de tensão crescente
                float f = Mathf.Clamp01((tb - 0.45f) / 1.5f) * 2.2f;
                p.AddRot(MTBone.ArmL_Fore, f * Osc(beat, 0.2f, 0f)); p.AddRot(MTBone.ArmR_Fore, -f * Osc(beat, 0.2f, 0.4f));
            }
            if (atk == 5 && tb > 0.9f && tb < 1.4f)
            {   // segundo estalo do pulso (a rosa balança)
                p.AddRot(MTBone.ArmL_Hand, 18f * Mathf.Sin((tb - 0.9f) * Mathf.PI * 4f) * (1.4f - tb));
            }
        }

        public static void Vulnerable(MTBossRigPose p, double beat, float tb)
        {
            p.Identity();
            Key k = Sample(VulnKeys, 0f);
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);
            // ofegante: 1 respiração por batida (peito e ombros sobem e descem), cabeça pesada
            float b = Osc(beat, 1f, -0.25f);
            float slow = Osc(beat, 4f, 0f);
            p.MulScale(MTBone.Torso, 1f + 0.012f * b, 1f + 0.03f * b);
            p.AddRot(MTBone.Torso, 1.6f * b);
            p.AddRot(MTBone.ArmL_Upper, 3.0f * b); p.AddRot(MTBone.ArmR_Upper, -3.0f * b);
            p.AddPos(MTBone.ArmL_Upper, 0f, 0.012f * b); p.AddPos(MTBone.ArmR_Upper, 0f, 0.012f * b);
            p.AddRot(MTBone.Head, 2.0f * Osc(beat, 1f, -0.4f) + 1.5f * slow);
            p.AddPos(MTBone.Hips, 0f, -0.012f * b);
            p.AddRot(MTBone.ArmL_Hand, 5f * Osc(beat, 1f, 0.1f));
        }

        /// <summary>Pose da transformação. spinAngle (graus) é devolvido para o rig usar no brilho/efeitos.</summary>
        public static void Transform(MTBossRigPose p, double beat, float tb)
        {
            p.Identity();
            Key k = Sample(TransformKeys, tb);
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);
            // rodopio: 2 voltas entre as batidas 1 e 3 (escala X do Rig = cosseno do ângulo, como uma pirueta de papel)
            if (tb > 1.0f && tb < 3.0f)
            {
                float u = (tb - 1.0f) / 2f;
                float e = u * u * (3f - 2f * u);
                float phi = 4f * Mathf.PI * e;
                float c = Mathf.Cos(phi);
                float sgn = c < 0f ? -1f : 1f;
                p.v[(int)MTBone.Rig * MTBossRigPose.Stride + 3] = sgn * Mathf.Max(0.05f, Mathf.Abs(c));
                float wob = Mathf.Sin(phi) * 0.5f;                    // cauda/saia abrem no giro
                p.AddRot(MTBone.Cape3, 10f * wob); p.AddRot(MTBone.Cape2, 6f * wob);
                p.MulScale(MTBone.Skirt, 1.1f, 0.96f);
            }
        }

        public static void Die(MTBossRigPose p, double beat, float tb)
        {
            p.Identity();
            Key k = Sample(DieKeys, tb);
            ApplyKey(p, ref k);
            AddIdle(p, beat, k.idle);
            if (tb < 1.6f)
            {   // cambaleio
                float f = Mathf.Clamp01(1f - tb / 1.6f);
                p.AddRot(MTBone.Torso, 5f * f * Osc(beat, 0.5f, 0f));
                p.AddRot(MTBone.Head, 7f * f * Osc(beat, 0.5f, 0.2f));
                p.AddPos(MTBone.Rig, 0.05f * f * Osc(beat, 0.5f, 0.1f), 0f);
            }
        }

        /// <summary>
        /// Recuo do Hurt somado por cima de qualquer pose. r = 1 no impacto e decai até 0; sacudida rápida em x.
        /// </summary>
        public static void AddHurt(MTBossRigPose p, float r, float seconds)
        {
            if (r <= 0.001f) return;
            float shake = Mathf.Sin(seconds * 70f) * r;
            p.AddPos(MTBone.Rig, 0.13f * r + 0.025f * shake, 0.02f * r);
            p.AddRot(MTBone.Hips, -4f * r);
            p.AddRot(MTBone.Torso, -9f * r);
            p.AddRot(MTBone.Head, -13f * r + 3f * shake);
            p.AddRot(MTBone.ArmL_Upper, 14f * r); p.AddRot(MTBone.ArmL_Fore, 8f * r);
            p.AddRot(MTBone.ArmR_Upper, -14f * r); p.AddRot(MTBone.ArmR_Fore, -8f * r);
            p.AddRot(MTBone.Cape1, 4f * r); p.AddRot(MTBone.Cape2, 6f * r);
            p.AddRot(MTBone.HairLow, 8f * r);
            p.MulScale(MTBone.Torso, 1f, 1f - 0.02f * r);
        }

        // =====================================================================================
        //  CORES (tinta por forma, brilho, pulso de aviso)
        // =====================================================================================

        /// <summary>Tinta multiplicativa de cada osso em cada forma (1 = vermelho original, 2 = vinho, 3 = quase preto).</summary>
        public static Color FormTint(int form, MTBone bone)
        {
            bool head = bone == MTBone.Head || bone == MTBone.HairLow;
            bool skin = bone == MTBone.ArmL_Hand || bone == MTBone.ArmR_Hand;
            switch (form)
            {
                case 2:
                    if (head) return new Color(0.96f, 0.86f, 0.80f, 1f);
                    if (skin) return new Color(0.80f, 0.72f, 0.78f, 1f);
                    return new Color(0.58f, 0.62f, 0.78f, 1f);
                case 3:
                    if (head) return new Color(0.66f, 0.52f, 0.60f, 1f);
                    if (skin) return new Color(0.46f, 0.36f, 0.42f, 1f);
                    return new Color(0.26f, 0.10f, 0.14f, 1f);
                default:
                    return Color.white;
            }
        }

        /// <summary>Peso do brilho de forma por osso (Forma 2: só luvas douradas; Forma 3: corpo todo em brasa).</summary>
        public static float FormGlowWeight(int form, MTBone bone)
        {
            switch (form)
            {
                case 2:
                    if (bone == MTBone.ArmL_Upper || bone == MTBone.ArmL_Fore || bone == MTBone.ArmL_Hand ||
                        bone == MTBone.ArmR_Upper || bone == MTBone.ArmR_Fore || bone == MTBone.ArmR_Hand) return 1f;
                    return 0f;
                case 3:
                    if (bone == MTBone.Head || bone == MTBone.HairLow) return 0.35f;
                    return 1f;
                default:
                    return 0f;
            }
        }

        public static Color FormGlowColor(int form)
        {
            return form == 3 ? new Color(1f, 0.16f, 0.04f, 1f) : new Color(1f, 0.80f, 0.22f, 1f);
        }

        /// <summary>Intensidade (0..1) do brilho da forma, pulsando na batida.</summary>
        public static float FormGlowAlpha(int form, double beat)
        {
            if (form == 2) return 0.20f + 0.20f * (0.5f + 0.5f * Osc(beat, 1f, 0f)) + 0.12f * Pulse(beat);
            if (form == 3) return 0.20f + 0.18f * (0.5f + 0.5f * Osc(beat, 2f, 0f)) + 0.22f * Pulse(beat);
            return 0f;
        }

        /// <summary>Pulso vermelho do aviso: duas pulsadas em 1 batida, cresce e segura.</summary>
        public static float TelegraphGlow(float tb)
        {
            float ramp = Mathf.Clamp01(tb / 0.25f);
            float pul = 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(tb) * 4f * Mathf.PI);
            return ramp * (0.30f + 0.38f * pul);
        }
    }
}

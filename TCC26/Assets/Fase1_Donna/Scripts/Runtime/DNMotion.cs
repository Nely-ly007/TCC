using System;

namespace PopAdventure.Fase1
{
    /// <summary>
    /// Biblioteca de movimentos da Donna: funções puras (só matemática, sem UnityEngine) que devolvem uma DNPose.
    /// Tudo no referencial das PEÇAS (olham para a DIREITA; o Visual com Scale X = -1 as mostra olhando para a ESQUERDA), relativo à pose de repouso do desenho.
    /// Tempos em BATIDAS (t = batidas desde o início da animação; a música da Fase 1 é 120 BPM), exceto Die/HurtDelta (segundos).
    /// Os números são de gosto: ajuste à vontade (amplitudes em graus / unidades).
    /// </summary>
    public static class DNMotion
    {
        /// <summary>Centro de giro do corpo (quadril no desenho), em unidades a partir dos pés. Medido do desenho: (643-604)/300, (1182-560)/300.</summary>
        public const float CenterX = 0.13f;
        public const float CenterY = 2.0733f;

        // Pose de repouso (o desenho): ângulo "para fora" medido a partir do braço pendurado, e flexão do cotovelo (0 = braço reto).
        public const float RestUL = -4.52f, RestUR = 25.62f;
        public const float RestFlexL = 11.18f, RestFlexR = 121.02f;

        /// <summary>Batidas, desde o início da etapa 1 do SkateThrow, em que os patins saem da mão (use para instanciar o projétil).</summary>
        public const float SkateReleaseBeat = 0.25f;
        /// <summary>Duração (batidas) do balanço do braço no lançamento.</summary>
        public const float SwingBeats = 0.4f;

        const float Tau = 6.2831853f;
        const float Deg2Rad = 0.01745329f;

        static float Sin(float x) { return (float)Math.Sin(x); }
        static float Cos(float x) { return (float)Math.Cos(x); }
        static float Sm(float x) { if (x <= 0f) return 0f; if (x >= 1f) return 1f; return x * x * (3f - 2f * x); }
        static float Ramp(float t, float a, float b) { return Sm((t - a) / (b - a)); }
        static float Clamp01(float x) { return x < 0f ? 0f : (x > 1f ? 1f : x); }
        static float Frac(double x) { return (float)(x - Math.Floor(x)); }
        static float Acc(float u, float power) { float k = 1f - u; if (k < 0f) k = 0f; return (float)Math.Pow(k, power); }
        static float Lf(float a, float b, float t) { return a + (b - a) * t; }
        static float Max(float a, float b) { return a > b ? a : b; }

        /// <summary>Duração padrão (em batidas) de cada animação quando o chamador não informa.</summary>
        public static float DefaultBeats(DNAnim a, int sub)
        {
            switch (a)
            {
                case DNAnim.Intro: return 8f;
                case DNAnim.Point: return 4f;
                case DNAnim.Hustle: return 4f;
                case DNAnim.Spin: return 4f;
                case DNAnim.SkateThrow: return sub == 0 ? 2f : (sub == 1 ? 1.5f : 2f);
                case DNAnim.Glide: return 3f;
                case DNAnim.PhaseChange: return 4f;
                default: return 0f;
            }
        }

        public static DNPose Evaluate(DNAnim anim, double beat, float t, float dur, int sub, float e)
        {
            switch (anim)
            {
                case DNAnim.Dormant: return Dormant(beat);
                case DNAnim.Intro: return Intro(beat, t, dur, e);
                case DNAnim.Point: return Point(beat, t, dur, e);
                case DNAnim.Hustle: return Hustle(beat, t, dur, e);
                case DNAnim.Spin: return Spin(beat, t, dur, e);
                case DNAnim.SkateThrow: return SkateThrow(beat, sub, t, dur, e);
                case DNAnim.Glide: return Glide(beat, t, dur, e);
                case DNAnim.PhaseChange: return PhaseChange(beat, t, dur, e);
                case DNAnim.Die: return Die(t);
                default: return Idle(beat, e);
            }
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Gira o corpo todo em torno do quadril e põe o quadril a (dx, dy) do lugar de repouso.</summary>
        static void Place(ref DNPose p, float deg, float dx, float dy)
        {
            float c = Cos(deg * Deg2Rad), s = Sin(deg * Deg2Rad);
            float rx = c * CenterX - s * CenterY, ry = s * CenterX + c * CenterY;
            p.rigRot = deg;
            p.rigX = CenterX - rx + dx;
            p.rigY = CenterY - ry + dy;
        }

        /// <summary>
        /// Braços, em valores ABSOLUTOS: u = quanto o ombro levanta PARA FORA a partir do braço pendurado
        /// (0 = pendurado, 90 = horizontal, 180 = para cima; o braço "de trás" (esquerda da tela) sobe para trás, o "da frente" (direita da tela) sobe para a frente);
        /// f = flexão do cotovelo (0 = braço reto; positivo dobra para fora/para cima; negativo dobra para o outro lado).
        /// Repouso (desenho): Arms(L: -4.5, 11.2  |  R: 25.6, 121).
        /// </summary>
        static void Arms(ref DNPose p, float uL, float fL, float uR, float fR)
        {
            p.armLU = uL - RestUL; p.armLL = fL - RestFlexL;
            p.armRU = uR - RestUR; p.armRL = fR - RestFlexR;
        }

        // ------------------------------------------------------------------ repouso / idle
        /// <summary>Parada no chão, cabeça baixa, braços moles, respirando devagar (antes da luta).</summary>
        public static DNPose Dormant(double beat)
        {
            DNPose p = DNPose.Rest;
            float br = Sin(Tau * Frac(beat * 0.25));
            Place(ref p, 0f, 0f, 0f);
            p.hipsY = -0.04f + 0.012f * br;
            p.torso = -8f + 1f * br;
            p.head = -22f + 2f * br;
            p.hair = 1.5f * br;
            Arms(ref p, 4f + 0.5f * br, 9f, 6f - 0.5f * br, 14f);
            p.footRY = 0f;
            return p;
        }

        /// <summary>Dança no ritmo: quadril balança, "pulso" a cada batida, braço da frente acena no tempo, afro balança.</summary>
        public static DNPose Idle(double beat, float e)
        {
            DNPose p = DNPose.Rest;
            float u = Frac(beat);
            float b2 = Frac(beat * 0.5);
            float acc = Acc(u, 3f);
            float s1 = Sin(Tau * b2);
            Place(ref p, 1.6f * s1, 0f, 0f);
            p.hipsX = 0.09f * s1;
            p.hipsY = -0.05f * e * acc;
            p.torso = -5f * s1 - 2.5f * e * acc;
            p.head = 6f * Sin(Tau * b2 + 1f) - 3f * e * acc;
            p.hair = 7f * Sin(Tau * b2 - 0.9f) + 5f * e * acc;
            // braço de trás: balança; braço da frente: mantém a mão para o alto, dando "tchauzinho" no ritmo
            Arms(ref p, -4.5f + 10f * s1 + 5f * e * acc, 11f + 10f * Sin(Tau * u + 0.5f),
                        25.6f + 8f * Sin(Tau * b2 + 0.5f), 121f + 20f * Sin(Tau * u + 1.2f));
            return p;
        }

        /// <summary>Patinação (locomoção): inclina para a frente, pernas em tesoura, braços de equilíbrio, afro para trás. v = velocidade "para frente" normalizada (-1..1).</summary>
        public static DNPose Skate(double beat, float e, float v)
        {
            DNPose p = Idle(beat, e);
            float k = Clamp01(Math.Abs(v)) * (v < 0f ? -0.6f : 1f);
            float ak = Math.Abs(k);
            float ph = Tau * Frac(beat * 0.5);
            DNPose s = DNPose.Rest;
            Place(ref s, -9f * k, 0.05f * k, 0f);
            s.hipsY = -0.07f * ak + -0.02f * Sin(Tau * Frac(beat));
            s.torso = -5f * k;
            s.head = 7f * k + 2f * Sin(ph);
            s.hair = 22f * k + 5f * Sin(ph - 0.8f);
            Arms(ref s, 40f + 8f * Sin(ph), 25f, 50f - 8f * Sin(ph), 45f);
            s.footLX = 0.20f * Sin(ph) * ak - 0.08f * k;
            s.footRX = -0.20f * Sin(ph) * ak + 0.08f * k;
            s.footLY = 0.10f * Max(0f, Cos(ph)) * ak;
            s.footRY = 0.10f * Max(0f, -Cos(ph)) * ak;
            return DNPose.Lerp(p, s, ak);
        }

        // ------------------------------------------------------------------ intro
        static DNPose SaturdayNight(double beat, float e)
        {
            DNPose p = DNPose.Rest;
            float acc = Acc(Frac(beat), 3f);
            Place(ref p, -3f, 0.05f, 0f);
            p.hipsX = -0.10f; p.hipsY = -0.05f - 0.02f * acc;
            p.torso = 4f; p.head = 14f; p.hair = 8f + 3f * acc;
            Arms(ref p, 50f, -75f, 150f, 6f);          // mão na cintura (trás) e dedo apontando para o alto (frente)
            p.footLX = -0.05f; p.footLY = 0.05f;
            return p;
        }

        public static DNPose Intro(double beat, float t, float dur, float e)
        {
            float s = t * (8f / Max(1f, dur));
            DNPose p = Dormant(beat);
            // levanta a cabeça devagar
            DNPose look = Dormant(beat);
            look.head = 2f; look.torso = 0f; look.hipsY = 0f;
            p = DNPose.Lerp(p, look, Ramp(s, 1.6f, 3.0f));
            // preparação (agacha) e estouro na batida 4
            float crouch = Ramp(s, 3.0f, 3.9f) * (1f - Ramp(s, 3.9f, 4.1f));
            DNPose c = DNPose.Rest;
            Place(ref c, 4f, -0.04f, 0f);
            c.hipsY = -0.16f; c.torso = -8f; c.head = -4f; c.hair = -8f;
            Arms(ref c, 30f, 20f, -20f, 20f);
            c.footLX = -0.05f; c.footRX = 0.05f;
            p = DNPose.Lerp(p, c, crouch);
            float pop = Ramp(s, 3.95f, 4.2f) * (1f - Ramp(s, 6.6f, 7.4f));
            p = DNPose.Lerp(p, SaturdayNight(beat, e), pop);
            float groove = Ramp(s, 6.4f, 7.6f);
            p = DNPose.Lerp(p, Idle(beat, e), groove);
            return p;
        }

        // ------------------------------------------------------------------ pose de disco (aponta para o alto e para baixo)
        static DNPose PointUp(double beat, float e)
        {
            DNPose p = DNPose.Rest;
            float acc = Acc(Frac(beat), 3f);
            Place(ref p, -2f, 0.05f, 0f);
            p.hipsX = -0.12f; p.hipsY = -0.05f - 0.02f * acc;
            p.torso = 6f - 2f * acc; p.head = 14f; p.hair = 10f + 4f * acc;
            Arms(ref p, 55f, -80f, 150f + 3f * acc, 4f);
            p.footLX = -0.08f; p.footLY = 0.05f;
            return p;
        }

        static DNPose PointDown(double beat, float e)
        {
            DNPose p = DNPose.Rest;
            float acc = Acc(Frac(beat), 3f);
            Place(ref p, 3f, -0.04f, 0f);
            p.hipsX = 0.12f; p.hipsY = -0.07f - 0.02f * acc;
            p.torso = -6f - 2f * acc; p.head = -8f; p.hair = -10f + 4f * acc;
            Arms(ref p, 150f, 4f, 40f, 6f);
            p.footRX = 0.06f; p.footLX = -0.05f;
            return p;
        }

        public static DNPose Point(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            DNPose p = Idle(beat, e);
            p = DNPose.Lerp(p, PointUp(beat, e), Ramp(s, 0f, 0.5f));
            p = DNPose.Lerp(p, PointDown(beat, e), Ramp(s, 1.9f, 2.4f));
            p = DNPose.Lerp(p, Idle(beat, e), Ramp(s, 3.4f, 3.95f));
            return p;
        }

        // ------------------------------------------------------------------ hustle
        static DNPose HustlePose(double beat, float e)
        {
            float u = Frac(beat), b2 = Frac(beat * 0.5);
            float acc = Acc(u, 2.2f);
            float s1 = Sin(Tau * b2), c1 = Cos(Tau * b2);
            DNPose p = DNPose.Rest;
            Place(ref p, 2.5f * s1, 0f, 0f);
            p.hipsX = 0.13f * s1;
            p.hipsY = -0.07f * e * acc;
            p.torso = -6f * s1 - 3f * e * acc;
            p.head = 7f * Sin(Tau * b2 + 1f) - 3f * e * acc;
            p.hair = 9f * Sin(Tau * b2 - 0.9f) + 6f * e * acc;
            // braços alternando: um sobe para a frente enquanto o outro vai para trás
            Arms(ref p, 28f + 30f * c1, 20f + 12f * c1, 60f - 30f * c1, 55f - 25f * c1);
            // pés: o pé do lado do peso fica no chão, o outro "toca" no tempo
            p.footLY = 0.10f * Max(0f, s1); p.footRY = 0.10f * Max(0f, -s1);
            p.footLX = 0.10f * Max(0f, s1); p.footRX = -0.08f * Max(0f, -s1);
            return p;
        }

        public static DNPose Hustle(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            DNPose p = Idle(beat, e);
            p = DNPose.Lerp(p, HustlePose(beat, e), Ramp(s, 0f, 0.5f) * (1f - Ramp(s, 3.5f, 4f)));
            return p;
        }

        // ------------------------------------------------------------------ giro de diva
        public static DNPose Spin(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            DNPose p = Idle(beat, e);
            float spin = Ramp(s, 0.4f, 3.1f);
            float ang = spin * 2f * Tau;                      // 2 giros
            float hold = Ramp(s, 3.1f, 3.4f);
            float air = Sin(3.1415927f * Clamp01((s - 0.4f) / 2.7f));
            p.scaleX = Cos(ang);
            Place(ref p, 0f, 0f, 0.18f * air);
            Arms(ref p, Lf(-4.5f, 85f, air), Lf(11f, 8f, air), Lf(25f, 85f, air), Lf(121f, 8f, air));
            p.hair = Lf(p.hair, 34f * Sin(ang + 0.6f), air);
            p.torso += -4f * air; p.head += 4f * air;
            p.footLY = 0.14f * air; p.footRY = 0.14f * air;
            // pose final: braços em "V"
            Arms(ref p, Lf(Lf(-4.5f, 85f, air), 140f, hold), Lf(8f, 8f, hold), Lf(Lf(25f, 85f, air), 150f, hold), Lf(8f, 6f, hold));
            p.head = Lf(p.head, 12f, hold); p.torso = Lf(p.torso, 4f, hold);
            return p;
        }

        // ------------------------------------------------------------------ lançamento de patins
        static DNPose SkateWind(double beat, float k)
        {
            DNPose p = DNPose.Rest;
            Place(ref p, 7f * k, -0.06f * k, 0f);
            p.hipsY = -0.10f * k; p.hipsX = -0.05f * k;
            p.torso = 6f * k; p.head = -3f * k; p.hair = 14f * k;
            Arms(ref p, Lf(-4.5f, -30f, k), Lf(11f, -10f, k), Lf(25.6f, -55f, k), Lf(121f, 15f, k));   // braço da frente vai para trás; o outro se estica para a frente (equilíbrio)
            p.footLX = -0.18f * k; p.footRX = -0.12f * k;
            p.footLY = 0.03f * k;
            return p;
        }

        static DNPose SkateReleasePose(float q, float hold)
        {
            // q = 0..1 progresso do balanço; hold = oscilação amortecida depois do lançamento
            DNPose p = DNPose.Rest;
            float ks = Sm(q);
            Place(ref p, Lf(7f, -11f, ks), Lf(-0.06f, 0.16f, ks), 0f);
            p.hipsY = Lf(-0.10f, -0.26f, ks); p.hipsX = Lf(-0.05f, 0.05f, ks);
            p.torso = Lf(6f, -14f, ks); p.head = Lf(-3f, -6f, ks);
            p.hair = Lf(14f, -22f, ks) + hold * 10f;
            Arms(ref p, Lf(-30f, 35f, ks), Lf(-10f, 15f, ks), Lf(-55f, 62f, ks), Lf(15f, 8f, ks));
            p.footLX = Lf(-0.18f, -0.42f, ks); p.footRX = Lf(-0.12f, 0.30f, ks);
            p.footLY = Lf(0.03f, 0.06f, ks);
            return p;
        }

        public static DNPose SkateThrow(double beat, int sub, float t, float dur, float e)
        {
            DNPose p = Idle(beat, e);
            if (sub == 0)
            {
                // preparação: inclina para trás, braço da frente vai para trás, joelhos dobram
                float k = Ramp(t / Max(0.5f, dur), 0f, 0.85f);
                float tremble = Sin(Tau * Frac(beat * 4.0)) * k;
                DNPose w = SkateWind(beat, k);
                w.hipsY += 0.008f * tremble;
                return DNPose.Lerp(p, w, Clamp01(k * 1.25f));
            }
            if (sub == 1)
            {
                // lançamento: balanço rápido do braço (SwingBeats), depois segura e assenta
                float q = Clamp01(t / SwingBeats);
                float settle = Clamp01((t - SwingBeats) / 0.5f);
                float hold = Sin(Tau * Clamp01((t - SwingBeats) / 0.6f)) * (1f - settle);
                return SkateReleasePose(q, hold);
            }
            {
                float k = Ramp(t / Max(0.5f, dur), 0f, 0.9f);
                DNPose thr = SkateReleasePose(1f, 0f);
                DNPose r = DNPose.Lerp(thr, p, k);
                return r;
            }
        }

        // ------------------------------------------------------------------ deslize de patins
        static DNPose GlidePose(double beat, float e)
        {
            DNPose p = DNPose.Rest;
            float acc = Acc(Frac(beat), 3f);
            Place(ref p, -15f, 0.12f, 0f);
            p.hipsY = -0.20f - 0.02f * acc; p.hipsX = 0.05f;
            p.torso = -10f; p.head = 12f; p.hair = 34f + 5f * acc;
            Arms(ref p, 105f + 4f * acc, 18f, 85f + 4f * acc, 28f);   // braços abertos para o equilíbrio
            p.footLX = -0.55f; p.footLY = 0.28f;                          // perna de trás estendida e levantada
            p.footRX = 0.12f; p.footRY = 0f;                              // perna da frente dobrada
            return p;
        }

        public static DNPose Glide(double beat, float t, float dur, float e)
        {
            float s = t * (3f / Max(1f, dur));
            DNPose p = Idle(beat, e);
            float k = Ramp(s, 0f, 0.5f) * (1f - Ramp(s, 2.4f, 3f));
            return DNPose.Lerp(p, GlidePose(beat, e), k);
        }

        // ------------------------------------------------------------------ mudança de fase
        public static DNPose PhaseChange(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            DNPose p = Idle(beat, e);
            float crouch = Ramp(s, 0f, 0.8f) * (1f - Ramp(s, 0.8f, 1.05f));
            float up = Ramp(s, 0.85f, 1.25f) * (1f - Ramp(s, 3.2f, 4f));
            float shake = Sin(Tau * Frac(beat * 7.0)) * up;
            float pulse = Acc(Frac(beat), 3f);
            // agacha (preparação)
            DNPose c = DNPose.Rest;
            Place(ref c, 0f, 0f, 0f);
            c.hipsY = -0.20f; c.torso = -10f; c.head = -6f; c.hair = -8f;
            Arms(ref c, 40f, 15f, -20f, 20f);
            c.footLX = -0.06f; c.footRX = 0.06f;
            p = DNPose.Lerp(p, c, crouch);
            // pula e abre os braços em "V", tremendo
            DNPose j = DNPose.Rest;
            Place(ref j, 3f * shake, 0.02f * shake, 0.22f + 0.04f * pulse);
            Arms(ref j, 150f + 5f * shake, 6f, 158f - 5f * shake, 6f);
            j.head = 16f; j.torso = 7f; j.hair = 22f + 8f * shake;
            j.footLY = 0.10f; j.footRY = 0.12f; j.footLX = -0.08f; j.footRX = 0.08f;
            p = DNPose.Lerp(p, j, up);
            return p;
        }

        // ------------------------------------------------------------------ morte (tempo em SEGUNDOS)
        public static DNPose Die(float s)
        {
            float stag = Ramp(s, 0f, 0.12f) * (1f - Ramp(s, 0.12f, 0.5f));
            float fall = Ramp(s, 0.25f, 1.3f);
            float bounce = Sin(Tau * Ramp(s, 1.3f, 1.9f)) * 0.5f * (1f - Ramp(s, 1.3f, 1.9f));
            return DiePose(fall, stag, DieDy(fall) + 0.10f * bounce);
        }

        /// <summary>Quanto o quadril desce (unidades) para o corpo encostar no chão enquanto gira (fall = 0 em pé ... 1 deitada). Ajustado pela medida do desenho.</summary>
        public static float DieDy(float fall)
        {
            float f = fall;
            return f * (DIE_C1 + f * (DIE_C2 + f * (DIE_C3 + f * DIE_C4)));
        }
        // polinômio ajustado (por medição dos pixels das peças) para o corpo tocar o chão sem afundar nem flutuar
        const float DIE_C1 = 0.36856f, DIE_C2 = -0.26062f, DIE_C3 = -2.94714f, DIE_C4 = 1.61186f;

        /// <summary>Pose de queda: fall (0..1) = quanto já caiu; stag = cambaleio inicial; dy = descida do quadril.</summary>
        public static DNPose DiePose(float fall, float stag, float dy)
        {
            DNPose p = DNPose.Rest;
            // cai para trás: gira 90° em torno do quadril
            Place(ref p, 90f * fall, -0.3f * fall, dy);
            p.torso = 10f * stag + 3f * fall;
            p.head = 20f * stag + 18f * fall;
            // o afro deita junto com o corpo (cancela o "pendurado") e se espalha
            p.hair = -26f * stag + DNSolver.HairHang * (p.torso + p.head + p.rigRot) + 12f * fall;
            // braços: caem ao longo do corpo (deitada, o braço pendurado aponta para o chão sem atravessá-lo)
            Arms(ref p, Lf(-4.5f, -12f, fall), Lf(11f, 6f, fall), Lf(25.6f, 18f, fall), Lf(121f, 60f, fall));
            p.footLY = 0.10f * fall; p.footRY = 0.04f * fall;
            return p;
        }

        // ------------------------------------------------------------------ dano (sobreposição, tempo em SEGUNDOS)
        public static DNPose HurtDelta(float s)
        {
            DNPose p = DNPose.Rest;
            float a = Acc(Clamp01(s / 0.7f), 2f);
            float snap = Ramp(s, 0f, 0.05f);
            float k = snap * a;
            float shake = Sin(Tau * s * 9f) * a;
            p.hipsX = -0.10f * k; p.hipsY = 0.0f;
            p.torso = 11f * k; p.head = 20f * k + 3f * shake;
            p.hair = -24f * k + 6f * shake;
            p.armLU = 18f * k; p.armRU = -16f * k; p.armLL = 10f * k; p.armRL = 12f * k;
            return p;
        }
    }
}

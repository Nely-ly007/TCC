using System;

namespace PopAdventure.QueenBee
{
    /// <summary>
    /// Biblioteca de movimentos da Queen Bee: funções puras (só matemática, sem UnityEngine) que devolvem uma QBPose.
    /// Tudo no referencial "olhando para a DIREITA", relativo à pose de repouso do desenho.
    /// Tempos em BATIDAS (t = batidas desde o início da animação; a música da Fase 2 é 108 BPM), exceto Die/HurtDelta (segundos).
    /// Os números são de gosto: ajuste à vontade (amplitudes em graus / unidades).
    /// </summary>
    public static class QBMotion
    {
        /// <summary>Centro de giro do corpo (quadril no desenho), em unidades a partir dos pés. Medido do desenho: (905-957)/530, (2029-985)/530.</summary>
        public const float CenterX = -0.0981f;
        public const float CenterY = 1.9698f;
        /// <summary>Altura de voo padrão (unidades acima do chão).</summary>
        public const float Hover = 0.34f;

        /// <summary>Valor do antebraço (armLL/armRL) que ESTICA o cotovelo (o desenho original tem o antebraço dobrado para cima).</summary>
        public const float StraightL = -122f;
        public const float StraightR = -132f;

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
        public static float DefaultBeats(QBAnim a)
        {
            switch (a)
            {
                case QBAnim.Intro: return 8f;
                case QBAnim.Sting: return 2f;
                case QBAnim.Swarm: return 4f;
                case QBAnim.Gust: return 3f;
                case QBAnim.Orbs: return 5f;
                case QBAnim.Twirl: return 4f;
                case QBAnim.PhaseChange: return 4f;
                default: return 0f;
            }
        }

        public static QBPose Evaluate(QBAnim anim, double beat, float t, float dur, int sub, float e)
        {
            switch (anim)
            {
                case QBAnim.Dormant: return Dormant(beat);
                case QBAnim.Intro: return Intro(beat, t, dur, e);
                case QBAnim.Sting: return Sting(beat, sub, t, dur, e);
                case QBAnim.Swarm: return Swarm(beat, t, dur, e);
                case QBAnim.Gust: return Gust(beat, t, dur, e);
                case QBAnim.Orbs: return Orbs(beat, t, dur, e);
                case QBAnim.Twirl: return Twirl(beat, t, dur, e);
                case QBAnim.PhaseChange: return PhaseChange(beat, t, dur, e);
                case QBAnim.Die: return Die(t);
                default: return Idle(beat, e);
            }
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Gira o corpo todo em torno do quadril e põe o quadril a (dx, dy) do lugar de repouso.</summary>
        static void Place(ref QBPose p, float deg, float dx, float dy)
        {
            float c = Cos(deg * Deg2Rad), s = Sin(deg * Deg2Rad);
            float rx = c * CenterX - s * CenterY, ry = s * CenterX + c * CenterY;
            p.rigRot = deg;
            p.rigX = CenterX - rx + dx;
            p.rigY = CenterY - ry + dy;
        }

        /// <summary>
        /// Braços: u = quanto o braço levanta PARA FORA (0 = pendurado, ~70 = braço aberto na horizontal, ~150 = para cima em "V");
        /// ex = 0 deixa o cotovelo dobrado como no desenho (encolher de ombros), ex = 1 estica o braço.
        /// </summary>
        static void Arms(ref QBPose p, float uL, float exL, float uR, float exR)
        {
            p.armLU = uL; p.armLL = Lf(0f, StraightL, exL);
            p.armRU = uR; p.armRL = Lf(0f, StraightR, exR);
        }

        /// <summary>Pernas: lift = sobe os pés (dobra os joelhos), spread = afasta os pés, swing = balanço lateral (pêndulo).</summary>
        static void Legs(ref QBPose p, float lift, float spread, float swing)
        {
            p.footLY = lift; p.footRY = lift;
            p.footLX = -spread - swing; p.footRX = spread + swing;
        }

        /// <summary>Bater de asas. rate = ciclos por batida; spread = abertura média (graus); amp = amplitude; squash = quanto estreita ao subir.</summary>
        static void Wings(ref QBPose p, double beat, float rate, float spread, float amp, float squash)
        {
            float ph = Tau * Frac(beat * rate);
            float f = Sin(ph), g = Sin(ph - 0.9f);
            p.wingUL = p.wingUR = spread + amp * f;
            p.wingLL = p.wingLR = spread * 0.35f + amp * 0.5f * g;   // asas de baixo mexem menos (ficam presas atrás do corpo)
            p.wingSU = 1f - squash * Max(0f, f);
            p.wingSL = 1f - squash * Max(0f, g);
        }

        /// <summary>Asas fechadas (encolhidas, apontando para cima).</summary>
        static void WingsFolded(ref QBPose p)
        {
            p.wingUL = p.wingUR = 52f; p.wingLL = p.wingLR = 24f;
            p.wingSU = 0.42f; p.wingSL = 0.45f;
        }

        static void Antennae(ref QBPose p, double beat, float amp)
        {
            p.antL = amp * Sin(Tau * Frac(beat * 1.0) + 0.3f);
            p.antR = amp * Sin(Tau * Frac(beat * 1.0) + 1.5f);
        }

        // ------------------------------------------------------------------ repouso / idle
        /// <summary>Parada no chão, cabeça baixa, asas fechadas, braços moles, respirando devagar.</summary>
        public static QBPose Dormant(double beat)
        {
            QBPose p = QBPose.Rest;
            float br = Sin(Tau * Frac(beat * 0.25));
            p.hipsY = -0.03f + 0.01f * br;
            p.torso = -9f + 1f * br;
            p.head = -26f + 2f * br;
            p.hair = 1.5f * br;
            p.antL = -22f; p.antR = -26f;
            Arms(ref p, -12f + 1f * br, 1f, -12f - 1f * br, 1f);
            p.armLL += 2f * br; p.armRL -= 2f * br;
            WingsFolded(ref p);
            return p;
        }

        /// <summary>Paira dançando no ritmo: quadril balança, "pulso" a cada batida, asas batendo, cabelo e antenas ondulam.</summary>
        public static QBPose Idle(double beat, float e)
        {
            QBPose p = QBPose.Rest;
            float u = Frac(beat);
            float b2 = Frac(beat * 0.5);
            float acc = Acc(u, 3f);
            float s1 = Sin(Tau * b2);
            Place(ref p, 0.8f * s1, 0.02f * s1, Hover + 0.05f * s1 - 0.03f * e * acc);
            p.hipsX = 0.035f * s1;
            p.hipsY = -0.02f * e * acc;
            p.torso = -3f * s1 - 1.5f * e * acc;
            p.head = 4f * Sin(Tau * b2 + 1f) - 3f * e * acc;
            p.hair = 6f * Sin(Tau * b2 - 0.9f) + 3f * e * acc;
            Antennae(ref p, beat, 9f);
            p.armLU = 3f * s1 + 5f * e * acc;  p.armLL = 6f * Sin(Tau * u + 0.5f);
            p.armRU = -3f * s1 + 5f * e * acc; p.armRL = 6f * Sin(Tau * u + 2f);
            Wings(ref p, beat, 3f, 4f, 10f, 0.15f);
            Legs(ref p, 0f, 0f, 0.06f * s1);   // pernas pendem retas e balançam como pêndulo
            return p;
        }

        /// <summary>Voo/deslocamento: inclina para a frente, pernas para trás, asas rápidas. v = velocidade "para frente" normalizada (-1..1).</summary>
        public static QBPose Fly(double beat, float e, float v)
        {
            QBPose p = Idle(beat, e);
            float k = Clamp01(Math.Abs(v)) * (v < 0f ? -0.6f : 1f);
            float ak = Math.Abs(k);
            Place(ref p, -14f * k, 0.12f * k, Hover + 0.02f);
            p.torso += -6f * k;
            p.head += 8f * k;
            p.hair += 14f * k;
            Arms(ref p, Lf(p.armLU, 8f, ak), Lf(0f, 0.9f, ak), Lf(p.armRU, 12f, ak), Lf(0f, 0.9f, ak));
            Wings(ref p, beat, 4f, 10f + 6f * ak, 14f, 0.18f);
            p.footLX = -0.22f * k + p.footLX * (1f - ak); p.footRX = -0.26f * k + p.footRX * (1f - ak);
            p.footLRot = -18f * k; p.footRRot = -22f * k;
            return p;
        }

        // ------------------------------------------------------------------ intro
        static QBPose Regal(double beat)
        {
            QBPose p = QBPose.Rest;
            float tr = Sin(Tau * Frac(beat * 4.0));
            Place(ref p, 0f, 0f, Hover + 0.14f);
            p.torso = 4f; p.head = 10f + 1.5f * tr; p.hair = 8f;
            Antennae(ref p, beat, 7f);
            Arms(ref p, 58f, 0.35f, 58f, 0.35f);
            Wings(ref p, beat, 3f, 16f, 8f, 0.1f);
            Legs(ref p, 0.02f, 0.05f, 0f);
            return p;
        }

        public static QBPose Intro(double beat, float t, float dur, float e)
        {
            float s = t * (8f / Max(1f, dur));
            QBPose p = Dormant(beat);
            float tw = Sin(Tau * Frac(beat * 3.0)) * Ramp(s, 0.8f, 1.2f) * (1f - Ramp(s, 1.9f, 2.4f));
            p.head += 6f * tw; p.armLL += 5f * tw; p.armRL -= 5f * tw; p.antL += 8f * tw; p.antR -= 8f * tw;
            QBPose idle = Idle(beat, e);
            float open = Ramp(s, 2.2f, 3.0f);
            p = QBPose.Lerp(p, idle, Ramp(s, 2.4f, 4.4f));
            // asas abrem num estouro de bater rápido e ela sobe
            QBPose wp = QBPose.Rest; Wings(ref wp, beat, 5f, 12f, 16f, 0.2f);
            float burst = Ramp(s, 2.2f, 2.6f) * (1f - Ramp(s, 4.0f, 4.8f));
            p.wingUL = Lf(p.wingUL, wp.wingUL, burst); p.wingUR = p.wingUL;
            p.wingLL = Lf(p.wingLL, wp.wingLL, burst); p.wingLR = p.wingLL;
            p.wingSU = Lf(p.wingSU, wp.wingSU, burst); p.wingSL = Lf(p.wingSL, wp.wingSL, burst);
            p.wingSU = Lf(0.42f, p.wingSU, open); p.wingSL = Lf(0.45f, p.wingSL, open);
            float w = Ramp(s, 4.4f, 5.0f) * (1f - Ramp(s, 7.2f, 7.9f));
            p = QBPose.Lerp(p, Regal(beat), w);
            return p;
        }

        // ------------------------------------------------------------------ mergulho com o ferrão
        public static QBPose Sting(double beat, int sub, float t, float dur, float e)
        {
            QBPose p = Idle(beat, e);
            if (sub == 0)
            {
                // aviso: sobe, inclina para trás, braços em "V", asas abertas tremendo
                float k = Ramp(t / Max(0.5f, dur), 0f, 0.85f);
                float tremble = Sin(Tau * Frac(beat * 8.0)) * k;
                Place(ref p, 16f * k, -0.2f * k, Hover + 0.7f * k + 0.01f * tremble);
                p.torso = Lf(p.torso, 8f, k); p.head = Lf(p.head, 12f, k);
                p.hair = Lf(p.hair, -6f, k);
                Arms(ref p, Lf(p.armLU, 130f, k), Lf(0f, 0.85f, k), Lf(p.armRU, 130f, k), Lf(0f, 0.85f, k));
                Wings(ref p, beat, 3f + 3f * k, 8f + 14f * k, 10f + 6f * k, 0.18f);
                Legs(ref p, 0.08f * k, 0.10f * k, 0.06f * (1f - k) * Sin(Tau * Frac(beat * 0.5)));
                p.antL = Lf(p.antL, -26f, k); p.antR = Lf(p.antR, -26f, k);
            }
            else if (sub == 1)
            {
                // mergulho: corpo na horizontal, braços à frente, pernas esticadas para trás, asas varridas para trás
                float k = Ramp(t / Max(0.3f, dur), 0f, 0.15f);
                Place(ref p, Lf(16f, -68f, k), Lf(-0.2f, 0.3f, k), Lf(Hover + 0.7f, Hover + 0.15f, k));
                p.torso = Lf(8f, -4f, k); p.head = Lf(12f, -8f, k);
                p.hair = Lf(-6f, 0f, k) + QBSolver.HairHang * (p.torso + p.head + p.rigRot) * k + 8f * k;
                Arms(ref p, Lf(130f, 172f, k), Lf(0.85f, 1f, k), Lf(130f, 172f, k), Lf(0.85f, 1f, k));
                Wings(ref p, beat, 5f, Lf(22f, -38f, k), 5f, 0.4f);
                p.wingSU = Lf(p.wingSU, 0.6f, k); p.wingSL = Lf(p.wingSL, 0.6f, k);
                Legs(ref p, 0f, 0.04f, 0f);
                p.antL = Lf(-26f, 24f, k); p.antR = Lf(-26f, 24f, k);
            }
            else
            {
                float k = Ramp(t / Max(0.5f, dur), 0f, 0.9f);
                QBPose dive = Sting(beat, 1, 99f, 1f, e);
                p = QBPose.Lerp(dive, p, k);
                p.rigY += 0.06f * Sin(Tau * Frac(beat * 2.0)) * (1f - k);
            }
            return p;
        }

        // ------------------------------------------------------------------ enxame
        public static QBPose Swarm(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            QBPose p = Idle(beat, e);
            float gather = Ramp(s, 0f, 0.8f) * (1f - Ramp(s, 0.8f, 1.05f));
            float pop = Ramp(s, 0.8f, 1.1f) * (1f - Ramp(s, 3.2f, 3.9f));
            float buzz = Sin(Tau * Frac(beat * 6.0));
            float pulse = Acc(Frac(beat), 3f);
            // junta (encolhe)
            Arms(ref p, Lf(p.armLU, -8f, gather), Lf(0f, 0.5f, gather), Lf(p.armRU, -8f, gather), Lf(0f, 0.5f, gather));
            p.torso = Lf(p.torso, -10f, gather); p.head = Lf(p.head, -14f, gather);
            Place(ref p, 0f, 0f, Hover - 0.08f * gather);
            // abre (invoca): braços para o alto, asas abertas, cabeça para trás
            Place(ref p, Lf(p.rigRot, 5f, pop), 0f, Hover + 0.22f * pop + 0.03f * pulse * pop);
            Arms(ref p, Lf(p.armLU, 150f + 4f * buzz, pop), Lf(p.armLL / StraightL, 0.9f, pop),
                        Lf(p.armRU, 150f - 4f * buzz, pop), Lf(p.armRL / StraightR, 0.9f, pop));
            p.head = Lf(p.head, 14f, pop); p.torso = Lf(p.torso, 5f, pop);
            p.hair = Lf(p.hair, 12f + 4f * buzz, pop);
            Wings(ref p, beat, Lf(3f, 6f, pop), Lf(4f, 24f, pop), Lf(10f, 14f, pop), 0.2f);
            Legs(ref p, 0.05f * pop, 0.06f * pop, 0.04f * (1f - pop) * Sin(Tau * Frac(beat * 0.5)));
            p.antL = Lf(p.antL, 18f * buzz, pop); p.antR = Lf(p.antR, -18f * buzz, pop);
            return p;
        }

        // ------------------------------------------------------------------ rajada de vento
        public static QBPose Gust(double beat, float t, float dur, float e)
        {
            float s = t * (3f / Max(1f, dur));
            QBPose p = Idle(beat, e);
            float wind = Ramp(s, 0f, 0.9f) * (1f - Ramp(s, 0.9f, 1.15f));
            float thrust = Ramp(s, 0.9f, 1.15f) * (1f - Ramp(s, 2.4f, 3.0f));
            // carrega: inclina para trás, asas bem abertas
            Place(ref p, Lf(0f, 12f, wind), Lf(0f, -0.2f, wind), Hover + 0.1f * wind);
            p.torso = Lf(p.torso, 8f, wind); p.head = Lf(p.head, 10f, wind);
            Arms(ref p, Lf(p.armLU, 110f, wind), Lf(0f, 0.7f, wind), Lf(p.armRU, 110f, wind), Lf(0f, 0.7f, wind));
            Wings(ref p, beat, 3f, Lf(4f, 40f, wind), 10f, 0.2f);
            // empurra: braço da frente aberto para a frente, asas batendo forte
            Place(ref p, Lf(p.rigRot, -10f, thrust), 0.25f * thrust, Hover + 0.05f * thrust);
            p.torso = Lf(p.torso, -8f, thrust); p.head = Lf(p.head, -4f, thrust);
            Arms(ref p, Lf(p.armLU, 35f, thrust), Lf(p.armLL / StraightL, 0.8f, thrust),
                        Lf(p.armRU, 85f, thrust), Lf(p.armRL / StraightR, 1f, thrust));
            Wings(ref p, beat, Lf(3f, 6f, thrust), Lf(p.wingUL, 14f, thrust), Lf(10f, 22f, thrust), 0.25f);
            p.hair = Lf(p.hair, 24f, thrust);
            p.footLX = Lf(p.footLX, -0.22f, thrust); p.footRX = Lf(p.footRX, -0.26f, thrust);
            return p;
        }

        // ------------------------------------------------------------------ orbs de mel
        public static QBPose Orbs(double beat, float t, float dur, float e)
        {
            QBPose p = Idle(beat, e);
            float aim = Ramp(t, 0f, 0.8f) * (1f - Ramp(t, dur - 0.8f, dur));
            float u = Frac(t);
            // empurra a mão da frente em cada batida inteira (a partir da 1ª)
            bool active = t >= 1f && t < dur - 0.5f;
            float throwK = active ? Acc(u, 2.2f) : 0f;
            float wind = active ? Ramp(u, 0.55f, 0.95f) : 0f;
            p.torso = Lf(p.torso, -6f, aim);
            // mão de trás: contrapeso
            p.armLU = Lf(p.armLU, 30f, aim); p.armLL = Lf(p.armLL, 0.5f * StraightL, aim);
            // mão da frente (direita da tela): puxa para cima e empurra para a frente
            float uR = Lf(95f, 70f, throwK) - 8f * wind;
            float exR = Lf(0.55f, 1f, throwK);
            p.armRU = Lf(p.armRU, uR, aim); p.armRL = Lf(p.armRL, exR * StraightR, aim);
            p.head = Lf(p.head, -4f, aim);
            p.hair += 8f * throwK;
            Wings(ref p, beat, 3f, 8f, 10f, 0.15f);
            return p;
        }

        // ------------------------------------------------------------------ giro de diva
        public static QBPose Twirl(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            QBPose p = Idle(beat, e);
            float spin = Ramp(s, 0.4f, 3.1f);
            float ang = spin * 2f * Tau;                      // 2 giros
            float hold = Ramp(s, 3.1f, 3.4f);
            float air = Sin(3.1415927f * Clamp01((s - 0.4f) / 2.7f));
            p.scaleX = Cos(ang);
            Place(ref p, 0f, 0f, Hover + 0.28f * air);
            Arms(ref p, Lf(p.armLU, 75f, air), Lf(0f, 1f, air), Lf(p.armRU, 75f, air), Lf(0f, 1f, air));
            p.hair = Lf(p.hair, 38f * Sin(ang + 0.6f), air);
            p.torso += -6f * air; p.head += 6f * air;
            Wings(ref p, beat, 4f, 14f * air + 4f, 12f, 0.2f);
            Legs(ref p, 0.04f * air, 0.08f * air, 0f);
            // pose final: braços em "V"
            Arms(ref p, Lf(p.armLU, 135f, hold), Lf(p.armLL / StraightL, 0.9f, hold), Lf(p.armRU, 135f, hold), Lf(p.armRL / StraightR, 0.9f, hold));
            p.head = Lf(p.head, 12f, hold); p.torso = Lf(p.torso, 5f, hold);
            return p;
        }

        // ------------------------------------------------------------------ mudança de fase
        public static QBPose PhaseChange(double beat, float t, float dur, float e)
        {
            float s = t * (4f / Max(1f, dur));
            QBPose p = Idle(beat, e);
            float up = Ramp(s, 0f, 0.8f) * (1f - Ramp(s, 3.2f, 4f));
            float shake = Sin(Tau * Frac(beat * 7.0)) * up;
            Place(ref p, 0f, 0.02f * shake, Hover + 0.5f * up);
            Arms(ref p, Lf(p.armLU, 150f + 5f * shake, up), Lf(0f, 1f, up), Lf(p.armRU, 150f - 5f * shake, up), Lf(0f, 1f, up));
            p.head = Lf(p.head, 20f, up); p.torso = Lf(p.torso, 8f, up);
            p.hair = Lf(p.hair, 16f + 6f * shake, up);
            Wings(ref p, beat, Lf(3f, 7f, up), Lf(4f, 26f, up), Lf(10f, 16f, up), 0.22f);
            Legs(ref p, 0.04f * up, 0.06f * up, 0f);
            p.antL = Lf(p.antL, 20f * shake, up); p.antR = Lf(p.antR, -20f * shake, up);
            p.hipsX += 0.012f * shake;
            return p;
        }

        // ------------------------------------------------------------------ morte (tempo em SEGUNDOS)
        public static QBPose Die(float s)
        {
            QBPose p = QBPose.Rest;
            float stag = Ramp(s, 0f, 0.12f) * (1f - Ramp(s, 0.12f, 0.5f));
            float fall = Ramp(s, 0.25f, 1.3f);
            float bounce = Sin(Tau * Ramp(s, 1.3f, 1.9f)) * 0.5f * (1f - Ramp(s, 1.3f, 1.9f));
            // cai para trás: gira 90° em torno do quadril e o quadril desce até ~0.58 do chão (o tronco deita rente ao piso)
            Place(ref p, 90f * fall, -0.3f * fall, Lf(Hover, 0.58f - CenterY, fall) + 0.10f * bounce);
            p.torso = 10f * stag + 4f * fall;
            p.head = 22f * stag + 22f * fall;
            // o cabelo deita junto com o corpo (cancela o "pendurado") e se espalha
            p.hair = -30f * stag + QBSolver.HairHang * (p.torso + p.head + p.rigRot) + 170f * fall;
            Arms(ref p, Lf(0f, 22f, fall), Lf(0f, 0.9f, fall), Lf(0f, 14f, fall), Lf(0f, 0.9f, fall));
            // asas: tremem e vão fechando
            float flutter = Sin(Tau * s * 7f) * (1f - Ramp(s, 0.3f, 1.4f));
            p.wingUL = p.wingUR = Lf(4f + 12f * flutter, 55f, fall);
            p.wingLL = p.wingLR = Lf(3f + 6f * flutter, 26f, fall);
            p.wingSU = Lf(1f, 0.45f, fall); p.wingSL = Lf(1f, 0.5f, fall);
            p.antL = Lf(0f, -40f, fall); p.antR = Lf(0f, -50f, fall);
            return p;
        }

        // ------------------------------------------------------------------ dano (sobreposição, tempo em SEGUNDOS)
        public static QBPose HurtDelta(float s)
        {
            QBPose p = QBPose.Rest;
            float a = Acc(Clamp01(s / 0.7f), 2f);
            float snap = Ramp(s, 0f, 0.05f);
            float k = snap * a;
            float shake = Sin(Tau * s * 9f) * a;
            p.hipsX = -0.10f * k; p.hipsY = 0.02f * k;
            p.torso = 11f * k; p.head = 22f * k + 3f * shake;
            p.hair = -26f * k + 6f * shake;
            p.armLU = -16f * k; p.armRU = -16f * k; p.armLL = 12f * k; p.armRL = 12f * k;
            p.wingUL = p.wingUR = -22f * k; p.wingLL = p.wingLR = -16f * k;
            p.antL = 22f * k; p.antR = 22f * k;
            return p;
        }
    }
}

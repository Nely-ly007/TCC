using System;

namespace PopAdventure.Fase1
{
    /// <summary>Animações automáticas da Donna (DNRig). Boss da Fase 1 "Disco Fever" (120 BPM).</summary>
    public enum DNAnim
    {
        Dormant = 0,     // parada no chão, cabeça baixa, braços moles (antes da luta)
        Idle = 1,        // dança no ritmo (padrão durante a luta) + patinação automática quando ela anda
        Intro = 2,       // acorda, pose "Saturday Night" e entra no ritmo (~8 batidas)
        Point = 3,       // pose de disco: aponta para o alto e depois para baixo (~4 batidas)
        Hustle = 4,      // passo de Hustle: balanço de quadril e braços alternados (~4 batidas)
        Spin = 5,        // giro de diva sobre si mesma + pose final (~4 batidas)
        SkateThrow = 6,  // lança os patins pelo chão: sub 0 = preparação, 1 = lançamento, 2 = recuperação
        Glide = 7,       // deslize de patins: inclinada para a frente, uma perna para trás (~3 batidas)
        PhaseChange = 8, // pula, braços para o alto e treme no ritmo (mudança de fase)
        Die = 9          // cambaleia e cai para trás, fica no chão
    }

    /// <summary>
    /// Pose da Donna em graus/unidades RELATIVAS à pose de repouso (a do desenho original).
    /// Referencial das PEÇAS (olham para a DIREITA). O prefab traz o Visual com Scale X = -1, então na tela ela olha para a ESQUERDA; as poses abaixo valem nos dois casos.
    /// Convenções:
    ///   • torso, head, hair, rigRot: graus, positivo = anti-horário (tronco inclina PARA TRÁS, cabeça levanta);
    ///   • braços: positivo = gira PARA FORA (braço "da frente" = direita da tela sobe para a frente; braço "de trás" = esquerda da tela sobe para trás), igual nos dois lados;
    ///   • L / R = lado ESQUERDO / DIREITO da TELA no desenho; U = ombro (braço), L = cotovelo (antebraço).
    ///     Ex.: armLU = ombro do braço que fica para trás, armRL = antebraço do braço que acena;
    ///   • pés: alvos dos tornozelos (offset do repouso, em unidades); footLRot / footRRot = rotação desejada do pé "no mundo".
    /// </summary>
    public struct DNPose
    {
        // corpo inteiro (pivô nos pés)
        public float rigX, rigY, rigRot, scaleX, scaleY;
        // quadril (translação) e articulações
        public float hipsX, hipsY;
        public float torso, head, hair;
        public float armLU, armLL, armRU, armRL;
        public float footLX, footLY, footRX, footRY;
        public float footLRot, footRRot;

        public static DNPose Rest
        {
            get
            {
                DNPose p = new DNPose();
                p.scaleX = 1f; p.scaleY = 1f;
                return p;
            }
        }

        static float L(float a, float b, float t) { return a + (b - a) * t; }

        public static DNPose Lerp(DNPose a, DNPose b, float t)
        {
            DNPose r = new DNPose();
            r.rigX = L(a.rigX, b.rigX, t); r.rigY = L(a.rigY, b.rigY, t); r.rigRot = L(a.rigRot, b.rigRot, t);
            r.scaleX = L(a.scaleX, b.scaleX, t); r.scaleY = L(a.scaleY, b.scaleY, t);
            r.hipsX = L(a.hipsX, b.hipsX, t); r.hipsY = L(a.hipsY, b.hipsY, t);
            r.torso = L(a.torso, b.torso, t); r.head = L(a.head, b.head, t); r.hair = L(a.hair, b.hair, t);
            r.armLU = L(a.armLU, b.armLU, t); r.armLL = L(a.armLL, b.armLL, t);
            r.armRU = L(a.armRU, b.armRU, t); r.armRL = L(a.armRL, b.armRL, t);
            r.footLX = L(a.footLX, b.footLX, t); r.footLY = L(a.footLY, b.footLY, t);
            r.footRX = L(a.footRX, b.footRX, t); r.footRY = L(a.footRY, b.footRY, t);
            r.footLRot = L(a.footLRot, b.footLRot, t); r.footRRot = L(a.footRRot, b.footRRot, t);
            return r;
        }

        /// <summary>Soma um delta (sobreposição, ex.: recuo ao levar dano). Escalas não mudam.</summary>
        public static DNPose Add(DNPose a, DNPose d)
        {
            DNPose r = a;
            r.rigX += d.rigX; r.rigY += d.rigY; r.rigRot += d.rigRot;
            r.hipsX += d.hipsX; r.hipsY += d.hipsY;
            r.torso += d.torso; r.head += d.head; r.hair += d.hair;
            r.armLU += d.armLU; r.armLL += d.armLL; r.armRU += d.armRU; r.armRL += d.armRL;
            r.footLX += d.footLX; r.footLY += d.footLY; r.footRX += d.footRX; r.footRY += d.footRY;
            r.footLRot += d.footLRot; r.footRRot += d.footRRot;
            return r;
        }
    }
}

using System;

namespace PopAdventure.QueenBee
{
    /// <summary>Animações automáticas da Queen Bee (QBRig).</summary>
    public enum QBAnim
    {
        Dormant = 0,     // parada no chão, cabeça baixa, asas fechadas (antes da luta)
        Idle = 1,        // paira dançando no ritmo (padrão durante a luta)
        Intro = 2,       // acorda, abre as asas e faz a pose de rainha (~8 batidas)
        Sting = 3,       // mergulho com o ferrão: sub 0 = aviso (sobe), 1 = mergulho, 2 = recuperação
        Swarm = 4,       // braços para o alto, invoca o enxame de abelhas
        Gust = 5,        // rajada: bate as asas e empurra o vento para a frente
        Orbs = 6,        // lança orbs de mel (empurra a mão da frente no tempo)
        Twirl = 7,       // giro de diva (gira sobre si mesma) + pose final
        PhaseChange = 8, // asas abertas, treme e brilha (mudança de fase)
        Die = 9          // cai para trás e fica no chão
    }

    /// <summary>
    /// Pose da Queen Bee em graus/unidades RELATIVAS à pose de repouso (a do desenho original).
    /// Referencial "olhando para a DIREITA" (o QBRig espelha tudo sozinho quando ela olha para a esquerda).
    /// Convenções:
    ///   • torso, head, hair, antL, antR, rigRot: graus, positivo = anti-horário (tronco inclina PARA TRÁS, cabeça levanta);
    ///   • braços (arm*) e asas (wing*): positivo = gira PARA FORA / PARA CIMA (levantar o braço, subir a asa), igual nos dois lados;
    ///   • L / R = lado ESQUERDO / DIREITO da TELA no desenho; U = parte de cima (ombro / asa de cima), L = parte de baixo (cotovelo / asa de baixo).
    ///     Ex.: armLU = ombro do braço esquerdo, armLL = antebraço esquerdo, wingUR = asa de cima direita, wingLL = asa de baixo esquerda.
    /// </summary>
    public struct QBPose
    {
        // corpo inteiro (pivô nos pés)
        public float rigX, rigY, rigRot, scaleX, scaleY;
        // quadril (translação) e articulações
        public float hipsX, hipsY;
        public float torso, head, hair, antL, antR;
        public float armLU, armLL, armRU, armRL;
        // asas de cima (U) e de baixo (L) dos lados esquerdo (L) e direito (R); escala X das asas (1 = normal)
        public float wingUL, wingUR, wingLL, wingLR;
        public float wingSU, wingSL;
        // alvos dos tornozelos (offset do repouso, em unidades) e rotação desejada dos pés (graus, "no mundo")
        public float footLX, footLY, footRX, footRY;
        public float footLRot, footRRot;

        public static QBPose Rest
        {
            get
            {
                QBPose p = new QBPose();
                p.scaleX = 1f; p.scaleY = 1f;
                p.wingSU = 1f; p.wingSL = 1f;
                return p;
            }
        }

        static float L(float a, float b, float t) { return a + (b - a) * t; }

        public static QBPose Lerp(QBPose a, QBPose b, float t)
        {
            QBPose r = new QBPose();
            r.rigX = L(a.rigX, b.rigX, t); r.rigY = L(a.rigY, b.rigY, t); r.rigRot = L(a.rigRot, b.rigRot, t);
            r.scaleX = L(a.scaleX, b.scaleX, t); r.scaleY = L(a.scaleY, b.scaleY, t);
            r.hipsX = L(a.hipsX, b.hipsX, t); r.hipsY = L(a.hipsY, b.hipsY, t);
            r.torso = L(a.torso, b.torso, t); r.head = L(a.head, b.head, t); r.hair = L(a.hair, b.hair, t);
            r.antL = L(a.antL, b.antL, t); r.antR = L(a.antR, b.antR, t);
            r.armLU = L(a.armLU, b.armLU, t); r.armLL = L(a.armLL, b.armLL, t);
            r.armRU = L(a.armRU, b.armRU, t); r.armRL = L(a.armRL, b.armRL, t);
            r.wingUL = L(a.wingUL, b.wingUL, t); r.wingUR = L(a.wingUR, b.wingUR, t);
            r.wingLL = L(a.wingLL, b.wingLL, t); r.wingLR = L(a.wingLR, b.wingLR, t);
            r.wingSU = L(a.wingSU, b.wingSU, t); r.wingSL = L(a.wingSL, b.wingSL, t);
            r.footLX = L(a.footLX, b.footLX, t); r.footLY = L(a.footLY, b.footLY, t);
            r.footRX = L(a.footRX, b.footRX, t); r.footRY = L(a.footRY, b.footRY, t);
            r.footLRot = L(a.footLRot, b.footLRot, t); r.footRRot = L(a.footRRot, b.footRRot, t);
            return r;
        }

        /// <summary>Soma um delta (sobreposição, ex.: recuo ao levar dano). Escalas não mudam.</summary>
        public static QBPose Add(QBPose a, QBPose d)
        {
            QBPose r = a;
            r.rigX += d.rigX; r.rigY += d.rigY; r.rigRot += d.rigRot;
            r.hipsX += d.hipsX; r.hipsY += d.hipsY;
            r.torso += d.torso; r.head += d.head; r.hair += d.hair; r.antL += d.antL; r.antR += d.antR;
            r.armLU += d.armLU; r.armLL += d.armLL; r.armRU += d.armRU; r.armRL += d.armRL;
            r.wingUL += d.wingUL; r.wingUR += d.wingUR; r.wingLL += d.wingLL; r.wingLR += d.wingLR;
            r.footLX += d.footLX; r.footLY += d.footLY; r.footRX += d.footRX; r.footRY += d.footRY;
            r.footLRot += d.footLRot; r.footRRot += d.footRRot;
            return r;
        }
    }
}

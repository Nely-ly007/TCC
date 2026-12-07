using System;

namespace PopAdventure.QueenBee
{
    /// <summary>Medidas de uma perna no repouso (referencial do SPRITE, y para cima, unidades): offsets locais.</summary>
    public struct QBLegRest
    {
        public float hipX, hipY;     // articulação da coxa, relativa ao Hips
        public float kneeX, kneeY;   // joelho (filho da coxa), relativo à coxa
        public float ankleX, ankleY; // tornozelo (filho da canela), relativo ao joelho
        public float bend;           // lado do joelho: 0 = automático (o do desenho), +1 / -1 = forçar
    }

    /// <summary>Esqueleto de repouso lido da hierarquia do prefab.</summary>
    public struct QBRestData
    {
        public float hipsX, hipsY;       // posição local do Hips dentro do Rig
        public QBLegRest legL, legR;     // perna esquerda e direita (lados da TELA)
    }

    /// <summary>Resultado: valores locais prontos para aplicar nos Transforms (graus anti-horário, Unity).</summary>
    public struct QBJoints
    {
        public float rigX, rigY, rigRot, rigSX, rigSY;
        public float hipsX, hipsY;
        public float torso, head, hair, antL, antR;
        public float armLU, armLL, armRU, armRL;
        public float wingUL, wingUR, wingLL, wingLR, wingSU, wingSL;
        public float thighL, calfL, footL, thighR, calfR, footR;
    }

    /// <summary>Converte uma QBPose em rotações/posições dos joints (IK de 2 ossos nas pernas; braços e asas em FK).</summary>
    public static class QBSolver
    {
        const float Rad2Deg = 57.29578f;

        /// <summary>O cabelo "pesa": contra-gira uma fração da inclinação do corpo/cabeça para continuar pendurado. 0 = preso à cabeça, 1 = sempre vertical.</summary>
        public const float HairHang = 0.75f;

        static float Wrap(float a)
        {
            while (a > 180f) a -= 360f;
            while (a < -180f) a += 360f;
            return a;
        }

        public static QBJoints Solve(QBRestData r, QBPose p)
        {
            QBJoints j = new QBJoints();
            j.rigX = p.rigX; j.rigY = p.rigY; j.rigRot = p.rigRot;
            j.rigSX = p.scaleX; j.rigSY = p.scaleY;
            j.hipsX = r.hipsX + p.hipsX; j.hipsY = r.hipsY + p.hipsY;
            j.torso = p.torso; j.head = p.head; j.antL = p.antL; j.antR = p.antR;
            j.hair = p.hair - HairHang * (p.torso + p.head + p.rigRot);

            // braços e asas: "positivo = para fora/para cima". Esquerda da tela = horário (-), direita = anti-horário (+)
            j.armLU = -p.armLU; j.armLL = -p.armLL; j.armRU = p.armRU; j.armRL = p.armRL;
            j.wingUL = -p.wingUL; j.wingLL = -p.wingLL; j.wingUR = p.wingUR; j.wingLR = p.wingLR;
            j.wingSU = p.wingSU; j.wingSL = p.wingSL;

            SolveLeg(r.legL, r.hipsX, r.hipsY, j.hipsX, j.hipsY, p.footLX, p.footLY, p.footLRot, j.rigRot,
                out j.thighL, out j.calfL, out j.footL);
            SolveLeg(r.legR, r.hipsX, r.hipsY, j.hipsX, j.hipsY, p.footRX, p.footRY, p.footRRot, j.rigRot,
                out j.thighR, out j.calfR, out j.footR);
            return j;
        }

        static void SolveLeg(QBLegRest leg, float restHipsX, float restHipsY, float hipsX, float hipsY,
            float dx, float dy, float footRot, float rigRot,
            out float thigh, out float calf, out float foot)
        {
            float hx = hipsX + leg.hipX, hy = hipsY + leg.hipY;
            float l1 = (float)Math.Sqrt(leg.kneeX * leg.kneeX + leg.kneeY * leg.kneeY);
            float l2 = (float)Math.Sqrt(leg.ankleX * leg.ankleX + leg.ankleY * leg.ankleY);

            float tx = restHipsX + leg.hipX + leg.kneeX + leg.ankleX + dx;
            float ty = restHipsY + leg.hipY + leg.kneeY + leg.ankleY + dy;

            float cx = tx - hx, cy = ty - hy;
            float d = (float)Math.Sqrt(cx * cx + cy * cy);
            float dMax = (l1 + l2) * 0.99995f; // perto do esticado total (a perna esquerda do desenho já é quase reta)
            float dMin = Math.Abs(l1 - l2) * 1.001f + 0.001f;
            if (d > dMax) { float k = dMax / d; cx *= k; cy *= k; d = dMax; tx = hx + cx; ty = hy + cy; }
            else if (d < dMin)
            {
                if (d < 1e-5f) { cx = 0f; cy = -1f; d = 1f; }
                float k = dMin / d;
                cx *= k; cy *= k; d = dMin;
                tx = hx + cx; ty = hy + cy;
            }

            float bend = leg.bend;
            if (bend == 0f)
            {
                float rcx = leg.kneeX + leg.ankleX, rcy = leg.kneeY + leg.ankleY;
                float cross = rcx * leg.kneeY - rcy * leg.kneeX;
                bend = cross >= 0f ? 1f : -1f;
            }

            float cosA = (l1 * l1 + d * d - l2 * l2) / (2f * l1 * d);
            if (cosA > 1f) cosA = 1f; else if (cosA < -1f) cosA = -1f;
            float A = (float)Math.Acos(cosA);
            float a1 = (float)Math.Atan2(cy, cx) + bend * A;
            float kx = hx + l1 * (float)Math.Cos(a1);
            float ky = hy + l1 * (float)Math.Sin(a1);
            float a2 = (float)Math.Atan2(ty - ky, tx - kx);

            float a1Rest = (float)Math.Atan2(leg.kneeY, leg.kneeX);
            float a2Rest = (float)Math.Atan2(leg.ankleY, leg.ankleX);
            float thighD = Wrap((a1 - a1Rest) * Rad2Deg);
            float totalD = Wrap((a2 - a2Rest) * Rad2Deg);
            thigh = thighD;
            calf = Wrap(totalD - thighD);
            foot = Wrap(footRot - rigRot - totalD);
        }
    }
}

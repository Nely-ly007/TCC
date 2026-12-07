namespace PopAdventure.QueenBee.EditorTools
{
    /// <summary>
    /// Medidas do desenho da Queen Bee (geradas a partir do recorte das suas peças — NÃO edite à mão).
    /// Posições em PIXELS da imagem original (2048x2048, y para BAIXO). O construtor converte para unidades (÷ Ppu, y para cima).
    /// </summary>
    public static class QBRigLayout
    {
        public const string ArtFolderName = "QueenRig";
        public const float Ppu = 530.0f;                      // pixels por unidade das peças (a Queen Bee tem ~3.9 unidades de altura)
        public const float RootX = 957.0f, RootY = 2029.0f;     // pés (origem do Rig)
        public const float HipsX = 905.0f, HipsY = 985.0f;     // quadril (pivô do Torso)

        public struct Part
        {
            public string name;    // nome do GameObject da junta
            public string file;    // sprite (arquivo em Art/QueenRig, sem extensão)
            public string parent;  // junta pai
            public float jointX, jointY;   // articulação (px, imagem original)
            public float pivotX, pivotY;   // mesma articulação, normalizada DENTRO do recorte (y de baixo para cima)
            public int order;      // ordem de desenho (0 = atrás de tudo)

            public Part(string name, string file, string parent, float jx, float jy, float px, float py, int order)
            {
                this.name = name; this.file = file; this.parent = parent;
                jointX = jx; jointY = jy; pivotX = px; pivotY = py; this.order = order;
            }
        }

        /// <summary>Em ordem de hierarquia (pai antes do filho).</summary>
        public static readonly Part[] Parts =
        {
            new Part("Torso", "qbee_torso", "Hips", 905.0f, 985.0f, 0.3929889f, 0.0970043f, 13),
            new Part("Head", "qbee_head", "Torso", 948.0f, 430.0f, 0.4021352f, 0.185567f, 14),
            new Part("Hair", "qbee_hair", "Head", 985.0f, 255.0f, 0.5022355f, 0.8842887f, 4),
            new Part("Antenna_L", "qbee_antenna_l", "Head", 899.0f, 221.0f, 0.9647059f, 0.0655738f, 14),
            new Part("Antenna_R", "qbee_antenna_r", "Head", 998.0f, 216.0f, 0.0338983f, 0.0448718f, 14),
            new Part("ArmL_Upper", "qbee_arml_upper", "Torso", 885.0f, 548.0f, 0.7455621f, 0.8929766f, 11),
            new Part("ArmL_Lower", "qbee_arml_lower", "ArmL_Upper", 803.0f, 778.0f, 0.8130312f, 0.0657534f, 12),
            new Part("ArmR_Upper", "qbee_armr_upper", "Torso", 1170.0f, 520.0f, 0.3394495f, 0.8818898f, 16),
            new Part("ArmR_Lower", "qbee_armr_lower", "ArmR_Upper", 1226.0f, 828.0f, 0.0804196f, 0.0751445f, 15),
            new Part("WingUpper_L", "qbee_wingupper_l", "Torso", 868.0f, 505.0f, 0.992629f, 0.057508f, 2),
            new Part("WingUpper_R", "qbee_wingupper_r", "Torso", 1182.0f, 540.0f, 0.0079365f, 0.122449f, 3),
            new Part("WingLower_L", "qbee_winglower_l", "Torso", 800.0f, 690.0f, 0.9864865f, 0.5578231f, 0),
            new Part("WingLower_R", "qbee_winglower_r", "Torso", 1205.0f, 705.0f, 0.0160428f, 0.488f, 1),
            new Part("LegL_Thigh", "qbee_legl_thigh", "Hips", 712.0f, 960.0f, 0.4897959f, 0.7776074f, 5),
            new Part("LegL_Calf", "qbee_legl_calf", "LegL_Thigh", 705.0f, 1400.0f, 0.6054422f, 0.9931818f, 6),
            new Part("LegL_Foot", "qbee_legl_foot", "LegL_Calf", 688.0f, 1790.0f, 0.6821705f, 0.9860465f, 7),
            new Part("LegR_Thigh", "qbee_legr_thigh", "Hips", 975.0f, 1010.0f, 0.4575646f, 0.8771626f, 8),
            new Part("LegR_Calf", "qbee_legr_calf", "LegR_Thigh", 1055.0f, 1450.0f, 0.2058824f, 0.947644f, 9),
            new Part("LegR_Foot", "qbee_legr_foot", "LegR_Calf", 1225.0f, 1765.0f, 0.2008929f, 0.9335664f, 10),
        };
    }
}

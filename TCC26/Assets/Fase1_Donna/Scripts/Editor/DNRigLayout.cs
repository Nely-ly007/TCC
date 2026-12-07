namespace PopAdventure.Fase1.EditorTools
{
    /// <summary>
    /// Medidas do desenho da Donna (geradas a partir do recorte das peças — NÃO edite à mão).
    /// Posições em PIXELS da imagem de 1200x1200 JÁ ESPELHADA (a Donna olha para a DIREITA), y para BAIXO.
    /// O construtor converte para unidades (÷ Ppu, y para cima). Peças sem arquivo (file = "") são só juntas (os pés).
    /// </summary>
    public static class DNRigLayout
    {
        public const string ArtFolderName = "DonnaRig";
        public const float Ppu = 300.0f;                      // pixels por unidade das peças (a Donna tem ~3.9 unidades de altura)
        public const float RootX = 604.0f, RootY = 1182.0f;     // pés (origem do Rig)
        public const float HipsX = 643.0f, HipsY = 560.0f;     // quadril (pivô do Torso)

        public struct Part
        {
            public string name;    // nome do GameObject da junta
            public string file;    // sprite (arquivo em Art/DonnaRig, sem extensão); vazio = junta sem sprite
            public string parent;  // junta pai
            public float jointX, jointY;   // articulação (px, imagem espelhada)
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
            new Part("Torso", "dn_torso", "Hips", 643.0f, 560.0f, 0.5213270f, 0.0899183f, 7),
            new Part("Head", "dn_head", "Torso", 637.0f, 258.0f, 0.4800000f, 0.0840336f, 10),
            new Part("Hair", "dn_hair", "Head", 637.0f, 262.0f, 0.5796178f, 0.2317460f, 0),
            new Part("ArmL_Upper", "dn_arml_upper", "Torso", 531.0f, 345.0f, 0.4545455f, 0.8659794f, 8),
            new Part("ArmL_Lower", "dn_arml_lower", "ArmL_Upper", 542.0f, 484.0f, 0.6885246f, 0.9886364f, 9),
            new Part("ArmR_Upper", "dn_armr_upper", "Torso", 659.0f, 322.0f, 0.3544304f, 0.7202797f, 5),
            new Part("ArmR_Lower", "dn_armr_lower", "ArmR_Upper", 706.0f, 420.0f, 0.1585366f, 0.0755556f, 6),
            new Part("LegL_Thigh", "dn_legl_thigh", "Hips", 613.0f, 588.0f, 0.4195804f, 0.7368421f, 4),
            new Part("LegL_Calf", "dn_legl_calf", "LegL_Thigh", 667.0f, 790.0f, 0.8976898f, 0.9611650f, 3),
            new Part("LegL_Foot", "", "LegL_Calf", 507.0f, 1138.0f, 0.5000000f, 0.5000000f, 12),
            new Part("LegR_Thigh", "dn_legr_thigh", "Hips", 697.0f, 584.0f, 0.5377358f, 0.7352025f, 2),
            new Part("LegR_Calf", "dn_legr_calf", "LegR_Thigh", 706.0f, 806.0f, 0.6082474f, 0.9835165f, 1),
            new Part("LegR_Foot", "", "LegR_Calf", 709.0f, 1130.0f, 0.5000000f, 0.5000000f, 11),
        };
    }
}

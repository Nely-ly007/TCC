// GERADO por tools/boss_prep.py - NAO EDITE A MAO (rode o script de novo).
// Layout do rig da Lady in Red: junta de cada osso relativa ao pai (em unidades) e ordem de desenho.
namespace PopAdventure.MayhemTheatre
{
    /// <summary>Layout gerado a partir da arte (fonte unica dos pivots/juntas). Usado pelo builder do prefab e pelos testes.</summary>
    public static class MTBossRigLayout
    {
        /// <summary>Pixels por unidade dos sprites (arte reduzida a 50%%): 400 px da arte original = 1 unidade.</summary>
        public const float Ppu = 200.0f;
        public const float ArtPxPerUnit = 400.0f;
        public const float RigHeight = 4.928f;  // altura total (cabelo ate o sapato) em unidades

        public struct Bone
        {
            public string name;     // nome do GameObject (e do osso em MTBossRigMotion.Bone)
            public int parent;      // indice do pai (-1 = filho direto da raiz do prefab)
            public float x, y;      // posicao local da junta relativa a junta do pai (unidades)
            public int order;       // ordem de desenho dentro do SortingGroup (-1 = sem sprite)
            public string sprite;   // PNG em Sprites/boss_ladyinred (sem extensao); null = sem sprite
            public string white;    // silhueta branca (brilho/flash)
            public Bone(string n, int p, float x, float y, int o, string s, string w)
            { name = n; parent = p; this.x = x; this.y = y; order = o; sprite = s; white = w; }
        }

        public struct FxPoint
        {
            public string name; public int parent; public float x, y;
            public FxPoint(string n, int p, float x, float y) { name = n; parent = p; this.x = x; this.y = y; }
        }

        public static readonly Bone[] Bones = new Bone[]
        {
            new Bone("Rig", -1, 0.00000f, 0.00000f, -1, null, null),
            new Bone("Hips", 0, -0.05000f, 2.69750f, -1, null, null),
            new Bone("Cape1", 1, -0.07500f, 0.40000f, 2, "lir_cape1", "lir_cape1_w"),
            new Bone("Cape2", 2, 0.05000f, -1.15000f, 1, "lir_cape2", "lir_cape2_w"),
            new Bone("Cape3", 3, 0.07500f, -1.00000f, 0, "lir_cape3", "lir_cape3_w"),
            new Bone("Skirt", 1, 0.00000f, 0.67500f, 14, "lir_skirt", "lir_skirt_w"),
            new Bone("ThighL", 1, -0.46250f, 0.00000f, 13, "lir_thighl", "lir_thighl_w"),
            new Bone("CalfL", 6, -0.06500f, -0.89500f, 16, "lir_calfl", "lir_calfl_w"),
            new Bone("ThighR", 1, -0.05000f, -0.06250f, 12, "lir_thighr", "lir_thighr_w"),
            new Bone("CalfR", 8, 0.21500f, -0.81000f, 15, "lir_calfr", "lir_calfr_w"),
            new Bone("Torso", 1, 0.01250f, 0.73750f, 6, "lir_torso", "lir_torso_w"),
            new Bone("Head", 10, 0.31750f, 0.78250f, 4, "lir_head", "lir_head_w"),
            new Bone("HairLow", 11, -0.00500f, -0.29500f, 3, "lir_hairlow", "lir_hairlow_w"),
            new Bone("ArmL_Upper", 10, -0.06250f, 0.45000f, 5, "lir_arml_upper", "lir_arml_upper_w"),
            new Bone("ArmL_Fore", 13, -0.28750f, -0.33250f, 7, "lir_arml_fore", "lir_arml_fore_w"),
            new Bone("ArmL_Hand", 14, -0.11250f, 0.51500f, 8, "lir_arml_hand", "lir_arml_hand_w"),
            new Bone("ArmR_Upper", 10, 0.56250f, 0.43750f, 9, "lir_armr_upper", "lir_armr_upper_w"),
            new Bone("ArmR_Fore", 16, 0.39500f, -0.44500f, 10, "lir_armr_fore", "lir_armr_fore_w"),
            new Bone("ArmR_Hand", 17, 0.23000f, 0.47500f, 11, "lir_armr_hand", "lir_armr_hand_w"),
        };

        public static readonly FxPoint[] FxPoints = new FxPoint[]
        {
            new FxPoint("Fx_HandL", 15, 0.05500f, 0.28000f),
            new FxPoint("Fx_HandR", 18, -0.27500f, 0.14500f),
            new FxPoint("Fx_Chest", 10, 0.25000f, 0.48750f),
            new FxPoint("Fx_Feet", 0, 0.00000f, 0.00000f),
            new FxPoint("Fx_Eye", 11, -0.12500f, 0.27500f),
            new FxPoint("Fx_Rose", 10, 0.28750f, 0.67500f),
        };

        /// <summary>Hurtbox (trigger) em coordenadas da raiz (pes): tronco + saia + cabeca + coxas, sem a cauda.</summary>
        public static readonly float[] Hurtbox = new float[] { -0.0250f, 3.3600f, 1.4500f, 3.1250f }; // offX, offY, sizeX, sizeY
    }
}

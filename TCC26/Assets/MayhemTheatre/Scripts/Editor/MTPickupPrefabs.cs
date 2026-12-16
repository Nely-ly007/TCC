using UnityEditor;
using UnityEngine;

namespace PopAdventure.MayhemTheatre.EditorTools
{
    /// <summary>Cria (uma vez) os prefabs de coletáveis da Fase 4: MT_Vinyl, MT_HealNote, MT_Fragment. Todos já saem com MTPickup + trigger + tag/layer.</summary>
    public static class MTPickupPrefabs
    {
        public static GameObject Vinyl() { return Make("MT_Vinyl", "mt_vinyl_bw", MTPickup.PickupKind.Vinyl, 0.8f); }
        public static GameObject HealNote() { return Make("MT_HealNote", "mt_note_heal", MTPickup.PickupKind.Note, 0.7f); }
        public static GameObject Fragment() { return Make("MT_Fragment", "mt_fragment_gold", MTPickup.PickupKind.Fragment, 1.2f); }

        public static void EnsureAll()
        {
            Vinyl();
            HealNote();
            Fragment();
            AssetDatabase.SaveAssets();
        }

        static GameObject Make(string prefabName, string spriteName, MTPickup.PickupKind kind, float diameter)
        {
            MTAssetSetup.EnsureFolder(MTPaths.Prefabs);
            string path = MTPaths.Prefabs + "/" + prefabName + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            Sprite sp = MTAssetSetup.LoadSprite("collectibles", spriteName);
            GameObject go = MTPickupFactory.Create(kind, Vector3.zero, null, sp, Color.white, diameter);
            go.name = prefabName;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }
    }
}

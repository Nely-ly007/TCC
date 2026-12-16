using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopAdventure.MayhemTheatre.EditorTools
{
    /// <summary>
    /// Monta o prefab da Lady in Red (visual + rig procedural) a partir das 16 peças recortadas em Sprites/boss_ladyinred.
    /// Menu: POP ADVENTURE ▸ Mayhem Theatre ▸ Boss - Criar prefab da Lady in Red.
    /// Hierarquia: MT_Boss_LadyInRed (raiz = pés, SortingGroup, hurtbox trigger, MTBossRig) ▸ Rig ▸ Hips ▸ (Torso ▸ Head/Braços, Coxas ▸ Canelas, Saia, Capa1..3) + Fx_*.
    /// </summary>
    public static class MTBossRigBuilder
    {
        public const string PrefabName = "MT_Boss_LadyInRed";
        public const string Category = "boss_ladyinred";

        static string PrefabPath { get { return MTPaths.Prefabs + "/" + PrefabName + ".prefab"; } }

        [MenuItem("POP ADVENTURE/Mayhem Theatre/Boss - Criar prefab da Lady in Red")]
        static void Menu()
        {
            GameObject p = EnsurePrefab(true);
            if (p != null)
            {
                Selection.activeObject = p;
                EditorGUIUtility.PingObject(p);
            }
        }

        [MenuItem("POP ADVENTURE/Mayhem Theatre/Boss - Testar animacao (poe na cena e toca)")]
        static void MenuTest()
        {
            GameObject prefab = EnsurePrefab(false);
            if (prefab == null) return;
            GameObject inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null) return;
            inst.name = PrefabName + "_TESTE";
            inst.transform.position = Vector3.zero;
            MTBossRig rig = inst.GetComponent<MTBossRig>();
            if (rig != null) rig.demoLoop = true;
            Undo.RegisterCreatedObjectUndo(inst, "Lady in Red (teste)");
            Selection.activeGameObject = inst;
            EditorUtility.DisplayDialog("Lady in Red",
                "Coloquei a boss na cena em (0,0) com o 'Demo Loop' ligado.\n\nDê Play: ela faz intro, os 6 ataques, vulnerável, dano, 2 transformações e morte, em loop (64 BPM).\nDepois apague o objeto " + inst.name + " da cena.", "OK");
        }

        /// <summary>Devolve o prefab da Lady in Red; cria se não existir. Nunca sobrescreve sem confirmação (askConfirm=false nunca sobrescreve).</summary>
        public static GameObject EnsurePrefab(bool askConfirm)
        {
            MTAssetSetup.EnsureFolder(MTPaths.Prefabs);
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                if (!askConfirm) return existing;
                if (!EditorUtility.DisplayDialog("Lady in Red",
                        "O prefab " + PrefabName + " já existe.\nRecriar do zero? (alterações feitas à mão nele serão perdidas)", "Recriar", "Manter"))
                    return existing;
            }

            if (!AllSpritesLoad())
            {
                MTAssetSetup.Run(false); // aplica PPU/pivô de TODOS os manifestos (inclui MT_SpriteManifest_Boss.json)
                if (!AllSpritesLoad())
                {
                    Debug.LogError("[Mayhem Theatre] Faltam sprites em " + MTPaths.Sprites + "/" + Category +
                                   " (esperado: lir_*.png e lir_*_w.png). Copie a pasta Sprites inteira do pacote.");
                    return existing;
                }
            }

            GameObject root = Build();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Mayhem Theatre] Prefab da Lady in Red criado: " + PrefabPath);
            return prefab;
        }

        static bool AllSpritesLoad()
        {
            for (int i = 0; i < MTBossRigLayout.Bones.Length; i++)
            {
                MTBossRigLayout.Bone b = MTBossRigLayout.Bones[i];
                if (b.sprite != null && MTAssetSetup.LoadSprite(Category, b.sprite) == null) return false;
                if (b.white != null && MTAssetSetup.LoadSprite(Category, b.white) == null) return false;
            }
            return true;
        }

        static GameObject Build()
        {
            int n = (int)MTBone.Count;
            GameObject root = new GameObject(PrefabName);

            SortingGroup sg = root.AddComponent<SortingGroup>();
            sg.sortingOrder = 3;

            float[] hb = MTBossRigLayout.Hurtbox;
            BoxCollider2D hurt = root.AddComponent<BoxCollider2D>();
            hurt.isTrigger = true;
            hurt.offset = new Vector2(hb[0], hb[1]);
            hurt.size = new Vector2(hb[2], hb[3]);

            Transform[] bones = new Transform[n];
            SpriteRenderer[] main = new SpriteRenderer[n];
            SpriteRenderer[] overlay = new SpriteRenderer[n];

            for (int i = 0; i < n; i++)
            {
                MTBossRigLayout.Bone lb = MTBossRigLayout.Bones[i];
                GameObject go = new GameObject(lb.name);
                Transform parent = lb.parent < 0 ? root.transform : bones[lb.parent];
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(lb.x, lb.y, 0f);
                bones[i] = go.transform;

                if (lb.sprite == null) continue;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = MTAssetSetup.LoadSprite(Category, lb.sprite);
                sr.sortingOrder = lb.order * 2;
                main[i] = sr;

                if (lb.white != null)
                {
                    GameObject ov = new GameObject("Overlay");
                    ov.transform.SetParent(go.transform, false);
                    SpriteRenderer osr = ov.AddComponent<SpriteRenderer>();
                    osr.sprite = MTAssetSetup.LoadSprite(Category, lb.white);
                    osr.sortingOrder = lb.order * 2 + 1;
                    osr.color = new Color(1f, 1f, 1f, 0f);
                    osr.enabled = false;
                    overlay[i] = osr;
                }
            }

            Transform fxHandL = null, fxHandR = null, fxChest = null, fxFeet = null, fxEye = null, fxRose = null;
            for (int j = 0; j < MTBossRigLayout.FxPoints.Length; j++)
            {
                MTBossRigLayout.FxPoint fp = MTBossRigLayout.FxPoints[j];
                GameObject go = new GameObject(fp.name);
                go.transform.SetParent(bones[fp.parent], false);
                go.transform.localPosition = new Vector3(fp.x, fp.y, 0f);
                switch (fp.name)
                {
                    case "Fx_HandL": fxHandL = go.transform; break;
                    case "Fx_HandR": fxHandR = go.transform; break;
                    case "Fx_Chest": fxChest = go.transform; break;
                    case "Fx_Feet": fxFeet = go.transform; break;
                    case "Fx_Eye": fxEye = go.transform; break;
                    case "Fx_Rose": fxRose = go.transform; break;
                }
            }

            root.AddComponent<MTBossBody>();
            MTBossRig rig = root.AddComponent<MTBossRig>();
            rig.bones = bones;
            rig.main = main;
            rig.overlay = overlay;
            rig.fxHandL = fxHandL; rig.fxHandR = fxHandR; rig.fxChest = fxChest;
            rig.fxFeet = fxFeet; rig.fxEye = fxEye; rig.fxRose = fxRose;
            return root;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using PopAdventure.Fase1;
using Object = UnityEngine.Object;

namespace PopAdventure.Fase1.EditorTools
{
    /// <summary>
    /// Monta a Donna com as PEÇAS do seu desenho (Art/DonnaRig/dn_*.png) e liga a animação automática (DNRig).
    ///
    /// Menus (Pop Adventure > Fase 1):
    ///   1) Criar Donna (Rig Procedural)            — configura as 11 peças (PPU 300, pivô = articulação) e cria/atualiza o prefab
    ///                                                    Assets/Fase1_Donna/Prefabs/DonnaRig_Visual.prefab
    ///   2) Colocar Donna no objeto selecionado     — instancia o prefab como filho "Visual" do boss que está selecionado na cena
    ///                                                    e desliga o SpriteRenderer/Animator antigo dele
    ///   3) Criar cena de teste (demo)                  — cena nova com a Donna sozinha passando por todas as animações
    /// </summary>
    public static class DNRigBuilder
    {
        public const string Root = "Assets/Fase1_Donna";
        public const string ArtFolder = Root + "/Art/" + DNRigLayout.ArtFolderName;
        public const string PrefabFolder = Root + "/Prefabs";
        public const string PrefabName = "DonnaRig_Visual";
        public const string SceneFolder = Root + "/Scenes";
        const string Tag = "[Fase1] ";

        static string PrefabPath { get { return PrefabFolder + "/" + PrefabName + ".prefab"; } }

        // ------------------------------------------------------------------ menus
        [MenuItem("Pop Adventure/Fase 1/Criar Donna (Rig Procedural)")]
        public static void MenuBuild()
        {
            try { Build(); }
            catch (System.Exception e) { Debug.LogError(Tag + "Erro ao montar a Donna: " + e); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Pop Adventure/Fase 1/Colocar Donna no objeto selecionado")]
        public static void MenuApplyToSelection()
        {
            GameObject target = Selection.activeGameObject;
            if (target == null)
            {
                EditorUtility.DisplayDialog("Donna", "Selecione na Hierarquia o objeto do boss da Fase 1 (a raiz, com os pés na origem) e rode de novo.", "OK");
                return;
            }
            if (EditorUtility.IsPersistent(target))
            {
                EditorUtility.DisplayDialog("Donna",
                    "Selecione o boss na HIERARQUIA da cena (ou abra o prefab do boss) — não um arquivo da janela Project.", "OK");
                return;
            }
            if (target.GetComponent<DNRig>() != null)
            {
                EditorUtility.DisplayDialog("Donna",
                    "Você selecionou o próprio 'Visual' da Donna. Selecione o objeto PAI (a raiz do boss) e rode de novo.", "OK");
                return;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                if (!EditorUtility.DisplayDialog("Donna", "O prefab ainda não existe. Criar agora?", "Criar", "Cancelar")) return;
                try { if (!Build()) return; }
                finally { EditorUtility.ClearProgressBar(); }
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) return;
            }

            // já tem uma Donna? troca
            DNRig old = target.GetComponentInChildren<DNRig>(true);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, target.transform);
            Undo.RegisterCreatedObjectUndo(inst, "Colocar Donna");
            inst.name = "Visual";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            // mantém a escala do prefab: o Visual da Donna nasce com Scale X = -1 (as peças são espelhadas => ela olha para a ESQUERDA)
            inst.transform.localScale = prefab.transform.localScale;

            // desliga o visual antigo do boss (sprite/animator na própria raiz)
            List<string> disabled = new List<string>();
            SpriteRenderer sr = target.GetComponent<SpriteRenderer>();
            if (sr != null && sr.enabled) { Undo.RecordObject(sr, "Desligar sprite antigo"); sr.enabled = false; disabled.Add("SpriteRenderer"); }
            Animator an = target.GetComponent<Animator>();
            if (an != null && an.enabled) { Undo.RecordObject(an, "Desligar animator antigo"); an.enabled = false; disabled.Add("Animator"); }

            Selection.activeGameObject = inst;
            EditorSceneManager.MarkSceneDirty(target.scene);
            Debug.Log(Tag + "Donna colocada em '" + target.name + "/Visual'. "
                      + (disabled.Count > 0 ? "Desligado no objeto antigo: " + string.Join(", ", disabled.ToArray()) + ". " : "")
                      + "Ela nasce olhando para a ESQUERDA (Visual com Scale X = -1: normal). "
                      + "Se o boss tinha OUTROS filhos de sprite (ex.: um 'Sprite' antigo), desative-os na mão. "
                      + "Chame DNRig.PlayIntro()/PlayPoint()/PlaySkateThrow()/... a partir do seu script do boss.", inst);
        }

        [MenuItem("Pop Adventure/Fase 1/Criar cena de teste (demo)")]
        public static void MenuDemoScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                if (!EditorUtility.DisplayDialog("Donna", "O prefab ainda não existe. Criar agora?", "Criar", "Cancelar")) return;
                try { if (!Build()) return; }
                finally { EditorUtility.ClearProgressBar(); }
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 3.3f;
                cam.transform.position = new Vector3(0f, 2.05f, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.22f, 0.12f, 0.30f);
            }

            GameObject holder = new GameObject("Donna_Demo");
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            inst.name = "Visual";
            inst.transform.localPosition = Vector3.zero;
            DNRig rig = inst.GetComponent<DNRig>();
            if (rig != null)
            {
                SetBool(rig, "demoLoop", true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
                EditorUtility.SetDirty(rig);
            }

            EnsureFolder(SceneFolder);
            string path = SceneFolder + "/Donna_Demo.unity";
            EditorSceneManager.SaveScene(scene, path);
            Selection.activeGameObject = holder;
            Debug.Log(Tag + "Cena de teste criada: " + path + ". Dê Play: a Donna passa por todas as animações (texto no canto da tela).");
        }

        // ------------------------------------------------------------------ importador das peças
        /// <summary>Configura as 11 peças como sprites com pivô na articulação. Devolve false se faltar alguma.</summary>
        public static bool ConfigureImporters()
        {
            List<string> missing = new List<string>();
            DNRigLayout.Part[] parts = DNRigLayout.Parts;
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i].file)) continue;     // junta sem sprite (os pés)
                string path = ArtFolder + "/" + parts[i].file + ".png";
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) { missing.Add(parts[i].file + ".png"); continue; }

                Vector2 pivot = new Vector2(parts[i].pivotX, parts[i].pivotY);
                TextureImporterSettings s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                bool same = ti.textureType == TextureImporterType.Sprite
                            && ti.spriteImportMode == SpriteImportMode.Single
                            && Mathf.Approximately(ti.spritePixelsPerUnit, DNRigLayout.Ppu)
                            && s.spriteAlignment == (int)SpriteAlignment.Custom
                            && Vector2.Distance(s.spritePivot, pivot) < 0.0005f
                            && ti.filterMode == FilterMode.Bilinear
                            && !ti.mipmapEnabled
                            && ti.textureCompression == TextureImporterCompression.Uncompressed;
                if (same) continue;

                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = DNRigLayout.Ppu;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;

                ti.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Custom;
                s.spritePivot = pivot;
                s.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(s);
                ti.SaveAndReimport();
            }

            if (missing.Count > 0)
            {
                string msg = "Faltam peças em " + ArtFolder + ":\n• " + string.Join("\n• ", missing.ToArray())
                             + "\n\nCopie a pasta Fase1_Donna inteira (com Art/DonnaRig) para dentro de Assets.";
                Debug.LogError(Tag + msg);
                EditorUtility.DisplayDialog("Donna", msg, "OK");
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ prefab
        /// <summary>Cria ou atualiza o prefab DonnaRig_Visual. Se já existe, mantém o componente DNRig (e o que você ajustou nele) e refaz as peças.</summary>
        public static bool Build()
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder))
            {
                EditorUtility.DisplayDialog("Donna",
                    "Pasta " + ArtFolder + " não encontrada. Copie a pasta Fase1_Donna inteira para dentro de Assets.", "OK");
                return false;
            }

            EditorUtility.DisplayProgressBar("Donna", "Configurando as peças...", 0.2f);
            if (!ConfigureImporters()) return false;
            AssetDatabase.Refresh();

            EnsureFolder(PrefabFolder);
            string path = PrefabPath;
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;

            EditorUtility.DisplayProgressBar("Donna", "Montando o rig...", 0.6f);
            if (exists)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ApplyRig(contents);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            else
            {
                GameObject root = new GameObject(PrefabName);
                // Scale X = -1: as peças da Donna foram espelhadas (olham para a DIREITA); com -1 na tela ela olha para a ESQUERDA,
                // que é o padrão de todos os bosses (ficam no fim da fase e o player chega pela esquerda).
                root.transform.localScale = new Vector3(-1f, 1f, 1f);
                ApplyRig(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(Tag + "Donna com rig procedural " + (exists ? "ATUALIZADA" : "CRIADA") + ": " + path
                      + ". Teste rápido: menu Pop Adventure > Fase 1 > Criar cena de teste (demo), ou arraste o prefab para uma cena vazia, marque 'Demo Loop' no DNRig e dê Play.");
            return true;
        }

        /// <summary>Refaz a hierarquia de juntas dentro de 'root' (origem nos PÉS) e liga o DNRig + SortingGroup.</summary>
        static void ApplyRig(GameObject root)
        {
            // 1) limpa o que havia (mantém o DNRig e o SortingGroup do root)
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            SortingGroup sg = root.GetComponent<SortingGroup>();
            if (sg == null) { sg = root.AddComponent<SortingGroup>(); sg.sortingOrder = 2; }
            DNRig rig = root.GetComponent<DNRig>();
            if (rig == null) rig = root.AddComponent<DNRig>();

            // 2) Rig (pés) -> Hips -> peças
            GameObject rigGo = NewChild(root.transform, "Rig", Vector3.zero);
            Vector3 hipsLocal = new Vector3(
                (DNRigLayout.HipsX - DNRigLayout.RootX) / DNRigLayout.Ppu,
                (DNRigLayout.RootY - DNRigLayout.HipsY) / DNRigLayout.Ppu, 0f);
            GameObject hips = NewChild(rigGo.transform, "Hips", hipsLocal);

            Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
            Dictionary<string, Vector2> jointPx = new Dictionary<string, Vector2>();
            joints["Hips"] = hips.transform;
            jointPx["Hips"] = new Vector2(DNRigLayout.HipsX, DNRigLayout.HipsY);

            DNRigLayout.Part[] parts = DNRigLayout.Parts;
            for (int i = 0; i < parts.Length; i++)
            {
                DNRigLayout.Part p = parts[i];
                Transform parent;
                Vector2 parentPx;
                if (!joints.TryGetValue(p.parent, out parent) || !jointPx.TryGetValue(p.parent, out parentPx))
                {
                    Debug.LogError(Tag + "Peça '" + p.name + "': pai '" + p.parent + "' ainda não foi criado (ordem do layout).");
                    continue;
                }
                Vector3 local = new Vector3(
                    (p.jointX - parentPx.x) / DNRigLayout.Ppu,
                    -(p.jointY - parentPx.y) / DNRigLayout.Ppu, 0f);
                GameObject go = NewChild(parent, p.name, local);
                if (!string.IsNullOrEmpty(p.file))
                {
                    SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "/" + p.file + ".png");
                    if (sr.sprite == null) Debug.LogWarning(Tag + "Sprite não encontrado: " + p.file);
                    sr.sortingOrder = p.order;
                }
                joints[p.name] = go.transform;
                jointPx[p.name] = new Vector2(p.jointX, p.jointY);
            }

            // ponto de saída dos patins: no chão, na frente dela (referencial do Rig; vira junto com o Visual)
            NewChild(rigGo.transform, "SkateSpawn", new Vector3(1.15f, 0.12f, 0f));

            // 3) DNRig: liga as juntas pelos nomes
            rig.AutoAssignJoints();
            EditorUtility.SetDirty(rig);
            EditorUtility.SetDirty(root);
        }

        // ------------------------------------------------------------------ utilidades
        static GameObject NewChild(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        static void SetBool(Object target, string field, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning(Tag + "Campo não encontrado: " + target.GetType().Name + "." + field); return; }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}

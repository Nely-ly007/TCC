using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace PopAdventure.MayhemTheatre.EditorTools
{
    /// <summary>
    /// Resolve Tags e Layers da Fase 4 (REAPROVEITA as que o seu projeto já tem; cria só o que faltar), grava
    /// Assets/MayhemTheatre/Resources/MTSettings.asset e prepara o Player (MT Player Hook) e o prefab do projétil (MT Damage Source).
    /// Menu: POP ADVENTURE ▸ Mayhem Theatre ▸ Tags, Layers e Player
    /// </summary>
    public static class MTTagSetup
    {
        const string SettingsPath = MTPaths.Root + "/Resources/MTSettings.asset";

        [MenuItem("POP ADVENTURE/Mayhem Theatre/Tags, Layers e Player")]
        static void Menu()
        {
            EnsureAll();
            PreparePlayerAndProjectile(true);
        }

        public static MTSettings EnsureAll()
        {
            MTAssetSetup.EnsureFolder(MTPaths.Root + "/Resources");
            MTSettings s = AssetDatabase.LoadAssetAtPath<MTSettings>(SettingsPath);
            if (s == null)
            {
                s = ScriptableObject.CreateInstance<MTSettings>();
                AssetDatabase.CreateAsset(s, SettingsPath);
            }

            StringBuilder log = new StringBuilder("[Mayhem Theatre] Tags e Layers:\n");

            s.tagEnemy = Tag("Enemy", new[] { "Enemy", "Enemies", "Inimigo", "Inimigos" }, log);
            s.tagBoss = Tag("Boss", new[] { "Boss", "Chefe" }, log);
            s.tagPickup = Tag("Collectible", new[] { "Collectible", "Collectable", "Vinyl", "Vinil", "Pickup", "Coletavel", "Item" }, log);
            s.tagGround = Tag("Ground", new[] { "Ground", "Chao", "Floor", "Terrain" }, log);
            s.tagHazard = Tag("Hazard", new[] { "Hazard", "Trap", "Armadilha", "Spike" }, log);
            s.tagPlayerShot = Tag("PlayerShot", new[] { "PlayerShot", "PlayerProjectile", "Projectile", "Projetil", "Bullet" }, log);
            s.tagPlayer = "Player";

            s.layerEnemy = Layer("Enemy", new[] { "Enemy", "Enemies", "Inimigo", "Inimigos" }, log);
            s.layerBoss = s.layerEnemy;
            s.layerPickup = Layer("Pickup", new[] { "Collectible", "Collectable", "Vinyl", "Vinil", "Pickup", "Coletavel", "Item" }, log);
            s.layerGround = Layer("Ground", new[] { "Ground", "Chao", "Floor", "Terrain" }, log);
            s.layerHazard = Layer("Hazard", new[] { "Hazard", "Trap", "Armadilha", "Spike" }, log);
            s.layerPlayerShot = Layer("PlayerShot", new[] { "PlayerShot", "PlayerProjectile", "Projectile", "Projetil", "Bullet" }, log);
            string pl = FindExisting(InternalEditorUtility.layers, new[] { "Player" });
            s.layerPlayer = pl != null ? pl : "";

            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            MTSettings.ResetCache();
            Debug.Log(log.ToString());
            return s;
        }

        // ------------------------------------------------------------ Player e projétil
        public static void PreparePlayerAndProjectile(bool askConfirm)
        {
            MTSettings st = MTSettings.Get();
            StringBuilder log = new StringBuilder("[Mayhem Theatre] Player e projétil:\n");

            GameObject player = null;
            try { player = GameObject.FindWithTag(st.tagPlayer); }
            catch (UnityException) { player = null; }

            if (player == null) log.AppendLine("  Player: nenhum objeto com a tag '" + st.tagPlayer + "' na cena aberta. Abra a cena da fase e rode de novo (ou adicione 'MT Player Hook' ao Player à mão).");
            else if (player.GetComponent<MTPlayerHook>() == null)
            {
                Undo.AddComponent<MTPlayerHook>(player);
                log.AppendLine("  Player '" + player.name + "': adicionei MT Player Hook. Ligue onDamaged/onDied à sua vida (ou deixe 'Use Internal Health' ligado).");
            }
            else log.AppendLine("  Player '" + player.name + "': MT Player Hook já está lá.");

            List<string> paths = FindProjectilePrefabs();
            if (paths.Count == 0)
            {
                log.AppendLine("  Projétil: não achei nenhum prefab com nome/script de projétil. Adicione MT Damage Source ao seu prefab à mão (dano 10).");
                Debug.Log(log.ToString());
                return;
            }

            StringBuilder names = new StringBuilder();
            for (int i = 0; i < paths.Count; i++) names.AppendLine("  " + paths[i]);

            bool go = true;
            if (askConfirm)
                go = EditorUtility.DisplayDialog("Mayhem Theatre",
                    "Vou adicionar o componente MT Damage Source (dano 10) aos prefabs abaixo, para os inimigos e o boss da Fase 4 reconhecerem o seu tiro. Nada mais neles muda.\n\n" + names, "Adicionar", "Pular");

            if (go)
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    GameObject root = PrefabUtility.LoadPrefabContents(paths[i]);
                    if (root == null) continue;
                    if (root.GetComponent<MTDamageSource>() == null)
                    {
                        MTDamageSource d = root.AddComponent<MTDamageSource>();
                        d.damage = 10f;
                        d.destroyOnHit = false; // o seu script de projétil já se destrói
                        PrefabUtility.SaveAsPrefabAsset(root, paths[i]);
                        log.AppendLine("  MT Damage Source adicionado em " + paths[i]);
                    }
                    else log.AppendLine("  " + paths[i] + ": já tinha MT Damage Source.");
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            else log.AppendLine("  Projétil: pulado (sem MT Damage Source os inimigos ainda reconhecem nomes como Projectile/MusicNote/Melody).");
            Debug.Log(log.ToString());
        }

        static List<string> FindProjectilePrefabs()
        {
            string[] strong = { "projectile", "projetil", "musicnote", "music_note", "melody", "melodia", "bullet", "notamusical", "nota_musical" };
            List<string> res = new List<string>();
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/") || path.StartsWith(MTPaths.Root)) continue;
                string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (n.Contains("enemy") || n.Contains("inimigo") || n.Contains("boss")) continue;

                bool match = false;
                for (int k = 0; k < strong.Length && !match; k++) if (n.Contains(strong[k])) match = true;
                if (!match)
                {
                    GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (g != null)
                    {
                        MonoBehaviour[] mbs = g.GetComponents<MonoBehaviour>();
                        for (int m = 0; m < mbs.Length && !match; m++)
                        {
                            if (mbs[m] == null) continue;
                            string tn = mbs[m].GetType().Name.ToLowerInvariant();
                            if (tn.Contains("projectile") || tn.Contains("projetil") || tn.Contains("bullet")) match = true;
                        }
                    }
                }
                if (match) res.Add(path);
            }
            return res;
        }

        // ------------------------------------------------------------ tags / layers
        static string Tag(string create, string[] candidates, StringBuilder log)
        {
            string found = FindExisting(InternalEditorUtility.tags, candidates);
            if (found != null) { log.AppendLine("  tag '" + found + "': já existia (reaproveitada)"); return found; }
            SerializedObject tm = TagManager();
            if (tm == null) { log.AppendLine("  tag '" + create + "': não consegui abrir o TagManager (crie à mão)"); return create; }
            SerializedProperty tags = tm.FindProperty("tags");
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = create;
            tm.ApplyModifiedProperties();
            log.AppendLine("  tag '" + create + "': criada");
            return create;
        }

        static string Layer(string create, string[] candidates, StringBuilder log)
        {
            string found = FindExisting(InternalEditorUtility.layers, candidates);
            if (found != null) { log.AppendLine("  layer '" + found + "': já existia (reaproveitada)"); return found; }
            SerializedObject tm = TagManager();
            if (tm != null)
            {
                SerializedProperty layers = tm.FindProperty("layers");
                for (int i = 8; i < layers.arraySize && i < 32; i++)
                {
                    SerializedProperty e = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(e.stringValue))
                    {
                        e.stringValue = create;
                        tm.ApplyModifiedProperties();
                        log.AppendLine("  layer '" + create + "': criada no slot " + i);
                        return create;
                    }
                }
            }
            log.AppendLine("  AVISO: sem slot de layer livre para '" + create + "' (esse papel ficará só com tag).");
            return "";
        }

        static SerializedObject TagManager()
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (all == null || all.Length == 0) return null;
            return new SerializedObject(all[0]);
        }

        static string FindExisting(string[] existing, string[] candidates)
        {
            if (existing == null) return null;
            for (int c = 0; c < candidates.Length; c++)
            {
                string want = Norm(candidates[c]);
                for (int i = 0; i < existing.Length; i++)
                    if (!string.IsNullOrEmpty(existing[i]) && Norm(existing[i]) == want) return existing[i];
            }
            return null;
        }

        static string Norm(string s)
        {
            return s.ToLowerInvariant().Replace("ã", "a").Replace("á", "a").Replace("â", "a").Replace("é", "e").Replace("ê", "e")
                .Replace("í", "i").Replace("ó", "o").Replace("ô", "o").Replace("õ", "o").Replace("ú", "u").Replace("ç", "c");
        }
    }
}

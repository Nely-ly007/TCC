using System.Collections.Generic;
using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>Papel de um objeto da fase: decide qual Tag e Layer ele recebe (veja MTSettings).</summary>
    public enum MTRole { Ground, Platform, Wall, Enemy, Boss, Pickup, Hazard, PlayerShot, None }

    /// <summary>Aplica Tag/Layer de forma SEGURA: só usa os que existem no projeto (nunca dá erro de "Tag is not defined").</summary>
    public static class MTTags
    {
        static readonly Dictionary<string, bool> tagOk = new Dictionary<string, bool>();

        public static string TagFor(MTRole role)
        {
            MTSettings s = MTSettings.Get();
            switch (role)
            {
                case MTRole.Ground:
                case MTRole.Platform:
                case MTRole.Wall: return s.tagGround;
                case MTRole.Enemy: return s.tagEnemy;
                case MTRole.Boss: return s.tagBoss;
                case MTRole.Pickup: return s.tagPickup;
                case MTRole.Hazard: return s.tagHazard;
                case MTRole.PlayerShot: return s.tagPlayerShot;
            }
            return null;
        }

        public static string LayerFor(MTRole role)
        {
            MTSettings s = MTSettings.Get();
            switch (role)
            {
                case MTRole.Ground:
                case MTRole.Platform:
                case MTRole.Wall: return s.layerGround;
                case MTRole.Enemy: return s.layerEnemy;
                case MTRole.Boss: return s.layerBoss;
                case MTRole.Pickup: return s.layerPickup;
                case MTRole.Hazard: return s.layerHazard;
                case MTRole.PlayerShot: return s.layerPlayerShot;
            }
            return null;
        }

        /// <summary>Define tag e layer do objeto (e de todos os filhos se recursive). Ignora o que não existir.</summary>
        public static void Apply(GameObject go, MTRole role, bool recursive)
        {
            if (go == null || role == MTRole.None) return;
            string tag = TagFor(role);
            string layerName = LayerFor(role);
            int layer = string.IsNullOrEmpty(layerName) ? -1 : LayerMask.NameToLayer(layerName);
            ApplyTo(go.transform, tag, layer, recursive);
        }

        static void ApplyTo(Transform t, string tag, int layer, bool recursive)
        {
            TrySetTag(t.gameObject, tag);
            if (layer >= 0) t.gameObject.layer = layer;
            if (!recursive) return;
            for (int i = 0; i < t.childCount; i++) ApplyTo(t.GetChild(i), tag, layer, true);
        }

        public static bool TrySetTag(GameObject go, string tag)
        {
            if (go == null || string.IsNullOrEmpty(tag)) return false;
            bool ok;
            if (tagOk.TryGetValue(tag, out ok) && !ok) return false;
            try
            {
                go.tag = tag;
                tagOk[tag] = true;
                return true;
            }
            catch (UnityException)
            {
                tagOk[tag] = false;
                return false;
            }
        }

        /// <summary>Compara a tag sem lançar erro quando ela não existe no projeto.</summary>
        public static bool HasTag(GameObject go, string tag)
        {
            if (go == null || string.IsNullOrEmpty(tag)) return false;
            return go.tag == tag;
        }
    }
}

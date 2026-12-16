using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Configurações da Fase 4 (nomes de Tags/Layers, como falar com o SEU GameManager, palavras que identificam o seu projétil).
    /// O asset fica em Assets/MayhemTheatre/Resources/MTSettings.asset (criado pelo menu "POP ADVENTURE ▸ Mayhem Theatre ▸ Tags, Layers e Player").
    /// Se o asset não existir, valem os padrões abaixo.
    /// </summary>
    public class MTSettings : ScriptableObject
    {
        [Header("Tags (a ferramenta reaproveita as que já existem no seu projeto)")]
        public string tagPlayer = "Player";
        public string tagEnemy = "Enemy";
        public string tagBoss = "Boss";
        public string tagPickup = "Collectible";
        public string tagGround = "Ground";
        public string tagHazard = "Hazard";
        public string tagPlayerShot = "PlayerShot";

        [Header("Layers")]
        public string layerPlayer = "Player";
        public string layerGround = "Ground";
        public string layerEnemy = "Enemy";
        public string layerBoss = "Enemy";
        public string layerPickup = "Pickup";
        public string layerHazard = "Hazard";
        public string layerPlayerShot = "PlayerShot";

        [Header("Reconhecer o projétil do Player (além do componente MTDamageSource)")]
        [Tooltip("Se o nome do objeto, a tag ou o nome de um script do objeto tiver uma destas palavras, ele conta como tiro do Player.")]
        public string[] shotKeywords =
        {
            "projectile", "projetil", "projétil", "musicnote", "music_note", "melody", "melodia", "nota", "note",
            "bullet", "shot", "tiro", "attack", "ataque", "hitbox", "playerattack"
        };
        public float defaultShotDamage = 10f;

        [Header("Ponte com o SEU GameManager (reflexão; deixe vazio para só usar os UnityEvents do MTLevelController)")]
        public bool autoBridge = true;
        public string gameManagerType = "GameManager";
        public string[] instanceMembers = { "Instance", "instance", "Singleton", "Current" };
        public string[] addVinylMethods = { "AddVinyl", "AddVinyls", "CollectVinyl", "CollectVinil", "AddVinil", "AddVinis", "AdicionarVinil", "ColetarVinil", "AddCoin", "AddCoins", "AddCurrency", "AddMoney" };
        public string[] addFragmentMethods = { "AddFragment", "CollectFragment", "CollectGoldenFragment", "AddDiscFragment", "ColetarFragmento", "AdicionarFragmento", "AddGoldenFragment" };
        public string[] completeLevelMethods = { "CompleteLevel", "LevelComplete", "FinishLevel", "OnLevelComplete" };

        static MTSettings cached;

        public static void ResetCache() { cached = null; }

        public static MTSettings Get()
        {
            if (cached != null) return cached;
            cached = Resources.Load<MTSettings>("MTSettings");
            if (cached == null)
            {
                cached = ScriptableObject.CreateInstance<MTSettings>();
                cached.hideFlags = HideFlags.DontSave;
            }
            return cached;
        }
    }
}

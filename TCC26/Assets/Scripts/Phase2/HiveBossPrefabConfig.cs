using UnityEngine;

namespace PopAdventure.Hive
{
    [DefaultExecutionOrder(-100)]
    public class HiveBossPrefabConfig : MonoBehaviour
    {
        public static HiveBossPrefabConfig Instance { get; private set; }

        [Header("Prefab da Rainha")]
        [Tooltip("Prefab visual completo da Rainha Abelha.")]
        public GameObject bossPrefab;

        [Tooltip("Escala aplicada ao prefab.")]
        public Vector3 bossPrefabScale = Vector3.one;

        [Header("Rig procedural (QBRig)")]
        [Tooltip("Só vale se o prefab tiver o QBRig. O prefab da Queen Bee tem a origem nos PÉS e ~3,9 u de altura; esta é a altura do CENTRO do corpo " +
                 "acima dos pés (em unidades do prefab, antes da escala). O Visual é descido por esse valor para o corpo ficar centrado na hitbox. " +
                 "Use 0 se o seu prefab já tem a origem no centro. Se o corpo ficar alto/baixo demais em relação à hitbox, ajuste aqui.")]
        public float bossPrefabCenterY = 1.8f;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}

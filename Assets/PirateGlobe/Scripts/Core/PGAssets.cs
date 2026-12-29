using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// The imported art the game uses. Lives at Assets/Resources/PG/PGAssets.asset.
    /// Swap any slot in the Inspector to change a model; empty slots fall back to simple shapes.
    /// </summary>
    [CreateAssetMenu(menuName = "Pirate Globe/Asset Set", fileName = "PGAssets")]
    public class PGAssets : ScriptableObject
    {
        [Header("Player ship")]
        public GameObject playerShip;
        [Tooltip("Ship length in metres after scaling (the prototype ship was about 11).")]
        public float playerShipLength = 12f;
        [Tooltip("Extra turn in degrees if the model faces the wrong way.")]
        public float playerShipYaw = 0f;
        [Tooltip("How deep the hull sits in the water, in metres.")]
        public float playerShipDraft = 1.1f;

        [Header("Other ships (used from stage 3)")]
        [Tooltip("Sloop, frigate, galleon, man-o'-war.")]
        public GameObject[] marineShips;
        public GameObject pirateShip;
        public GameObject merchantShip;

        [Header("Characters")]
        [Tooltip("You, on land, in boarding fights and on your ship. Empty = the captain model.")]
        public GameObject player;
        public GameObject captain;
        public GameObject crew;
        public RuntimeAnimatorController humanoidAnimator;
        /// <summary>The model for you. Everybody else who looks like a captain keeps using "captain".</summary>
        public GameObject PlayerModel => player != null ? player : captain;

        [Header("Props")]
        public GameObject palmTree;
        public GameObject rock;
        public GameObject treasureChest;
        public GameObject cutlass;
        public GameObject flintlock;
        [Tooltip("Cutlass, Rapier, Boarding Axe, Ember Saber, Flintlock, Hywel's Hook (empty = cutlass).")]
        public GameObject[] weaponPrefabs;
        public GameObject barrel;
        public GameObject tent;

        [Header("Town (RPG Poly Pack)")]
        [Tooltip("House models, front door facing +Z. First one is Brann's shop.")]
        public GameObject[] houses;
        public GameObject shed;
        public GameObject well;
        public GameObject wagon;
        public GameObject awning;
        public GameObject crateModel;
        public GameObject barrelModel;
        public GameObject bench;
        public GameObject[] townProps;
        public GameObject[] rocks;

        [Header("Forests")]
        public GameObject[] treesTemperate;
        public GameObject[] treesPolar;
        public GameObject[] treesSwamp;
        public GameObject[] treesDesert;    // low-poly palms made in Blender (Assets/PirateGlobe/Models/Palms)
        public GameObject[] treesVolcanic;
        public GameObject[] undergrowth;
    }
}

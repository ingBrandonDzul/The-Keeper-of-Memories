using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Sprites y material compartidos de los efectos. Vive en Resources/KeeperFxLibrary.</summary>
    [CreateAssetMenu(fileName = "KeeperFxLibrary", menuName = "Keeper of Memories/FX Library", order = 20)]
    public class FxLibrary : ScriptableObject
    {
        public Sprite mote;
        public Sprite[] leaves = Array.Empty<Sprite>();
        public Sprite inkBolt;
        [Tooltip("Material sin iluminación para partículas que brillan (Sprite-Unlit-Default).")]
        public Material unlitMaterial;

        private static FxLibrary _cached;
        private static bool _searched;

        public static FxLibrary Instance
        {
            get
            {
                if (_cached != null || _searched) return _cached;
                _searched = true;
                _cached = Resources.Load<FxLibrary>("KeeperFxLibrary");
                return _cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cached = null;
            _searched = false;
        }
    }
}

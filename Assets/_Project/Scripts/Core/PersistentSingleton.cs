using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Base para managers únicos (MemoryManager, etc.). Si aparece un duplicado al cargar otra escena,
    /// el duplicado se destruye. Las subclases deben llamar a <c>base.Awake()</c> y salir si
    /// <see cref="IsDuplicate"/> es true.
    /// </summary>
    public abstract class PersistentSingleton<T> : MonoBehaviour where T : PersistentSingleton<T>
    {
        [Tooltip("Mueve el objeto a la raíz y lo marca DontDestroyOnLoad.")]
        [SerializeField] private bool persistAcrossScenes = true;

        public static T Instance { get; private set; }

        /// <summary>Usa la comparación de Unity: un objeto destruido cuenta como ausente.</summary>
        public static bool HasInstance => Instance != null;

        protected bool IsDuplicate { get; private set; }

        protected virtual void Awake()
        {
            if (Instance != null && Instance != this)
            {
                IsDuplicate = true;
                Destroy(gameObject);
                return;
            }

            Instance = (T)this;

            if (persistAcrossScenes)
            {
                transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
            }
        }

        protected virtual void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}

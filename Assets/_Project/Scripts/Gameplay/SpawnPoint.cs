using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Punto de llegada con nombre. Un <see cref="LevelExit"/> con <c>targetSpawnId</c> deja al jugador aquí al
    /// cargar la escena destino (backtracking: volver del Bosque a la Aldea aparece junto a su portal, no en la
    /// cabaña). Sin id pendiente, el jugador aparece donde lo dejó la escena (o en su último punto de control).
    /// </summary>
    public class SpawnPoint : MonoBehaviour
    {
        [SerializeField] private string spawnId = "start";
        [Tooltip("Dirección a la que mira el jugador al llegar (1 derecha, -1 izquierda).")]
        [SerializeField] private int facing = 1;

        /// <summary>Id que dejó el último portal usado; lo consume LevelController al empezar la escena.</summary>
        public static string Pending { get; set; }

        public string SpawnId => spawnId;
        public int Facing => facing >= 0 ? 1 : -1;

        public static SpawnPoint Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (SpawnPoint point in FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude))
                if (point.spawnId == id) return point;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Pending = null;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.8f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 1.2f, new Vector3(0.8f, 2.4f, 0f));
            Gizmos.DrawLine(transform.position + Vector3.up * 1.2f, transform.position + new Vector3(Facing * 0.8f, 1.2f, 0f));
        }
    }
}

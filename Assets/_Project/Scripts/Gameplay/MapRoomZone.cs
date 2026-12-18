using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Sala o sector del mapa: un BoxCollider2D trigger que cubre la sala. Al entrar el Guardián, la sala
    /// queda descubierta en MapSystem (minimapa, mapa completo y porcentaje de exploración). Las salas secretas
    /// no se dibujan en el mapa hasta que se pisan.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class MapRoomZone : MonoBehaviour
    {
        [SerializeField] private string roomId;
        [SerializeField] private string displayName = "Sala";
        [SerializeField] private bool secret;

        public string RoomId => string.IsNullOrEmpty(roomId) ? $"{gameObject.scene.name}_{name}" : roomId;
        public string DisplayName => displayName;
        public bool Secret => secret;

        /// <summary>Rectángulo de la sala en el mundo (lo usa el constructor para el catálogo).</summary>
        public Rect WorldRect
        {
            get
            {
                var box = GetComponent<BoxCollider2D>();
                Vector2 center = (Vector2)transform.TransformPoint(box.offset);
                Vector2 size = Vector2.Scale(box.size, (Vector2)transform.lossyScale);
                return new Rect(center - size / 2f, size);
            }
        }

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void OnTriggerEnter2D(Collider2D other) => TryVisit(other);

        // Al aparecer dentro de la sala (cargar partida, reaparecer) no hay OnTriggerEnter: se comprueba al quedarse.
        private void OnTriggerStay2D(Collider2D other)
        {
            if (MapSystem.CurrentRoomId != RoomId) TryVisit(other);
        }

        private void TryVisit(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || other.isTrigger) return;
            // Con dos salas que se tocan manda la que contiene el centro del cuerpo: no parpadea en el borde.
            Vector2 body = (Vector2)player.transform.position + Vector2.up * 1.2f;
            if (!WorldRect.Contains(body)) return;
            MapSystem.Visit(RoomId);
        }

        private void OnDrawGizmos()
        {
            Rect r = WorldRect;
            Gizmos.color = secret ? new Color(0.9f, 0.4f, 0.9f, 0.5f) : new Color(0.4f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireCube(r.center, r.size);
        }
    }
}

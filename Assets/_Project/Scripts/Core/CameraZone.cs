using System.Collections.Generic;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Zona de cámara: mientras el cuerpo del Guardián está dentro del trigger, <see cref="CameraFollow2D"/> usa
    /// <see cref="cameraBounds"/> en lugar de los límites de la escena, con una transición suave. Sirve para
    /// encuadrar arenas de jefe, abrir hacia arriba o hacia abajo una sala vertical y cerrar la vista en salas
    /// pequeñas sin cambiar los límites de toda la escena. Con zonas solapadas manda la de mayor prioridad.
    /// La crea el constructor (KeeperGameBuilder.OpenWorld) en la capa Ignore Raycast, como las salas del mapa.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CameraZone : MonoBehaviour
    {
        /// <summary>Vista de la cámara pixel perfect en unidades (640×360 a 32 PPU), para los gizmos.</summary>
        private static readonly Vector2 ViewSize = new Vector2(20f, 11.25f);

        [Tooltip("Límites del CENTRO de la cámara dentro de la zona (x min, y min, ancho, alto). Ancho/alto 0,01 = eje fijo.")]
        [SerializeField] private Rect cameraBounds;
        [Tooltip("Con zonas solapadas manda la de mayor prioridad (a igualdad, la última en la que se entró).")]
        [SerializeField] private int priority;

        private readonly HashSet<Collider2D> _inside = new HashSet<Collider2D>();
        private CameraFollow2D _follow;

        public Rect CameraBounds => cameraBounds;
        public int Priority => priority;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void OnTriggerEnter2D(Collider2D other) => TryAdd(other);

        // Al aparecer dentro de la zona (cargar partida, reaparecer) puede no llegar OnTriggerEnter (ver MapRoomZone).
        private void OnTriggerStay2D(Collider2D other)
        {
            if (!_inside.Contains(other)) TryAdd(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (_inside.Remove(other) && _inside.Count == 0) Exit();
        }

        private void OnDisable()
        {
            _inside.Clear();
            Exit();
        }

        private void TryAdd(Collider2D other)
        {
            if (other.isTrigger || other.GetComponentInParent<PlayerController>() == null) return;
            _inside.RemoveWhere(c => c == null);
            if (_inside.Add(other) && _inside.Count == 1) Enter();
        }

        private void Enter()
        {
            _follow = CameraFollow2D.Active;
            if (_follow != null) _follow.EnterZone(this);
        }

        private void Exit()
        {
            if (_follow != null) _follow.ExitZone(this);
            _follow = null;
        }

        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider2D>();
            Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.7f);
            Gizmos.DrawWireCube(transform.TransformPoint(box.offset), Vector2.Scale(box.size, transform.lossyScale));
            // Lo que puede llegar a verse dentro de la zona: los límites del centro más media vista por lado.
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(cameraBounds.center, cameraBounds.size + ViewSize);
        }
    }
}

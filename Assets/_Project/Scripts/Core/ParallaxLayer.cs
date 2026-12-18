using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Capa de fondo con parallax (BLENDER_PIPELINE.md §10): sigue a la cámara con un factor por eje.
    /// 1 = se mueve con la cámara (infinitamente lejos), 0 = fija en el mundo como el gameplay.
    /// Corre después de CameraFollow2D y ajusta la posición a la rejilla de píxeles para que no tiemble.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [Tooltip("bg_far 0,9 · bg_mid 0,6 · bg_near 0,3 · fg −0,25")]
        [SerializeField] private Vector2 factor = new Vector2(0.9f, 1f);
        [SerializeField] private bool pixelSnap = true;
        [SerializeField, Min(1)] private int pixelsPerUnit = 32;
        [Tooltip("Usa una posición de cámara fija como origen en lugar de la que tenga la cámara al empezar. Las piezas " +
                 "repartidas por todo el nivel (KeeperGameBuilder.OpenWorld) la necesitan: si no, se desplazarían según el " +
                 "punto de llegada (portal, vela o inicio).")]
        [SerializeField] private bool useReferenceCamera;
        [SerializeField] private Vector2 referenceCameraPosition;

        private Vector3 _startPosition;
        private Vector3 _cameraStart;
        private bool _ready;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            if (cameraTransform == null) return;
            _startPosition = transform.position;
            _cameraStart = useReferenceCamera
                ? new Vector3(referenceCameraPosition.x, referenceCameraPosition.y, cameraTransform.position.z)
                : cameraTransform.position;
            _ready = true;
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            Vector3 delta = cameraTransform.position - _cameraStart;
            var position = new Vector3(_startPosition.x + delta.x * factor.x,
                                       _startPosition.y + delta.y * factor.y,
                                       _startPosition.z);
            if (pixelSnap)
            {
                position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
                position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
            }
            transform.position = position;
        }
    }
}

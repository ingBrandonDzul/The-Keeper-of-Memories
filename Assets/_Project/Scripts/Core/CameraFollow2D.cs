using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Seguimiento simple con zona muerta vertical y anticipación horizontal, para el greybox.
    /// Para el juego final se recomienda Cinemachine 3 (Position Composer + Confiner 2D).
    /// Usa el delta escalado: durante el hitstop la cámara se congela con la acción.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
        [SerializeField, Min(0f)] private float smoothTime = 0.12f;
        [SerializeField, Min(0f)] private float lookAhead = 1.5f;
        [SerializeField, Min(0.01f)] private float lookAheadSmoothTime = 0.35f;
        [Tooltip("Movimiento vertical del objetivo que se ignora (salto corto sin mover la cámara).")]
        [SerializeField, Min(0f)] private float verticalDeadZone = 1.25f;

        private Rigidbody2D _targetBody;
        private Vector3 _velocity;
        private float _currentLookAhead;
        private float _lookAheadVelocity;
        private float _anchorY;
        private Vector3 _followPosition;
        private bool _hasFollowPosition;

        [Tooltip("Límites opcionales del centro de la cámara (x min, y min, x max, y max). Ancho 0 = sin límites.")]
        [SerializeField] private Rect bounds;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            _targetBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
            if (target != null) _anchorY = target.position.y;
        }

        private void Start()
        {
            if (target == null && PlayerEvents.PlayerTransform != null) target = PlayerEvents.PlayerTransform;
            SetTarget(target);
        }

        public void SetBounds(Rect newBounds) => bounds = newBounds;

        /// <summary>Coloca la cámara en el objetivo sin suavizado (al reaparecer o entrar a la escena).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            _anchorY = target.position.y;
            _followPosition = new Vector3(target.position.x + offset.x, _anchorY + offset.y, transform.position.z);
            _hasFollowPosition = true;
            _velocity = Vector3.zero;
            transform.position = _followPosition;
        }

        private void LateUpdate()
        {
            if (target == null || Time.deltaTime <= 0f) return;

            float vx = _targetBody != null ? _targetBody.linearVelocity.x : 0f;
            float desiredLookAhead = Mathf.Abs(vx) > 0.1f ? Mathf.Sign(vx) * lookAhead : _currentLookAhead;
            _currentLookAhead = Mathf.SmoothDamp(_currentLookAhead, desiredLookAhead, ref _lookAheadVelocity, lookAheadSmoothTime);

            float ty = target.position.y;
            if (ty > _anchorY + verticalDeadZone) _anchorY = ty - verticalDeadZone;
            else if (ty < _anchorY) _anchorY = ty; // al caer se sigue sin zona muerta

            var desired = new Vector3(target.position.x + offset.x + _currentLookAhead, _anchorY + offset.y, transform.position.z);
            if (bounds.width > 0f)
            {
                desired.x = Mathf.Clamp(desired.x, bounds.xMin, bounds.xMax);
                desired.y = Mathf.Clamp(desired.y, bounds.yMin, bounds.yMax);
            }
            if (!_hasFollowPosition)
            {
                _followPosition = transform.position;
                _hasFollowPosition = true;
            }
            // La sacudida se suma después del suavizado: no contamina la posición seguida.
            _followPosition = Vector3.SmoothDamp(_followPosition, desired, ref _velocity, smoothTime);
            transform.position = _followPosition + (Vector3)CameraShake.Sample(Time.unscaledDeltaTime);
        }
    }
}

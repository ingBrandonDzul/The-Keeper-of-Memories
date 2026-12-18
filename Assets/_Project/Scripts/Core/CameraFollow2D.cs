using System.Collections.Generic;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Seguimiento con zona muerta vertical, anticipación horizontal y mirada vertical (Metroidvania):
    ///  · Adelanto horizontal hacia donde corre el Guardián.
    ///  · Al caer rápido, la cámara baja por delante para ver dónde va a aterrizar.
    ///  · Quieto en el suelo, mantener Arriba o Abajo un momento desplaza la cámara para mirar.
    ///  · Límites: los de la escena (<see cref="bounds"/>) o los de la <see cref="CameraZone"/> en la que está el
    ///    jugador, con una transición suave entre unos y otros.
    /// Usa el delta escalado: durante el hitstop la cámara se congela con la acción.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [Tooltip("Desfase del centro respecto al jugador. Con Y = 2,5 el suelo ocupa ~el 28 % inferior de la pantalla.")]
        [SerializeField] private Vector2 offset = new Vector2(0f, 2.5f);
        [SerializeField, Min(0f)] private float smoothTime = 0.12f;
        [SerializeField, Min(0f)] private float lookAhead = 2.5f;
        [SerializeField, Min(0.01f)] private float lookAheadSmoothTime = 0.35f;
        [Tooltip("Movimiento vertical del objetivo que se ignora (salto corto sin mover la cámara).")]
        [SerializeField, Min(0f)] private float verticalDeadZone = 1.25f;

        [Header("Mirada vertical")]
        [Tooltip("Al caer rápido, la cámara se adelanta hacia abajo esta distancia.")]
        [SerializeField, Min(0f)] private float fallLookAhead = 2.5f;
        [Tooltip("Velocidad de caída (u/s) a partir de la cual se adelanta hacia abajo.")]
        [SerializeField, Min(0f)] private float fallLookSpeed = 7f;
        [Tooltip("Quieto en el suelo, mantener Arriba sube la cámara esta distancia.")]
        [SerializeField, Min(0f)] private float lookUpDistance = 2.5f;
        [Tooltip("Quieto en el suelo, mantener Abajo baja la cámara esta distancia.")]
        [SerializeField, Min(0f)] private float lookDownDistance = 3.5f;
        [Tooltip("Segundos manteniendo Arriba/Abajo antes de mirar (así apuntar el arco no mueve la cámara).")]
        [SerializeField, Min(0f)] private float lookHoldDelay = 0.35f;
        [SerializeField, Min(0.01f)] private float verticalLookSmoothTime = 0.3f;

        [Header("Límites")]
        [Tooltip("Límites opcionales del centro de la cámara (x min, y min, ancho, alto). Ancho 0 = sin límites.")]
        [SerializeField] private Rect bounds;
        [Tooltip("Rapidez de la transición de límites al entrar o salir de una CameraZone (mayor = más brusca).")]
        [SerializeField, Min(0.1f)] private float boundsBlendSpeed = 5f;

        private static CameraFollow2D _active;

        private readonly List<CameraZone> _zones = new List<CameraZone>();
        private Rigidbody2D _targetBody;
        private PlayerController _player;
        private Vector3 _velocity;
        private float _currentLookAhead;
        private float _lookAheadVelocity;
        private float _verticalLook;
        private float _verticalLookVelocity;
        private float _lookHoldTimer;
        private float _anchorY;
        private Vector3 _followPosition;
        private bool _hasFollowPosition;
        private Rect _blendedBounds;
        private bool _hasBlendedBounds;

        /// <summary>La cámara que sigue al jugador en la escena actual (la usan las CameraZone).</summary>
        public static CameraFollow2D Active => _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _active = null;

        private void OnEnable() => _active = this;

        private void OnDisable()
        {
            if (_active == this) _active = null;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            _targetBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
            _player = target != null ? target.GetComponent<PlayerController>() : null;
            if (target != null) _anchorY = target.position.y;
        }

        private void Start()
        {
            if (target == null && PlayerEvents.PlayerTransform != null) target = PlayerEvents.PlayerTransform;
            SetTarget(target);
        }

        /// <summary>Cambia los límites de la escena (los de una CameraZone activa siguen mandando mientras dure).</summary>
        public void SetBounds(Rect newBounds) => bounds = newBounds;

        #region Zonas de cámara

        public void EnterZone(CameraZone zone)
        {
            if (zone != null && !_zones.Contains(zone)) _zones.Add(zone);
        }

        public void ExitZone(CameraZone zone) => _zones.Remove(zone);

        /// <summary>Límites que tocan ahora: los de la zona de mayor prioridad (a igualdad, la última) o los de la escena.</summary>
        private Rect GoalBounds
        {
            get
            {
                CameraZone best = null;
                foreach (CameraZone zone in _zones)
                    if (zone != null && (best == null || zone.Priority >= best.Priority)) best = zone;
                return best != null ? best.CameraBounds : bounds;
            }
        }

        /// <summary>Acerca los límites usados a los que tocan. False si no hay límites.</summary>
        private bool UpdateBounds(float dt, bool snap, out Rect result)
        {
            Rect goal = GoalBounds;
            if (goal.width <= 0f)
            {
                _hasBlendedBounds = false;
                result = default;
                return false;
            }
            if (snap || !_hasBlendedBounds)
            {
                _blendedBounds = goal;
                _hasBlendedBounds = true;
            }
            else
            {
                float t = 1f - Mathf.Exp(-boundsBlendSpeed * dt);
                _blendedBounds = Rect.MinMaxRect(Mathf.Lerp(_blendedBounds.xMin, goal.xMin, t), Mathf.Lerp(_blendedBounds.yMin, goal.yMin, t),
                                                 Mathf.Lerp(_blendedBounds.xMax, goal.xMax, t), Mathf.Lerp(_blendedBounds.yMax, goal.yMax, t));
            }
            result = _blendedBounds;
            return true;
        }

        private static Vector3 Clamp(Vector3 position, Rect limits)
        {
            position.x = Mathf.Clamp(position.x, limits.xMin, limits.xMax);
            position.y = Mathf.Clamp(position.y, limits.yMin, limits.yMax);
            return position;
        }

        #endregion

        /// <summary>Coloca la cámara en el objetivo sin suavizado (al reaparecer o entrar a la escena).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            _anchorY = target.position.y;
            _verticalLook = 0f;
            _verticalLookVelocity = 0f;
            _lookHoldTimer = 0f;
            _followPosition = new Vector3(target.position.x + offset.x, _anchorY + offset.y, transform.position.z);
            if (UpdateBounds(0f, true, out Rect limits)) _followPosition = Clamp(_followPosition, limits);
            _hasFollowPosition = true;
            _velocity = Vector3.zero;
            transform.position = _followPosition;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (target == null || dt <= 0f) return;

            Vector2 velocity = _targetBody != null ? _targetBody.linearVelocity : Vector2.zero;
            float desiredLookAhead = Mathf.Abs(velocity.x) > 0.1f ? Mathf.Sign(velocity.x) * lookAhead : _currentLookAhead;
            _currentLookAhead = Mathf.SmoothDamp(_currentLookAhead, desiredLookAhead, ref _lookAheadVelocity, lookAheadSmoothTime);

            float ty = target.position.y;
            if (ty > _anchorY + verticalDeadZone) _anchorY = ty - verticalDeadZone;
            else if (ty < _anchorY) _anchorY = ty; // al caer se sigue sin zona muerta

            _verticalLook = Mathf.SmoothDamp(_verticalLook, VerticalLookGoal(velocity, dt), ref _verticalLookVelocity, verticalLookSmoothTime);

            var desired = new Vector3(target.position.x + offset.x + _currentLookAhead, _anchorY + offset.y + _verticalLook, transform.position.z);
            if (UpdateBounds(dt, false, out Rect limits)) desired = Clamp(desired, limits);
            if (!_hasFollowPosition)
            {
                _followPosition = transform.position;
                _hasFollowPosition = true;
            }
            // La sacudida se suma después del suavizado: no contamina la posición seguida.
            _followPosition = Vector3.SmoothDamp(_followPosition, desired, ref _velocity, smoothTime);
            transform.position = _followPosition + (Vector3)CameraShake.Sample(Time.unscaledDeltaTime);
        }

        /// <summary>Desplazamiento vertical deseado: adelanto al caer o mirada con Arriba/Abajo estando quieto.</summary>
        private float VerticalLookGoal(Vector2 velocity, float dt)
        {
            bool grounded = _player != null && _player.IsGrounded;
            float moveY = _player != null && _player.InputReader != null ? _player.InputReader.MoveY : 0f;

            if (grounded && Mathf.Abs(velocity.x) < 0.1f && Mathf.Abs(moveY) > 0.5f)
            {
                _lookHoldTimer += dt;
                if (_lookHoldTimer >= lookHoldDelay) return moveY > 0f ? lookUpDistance : -lookDownDistance;
                return 0f;
            }
            _lookHoldTimer = 0f;
            return !grounded && velocity.y < -fallLookSpeed ? -fallLookAhead : 0f;
        }
    }
}

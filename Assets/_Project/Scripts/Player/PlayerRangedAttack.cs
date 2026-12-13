using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Arma a distancia: el arco del Guardián y su Flecha de Luz (I / clic derecho / B del mando).
    /// Pulsar dispara la animación de tensar (PlayerShootState): la flecha sale cuando se suelta la cuerda.
    /// Se puede disparar de pie, corriendo (se planta) o en el aire. Arriba o abajo inclina el tiro 30°:
    /// la dirección es R(±30°)·(facing, 0). Transformado (Ascensión del Guardián) lanza un abanico de tres
    /// flechas que atraviesan enemigos, con menos espera entre tiros.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerRangedAttack : MonoBehaviour
    {
        [SerializeField, Min(1)] private int damage = 9;
        [Tooltip("Espera desde que sale una flecha hasta poder tensar la siguiente.")]
        [SerializeField, Min(0.05f)] private float cooldown = 0.22f;
        [SerializeField, Min(0.05f)] private float transformedCooldown = 0.1f;
        [SerializeField, Min(1f)] private float speed = 20f;
        [SerializeField, Min(0.1f)] private float lifetime = 0.8f;
        [Tooltip("Punto de salida respecto a los pies: la mano del arco a la altura del hombro.")]
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0.9f, 1.88f);
        [SerializeField, Range(0f, 60f)] private float aimAngle = 30f;
        [SerializeField, Range(0f, 30f)] private float spreadAngle = 11f;

        private PlayerController _player;
        private PlayerTransformation _transformation;
        private float _readyAt;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _transformation = GetComponent<PlayerTransformation>();
        }

        private void FixedUpdate()
        {
            if (_player == null || _player.InputReader == null) return;
            if (!_player.InputReader.ConsumeShootPressed()) return;
            if (Time.time < _readyAt || !CanShoot()) return;
            _player.StateMachine.ChangeState(_player.ShootState);
        }

        private bool CanShoot()
        {
            if (!_player.Health.IsAlive || TimeScaleController.IsPaused) return false;
            switch (_player.CurrentStateId)
            {
                case PlayerStateId.Idle:
                case PlayerStateId.Run:
                case PlayerStateId.Airborne:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>La cuerda se suelta: sale la flecha (o el abanico, transformado).</summary>
        public void Release()
        {
            if (_transformation == null) _transformation = GetComponent<PlayerTransformation>();
            bool transformed = _transformation != null && _transformation.IsTransformed;
            int facing = _player.Facing;
            float tilt = _player.MoveY > 0.5f ? aimAngle : (_player.MoveY < -0.5f && !_player.IsGrounded ? -aimAngle : 0f);
            Vector2 forward = Matrix3x3.Rotation(tilt * facing).MultiplyVector(new Vector2(facing, 0f));
            float scale = Mathf.Abs(_player.VisualRoot != null ? _player.VisualRoot.lossyScale.y : 1f);
            Vector2 origin = (Vector2)transform.position + new Vector2(muzzleOffset.x * facing, muzzleOffset.y) * scale;
            int dmg = _player.Combat.ScaleDamage(transformed ? Mathf.RoundToInt(damage * 1.25f) : damage);

            if (transformed)
            {
                for (int k = -1; k <= 1; k++)
                {
                    Vector2 dir = Matrix3x3.Rotation(k * spreadAngle).MultiplyVector(forward);
                    LightQuillProjectile.Fire(gameObject, origin, dir, dmg, speed * 1.15f, lifetime, 2, _player.GroundMask, 1.3f);
                }
            }
            else
            {
                LightQuillProjectile.Fire(gameObject, origin, forward, dmg, speed, lifetime, 0, _player.GroundMask);
            }

            _readyAt = Time.time + (transformed ? transformedCooldown : cooldown);
            Color flash = new Color(1f, 0.86f, 0.45f);
            SpriteFx.Burst(origin, flash, transformed ? 10 : 5, 2.5f, 0.25f, 0f);
            PlayerEvents.RaiseAction(PlayerAction.Shoot, origin);
        }
    }
}

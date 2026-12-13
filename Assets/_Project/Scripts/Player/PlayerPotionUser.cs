using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Bolsa de pociones del Guardián: con Usar poción (R / LT del mando) y una poción en la bolsa, pasa
    /// a PlayerDrinkState (animación de beber) si está de pie en el suelo y le falta vida. Al tragar, gasta
    /// la poción, cura PlayerProgress.PotionHeal PV y suelta una espiral de luz verde-agua.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerPotionUser : MonoBehaviour
    {
        private static readonly Color Ether = new Color(0.45f, 0.95f, 0.85f);

        private PlayerController _player;
        private float _noticeAt;

        private void Awake() => _player = GetComponent<PlayerController>();

        private void FixedUpdate()
        {
            if (_player == null || _player.InputReader == null) return;
            if (_player.InputReader.ConsumePotionPressed()) TryDrink();
        }

        /// <summary>Empieza a beber si se puede (también lo llama el inventario). Devuelve true si empezó.</summary>
        public bool TryDrink()
        {
            if (!_player.Health.IsAlive || TimeScaleController.IsPaused) return false;
            if (PlayerProgress.Potions <= 0)
            {
                Notice("Sin pociones", "Los enemigos las sueltan; también se compran en las velas encendidas");
                return false;
            }
            if (_player.Health.Current >= _player.Health.Max)
            {
                Notice("Vida llena", "Guarda la poción para cuando la necesites");
                return false;
            }
            PlayerStateId state = _player.CurrentStateId;
            if (!_player.IsGrounded || (state != PlayerStateId.Idle && state != PlayerStateId.Run)) return false;
            _player.StateMachine.ChangeState(_player.DrinkState);
            return true;
        }

        /// <summary>El trago: gasta la poción y cura (lo llama PlayerDrinkState en su frame).</summary>
        public void ApplyPotion()
        {
            if (!PlayerProgress.ConsumePotion()) return;
            int before = _player.Health.Current;
            _player.Health.Heal(PlayerProgress.PotionHeal);
            int healed = _player.Health.Current - before;
            Vector2 chest = (Vector2)transform.position + Vector2.up * 1.3f;
            // Espiral curativa: motas que suben (gravedad negativa) alrededor del cuerpo, más un destello.
            SpriteFx.Burst(chest, Ether, 26, 2.2f, 1.2f, -3f);
            SpriteFx.Burst(chest + Vector2.up * 0.6f, Color.white, 8, 1.4f, 0.5f, -1f);
            PlayerEvents.RaiseAction(PlayerAction.Drink, transform.position);
            GameNotifications.Post("Poción de Éter", $"+{healed} PV · quedan {PlayerProgress.Potions}");
        }

        private void Notice(string title, string detail)
        {
            if (Time.unscaledTime < _noticeAt) return;
            _noticeAt = Time.unscaledTime + 2f;
            GameNotifications.Post(title, detail);
        }
    }
}

using System.Collections.Generic;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Cortina de Tinta: un velo sólido que solo se cruza con el Impulso Aéreo. Mientras el Guardián está en
    /// el estado AirDash (o sigue dentro tras cruzarla), su colisión con la cortina se ignora; el resto del
    /// tiempo es un muro. Es la puerta de habilidad del Impulso Aéreo, como los Sellos lo son de los recuerdos.
    /// </summary>
    public class InkCurtain : MonoBehaviour
    {
        [SerializeField] private Collider2D solid;
        [SerializeField] private SpriteRenderer[] visuals;
        [SerializeField] private Color idleTint = new Color(0.55f, 0.35f, 0.85f, 0.85f);
        [SerializeField] private Color passTint = new Color(0.85f, 0.75f, 1f, 0.35f);

        private PlayerController _player;
        private readonly List<Collider2D> _playerColliders = new List<Collider2D>();
        private bool _ghost;
        private bool _hinted;

        private void Update()
        {
            if (solid == null) return;
            if (!ResolvePlayer()) return;

            bool dashing = _player.CurrentStateId == PlayerStateId.AirDash;
            bool inside = Overlapping();
            bool ghost = dashing || (_ghost && inside);
            if (ghost != _ghost)
            {
                _ghost = ghost;
                foreach (Collider2D col in _playerColliders)
                    if (col != null) Physics2D.IgnoreCollision(col, solid, ghost);
                if (ghost) SpriteFx.Burst(_player.transform.position + Vector3.up, idleTint, 10, 3f, 0.5f, 0f);
            }

            // Brillo ondulante; se aclara mientras se cruza.
            float wave = 0.85f + 0.15f * Mathf.Sin(Time.time * 3f + transform.position.x);
            Color tint = ghost ? passTint : idleTint;
            foreach (SpriteRenderer r in visuals)
                if (r != null) r.color = new Color(tint.r * wave, tint.g * wave, tint.b, tint.a);

            // Pista la primera vez que el Guardián la toca sin poder cruzarla.
            if (!_hinted && !ghost && Near())
            {
                _hinted = true;
                bool hasDash = _player.Abilities != null && _player.Abilities.HasAbility(AbilityType.AirDash);
                GameNotifications.Post("Cortina de Tinta",
                                       hasDash ? "Crúzala con el Impulso Aéreo" : "Una tinta espesa. Hará falta otra habilidad");
            }
        }

        private bool ResolvePlayer()
        {
            if (_player != null) return true;
            Transform t = PlayerEvents.PlayerTransform;
            if (t == null) return false;
            _player = t.GetComponent<PlayerController>();
            if (_player == null) return false;
            _playerColliders.Clear();
            foreach (Collider2D col in _player.GetComponentsInChildren<Collider2D>())
                if (!col.isTrigger) _playerColliders.Add(col);
            return true;
        }

        private bool Overlapping()
        {
            Bounds b = solid.bounds;
            foreach (Collider2D col in _playerColliders)
                if (col != null && col.bounds.Intersects(b)) return true;
            return false;
        }

        private bool Near()
        {
            Bounds b = solid.bounds;
            b.Expand(new Vector3(0.6f, 0f, 0f));
            foreach (Collider2D col in _playerColliders)
                if (col != null && col.bounds.Intersects(b)) return true;
            return false;
        }
    }
}

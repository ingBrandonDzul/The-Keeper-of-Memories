using System.Collections.Generic;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>Con Interactuar, activa el IInteractable más cercano dentro del radio (sellos, atriles…).</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.2f);
        [SerializeField, Min(0.1f)] private float radius = 1.2f;
        [SerializeField] private LayerMask interactableLayers = ~0;

        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);
        private PlayerInputReader _input;
        private ContactFilter2D _filter;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _filter = new ContactFilter2D { useTriggers = true };
            _filter.SetLayerMask(interactableLayers);
        }

        private void Update()
        {
            if (_input.ConsumeInteractPressed()) TryInteract();
        }

        public bool TryInteract()
        {
            IInteractable target = FindNearest();
            if (target == null) return false;
            target.Interact(gameObject);
            return true;
        }

        public IInteractable FindNearest()
        {
            Vector2 center = (Vector2)transform.position + offset;
            int count = Physics2D.OverlapCircle(center, radius, _filter, _overlaps);

            IInteractable best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider2D col = _overlaps[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                IInteractable candidate = col.GetComponentInParent<IInteractable>();
                if (candidate == null || (candidate is Object unityObject && unityObject == null)) continue;
                if (!candidate.CanInteract(gameObject)) continue;

                float distance = ((Vector2)col.transform.position - center).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.8f);
            Gizmos.DrawWireSphere((Vector2)transform.position + offset, radius);
        }
    }
}

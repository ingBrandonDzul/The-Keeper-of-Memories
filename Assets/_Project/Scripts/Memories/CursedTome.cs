using KeeperOfMemories.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace KeeperOfMemories.Memories
{
    /// <summary>
    /// Libro Maldito en el mundo. Sellado mientras viva su guardián; después solo el ataque del jugador
    /// reduce su corrupción. Al purificarlo: hitstop grande, recuerdo desbloqueado y eventos para FX.
    /// Si el recuerdo ya estaba desbloqueado (partida cargada), aparece ya purificado.
    /// </summary>
    [DisallowMultipleComponent]
    public class CursedTome : MonoBehaviour, IDamageable
    {
        [SerializeField] private MemorySO memory;
        [Tooltip("PV de purificación.")]
        [SerializeField, Min(1)] private int corruption = 30;
        [Tooltip("Mientras este guardián siga vivo, el libro no recibe daño. Vacío = sin guardián.")]
        [SerializeField] private Health guardian;
        [SerializeField, Min(0f)] private float purifyHitStop = 0.15f;

        [Header("Presentación")]
        [SerializeField] private GameObject corruptedVisual;
        [SerializeField] private GameObject purifiedVisual;
        [SerializeField] private GameObject purifyVfxPrefab;
        [Tooltip("Colisionadores que se desactivan al purificar (el libro deja de ser golpeable).")]
        [SerializeField] private Collider2D[] collidersToDisable;

        [Header("Eventos")]
        [SerializeField] private UnityEvent onHit;
        [SerializeField] private UnityEvent onPurified;

        private int _remaining;
        private bool _purified;

        public MemorySO Memory => memory;
        public Team Team => Team.Neutral;
        public bool IsAlive => !_purified;
        public bool IsSealed => guardian != null && guardian.IsAlive;
        public float CorruptionNormalized => _purified ? 0f : (float)_remaining / corruption;

        private void Awake() => _remaining = corruption;

        private void Start()
        {
            if (memory != null && MemoryManager.HasInstance && MemoryManager.Instance.IsUnlocked(memory))
                ApplyPurifiedState();
            else
                SetVisuals(false);
        }

        public bool TryTakeDamage(in DamageInfo info)
        {
            if (_purified || IsSealed || info.SourceTeam != Team.Player) return false;

            _remaining -= Mathf.Max(1, info.Amount);
            onHit?.Invoke();
            if (_remaining <= 0) Purify(info.HitPoint);
            return true;
        }

        private void Purify(Vector2 hitPoint)
        {
            CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Neutral, hitPoint, 0, purifyHitStop));
            ApplyPurifiedState();

            if (purifyVfxPrefab != null) Instantiate(purifyVfxPrefab, transform.position, Quaternion.identity);
            onPurified?.Invoke();

            if (memory == null)
                Debug.LogWarning($"[CursedTome] '{name}' no tiene MemorySO asignado.", this);
            else if (MemoryManager.HasInstance)
                MemoryManager.Instance.Unlock(memory);
            else
                Debug.LogWarning("[CursedTome] No hay MemoryManager en la escena: el recuerdo no se registró.", this);
        }

        private void ApplyPurifiedState()
        {
            _purified = true;
            _remaining = 0;
            SetVisuals(true);
            if (collidersToDisable == null) return;
            foreach (Collider2D col in collidersToDisable)
                if (col != null) col.enabled = false;
        }

        private void SetVisuals(bool purified)
        {
            if (corruptedVisual != null) corruptedVisual.SetActive(!purified);
            if (purifiedVisual != null) purifiedVisual.SetActive(purified);
        }
    }
}

using KeeperOfMemories.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace KeeperOfMemories.Memories
{
    /// <summary>
    /// Libro Maldito en el mundo. Sellado mientras viva su guardián; después solo el ataque del jugador
    /// reduce su corrupción. Al purificarlo: hitstop grande, recuerdo desbloqueado y eventos para FX.
    /// Si el recuerdo ya estaba desbloqueado (partida cargada), aparece ya purificado.
    /// Mientras está quieto, el libro gira sobre su eje vertical (escala X = cos θ: una rotación 3D
    /// proyectada en 2D); al recibir un golpe se endereza de frente y retoma el giro poco después.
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

        [Header("Giro en reposo")]
        [SerializeField] private bool spinWhileIdle = true;
        [SerializeField, Min(0f)] private float spinDegreesPerSecond = 90f;
        [Tooltip("Segundos de frente tras un golpe antes de volver a girar.")]
        [SerializeField, Min(0f)] private float pauseAfterHit = 0.9f;
        [Tooltip("Ancho mínimo (0–1) al quedar de canto, para que no desaparezca del todo.")]
        [SerializeField, Range(0.02f, 1f)] private float minEdgeWidth = 0.14f;

        [Header("Eventos")]
        [SerializeField] private UnityEvent onHit;
        [SerializeField] private UnityEvent onPurified;

        private int _remaining;
        private bool _purified;
        private float _spinAngle;
        private float _resumeSpinAt;
        private float _corruptedScaleX = 1f;
        private float _purifiedScaleX = 1f;

        public MemorySO Memory => memory;
        public Team Team => Team.Neutral;
        public bool IsAlive => !_purified;
        public bool IsSealed => guardian != null && guardian.IsAlive;
        public float CorruptionNormalized => _purified ? 0f : (float)_remaining / corruption;

        private void Awake() => _remaining = corruption;

        private void Start()
        {
            if (corruptedVisual != null) _corruptedScaleX = Mathf.Abs(corruptedVisual.transform.localScale.x);
            if (purifiedVisual != null) _purifiedScaleX = Mathf.Abs(purifiedVisual.transform.localScale.x);
            _spinAngle = Random.Range(0f, 360f); // cada libro empieza en un punto distinto del giro
            if (memory != null && MemoryManager.HasInstance && MemoryManager.Instance.IsUnlocked(memory))
                ApplyPurifiedState();
            else
                SetVisuals(false);
        }

        public bool TryTakeDamage(in DamageInfo info)
        {
            if (_purified || IsSealed || info.SourceTeam != Team.Player) return false;

            _remaining -= Mathf.Max(1, info.Amount);
            _resumeSpinAt = Time.time + pauseAfterHit;
            onHit?.Invoke();
            if (_remaining <= 0) Purify(info.HitPoint);
            return true;
        }

        private void Update()
        {
            if (!spinWhileIdle) return;
            GameObject visual = _purified ? purifiedVisual : corruptedVisual;
            if (visual == null) return;

            if (Time.time >= _resumeSpinAt)
                _spinAngle = Mathf.Repeat(_spinAngle + spinDegreesPerSecond * Time.deltaTime, 360f);
            else
                _spinAngle = Mathf.MoveTowardsAngle(_spinAngle, 0f, 720f * Time.deltaTime); // de frente al golpe

            float c = Mathf.Cos(_spinAngle * Mathf.Deg2Rad);
            float width = Mathf.Max(Mathf.Abs(c), minEdgeWidth) * (c < 0f ? -1f : 1f);
            Transform t = visual.transform;
            Vector3 s = t.localScale;
            s.x = width * (_purified ? _purifiedScaleX : _corruptedScaleX);
            t.localScale = s;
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

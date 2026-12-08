using KeeperOfMemories.Combat;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>Destello rojizo de los sprites al recibir daño (lectura clara del golpe).</summary>
    [RequireComponent(typeof(Health))]
    public class HitFlash : MonoBehaviour
    {
        [SerializeField] private Color flashColor = new Color(1f, 0.45f, 0.45f, 1f);
        [SerializeField, Min(0.01f)] private float duration = 0.1f;

        private Health _health;
        private SpriteRenderer[] _renderers;
        private Color[] _baseColors;
        private float _until;
        private bool _flashing;

        /// <summary>Color base actual (el jefe lo cambia al teñirse de carmesí).</summary>
        public void SetBaseColor(Color color)
        {
            if (_baseColors == null) return;
            for (int i = 0; i < _baseColors.Length; i++) _baseColors[i] = new Color(color.r, color.g, color.b, _baseColors[i].a);
            if (!_flashing) Restore();
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].color;
        }

        private void OnEnable() => _health.Damaged += OnDamaged;
        private void OnDisable() => _health.Damaged -= OnDamaged;

        private void OnDamaged(DamageInfo info)
        {
            _until = Time.time + duration;
            _flashing = true;
            foreach (SpriteRenderer r in _renderers)
                if (r != null) r.color = new Color(flashColor.r, flashColor.g, flashColor.b, r.color.a);
        }

        private void LateUpdate()
        {
            if (!_flashing || Time.time < _until) return;
            _flashing = false;
            Restore();
        }

        private void Restore()
        {
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].color = new Color(_baseColors[i].r, _baseColors[i].g, _baseColors[i].b, _renderers[i].color.a);
        }
    }
}

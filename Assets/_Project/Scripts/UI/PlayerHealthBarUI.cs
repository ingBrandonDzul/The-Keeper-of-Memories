using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Barra de vida basada en eventos (PlayerEvents.HealthChanged), sin referencia al jugador.
    /// La barra "trasera" baja con retraso para que el daño recibido se lea.
    /// Usa Images con Image Type = Filled.
    /// </summary>
    public class PlayerHealthBarUI : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image trailingFill;
        [SerializeField] private TMP_Text valueText;
        [SerializeField, Min(0f)] private float trailingDelay = 0.4f;
        [SerializeField, Min(0.01f)] private float trailingSpeed = 1.5f;

        private float _target = 1f;
        private float _trailingHoldUntil;

        private void OnEnable()
        {
            PlayerEvents.HealthChanged += OnHealthChanged;
            if (PlayerEvents.LastMaxHealth > 0) Apply(PlayerEvents.LastHealth, PlayerEvents.LastMaxHealth, true);
        }

        private void OnDisable() => PlayerEvents.HealthChanged -= OnHealthChanged;

        private void OnHealthChanged(int current, int max) => Apply(current, max, false);

        private void Apply(int current, int max, bool instant)
        {
            float previous = _target;
            _target = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (fill != null) fill.fillAmount = _target;
            if (valueText != null) valueText.text = $"{current}/{max}";

            if (trailingFill == null) return;
            if (instant || _target > previous) trailingFill.fillAmount = _target;
            else _trailingHoldUntil = Time.unscaledTime + trailingDelay;
        }

        private void Update()
        {
            if (trailingFill == null || Time.unscaledTime < _trailingHoldUntil) return;
            trailingFill.fillAmount = Mathf.MoveTowards(trailingFill.fillAmount, _target, trailingSpeed * Time.unscaledDeltaTime);
        }
    }
}

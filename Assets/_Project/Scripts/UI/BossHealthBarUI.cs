using KeeperOfMemories.Enemies;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Barra de vida del jefe, grande y abajo en el centro: aparece con el nombre al empezar el combate
    /// (con un rótulo "JEFE DE ZONA" encima), se tiñe de carmesí en la Fase 2 y se desvanece con la derrota.
    /// Sirve para el Devorador y para los jefes de zona.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class BossHealthBarUI : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image trailingFill;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private Color phaseTwoColor = new Color(0.78f, 0.16f, 0.22f, 1f);

        private CanvasGroup _group;
        private Color _baseColor;
        private float _target = 1f;
        private float _visible;
        private float _visibleTarget;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            if (fill != null) _baseColor = fill.color;
        }

        private void OnEnable()
        {
            BossEvents.FightStarted += OnStarted;
            BossEvents.HealthChanged += OnHealth;
            BossEvents.PhaseTwoStarted += OnPhaseTwo;
            BossEvents.Defeated += OnDefeated;
        }

        private void OnDisable()
        {
            BossEvents.FightStarted -= OnStarted;
            BossEvents.HealthChanged -= OnHealth;
            BossEvents.PhaseTwoStarted -= OnPhaseTwo;
            BossEvents.Defeated -= OnDefeated;
        }

        private void OnStarted(string bossName)
        {
            if (nameText != null) nameText.text = bossName;
            if (subtitleText != null)
                subtitleText.text = bossName.Contains("Devorador") ? "EL ÚLTIMO RECUERDO" : "JEFE DE ZONA";
            if (fill != null)
            {
                fill.color = _baseColor;
                fill.fillAmount = 1f;
            }
            if (trailingFill != null) trailingFill.fillAmount = 1f;
            _target = 1f;
            _visibleTarget = 1f;
        }

        private void OnHealth(float normalized)
        {
            _target = Mathf.Clamp01(normalized);
            if (fill != null) fill.fillAmount = _target;
        }

        private void OnPhaseTwo()
        {
            if (fill != null) fill.color = phaseTwoColor;
        }

        private void OnDefeated() => _visibleTarget = 0f;

        private void Update()
        {
            _visible = Mathf.MoveTowards(_visible, _visibleTarget, Time.unscaledDeltaTime * 2f);
            _group.alpha = _visible;
            if (trailingFill != null)
                trailingFill.fillAmount = Mathf.MoveTowards(trailingFill.fillAmount, _target, Time.unscaledDeltaTime * 0.6f);
        }
    }
}

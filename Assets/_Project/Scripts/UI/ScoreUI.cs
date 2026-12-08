using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Muestra el puntaje. En el HUD: "Puntaje 001250" con un aviso "+150" que sube y se desvanece y un
    /// pequeño pulso al cambiar. En el menú muestra el récord y en los créditos el puntaje final.
    /// </summary>
    public class ScoreUI : MonoBehaviour
    {
        public enum Mode
        {
            Hud = 0,
            Record = 1,
            Final = 2,
        }

        [SerializeField] private Mode mode = Mode.Hud;
        [SerializeField] private TMP_Text label;
        [Tooltip("Solo HUD: texto del aviso +puntos (opcional).")]
        [SerializeField] private TMP_Text deltaText;
        [SerializeField] private Color gainColor = new Color(0.91f, 0.77f, 0.41f);
        [SerializeField] private Color lossColor = new Color(0.86f, 0.3f, 0.3f);
        [SerializeField, Min(0.1f)] private float deltaSeconds = 1.1f;

        private float _deltaTimer;
        private float _pulse;
        private Vector2 _deltaBase;

        private void Awake()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (label != null)
            {
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
            }
            if (deltaText != null)
            {
                _deltaBase = deltaText.rectTransform.anchoredPosition;
                deltaText.alpha = 0f;
            }
        }

        private void OnEnable()
        {
            ScoreManager.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable() => ScoreManager.Changed -= OnChanged;

        private void OnChanged(int score, int delta)
        {
            Refresh();
            if (mode != Mode.Hud || delta == 0) return;
            _pulse = 1f;
            if (deltaText == null) return;
            deltaText.text = delta > 0 ? $"+{delta}" : delta.ToString();
            deltaText.color = delta > 0 ? gainColor : lossColor;
            _deltaTimer = deltaSeconds;
        }

        private void Refresh()
        {
            if (label == null) return;
            label.text = mode switch
            {
                Mode.Record => $"Récord {ScoreManager.Record:000000}",
                Mode.Final => $"Puntaje final {ScoreManager.Score:000000}   ·   Récord {ScoreManager.Record:000000}",
                _ => $"Puntaje {ScoreManager.Score:000000}",
            };
        }

        private void Update()
        {
            if (mode != Mode.Hud) return;
            float dt = Time.unscaledDeltaTime;
            if (label != null)
            {
                _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 4f);
                float s = 1f + 0.18f * _pulse;
                label.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (deltaText != null && _deltaTimer > 0f)
            {
                _deltaTimer -= dt;
                float t = 1f - Mathf.Clamp01(_deltaTimer / deltaSeconds);
                deltaText.alpha = 1f - t * t;
                deltaText.rectTransform.anchoredPosition = _deltaBase + new Vector2(0f, -10f * t);
            }
        }
    }
}

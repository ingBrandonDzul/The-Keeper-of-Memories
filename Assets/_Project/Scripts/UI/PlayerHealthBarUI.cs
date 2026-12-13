using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Vida del Guardián en el HUD, basada en eventos (PlayerEvents.HealthChanged), sin referencia al jugador.
    ///  - Retrato del Guardián en un marco: tiembla y se tiñe de rojo al recibir daño, destella verde-agua
    ///    al curarse y late como un corazón con poca vida.
    ///  - Barra con marcas cada 10 PV (se rehacen si cambian los PV máximos) cuyo color pasa de verde-agua
    ///    a ámbar y a carmesí según la vida que queda. La barra "trasera" baja con retraso para que el daño
    ///    se lea; al curarse, la barra delantera sube suave.
    ///  - "PV actual / máximo" con el texto en carmesí cuando queda poca vida, y una viñeta roja que late.
    /// Todo es opcional: sin retrato ni viñeta (escenas antiguas) funciona como la barra simple.
    /// </summary>
    public class PlayerHealthBarUI : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image trailingFill;
        [SerializeField] private TMP_Text valueText;
        [SerializeField, Min(0f)] private float trailingDelay = 0.4f;
        [SerializeField, Min(0.01f)] private float trailingSpeed = 1.5f;

        [Header("Personalización")]
        [Tooltip("Retrato del Guardián (chr_keeper_portrait).")]
        [SerializeField] private Image portrait;
        [Tooltip("Lo que tiembla y late (el marco del retrato con el retrato dentro).")]
        [SerializeField] private RectTransform portraitRoot;
        [Tooltip("Contenedor de las marcas cada 10 PV (mismo rectángulo que el relleno).")]
        [SerializeField] private RectTransform segmentParent;
        [SerializeField, Min(1)] private int hpPerSegment = 10;
        [Tooltip("Viñeta roja a pantalla completa que late con poca vida.")]
        [SerializeField] private Image lowHealthVignette;
        [SerializeField, Range(0.05f, 0.6f)] private float lowHealthThreshold = 0.3f;
        [SerializeField] private Color healthyColor = new Color(0.38f, 0.83f, 0.63f);
        [SerializeField] private Color woundedColor = new Color(0.91f, 0.69f, 0.29f);
        [SerializeField] private Color criticalColor = new Color(0.85f, 0.23f, 0.29f);
        [SerializeField] private Color healFlashColor = new Color(0.75f, 1f, 0.95f);
        [SerializeField] private Color textColor = new Color(0.79f, 0.82f, 0.89f);

        private float _target = 1f;
        private float _shown = 1f;
        private float _trailingHoldUntil;
        private int _current = -1;
        private int _max = -1;
        private int _segmentsFor = -1;
        private float _shakeUntil;
        private float _hurtFlashUntil;
        private float _healFlashUntil;
        private Vector2 _portraitHome;
        private bool _homeSet;

        private bool IsLow => _max > 0 && _current > 0 && _target <= lowHealthThreshold;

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
            bool firstValue = _current < 0;

            if (!instant && !firstValue && max == _max)
            {
                float now = Time.unscaledTime;
                if (current < _current)
                {
                    _shakeUntil = now + 0.3f;
                    _hurtFlashUntil = now + 0.25f;
                }
                else if (current > _current)
                {
                    _healFlashUntil = now + 0.45f;
                }
            }
            _current = current;
            _max = max;

            if (instant || firstValue || _target < previous) _shown = _target; // el daño se ve al instante
            if (fill != null) fill.fillAmount = _shown;
            if (valueText != null) valueText.text = $"PV {current}<color=#8A86A0>/{max}</color>";
            RebuildSegments(max);

            if (trailingFill == null) return;
            if (instant || _target > previous) trailingFill.fillAmount = _target;
            else _trailingHoldUntil = Time.unscaledTime + trailingDelay;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            // La curación sube suave (la barra trasera ya está arriba).
            if (_shown < _target)
            {
                _shown = Mathf.MoveTowards(_shown, _target, 1.6f * dt);
                if (fill != null) fill.fillAmount = _shown;
            }
            if (trailingFill != null && now >= _trailingHoldUntil)
                trailingFill.fillAmount = Mathf.MoveTowards(trailingFill.fillAmount, _target, trailingSpeed * dt);

            if (fill != null) fill.color = now < _healFlashUntil
                ? Color.Lerp(HealthColor(_target), healFlashColor, (_healFlashUntil - now) / 0.45f)
                : HealthColor(_target);
            if (valueText != null) valueText.color = IsLow ? Color.Lerp(textColor, criticalColor, 0.5f + 0.5f * Heartbeat(now)) : textColor;

            AnimatePortrait(now);
            if (lowHealthVignette != null)
            {
                float alpha = IsLow ? Mathf.Lerp(0.12f, 0.42f, Heartbeat(now)) * (1f - _target / lowHealthThreshold * 0.5f) : 0f;
                Color c = lowHealthVignette.color;
                c.a = Mathf.MoveTowards(c.a, alpha, dt * 2f);
                lowHealthVignette.color = c;
            }
        }

        /// <summary>Verde-agua → ámbar → carmesí según la fracción de vida.</summary>
        private Color HealthColor(float k)
        {
            if (k >= 0.6f) return healthyColor;
            if (k >= lowHealthThreshold) return Color.Lerp(woundedColor, healthyColor, (k - lowHealthThreshold) / (0.6f - lowHealthThreshold));
            return Color.Lerp(criticalColor, woundedColor, k / lowHealthThreshold);
        }

        /// <summary>Latido doble (pum-pum… pausa), 0..1, a unos 80 lpm; más rápido cuanta menos vida.</summary>
        private float Heartbeat(float time)
        {
            float rate = Mathf.Lerp(2.2f, 1.3f, Mathf.Clamp01(_target / lowHealthThreshold));
            float phase = Mathf.Repeat(time * rate, 1f);
            float beat1 = Mathf.Exp(-Mathf.Pow((phase - 0.08f) * 18f, 2f));
            float beat2 = 0.7f * Mathf.Exp(-Mathf.Pow((phase - 0.3f) * 18f, 2f));
            return Mathf.Clamp01(beat1 + beat2);
        }

        private void AnimatePortrait(float now)
        {
            if (portraitRoot != null)
            {
                if (!_homeSet)
                {
                    _portraitHome = portraitRoot.anchoredPosition;
                    _homeSet = true;
                }
                Vector2 offset = Vector2.zero;
                if (now < _shakeUntil)
                {
                    float k = (_shakeUntil - now) / 0.3f;
                    offset = new Vector2(Mathf.Sin(now * 90f), Mathf.Cos(now * 70f)) * (3f * k);
                }
                portraitRoot.anchoredPosition = _portraitHome + new Vector2(Mathf.Round(offset.x), Mathf.Round(offset.y));
                float scale = IsLow ? 1f + 0.08f * Heartbeat(now) : 1f;
                portraitRoot.localScale = new Vector3(scale, scale, 1f);
            }

            if (portrait == null) return;
            Color tint = Color.white;
            if (_current == 0) tint = new Color(0.35f, 0.32f, 0.4f); // derrotado: apagado
            else if (now < _hurtFlashUntil) tint = new Color(1f, 0.45f, 0.45f);
            else if (now < _healFlashUntil) tint = Color.Lerp(Color.white, healFlashColor, (_healFlashUntil - now) / 0.45f);
            else if (IsLow) tint = Color.Lerp(Color.white, new Color(1f, 0.65f, 0.65f), Heartbeat(now));
            portrait.color = tint;
        }

        /// <summary>Una marca fina cada hpPerSegment PV, para leer la vida de un vistazo.</summary>
        private void RebuildSegments(int max)
        {
            if (segmentParent == null || max == _segmentsFor || max <= 0) return;
            _segmentsFor = max;
            for (int i = segmentParent.childCount - 1; i >= 0; i--)
                Destroy(segmentParent.GetChild(i).gameObject);

            int count = Mathf.CeilToInt((float)max / hpPerSegment) - 1;
            if (count <= 0 || count > 40) return;
            Sprite sprite = fill != null ? fill.sprite : null;
            for (int i = 1; i <= count; i++)
            {
                var go = new GameObject($"Tick {i * hpPerSegment}", typeof(RectTransform));
                go.transform.SetParent(segmentParent, false);
                var rect = (RectTransform)go.transform;
                float x = (float)(i * hpPerSegment) / max;
                rect.anchorMin = new Vector2(x, 0f);
                rect.anchorMax = new Vector2(x, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(1f, i % 5 == 0 ? 0f : -2f); // cada 50 PV, marca completa
                rect.anchoredPosition = Vector2.zero;
                var image = go.AddComponent<Image>();
                image.sprite = sprite;
                image.color = new Color(0.04f, 0.03f, 0.07f, i % 5 == 0 ? 0.85f : 0.55f);
                image.raycastTarget = false;
            }
        }
    }
}

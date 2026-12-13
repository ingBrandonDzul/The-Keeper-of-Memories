using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Barra de Resonancia (la carga de la Ascensión del Guardián), debajo de los objetos del HUD.
    /// Se crea por código la primera vez que aparece el jugador en una escena, así no hay que reconstruir
    /// los niveles. Escucha <see cref="PlayerEvents.ResonanceChanged"/>: llena brilla y avisa "Q";
    /// durante la transformación se vacía y late en blanco dorado.
    /// </summary>
    public class ResonanceMeterUI : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.95f, 0.78f, 0.36f);
        private static readonly Color Dim = new Color(0.55f, 0.45f, 0.25f);
        /// <summary>Altura de la fila en el canvas de 640×360: entre los objetos y los iconos de habilidad.</summary>
        public const float RowY = -84f;
        private static ResonanceMeterUI _instance;
        private static Sprite _white;

        private Image _fill;
        private Image _gem;
        private RectTransform _gemRect;
        private TextMeshProUGUI _label;
        private float _value;
        private bool _transformed;

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("Resonance Meter Canvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _instance = go.AddComponent<ResonanceMeterUI>();
            _instance.Build(go.transform);
        }

        private static Sprite White()
        {
            if (_white != null) return _white;
            Texture2D tex = Texture2D.whiteTexture;
            _white = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return _white;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Img(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = White();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void Build(Transform root)
        {
            // Gema: un cuadrado rotado 45° (rotación de la UI).
            _gemRect = Rect("Gem", root, new Vector2(13f, RowY), new Vector2(9f, 9f));
            _gemRect.pivot = new Vector2(0.5f, 0.5f);
            _gemRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _gem = Img(_gemRect, Gold);

            // Borde dorado de 1 px: un rectángulo mayor detrás del fondo oscuro.
            Img(Rect("Border", root, new Vector2(26f, RowY), new Vector2(128f, 11f)), new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            RectTransform frame = Rect("Frame", root, new Vector2(27f, RowY), new Vector2(126f, 9f));
            Img(frame, new Color(0.08f, 0.06f, 0.1f, 0.92f));

            RectTransform fillRect = Rect("Fill", frame, new Vector2(1.5f, 0f), new Vector2(123f, 6f));
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
            _fill = Img(fillRect, Dim);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.fillAmount = 0f;

            RectTransform labelRect = Rect("Label", root, new Vector2(158f, RowY), new Vector2(150f, 12f));
            _label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            _label.fontSize = 10f;
            _label.alignment = TextAlignmentOptions.Left;
            _label.raycastTarget = false;
            _label.text = "Resonancia";
            _label.color = new Color(0.8f, 0.78f, 0.7f);
        }

        private void OnEnable()
        {
            PlayerEvents.ResonanceChanged += OnChanged;
            OnChanged(PlayerEvents.LastResonance, PlayerEvents.LastTransformed);
        }

        private void OnDisable() => PlayerEvents.ResonanceChanged -= OnChanged;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void OnChanged(float value, bool transformed)
        {
            _value = value;
            _transformed = transformed;
        }

        private void Update()
        {
            if (_fill == null) return;
            _fill.fillAmount = Mathf.MoveTowards(_fill.fillAmount, _value, Time.unscaledDeltaTime * 2.5f);
            float t = Time.unscaledTime;
            bool full = !_transformed && _value >= 1f;
            if (_transformed)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 10f);
                _fill.color = Color.Lerp(Gold, Color.white, pulse * 0.6f);
                _label.text = "ASCENSIÓN";
                _label.color = Color.Lerp(Gold, Color.white, pulse);
                _gemRect.localRotation = Quaternion.Euler(0f, 0f, 45f + t * 180f);
            }
            else if (full)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6f);
                _fill.color = Color.Lerp(Gold, Color.white, pulse * 0.4f);
                _label.text = "¡Q! Ascensión";
                _label.color = Color.Lerp(Gold, Color.white, pulse);
                float s = 1f + 0.25f * pulse;
                _gemRect.localScale = new Vector3(s, s, 1f);
                _gemRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            else
            {
                _fill.color = Color.Lerp(Dim, Gold, _value);
                _label.text = "Resonancia";
                _label.color = new Color(0.8f, 0.78f, 0.7f);
                _gemRect.localScale = Vector3.one;
                _gemRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            _gem.color = _transformed || full ? _fill.color : Color.Lerp(Dim, Gold, _value);
        }
    }
}

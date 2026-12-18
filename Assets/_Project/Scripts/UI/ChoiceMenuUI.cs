using System;
using System.Collections.Generic;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.UI
{
    /// <summary>Una opción del <see cref="ChoiceMenuUI"/>.</summary>
    public sealed class ChoiceOption
    {
        public string Label;
        /// <summary>Texto que se ve abajo con la opción seleccionada (precio, efecto, motivo del rechazo).</summary>
        public string Detail;
        /// <summary>Etiqueta a la derecha (precio, "Equipado", "2/3").</summary>
        public string Tag;
        public bool Enabled = true;
        public Action OnChosen;
        /// <summary>Cierra el menú al elegirla (si no, el menú se redibuja con las opciones nuevas).</summary>
        public bool CloseOnChoose;
        public Color? Color;

        public ChoiceOption(string label, Action onChosen = null, string detail = null, string tag = null,
                            bool enabled = true, bool closeOnChoose = false, Color? color = null)
        {
            Label = label;
            OnChosen = onChosen;
            Detail = detail;
            Tag = tag;
            Enabled = enabled;
            CloseOnChoose = closeOnChoose;
            Color = color;
        }
    }

    /// <summary>
    /// Menú de opciones en pausa (servicios del Herrero y la Herbolaria, equipo del inventario, entregas de
    /// misiones). Se construye solo en tiempo de ejecución con la fuente TMP por defecto (KeeperGothic), así
    /// que funciona en cualquier escena sin regenerar el HUD. Las opciones salen de un proveedor que se vuelve a
    /// llamar tras cada elección: los textos (precios, "Equipado") siempre están al día.
    /// Arriba/Abajo (W/S, cruceta) elige, E / Espacio / Enter (A) confirma, Esc / Retroceso (B) vuelve.
    /// </summary>
    public class ChoiceMenuUI : MonoBehaviour
    {
        private const int VisibleRows = 9;
        private static readonly Color Gold = new Color(0.91f, 0.77f, 0.41f);
        private static readonly Color Ink = new Color(0.86f, 0.84f, 0.92f);
        private static readonly Color Disabled = new Color(0.45f, 0.43f, 0.55f);

        private static ChoiceMenuUI _instance;
        private static int _closedFrame = -1;

        private CanvasGroup _group;
        private TMP_Text _title;
        private TMP_Text _subtitle;
        private TMP_Text _detail;
        private TMP_Text _footer;
        private readonly List<TMP_Text> _rows = new List<TMP_Text>();
        private readonly List<TMP_Text> _tags = new List<TMP_Text>();

        private Func<IReadOnlyList<ChoiceOption>> _provider;
        private IReadOnlyList<ChoiceOption> _options = Array.Empty<ChoiceOption>();
        private Action _onCancel;
        private int _selected;
        private int _scroll;
        private int _openedFrame;
        private bool _open;
        private float _repeatAt;
        private int _heldDirection;
        private string _flash;
        private float _flashUntil;

        public static bool IsOpen => _instance != null && _instance._open;

        /// <summary>El menú de pausa no debe abrirse con la misma Esc que cerró este menú.</summary>
        public static bool BlocksPause => IsOpen || Time.frameCount <= _closedFrame + 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _closedFrame = -1;
        }

        /// <summary>Abre (o reemplaza) el menú. <paramref name="onCancel"/> se llama al volver con Esc / B.</summary>
        public static void Show(string title, string subtitle, Func<IReadOnlyList<ChoiceOption>> provider, Action onCancel = null)
        {
            if (provider == null) return;
            ChoiceMenuUI menu = Instance;
            bool wasOpen = menu._open;
            menu._provider = provider;
            menu._onCancel = onCancel;
            menu._title.text = title ?? string.Empty;
            menu._subtitle.text = subtitle ?? string.Empty;
            menu._selected = 0;
            menu._scroll = 0;
            menu._flash = null;
            menu._openedFrame = Time.frameCount;
            menu._open = true;
            if (!wasOpen) TimeScaleController.PushPause();
            menu.SetVisible(true);
            menu.Rebuild();
        }

        /// <summary>Mensaje breve en la línea de detalle ("No te alcanzan las monedas").</summary>
        public static void Flash(string message)
        {
            if (!IsOpen) return;
            _instance._flash = message;
            _instance._flashUntil = Time.unscaledTime + 2.2f;
            _instance.Redraw();
        }

        public static void Close()
        {
            if (_instance == null || !_instance._open) return;
            _instance._open = false;
            _closedFrame = Time.frameCount;
            TimeScaleController.PopPause();
            _instance.SetVisible(false);
        }

        private static ChoiceMenuUI Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("[ChoiceMenuUI]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<ChoiceMenuUI>();
                _instance.Build();
                return _instance;
            }
        }

        private void OnDisable()
        {
            if (_open) TimeScaleController.PopPause();
            _open = false;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        #region Construcción

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000; // bajo el fundido de SceneFlow (32000), sobre el HUD
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();

            var dim = Panel("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.016f, 0.035f, 0.55f));
            dim.raycastTarget = false;
            Image frame = Panel("Frame", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-196f, -132f),
                                new Vector2(196f, 132f), new Color(0.80f, 0.66f, 0.36f, 1f));
            Image body = Panel("Body", frame.transform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f),
                               new Color(0.05f, 0.04f, 0.08f, 0.97f));

            _title = Text("Title", body.transform, new Vector2(12f, -10f), new Vector2(-12f, -30f), 18f, Gold, TextAlignmentOptions.Left);
            _subtitle = Text("Subtitle", body.transform, new Vector2(12f, -30f), new Vector2(-12f, -46f), 9f,
                             new Color(0.62f, 0.60f, 0.72f), TextAlignmentOptions.Left);
            Panel("Rule", body.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -49f), new Vector2(-12f, -48f),
                  new Color(0.80f, 0.66f, 0.36f, 0.5f));
            for (int i = 0; i < VisibleRows; i++)
            {
                float top = -54f - i * 15f;
                _rows.Add(Text($"Row {i}", body.transform, new Vector2(14f, top), new Vector2(-90f, top - 15f), 11f, Ink, TextAlignmentOptions.Left));
                _tags.Add(Text($"Tag {i}", body.transform, new Vector2(-150f, top), new Vector2(-14f, top - 15f), 9f, Gold, TextAlignmentOptions.Right));
            }
            Panel("Rule 2", body.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 62f), new Vector2(-12f, 63f),
                  new Color(0.80f, 0.66f, 0.36f, 0.5f));
            _detail = Text("Detail", body.transform, new Vector2(12f, -0f), new Vector2(-12f, 0f), 9f, Ink, TextAlignmentOptions.TopLeft);
            var detailRect = (RectTransform)_detail.transform;
            detailRect.anchorMin = new Vector2(0f, 0f);
            detailRect.anchorMax = new Vector2(1f, 0f);
            detailRect.offsetMin = new Vector2(12f, 18f);
            detailRect.offsetMax = new Vector2(-12f, 58f);
            _detail.textWrappingMode = TextWrappingModes.Normal;
            _footer = Text("Footer", body.transform, Vector2.zero, Vector2.zero, 8f, new Color(0.55f, 0.53f, 0.66f), TextAlignmentOptions.Center);
            var footerRect = (RectTransform)_footer.transform;
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.offsetMin = new Vector2(12f, 4f);
            footerRect.offsetMax = new Vector2(-12f, 16f);
            _footer.text = "Arriba/Abajo elegir  ·  E / Espacio confirmar  ·  Esc volver";
            SetVisible(false);
        }

        private static Image Panel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Texto anclado arriba a lo ancho del padre, entre las alturas <paramref name="topLeft"/>.y y <paramref name="bottomRight"/>.y.</summary>
        private static TMP_Text Text(string name, Transform parent, Vector2 topLeft, Vector2 bottomRight, float size, Color color,
                                     TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(topLeft.x, bottomRight.y);
            rect.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void SetVisible(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = false;
            _group.interactable = visible;
        }

        #endregion

        #region Lógica

        private void Rebuild()
        {
            _options = _provider?.Invoke() ?? Array.Empty<ChoiceOption>();
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, _options.Count - 1));
            Redraw();
        }

        private void Redraw()
        {
            if (_selected < _scroll) _scroll = _selected;
            if (_selected >= _scroll + VisibleRows) _scroll = _selected - VisibleRows + 1;
            for (int i = 0; i < VisibleRows; i++)
            {
                int index = _scroll + i;
                bool exists = index < _options.Count;
                _rows[i].gameObject.SetActive(exists);
                _tags[i].gameObject.SetActive(exists);
                if (!exists) continue;
                ChoiceOption option = _options[index];
                bool selected = index == _selected;
                _rows[i].text = (selected ? "▸ " : "   ") + option.Label;
                _rows[i].color = !option.Enabled ? Disabled : selected ? Gold : option.Color ?? Ink;
                _tags[i].text = option.Tag ?? string.Empty;
                _tags[i].color = option.Enabled ? Gold : Disabled;
            }
            bool flashing = !string.IsNullOrEmpty(_flash) && Time.unscaledTime < _flashUntil;
            string detail = _selected < _options.Count ? _options[_selected].Detail : string.Empty;
            _detail.text = flashing ? $"<color=#E8C468>{_flash}</color>" : detail ?? string.Empty;
        }

        private void Update()
        {
            if (!_open) return;
            if (!string.IsNullOrEmpty(_flash) && Time.unscaledTime >= _flashUntil)
            {
                _flash = null;
                Redraw();
            }
            if (Time.frameCount == _openedFrame) return; // la pulsación que lo abrió no cuenta

            if (CancelPressed())
            {
                AudioManager.PlaySfx(Sfx.UiClick, 0.6f, 0.9f);
                Action cancel = _onCancel;
                Close();
                cancel?.Invoke();
                return;
            }

            int move = ReadVertical();
            if (move != 0 && _options.Count > 0)
            {
                _selected = (_selected - move + _options.Count) % _options.Count;
                AudioManager.PlaySfx(Sfx.UiHover);
                Redraw();
            }

            if (!UIInput.ConfirmPressedThisFrame() || _selected >= _options.Count) return;
            ChoiceOption option = _options[_selected];
            if (!option.Enabled)
            {
                AudioManager.PlaySfx(Sfx.UiHover, 1f, 0.7f);
                return;
            }
            AudioManager.PlaySfx(Sfx.UiClick);
            int frameBefore = _openedFrame;
            if (option.CloseOnChoose) Close();
            option.OnChosen?.Invoke();
            // Si la opción abrió otro menú (submenú), ya está dibujado; si no, se refresca con los datos nuevos.
            if (_open && _openedFrame == frameBefore) Rebuild();
        }

        private static bool CancelPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame ||
                                                 Keyboard.current.backspaceKey.wasPressedThisFrame)) ||
                   (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame ||
                                                Gamepad.current.startButton.wasPressedThisFrame));
#else
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace);
#endif
        }

        /// <summary>+1 arriba, −1 abajo, con repetición al mantener (0,35 s y luego cada 0,12 s).</summary>
        private int ReadVertical()
        {
            float raw = 0f;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.upArrowKey.isPressed || k.wKey.isPressed) raw += 1f;
                if (k.downArrowKey.isPressed || k.sKey.isPressed) raw -= 1f;
            }
            Gamepad g = Gamepad.current;
            if (g != null) raw += g.dpad.ReadValue().y + g.leftStick.ReadValue().y;
#else
            raw = Input.GetAxisRaw("Vertical");
#endif
            int direction = Mathf.Abs(raw) > 0.5f ? (int)Mathf.Sign(raw) : 0;
            if (direction == 0)
            {
                _heldDirection = 0;
                return 0;
            }
            float now = Time.unscaledTime;
            if (direction != _heldDirection)
            {
                _heldDirection = direction;
                _repeatAt = now + 0.35f;
                return direction;
            }
            if (now < _repeatAt) return 0;
            _repeatAt = now + 0.12f;
            return direction;
        }

        #endregion
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Text;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Minimapa Metroidvania (esquina superior derecha) y Mapa Completo (M / clic del stick izquierdo).
    /// Dibuja con rectángulos de UI las salas de la zona actual que el Guardián ya pisó (MapSystem), la sala
    /// actual resaltada, su posición y los marcadores: velas (encendidas en ámbar, apagadas en gris), jefes
    /// pendientes (rojo), Sellos de Memoria y rejas cerradas (caminos bloqueados), cortinas de tinta y portales.
    /// El mapa completo pausa el juego y muestra la zona entera, el porcentaje de exploración del mundo y el
    /// de cada zona, con su leyenda.
    /// </summary>
    public class MinimapUI : MonoBehaviour
    {
        [Header("Minimapa")]
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text percentText;
        [Tooltip("Píxeles de UI por unidad del mundo en el minimapa.")]
        [SerializeField, Min(0.2f)] private float miniScale = 2f;

        [Header("Mapa completo")]
        [SerializeField] private CanvasGroup fullMapGroup;
        [SerializeField] private RectTransform fullMapArea;
        [SerializeField] private RectTransform fullMapContent;
        [SerializeField] private TMP_Text fullMapTitle;
        [SerializeField] private TMP_Text fullMapStats;
        [SerializeField] private TMP_Text fullMapZones;

        [Header("Estilo")]
        [SerializeField] private Sprite whiteSprite;
        [SerializeField] private Color roomFill = new Color(0.20f, 0.24f, 0.38f, 0.92f);
        [SerializeField] private Color roomBorder = new Color(0.56f, 0.66f, 0.85f, 1f);
        [SerializeField] private Color currentFill = new Color(0.42f, 0.36f, 0.20f, 0.95f);
        [SerializeField] private Color secretFill = new Color(0.36f, 0.20f, 0.42f, 0.95f);
        [SerializeField] private Color playerColor = new Color(0.91f, 0.77f, 0.41f, 1f);

        private static readonly Color CandleLit = new Color(1f, 0.69f, 0.31f);
        private static readonly Color CandleUnlit = new Color(0.55f, 0.52f, 0.6f);
        private static readonly Color BossColor = new Color(0.86f, 0.16f, 0.24f);
        private static readonly Color SealColor = new Color(0.56f, 0.66f, 0.95f);
        private static readonly Color GateColor = new Color(0.72f, 0.72f, 0.78f);
        private static readonly Color CurtainColor = new Color(0.66f, 0.42f, 0.92f);
        private static readonly Color PortalColor = new Color(0.56f, 0.89f, 0.82f);

        private sealed class RoomView
        {
            public MapRoomData Room;
            public Image Border;
            public Image Fill;
        }

        private sealed class MarkerView
        {
            public MapMarkerData Marker;
            public Image Icon;
        }

        private readonly List<RoomView> _miniRooms = new List<RoomView>();
        private readonly List<MarkerView> _miniMarkers = new List<MarkerView>();
        private readonly List<RoomView> _fullRooms = new List<RoomView>();
        private readonly List<MarkerView> _fullMarkers = new List<MarkerView>();
        private Image _miniPlayer;
        private Image _fullPlayer;
        private string _scene;
        private bool _dirty = true;
        private bool _open;
        private float _fullScale = 4f;
        private Vector2 _fullCenter;
        private static int _closedFrame = -1;

        /// <summary>El mapa completo está abierto (o se cerró este frame): la pausa no debe abrirse con la misma tecla.</summary>
        public static bool BlocksPause => IsOpen || Time.frameCount <= _closedFrame + 1;
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsOpen = false;
            _closedFrame = -1;
        }

        private void Awake()
        {
            SetFullVisible(false);
        }

        private void OnEnable()
        {
            MapSystem.Changed += MarkDirty;
            PlayerProgress.Changed += MarkDirty;
            LevelController.Started += OnLevelStarted;
        }

        private void OnDisable()
        {
            MapSystem.Changed -= MarkDirty;
            PlayerProgress.Changed -= MarkDirty;
            LevelController.Started -= OnLevelStarted;
            if (_open) TimeScaleController.PopPause();
            _open = false;
            IsOpen = false;
        }

        private void Start()
        {
            if (LevelController.Current != null) OnLevelStarted(LevelController.Current);
            Build();
        }

        private void OnLevelStarted(LevelController level)
        {
            if (levelText != null) levelText.text = level.LevelTitle;
            MarkDirty();
        }

        private void MarkDirty() => _dirty = true;

        #region Construcción

        private void Build()
        {
            _scene = SceneManager.GetActiveScene().name;
            BuildLayer(content, _miniRooms, _miniMarkers, ref _miniPlayer, 3f);
            BuildLayer(fullMapContent, _fullRooms, _fullMarkers, ref _fullPlayer, 6f);
            ComputeFullMapFit();
            _dirty = true;
        }

        private void BuildLayer(RectTransform parent, List<RoomView> rooms, List<MarkerView> markers, ref Image player, float markerSize)
        {
            rooms.Clear();
            markers.Clear();
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);

            foreach (MapRoomData room in MapSystem.RoomsIn(_scene))
            {
                Image border = NewImage("Room_" + room.id, parent, roomBorder);
                Image fill = NewImage("Fill", border.rectTransform, roomFill);
                RectTransform f = fill.rectTransform;
                f.anchorMin = Vector2.zero;
                f.anchorMax = Vector2.one;
                f.offsetMin = new Vector2(1f, 1f);
                f.offsetMax = new Vector2(-1f, -1f);
                rooms.Add(new RoomView { Room = room, Border = border, Fill = fill });
            }
            foreach (MapMarkerData marker in MapSystem.MarkersIn(_scene))
            {
                Image icon = NewImage("Marker_" + marker.type, parent, Color.white);
                icon.rectTransform.sizeDelta = Vector2.one * markerSize;
                // Rombo para jefes y sellos, cuadrado para el resto.
                if (marker.type == MapMarkerType.Boss || marker.type == MapMarkerType.Seal)
                    icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                markers.Add(new MarkerView { Marker = marker, Icon = icon });
            }
            player = NewImage("Player", parent, playerColor);
            player.rectTransform.sizeDelta = Vector2.one * (markerSize + 1f);
        }

        private Image NewImage(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            var image = go.AddComponent<Image>();
            image.sprite = whiteSprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void ComputeFullMapFit()
        {
            List<MapRoomData> rooms = MapSystem.RoomsIn(_scene).ToList();
            if (rooms.Count == 0 || fullMapArea == null) return;
            float xMin = rooms.Min(r => r.rect.xMin), xMax = rooms.Max(r => r.rect.xMax);
            float yMin = rooms.Min(r => r.rect.yMin), yMax = rooms.Max(r => r.rect.yMax);
            Vector2 area = fullMapArea.rect.size - new Vector2(16f, 16f);
            _fullScale = Mathf.Max(0.5f, Mathf.Min(area.x / Mathf.Max(1f, xMax - xMin), area.y / Mathf.Max(1f, yMax - yMin)));
            _fullCenter = new Vector2((xMin + xMax) / 2f, (yMin + yMax) / 2f);
        }

        #endregion

        #region Actualización

        private void LateUpdate()
        {
            if (_scene != SceneManager.GetActiveScene().name) Build();
            if (ToggleMapPressed()) ToggleFullMap();
            else if (_open && CancelPressed()) CloseFullMap();

            if (_dirty)
            {
                _dirty = false;
                RefreshLayer(_miniRooms, _miniMarkers, miniScale, Vector2.zero);
                if (_open) RefreshFullMap();
                if (percentText != null) percentText.text = $"Exploración {MapSystem.ExplorationPercent:0}%";
            }

            // El contenido del minimapa se traslada para que el Guardián quede en el centro.
            Transform player = PlayerEvents.PlayerTransform;
            if (player == null) return;
            Vector2 p = (Vector2)player.position + Vector2.up * 1.2f;
            if (content != null) content.anchoredPosition = -p * miniScale;
            if (_miniPlayer != null)
            {
                _miniPlayer.rectTransform.anchoredPosition = p * miniScale;
                _miniPlayer.enabled = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.6f;
            }
            if (_open && _fullPlayer != null)
            {
                _fullPlayer.rectTransform.anchoredPosition = (p - _fullCenter) * _fullScale;
                _fullPlayer.enabled = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.6f;
            }
        }

        private void RefreshLayer(List<RoomView> rooms, List<MarkerView> markers, float scale, Vector2 center)
        {
            string current = MapSystem.CurrentRoomId;
            var visible = new List<Rect>();
            foreach (RoomView view in rooms)
            {
                bool visited = MapSystem.IsVisited(view.Room.id);
                view.Border.gameObject.SetActive(visited);
                if (!visited) continue;
                visible.Add(view.Room.rect);
                RectTransform r = view.Border.rectTransform;
                r.anchoredPosition = (view.Room.rect.center - center) * scale;
                r.sizeDelta = view.Room.rect.size * scale;
                view.Fill.color = view.Room.id == current ? currentFill : view.Room.secret ? secretFill : roomFill;
            }
            foreach (MarkerView view in markers)
            {
                MapMarkerData m = view.Marker;
                // Los jefes se anuncian en cuanto se pisa la zona; el resto, al descubrir su sala.
                bool inVisitedRoom = visible.Any(rect => rect.Contains(m.position));
                bool show = MapSystem.IsMarkerPending(m) &&
                            (m.type == MapMarkerType.Boss ? MapSystem.SceneVisited(_scene) : inVisitedRoom);
                view.Icon.gameObject.SetActive(show);
                if (!show) continue;
                view.Icon.rectTransform.anchoredPosition = (m.position + Vector2.up * 0.8f - center) * scale;
                view.Icon.color = MarkerColor(m);
            }
        }

        private static Color MarkerColor(MapMarkerData m)
        {
            switch (m.type)
            {
                case MapMarkerType.Candle: return PlayerProgress.IsCheckpointLit(m.id) ? CandleLit : CandleUnlit;
                case MapMarkerType.Boss: return BossColor;
                case MapMarkerType.Seal: return SealColor;
                case MapMarkerType.Gate: return GateColor;
                case MapMarkerType.Curtain: return CurtainColor;
                default: return PortalColor;
            }
        }

        #endregion

        #region Mapa completo

        private void ToggleFullMap()
        {
            if (_open) CloseFullMap();
            else if (CanOpen()) OpenFullMap();
        }

        private static bool CanOpen() =>
            !TimeScaleController.IsPaused && !SceneFlow.IsTransitioning && !GameOverScreenUI.IsOpen &&
            !InventoryScreenUI.IsOpen && !ChoiceMenuUI.IsOpen && PlayerEvents.PlayerTransform != null;

        private void OpenFullMap()
        {
            _open = true;
            IsOpen = true;
            TimeScaleController.PushPause();
            Audio.AudioManager.PlaySfx(Audio.Sfx.UiClick, 0.8f, 0.9f);
            ComputeFullMapFit();
            RefreshFullMap();
            SetFullVisible(true);
        }

        private void CloseFullMap()
        {
            if (!_open) return;
            _open = false;
            IsOpen = false;
            _closedFrame = Time.frameCount;
            TimeScaleController.PopPause();
            Audio.AudioManager.PlaySfx(Audio.Sfx.UiClick, 0.6f, 1.1f);
            SetFullVisible(false);
        }

        private void RefreshFullMap()
        {
            RefreshLayer(_fullRooms, _fullMarkers, _fullScale, _fullCenter);
            string title = LevelController.Current != null ? LevelController.Current.LevelTitle : SceneNames.LevelTitle(_scene);
            if (fullMapTitle != null) fullMapTitle.text = $"MAPA · {title}";
            if (fullMapStats != null)
            {
                MapRoomData room = MapSystem.FindRoom(MapSystem.CurrentRoomId);
                fullMapStats.text = $"Exploración total: {MapSystem.ExplorationPercent:0}%   ·   Esta zona: {MapSystem.ScenePercent(_scene):0}%" +
                                    (room != null ? $"   ·   Estás en: {room.displayName}" : string.Empty);
            }
            if (fullMapZones != null)
            {
                var sb = new StringBuilder();
                foreach (string scene in SceneNames.Order)
                {
                    if (!MapSystem.SceneHasRooms(scene)) continue;
                    string name = SceneNames.LevelTitle(scene);
                    bool known = MapSystem.SceneVisited(scene);
                    sb.Append(scene == _scene ? "<color=#E8C468>▸ " : "  ");
                    sb.Append(known ? name : "???");
                    sb.Append(known ? $"  {MapSystem.ScenePercent(scene):0}%" : string.Empty);
                    sb.Append(scene == _scene ? "</color>\n" : "\n");
                }
                fullMapZones.text = sb.ToString();
            }
        }

        private void SetFullVisible(bool visible)
        {
            if (fullMapGroup == null) return;
            fullMapGroup.alpha = visible ? 1f : 0f;
            fullMapGroup.blocksRaycasts = visible;
            fullMapGroup.interactable = visible;
        }

        private static bool ToggleMapPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.leftStickButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        private static bool CancelPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        #endregion
    }
}

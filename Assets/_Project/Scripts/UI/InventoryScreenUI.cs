using System;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.UI
{
    public enum InventoryEntry
    {
        Potion = 0,
        Coins = 1,
        LostPage = 2,
        ClockShard = 3,
        InkAmulet = 4,
        Memories = 5,
        Sword = 6,
        Bow = 7,
    }

    /// <summary>
    /// Inventario del Guardián (Tab / Select del mando): pausa el juego y muestra una cuadrícula de casillas
    /// (pociones, monedas, objetos, recuerdos y armas) con su cantidad. La casilla seleccionada se mueve con
    /// las flechas / WASD / cruceta y su detalle (nombre, descripción y efecto acumulado) sale a la derecha.
    /// Confirmar sobre la poción cierra el inventario y bebe. Se cierra con Tab, Select, Esc o B.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class InventoryScreenUI : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public InventoryEntry entry;
            public Image frame;
            public Image icon;
            public TMP_Text count;
        }

        [SerializeField] private Slot[] slots = Array.Empty<Slot>();
        [SerializeField, Min(1)] private int columns = 4;
        [SerializeField] private Sprite slotSprite;
        [SerializeField] private Sprite slotSelectedSprite;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text effectText;
        [SerializeField] private TMP_Text actionText;
        [SerializeField] private TMP_Text footerText;
        [SerializeField] private Image detailIcon;

        private static int _closedFrame = -1;
        private CanvasGroup _group;
        private bool _open;
        private int _selected;
        private float _repeatAt;
        private Vector2Int _heldDirection;

        public static bool IsOpen { get; private set; }

        /// <summary>El menú de pausa no debe abrirse con la misma Esc que cerró el inventario.</summary>
        public static bool BlocksPause => IsOpen || Time.frameCount == _closedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsOpen = false;
            _closedFrame = -1;
        }

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        private void OnDisable()
        {
            if (_open) TimeScaleController.PopPause();
            _open = false;
            IsOpen = false;
        }

        private void Update()
        {
            if (!_open)
            {
                if (TogglePressed() && CanOpen()) Open();
                return;
            }

            if (TogglePressed() || CancelPressed())
            {
                Close();
                return;
            }

            Vector2Int move = ReadDirection();
            if (move != Vector2Int.zero) Move(move);
            if (UIInput.ConfirmPressedThisFrame()) Use();
        }

        private static bool CanOpen() =>
            !TimeScaleController.IsPaused && !SceneFlow.IsTransitioning && !GameOverScreenUI.IsOpen && !MinimapUI.BlocksPause &&
            PlayerEvents.PlayerTransform != null;

        private void Open()
        {
            _open = true;
            IsOpen = true;
            TimeScaleController.PushPause();
            Refresh();
            SetVisible(true);
        }

        private void Close()
        {
            if (!_open) return;
            _open = false;
            IsOpen = false;
            _closedFrame = Time.frameCount;
            TimeScaleController.PopPause();
            SetVisible(false);
        }

        private void Move(Vector2Int direction)
        {
            if (slots.Length == 0) return;
            int col = _selected % columns;
            int row = _selected / columns;
            int rows = Mathf.CeilToInt(slots.Length / (float)columns);
            col = (col + direction.x + columns) % columns;
            row = (row - direction.y + rows) % rows;
            int next = Mathf.Min(row * columns + col, slots.Length - 1);
            if (next == _selected) return;
            _selected = next;
            AudioManager.PlaySfx(Sfx.UiHover);
            Refresh();
        }

        private void Use()
        {
            if (_selected >= slots.Length) return;
            if (slots[_selected].entry == InventoryEntry.Sword)
            {
                // Equipo: armas, amuletos, diario de misiones y materiales (sigue en pausa).
                Close();
                EquipmentMenuUI.Open();
                return;
            }
            if (slots[_selected].entry != InventoryEntry.Potion) return;
            Transform player = PlayerEvents.PlayerTransform;
            var potions = player != null ? player.GetComponent<PlayerPotionUser>() : null;
            Close(); // primero se quita la pausa: beber necesita el tiempo en marcha
            if (potions != null) potions.TryDrink();
        }

        private void Refresh()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot == null) continue;
                (int amount, bool owned) = Amount(slot.entry);
                if (slot.frame != null) slot.frame.sprite = i == _selected ? slotSelectedSprite : slotSprite;
                if (slot.icon != null) slot.icon.color = owned ? Color.white : new Color(0.35f, 0.33f, 0.45f, 0.7f);
                if (slot.count != null) slot.count.text = CountLabel(slot.entry, amount);
            }

            if (_selected >= slots.Length) return;
            Slot current = slots[_selected];
            (string title, string description, string effect) = Describe(current.entry);
            if (nameText != null) nameText.text = title;
            if (descriptionText != null) descriptionText.text = description;
            if (effectText != null) effectText.text = effect;
            if (detailIcon != null && current.icon != null)
            {
                detailIcon.sprite = current.icon.sprite;
                detailIcon.color = current.icon.color;
            }
            if (actionText != null)
                actionText.text = current.entry == InventoryEntry.Potion
                    ? (PlayerProgress.Potions > 0 ? "Confirmar ▸ beber" : "Sin pociones")
                    : current.entry == InventoryEntry.Sword ? "Confirmar ▸ equipo y amuletos" : string.Empty;
            if (footerText != null)
                footerText.text = $"Monedas {PlayerProgress.Coins}   ·   Puntaje {ScoreManager.Score:000000}   ·   " +
                                  "Flechas mover · Tab cerrar";
        }

        private static (int amount, bool owned) Amount(InventoryEntry entry)
        {
            switch (entry)
            {
                case InventoryEntry.Potion: return (PlayerProgress.Potions, PlayerProgress.Potions > 0);
                case InventoryEntry.Coins: return (PlayerProgress.Coins, PlayerProgress.Coins > 0);
                case InventoryEntry.LostPage: return (PlayerProgress.LostPages, PlayerProgress.LostPages > 0);
                case InventoryEntry.ClockShard: return (PlayerProgress.ClockShards, PlayerProgress.ClockShards > 0);
                case InventoryEntry.InkAmulet: return (PlayerProgress.InkAmulets, PlayerProgress.InkAmulets > 0);
                case InventoryEntry.Memories:
                    int got = MemoryManager.HasInstance ? MemoryManager.Instance.RecoveredRequiredCount : 0;
                    return (got, got > 0);
                default: return (1, true); // armas: siempre equipadas
            }
        }

        private static string CountLabel(InventoryEntry entry, int amount)
        {
            switch (entry)
            {
                case InventoryEntry.Potion: return $"{amount}/{PlayerProgress.MaxPotions}";
                case InventoryEntry.Coins: return amount.ToString();
                case InventoryEntry.Memories:
                    return MemoryManager.HasInstance ? $"{amount}/{MemoryManager.Instance.RequiredCount}" : amount.ToString();
                case InventoryEntry.Sword:
                case InventoryEntry.Bow: return "E";
                default: return $"x{amount}";
            }
        }

        private static (string title, string description, string effect) Describe(InventoryEntry entry)
        {
            switch (entry)
            {
                case InventoryEntry.Potion:
                    return ("Poción de Éter",
                        "Éter destilado de los recuerdos. Bébela de pie con R (LT en el mando): el Guardián se detiene a " +
                        "beber y un golpe antes del trago la salva. La sueltan los enemigos y se compra en las velas.",
                        $"Cura {PlayerProgress.PotionHeal} PV · bolsa {PlayerProgress.Potions}/{PlayerProgress.MaxPotions} · " +
                        $"precio {PlayerProgress.PotionPrice} monedas");
                case InventoryEntry.Coins:
                    return ("Monedas de Memoria",
                        "Brillan donde cae un enemigo y vuelan hacia ti al acercarte; desaparecen a los 20 s. " +
                        "Gástalas en una vela encendida (E) para comprar pociones.",
                        $"Tienes {PlayerProgress.Coins} · +{ScoreManager.CoinPoints} puntos cada una");
                case InventoryEntry.LostPage:
                    return ("Página Perdida", "Una hoja arrancada de tu propia historia. Cada una alarga tu vida.",
                        $"+{PlayerProgress.HealthPerLostPage} PV máximos cada una · total " +
                        $"+{PlayerProgress.LostPages * PlayerProgress.HealthPerLostPage} PV");
                case InventoryEntry.ClockShard:
                    return ("Fragmento de Reloj", "Un engranaje que aún late. Acelera tus golpes.",
                        $"Velocidad de ataque x{PlayerProgress.AttackSpeedMultiplier:0.00}");
                case InventoryEntry.InkAmulet:
                    return ("Amuleto de Tinta", "Tinta de los Libros Malditos, domada. Tus ataques pesan más.",
                        $"Daño x{PlayerProgress.DamageMultiplier:0.00} (espada y flechas)");
                case InventoryEntry.Memories:
                    return ("Recuerdos", "Los recuerdos purificados de los Libros Malditos. Cada uno despierta una habilidad.",
                        MemoryManager.HasInstance
                            ? $"{MemoryManager.Instance.RecoveredRequiredCount}/{MemoryManager.Instance.RequiredCount} recuperados"
                            : string.Empty);
                case InventoryEntry.Sword:
                    WeaponSO weapon = WeaponSystem.Equipped;
                    int level = WeaponSystem.GetUpgradeLevel(weapon);
                    return (level > 0 ? $"{weapon.DisplayName} +{level}" : weapon.DisplayName,
                        "Combo de tres golpes con J / clic izquierdo (X). También ataca en el aire. C cambia de arma; " +
                        $"confirmar abre el equipo (amuletos {CharmManager.UsedSlots}/{CharmManager.Slots}).",
                        weapon.StatSummary(level));
                default:
                    return ("Arco del Guardián",
                        "Dispara la Flecha de Luz con I / clic derecho (B). Arriba o abajo inclina el tiro 30°. " +
                        "Transformado lanza tres flechas que atraviesan enemigos.",
                        $"Daño de la flecha x{PlayerProgress.DamageMultiplier:0.00}");
            }
        }

        private static bool TogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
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

        /// <summary>Dirección digital con repetición al mantener (0,35 s y luego cada 0,12 s).</summary>
        private Vector2Int ReadDirection()
        {
            Vector2 raw = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.leftArrowKey.isPressed || k.aKey.isPressed) raw.x -= 1f;
                if (k.rightArrowKey.isPressed || k.dKey.isPressed) raw.x += 1f;
                if (k.upArrowKey.isPressed || k.wKey.isPressed) raw.y += 1f;
                if (k.downArrowKey.isPressed || k.sKey.isPressed) raw.y -= 1f;
            }
            Gamepad g = Gamepad.current;
            if (g != null) raw += g.dpad.ReadValue() + g.leftStick.ReadValue();
#else
            raw = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            var direction = new Vector2Int(Mathf.Abs(raw.x) > 0.5f ? (int)Mathf.Sign(raw.x) : 0,
                                           Mathf.Abs(raw.y) > 0.5f ? (int)Mathf.Sign(raw.y) : 0);
            if (direction.x != 0) direction.y = 0;
            if (direction == Vector2Int.zero)
            {
                _heldDirection = Vector2Int.zero;
                return Vector2Int.zero;
            }
            float now = Time.unscaledTime;
            if (direction != _heldDirection)
            {
                _heldDirection = direction;
                _repeatAt = now + 0.35f;
                return direction;
            }
            if (now < _repeatAt) return Vector2Int.zero;
            _repeatAt = now + 0.12f;
            return direction;
        }

        private void SetVisible(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
        }
    }
}

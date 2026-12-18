using System.Text;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Pausa con Esc / Start: Continuar o volver al menú principal. Muestra un resumen del inventario
    /// (objetos con su efecto acumulado, pociones, monedas, recuerdos, puntaje y dificultad), que se
    /// rellena cada vez que se abre. El inventario completo, con casillas, se abre con Tab.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private TMP_Text inventoryText;

        private CanvasGroup _group;
        private bool _open;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(false);
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (menuButton != null) menuButton.onClick.AddListener(ToMenu);
        }

        private void OnDisable()
        {
            if (_open) TimeScaleController.PopPause();
            _open = false;
        }

        private void Update()
        {
            if (!PausePressed() || SceneFlow.IsTransitioning || GameOverScreenUI.IsOpen || InventoryScreenUI.BlocksPause ||
                ChoiceMenuUI.BlocksPause || MinimapUI.BlocksPause) return;
            if (_open) Close();
            else if (!TimeScaleController.IsPaused) Open();
        }

        private static bool PausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private void Open()
        {
            _open = true;
            TimeScaleController.PushPause();
            RefreshInventory();
            SetVisible(true);
            if (resumeButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        private void Close()
        {
            if (!_open) return;
            _open = false;
            TimeScaleController.PopPause();
            SetVisible(false);
        }

        private void ToMenu()
        {
            Close();
            SceneFlow.Load(SceneNames.MainMenu);
        }

        private void RefreshInventory()
        {
            if (inventoryText == null) return;
            var sb = new StringBuilder();
            Row(sb, "Páginas Perdidas", PlayerProgress.LostPages,
                $"+{PlayerProgress.LostPages * PlayerProgress.HealthPerLostPage} PV máximos");
            Row(sb, "Fragmentos de Reloj", PlayerProgress.ClockShards,
                $"vel. de ataque x{PlayerProgress.AttackSpeedMultiplier:0.00}");
            Row(sb, "Amuletos de Tinta", PlayerProgress.InkAmulets,
                $"daño x{PlayerProgress.DamageMultiplier:0.00}");
            Row(sb, "Pociones de Éter", PlayerProgress.Potions,
                $"+{PlayerProgress.PotionHeal} PV c/u · R para beber");
            sb.Append("Monedas<pos=46%>").Append(PlayerProgress.Coins).Append('\n');
            if (MemoryManager.HasInstance)
                sb.Append("Recuerdos<pos=46%>")
                  .Append(MemoryManager.Instance.RecoveredRequiredCount).Append('/')
                  .Append(MemoryManager.Instance.RequiredCount).Append('\n');
            sb.Append("Puntaje<pos=46%>").Append(ScoreManager.Score.ToString("000000"))
              .Append("   Récord ").Append(ScoreManager.Record.ToString("000000")).Append('\n');
            sb.Append("Dificultad<pos=46%>").Append(Difficulty.DisplayName(Difficulty.Current));
            inventoryText.text = sb.ToString();
        }

        private static void Row(StringBuilder sb, string name, int count, string effect)
        {
            sb.Append(name).Append("<pos=46%>x").Append(count);
            if (count > 0) sb.Append("<pos=58%><color=#C8C2D8>").Append(effect).Append("</color>");
            sb.Append('\n');
        }

        private void SetVisible(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
        }
    }
}

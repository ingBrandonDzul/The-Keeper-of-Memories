using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.UI
{
    /// <summary>Pausa con Esc / Start: Continuar o volver al menú principal.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button menuButton;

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
            if (!PausePressed() || SceneFlow.IsTransitioning) return;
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

        private void SetVisible(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
        }
    }
}

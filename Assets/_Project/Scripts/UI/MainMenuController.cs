using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Menú principal: CONTINUAR (solo si hay partida guardada: vuelve a la última vela encendida con todo el
    /// progreso), JUGAR (nueva partida → historia de introducción), DIFICULTAD (Fácil / Normal /
    /// Difícil, se cambia con cada pulsación y se recuerda entre sesiones), CONTROLES (teclado y mando),
    /// CRÉDITOS (panel con los datos del proyecto) y SALIR. Música melancólica de órgano y piano.
    /// Los paneles se abren con un fundido; Esc o VOLVER los cierran.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text saveSummaryText;
        [SerializeField] private TMP_Text emblemText;
        [SerializeField] private Button playButton;
        [SerializeField] private Button difficultyButton;
        [SerializeField] private TMP_Text difficultyLabel;
        [SerializeField] private Button controlsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private CanvasGroup mainGroup;
        [SerializeField] private CanvasGroup creditsPanel;
        [SerializeField] private Button creditsBackButton;
        [SerializeField] private CanvasGroup controlsPanel;
        [SerializeField] private Button controlsBackButton;
        [SerializeField, Min(0.01f)] private float panelFade = 0.25f;

        private CanvasGroup _openPanel;
        private Button _returnTo;
        private bool _starting;

        private void Awake()
        {
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            if (playButton != null) playButton.onClick.AddListener(Play);
            if (difficultyButton != null) difficultyButton.onClick.AddListener(CycleDifficulty);
            if (controlsButton != null) controlsButton.onClick.AddListener(OpenControls);
            if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (creditsBackButton != null) creditsBackButton.onClick.AddListener(ClosePanel);
            if (controlsBackButton != null) controlsBackButton.onClick.AddListener(ClosePanel);
            SetGroup(creditsPanel, 0f);
            SetGroup(controlsPanel, 0f);
            RefreshDifficulty();
            RefreshSave();
        }

        /// <summary>CONTINUAR solo con partida guardada; debajo, la zona, la exploración y el tiempo jugado.</summary>
        private void RefreshSave()
        {
            SaveData save = SaveSystem.HasSave ? SaveSystem.Peek() : null;
            bool hasSave = save != null;
            if (continueButton != null)
            {
                continueButton.interactable = hasSave;
                var label = continueButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.alpha = hasSave ? 1f : 0.35f;
                if (!hasSave) SkipInNavigation(continueButton);
            }
            if (saveSummaryText != null)
            {
                saveSummaryText.text = hasSave
                    ? $"{SceneNames.LevelTitle(save.scene)} · {save.explorationPercent:0}% · {SaveSystem.FormatPlayTime(save.playSeconds)}"
                    : string.Empty;
            }
            if (emblemText != null)
            {
                emblemText.text = EndingConditions.HasTrueEndingEmblem ? "◂ Emblema del Alba: la promesa cumplida ▸" : string.Empty;
            }
        }

        /// <summary>Saca un botón deshabilitado de la navegación explícita (mando y teclado lo saltan).</summary>
        private void SkipInNavigation(Selectable skipped)
        {
            Navigation own = skipped.navigation;
            foreach (Selectable s in GetComponentsInChildren<Selectable>(true))
            {
                if (s == skipped || s.navigation.mode != Navigation.Mode.Explicit) continue;
                Navigation nav = s.navigation;
                if (nav.selectOnUp == skipped) nav.selectOnUp = own.selectOnUp;
                if (nav.selectOnDown == skipped) nav.selectOnDown = own.selectOnDown;
                if (nav.selectOnLeft == skipped) nav.selectOnLeft = own.selectOnLeft;
                if (nav.selectOnRight == skipped) nav.selectOnRight = own.selectOnRight;
                s.navigation = nav;
            }
        }

        public void Continue()
        {
            if (_starting || !SaveSystem.HasSave) return;
            _starting = true;
            AudioManager.StopMusic(1.2f);
            if (!SaveSystem.ContinueGame())
            {
                _starting = false;
                RefreshSave();
            }
        }

        public void CycleDifficulty()
        {
            Difficulty.Current = Difficulty.Next(Difficulty.Current);
            RefreshDifficulty();
        }

        private void RefreshDifficulty()
        {
            if (difficultyLabel != null) difficultyLabel.text = $"DIFICULTAD: {Difficulty.DisplayName(Difficulty.Current)}";
        }

        private void Start()
        {
            Time.timeScale = 1f;
            AudioManager.PlayMusic(MusicTrack.Menu, 2.5f);
            SceneFlow.FadeInFromBlack(1.2f);
            Select(continueButton != null && continueButton.interactable ? continueButton : playButton);
        }

        private void Update()
        {
            float step = Time.unscaledDeltaTime / panelFade;
            float shown = Mathf.Max(Fade(creditsPanel, step), Fade(controlsPanel, step));
            if (mainGroup != null)
            {
                mainGroup.alpha = 1f - shown * 0.85f;
                mainGroup.interactable = shown < 0.01f;
                mainGroup.blocksRaycasts = shown < 0.01f;
            }
            if (_openPanel != null && UIInputCancel()) ClosePanel();
        }

        private float Fade(CanvasGroup panel, float step)
        {
            if (panel == null) return 0f;
            float a = Mathf.MoveTowards(panel.alpha, panel == _openPanel ? 1f : 0f, step);
            SetGroup(panel, a);
            return a;
        }

        private static bool UIInputCancel()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Keyboard.current != null &&
                   UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        public void Play()
        {
            if (_starting) return;
            _starting = true;
            PlayerProgress.NewGame();
            AudioManager.StopMusic(1.2f);
            SceneFlow.Load(SceneNames.IntroStory, 1.2f, 1f);
        }

        public void OpenCredits() => OpenPanel(creditsPanel, creditsBackButton, creditsButton);

        public void OpenControls() => OpenPanel(controlsPanel, controlsBackButton, controlsButton);

        private void OpenPanel(CanvasGroup panel, Button back, Button returnTo)
        {
            if (panel == null) return;
            _openPanel = panel;
            _returnTo = returnTo;
            Select(back);
        }

        public void ClosePanel()
        {
            _openPanel = null;
            Select(_returnTo != null ? _returnTo : playButton);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void Select(Selectable selectable)
        {
            if (selectable != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }

        private static void SetGroup(CanvasGroup group, float alpha)
        {
            if (group == null) return;
            group.alpha = alpha;
            group.interactable = alpha > 0.99f;
            group.blocksRaycasts = alpha > 0.01f;
        }
    }
}

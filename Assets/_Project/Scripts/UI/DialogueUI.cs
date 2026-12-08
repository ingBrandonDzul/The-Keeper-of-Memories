using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Caja de diálogo con texto máquina de escribir. Pausa el juego mientras está abierta; Confirmar
    /// completa la línea o pasa a la siguiente. Una por escena (en el HUD).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DialogueUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private GameObject continueHint;
        [SerializeField, Min(1f)] private float charactersPerSecond = 40f;
        [SerializeField, Min(0f)] private float fadeDuration = 0.2f;
        [Tooltip("Tamaño máximo del texto. Si la línea no cabe en la caja, se reduce hasta el mínimo.")]
        [SerializeField, Min(6f)] private float maxBodyFontSize = 16f;
        [SerializeField, Min(6f)] private float minBodyFontSize = 10f;

        private CanvasGroup _group;
        private Coroutine _routine;
        private bool _holdsPause;

        public static DialogueUI Instance { get; private set; }
        public static bool HasInstance => Instance != null;
        public bool IsOpen => _routine != null;

        private void Awake()
        {
            Instance = this;
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            FitBodyToBox();
        }

        /// <summary>
        /// El texto se ajusta solo al tamaño de la caja: las líneas largas (3 renglones) ya no se salen
        /// del marco en ninguna resolución. Se aplica aquí para que valga también en escenas ya generadas.
        /// </summary>
        private void FitBodyToBox()
        {
            if (bodyText == null) return;
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMax = maxBodyFontSize;
            bodyText.fontSizeMin = Mathf.Min(minBodyFontSize, maxBodyFontSize);
            bodyText.lineSpacing = 0f;
        }

        private void OnDisable()
        {
            if (_holdsPause) TimeScaleController.PopPause();
            _holdsPause = false;
            _routine = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open(string speaker, Color speakerColor, string[] lines, Action onClosed = null)
        {
            if (IsOpen || lines == null || lines.Length == 0) return;
            _routine = StartCoroutine(Run(speaker, speakerColor, lines, onClosed));
        }

        private IEnumerator Run(string speaker, Color speakerColor, string[] lines, Action onClosed)
        {
            TimeScaleController.PushPause();
            _holdsPause = true;
            if (speakerText != null)
            {
                speakerText.text = speaker;
                speakerText.color = speakerColor;
            }
            yield return Fade(0f, 1f);
            foreach (string line in lines)
            {
                yield return TypeLine(line);
                if (continueHint != null) continueHint.SetActive(true);
                yield return null;
                while (!UIInput.ConfirmPressedThisFrame()) yield return null;
                if (continueHint != null) continueHint.SetActive(false);
            }
            yield return Fade(1f, 0f);
            TimeScaleController.PopPause();
            _holdsPause = false;
            _routine = null;
            onClosed?.Invoke();
        }

        private IEnumerator TypeLine(string line)
        {
            if (continueHint != null) continueHint.SetActive(false);
            if (bodyText == null) yield break;
            bodyText.text = line;
            bodyText.maxVisibleCharacters = 0;
            bodyText.ForceMeshUpdate();
            int total = bodyText.textInfo.characterCount;
            yield return null;
            float shown = 0f;
            int lastTick = 0;
            while (shown < total)
            {
                if (UIInput.ConfirmPressedThisFrame()) break;
                shown += charactersPerSecond * Time.unscaledDeltaTime;
                int visible = Mathf.Min(total, Mathf.FloorToInt(shown));
                bodyText.maxVisibleCharacters = visible;
                if (visible - lastTick >= 3)
                {
                    lastTick = visible;
                    AudioManager.PlaySfx(Sfx.Typewriter, 0.35f);
                }
                yield return null;
            }
            bodyText.maxVisibleCharacters = int.MaxValue;
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                _group.alpha = Mathf.Lerp(from, to, t / fadeDuration);
                yield return null;
            }
            _group.alpha = to;
        }
    }
}

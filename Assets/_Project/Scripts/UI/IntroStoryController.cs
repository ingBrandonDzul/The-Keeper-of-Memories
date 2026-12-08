using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Historia de introducción: ilustraciones pixel con texto máquina de escribir y transiciones de
    /// fundido, paneo (traslación) y zoom (escala) — efecto Ken Burns sobre el RectTransform de la imagen.
    /// "Saltar" o terminar la historia lleva al Nivel 1.
    /// </summary>
    public class IntroStoryController : MonoBehaviour
    {
        [Serializable]
        public class Panel
        {
            public Sprite illustration;
            [TextArea(2, 5)] public string[] lines;
            [Tooltip("Paneo: posición inicial y final de la imagen (px de la referencia 640×360).")]
            public Vector2 panFrom;
            public Vector2 panTo;
            public float zoomFrom = 1f;
            public float zoomTo = 1.12f;
        }

        [SerializeField] private Panel[] panels = Array.Empty<Panel>();
        [SerializeField] private Image illustration;
        [SerializeField] private CanvasGroup illustrationGroup;
        [SerializeField] private TMP_Text storyText;
        [SerializeField] private GameObject continueHint;
        [SerializeField] private Button skipButton;
        [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
        [SerializeField, Min(0.1f)] private float holdAfterLine = 1.8f;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 1f;
        [SerializeField] private string nextScene = SceneNames.Level1;

        private bool _leaving;
        private Coroutine _kenBurns;

        private void Awake()
        {
            if (skipButton != null) skipButton.onClick.AddListener(Leave);
            if (illustrationGroup != null) illustrationGroup.alpha = 0f;
            if (storyText != null) storyText.text = string.Empty;
            if (continueHint != null) continueHint.SetActive(false);
        }

        private void Start()
        {
            AudioManager.PlayMusic(MusicTrack.Intro, 2f);
            SceneFlow.FadeInFromBlack(0.8f);
            StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            yield return new WaitForSeconds(0.6f);
            foreach (Panel panel in panels)
            {
                if (_leaving) yield break;
                float duration = EstimateDuration(panel);
                if (illustration != null) illustration.sprite = panel.illustration;
                if (_kenBurns != null) StopCoroutine(_kenBurns);
                _kenBurns = StartCoroutine(KenBurns(panel, duration + fadeSeconds * 2f));
                yield return FadeIllustration(0f, 1f);

                foreach (string line in panel.lines)
                {
                    yield return TypeLine(line);
                    float until = Time.time + holdAfterLine;
                    if (continueHint != null) continueHint.SetActive(true);
                    yield return null;
                    while (Time.time < until && !UIInput.ConfirmPressedThisFrame()) yield return null;
                    if (continueHint != null) continueHint.SetActive(false);
                }

                if (storyText != null) StartCoroutine(FadeText());
                yield return FadeIllustration(1f, 0f);
            }
            Leave();
        }

        private float EstimateDuration(Panel panel)
        {
            float total = 0f;
            foreach (string line in panel.lines) total += line.Length / charactersPerSecond + holdAfterLine;
            return Mathf.Max(3f, total);
        }

        /// <summary>Paneo y zoom interpolados: T(lerp(a, b, t)) · S(lerp(z0, z1, t)) sobre la imagen.</summary>
        private IEnumerator KenBurns(Panel panel, float duration)
        {
            if (illustration == null) yield break;
            RectTransform rect = illustration.rectTransform;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                rect.anchoredPosition = Vector2.Lerp(panel.panFrom, panel.panTo, k);
                float zoom = Mathf.Lerp(panel.zoomFrom, panel.zoomTo, k);
                rect.localScale = new Vector3(zoom, zoom, 1f);
                yield return null;
            }
        }

        private IEnumerator TypeLine(string line)
        {
            if (storyText == null) yield break;
            storyText.alpha = 1f;
            storyText.text = line;
            storyText.maxVisibleCharacters = 0;
            storyText.ForceMeshUpdate();
            int total = storyText.textInfo.characterCount;
            yield return null;
            float shown = 0f;
            int lastTick = 0;
            while (shown < total)
            {
                if (UIInput.ConfirmPressedThisFrame()) break;
                shown += charactersPerSecond * Time.deltaTime;
                int visible = Mathf.Min(total, Mathf.FloorToInt(shown));
                storyText.maxVisibleCharacters = visible;
                if (visible - lastTick >= 2)
                {
                    lastTick = visible;
                    AudioManager.PlaySfx(Sfx.Typewriter, 0.3f);
                }
                yield return null;
            }
            storyText.maxVisibleCharacters = int.MaxValue;
        }

        private IEnumerator FadeIllustration(float from, float to)
        {
            if (illustrationGroup == null) yield break;
            for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
            {
                illustrationGroup.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            illustrationGroup.alpha = to;
        }

        private IEnumerator FadeText()
        {
            for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
            {
                storyText.alpha = 1f - t / fadeSeconds;
                yield return null;
            }
            storyText.text = string.Empty;
            storyText.alpha = 1f;
        }

        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            AudioManager.StopMusic(1.2f);
            SceneFlow.Load(nextScene, 1.2f, 1f);
        }
    }
}

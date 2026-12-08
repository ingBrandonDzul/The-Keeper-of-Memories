using System.Collections;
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
    /// Tarjeta de puntaje final al terminar los créditos: el Sello de Memoria (imagen) gira con su círculo de
    /// runas, el puntaje sube contando, aparece el rango del Guardián y, si se batió, «¡NUEVO RÉCORD!».
    /// Botones: VOLVER A JUGAR (nueva partida desde la historia) y MENÚ PRINCIPAL.
    /// </summary>
    public class FinalScoreScreenUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private CanvasGroup buttonsGroup;
        [SerializeField] private TMP_Text scoreValue;
        [SerializeField] private TMP_Text recordText;
        [SerializeField] private TMP_Text newRecordText;
        [SerializeField] private TMP_Text rankText;
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private RectTransform sealImage;
        [SerializeField] private RectTransform runeCircle;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button menuButton;
        [SerializeField, Min(0.2f)] private float countSeconds = 2.2f;

        private bool _shown;
        private bool _leaving;

        public bool IsShown => _shown;

        private void Awake()
        {
            if (replayButton != null) replayButton.onClick.AddListener(Replay);
            if (menuButton != null) menuButton.onClick.AddListener(ToMenu);
            SetGroup(group, 0f, false);
            SetGroup(buttonsGroup, 0f, false);
            if (newRecordText != null) newRecordText.alpha = 0f;
        }

        public void Show()
        {
            if (_shown) return;
            _shown = true;
            StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            int score = ScoreManager.Score;
            if (scoreValue != null) scoreValue.text = "000000";
            if (rankText != null) rankText.text = string.Empty;
            if (recordText != null) recordText.text = $"Récord {ScoreManager.Record:000000}";
            if (statsText != null)
                statsText.text = $"Dificultad {Difficulty.DisplayName(Difficulty.Current)}   ·   Caídas {ScoreManager.Deaths}";

            yield return Fade(group, 0f, 1f, 1f);
            SetGroup(group, 1f, true);

            // Conteo con curva ease-out: rápido al principio, se asienta al final.
            int lastTick = -1;
            for (float t = 0f; t < countSeconds; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / countSeconds, 3f);
                int shown = Mathf.RoundToInt(score * k);
                if (scoreValue != null) scoreValue.text = shown.ToString("000000");
                int tick = Mathf.FloorToInt(t * 14f);
                if (tick != lastTick && score > 0)
                {
                    lastTick = tick;
                    AudioManager.PlaySfx(Sfx.Typewriter, 0.4f, 1.3f);
                }
                yield return null;
            }
            if (scoreValue != null) scoreValue.text = score.ToString("000000");
            AudioManager.PlaySfx(Sfx.Purify, 0.8f, 1f);
            if (rankText != null) rankText.text = $"Rango: {Rank(score)}";
            if (ScoreManager.IsNewRecord && newRecordText != null)
            {
                AudioManager.PlaySfx(Sfx.Checkpoint, 0.8f, 1.2f);
                newRecordText.alpha = 1f;
            }
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Fade(buttonsGroup, 0f, 1f, 0.5f);
            SetGroup(buttonsGroup, 1f, true);
            if (menuButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(menuButton.gameObject);
        }

        /// <summary>Título según el puntaje (ya multiplicado por la dificultad).</summary>
        public static string Rank(int score)
        {
            if (score >= 10000) return "Guardián Eterno";
            if (score >= 7000) return "Guardián de la Memoria";
            if (score >= 4000) return "Custodio de Páginas";
            if (score >= 1500) return "Aprendiz del Archivo";
            return "Eco Olvidado";
        }

        private void Update()
        {
            if (!_shown) return;
            float t = Time.unscaledTime;
            if (runeCircle != null) runeCircle.localRotation = Quaternion.Euler(0f, 0f, -t * 12f);
            if (sealImage != null)
            {
                // El sello flota (traslación senoidal) y respira (escala).
                sealImage.anchoredPosition = new Vector2(sealImage.anchoredPosition.x, Mathf.Sin(t * 1.3f) * 3f);
                float s = 1f + 0.03f * Mathf.Sin(t * 2f);
                sealImage.localScale = new Vector3(s, s, 1f);
            }
            if (newRecordText != null && newRecordText.alpha > 0f)
            {
                float p = 1f + 0.08f * Mathf.Sin(t * 6f);
                newRecordText.rectTransform.localScale = new Vector3(p, p, 1f);
            }
        }

        public void Replay()
        {
            if (_leaving || SceneFlow.IsTransitioning) return;
            _leaving = true;
            PlayerProgress.NewGame();
            AudioManager.StopMusic(1.2f);
            SceneFlow.Load(SceneNames.IntroStory, 1.2f, 1f);
        }

        public void ToMenu()
        {
            if (_leaving || SceneFlow.IsTransitioning) return;
            _leaving = true;
            SceneFlow.Load(SceneNames.MainMenu, 1.5f, 1f);
        }

        private static IEnumerator Fade(CanvasGroup g, float from, float to, float seconds)
        {
            if (g == null) yield break;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetGroup(g, Mathf.Lerp(from, to, t / seconds), false);
                yield return null;
            }
        }

        private static void SetGroup(CanvasGroup g, float alpha, bool interactive)
        {
            if (g == null) return;
            g.alpha = alpha;
            g.interactable = interactive;
            g.blocksRaycasts = interactive;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Panel narrativo que se abre al recuperar un recuerdo. Pausa el juego, escribe cada línea con efecto
    /// máquina de escribir y avanza con Confirmar. Si llegan varios recuerdos seguidos, los encola.
    /// Todo usa tiempo real: funciona con timeScale 0.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class MemoryFragmentPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tomeText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Image illustration;
        [Tooltip("Indicador de 'pulsa para continuar' (opcional).")]
        [SerializeField] private GameObject continueHint;
        [SerializeField] private AudioSource audioSource;

        [SerializeField, Min(1f)] private float charactersPerSecond = 45f;
        [SerializeField, Min(0f)] private float fadeDuration = 0.35f;
        [SerializeField] private bool pauseGameWhileOpen = true;

        private readonly Queue<MemorySO> _queue = new Queue<MemorySO>();
        private CanvasGroup _group;
        private Coroutine _routine;
        private bool _holdsPause;

        public bool IsOpen => _routine != null;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(0f);
        }

        private void OnEnable() => MemoryEvents.MemoryUnlocked += Enqueue;

        private void OnDisable()
        {
            MemoryEvents.MemoryUnlocked -= Enqueue;
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            _queue.Clear();
            ReleasePause();
            SetVisible(0f);
        }

        private void Enqueue(MemorySO memory)
        {
            if (memory == null) return;
            _queue.Enqueue(memory);
            if (_routine == null) _routine = StartCoroutine(ShowQueue());
        }

        private IEnumerator ShowQueue()
        {
            if (pauseGameWhileOpen && !_holdsPause)
            {
                TimeScaleController.PushPause();
                _holdsPause = true;
            }

            while (_queue.Count > 0)
            {
                MemorySO memory = _queue.Dequeue();
                Populate(memory);
                yield return Fade(0f, 1f);

                foreach (string line in memory.Lines)
                {
                    yield return TypeLine(line);
                    yield return WaitForConfirm();
                }

                yield return Fade(1f, 0f);
            }

            ReleasePause();
            _routine = null;
        }

        private void Populate(MemorySO memory)
        {
            if (titleText != null) titleText.text = memory.Title;
            if (tomeText != null) tomeText.text = memory.TomeName;
            if (bodyText != null) bodyText.text = string.Empty;
            if (illustration != null)
            {
                illustration.sprite = memory.Illustration;
                illustration.enabled = memory.Illustration != null;
            }
            if (audioSource != null && memory.Stinger != null) audioSource.PlayOneShot(memory.Stinger);
        }

        private IEnumerator TypeLine(string line)
        {
            if (continueHint != null) continueHint.SetActive(false);
            if (bodyText == null) yield break;

            bodyText.text = line;
            bodyText.maxVisibleCharacters = 0;
            bodyText.ForceMeshUpdate();
            int total = bodyText.textInfo.characterCount;

            // Esperar un frame para que la pulsación que cerró la línea anterior no salte esta.
            yield return null;

            float shown = 0f;
            while (shown < total)
            {
                if (UIInput.ConfirmPressedThisFrame()) break;
                shown += charactersPerSecond * Time.unscaledDeltaTime;
                bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                yield return null;
            }

            bodyText.maxVisibleCharacters = int.MaxValue;
        }

        private IEnumerator WaitForConfirm()
        {
            if (continueHint != null) continueHint.SetActive(true);
            yield return null;
            while (!UIInput.ConfirmPressedThisFrame()) yield return null;
            if (continueHint != null) continueHint.SetActive(false);
        }

        private IEnumerator Fade(float from, float to)
        {
            if (fadeDuration <= 0f)
            {
                SetVisible(to);
                yield break;
            }

            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                SetVisible(Mathf.Lerp(from, to, t / fadeDuration));
                yield return null;
            }
            SetVisible(to);
        }

        private void SetVisible(float alpha)
        {
            if (_group == null) return;
            _group.alpha = alpha;
            _group.interactable = alpha > 0.99f;
            _group.blocksRaycasts = alpha > 0.01f;
        }

        private void ReleasePause()
        {
            if (!_holdsPause) return;
            _holdsPause = false;
            TimeScaleController.PopPause();
        }
    }
}

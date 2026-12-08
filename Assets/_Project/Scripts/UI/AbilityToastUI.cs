using System.Collections;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Aviso "Habilidad adquirida". Espera a que se cierre el panel de memoria (juego en pausa) para no
    /// taparlo, y después muestra cada habilidad durante unos segundos en tiempo real.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class AbilityToastUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text headerText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private string header = "Habilidad adquirida";
        [SerializeField, Min(0.5f)] private float visibleSeconds = 3f;
        [SerializeField, Min(0f)] private float fadeDuration = 0.25f;

        private readonly Queue<AbilityType> _queue = new Queue<AbilityType>();
        private CanvasGroup _group;
        private Coroutine _routine;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
        }

        private void OnEnable() => MemoryEvents.AbilityGranted += OnAbilityGranted;

        private void OnDisable()
        {
            MemoryEvents.AbilityGranted -= OnAbilityGranted;
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            _queue.Clear();
            _group.alpha = 0f;
        }

        private void OnAbilityGranted(AbilityType ability, MemorySO source)
        {
            _queue.Enqueue(ability);
            if (_routine == null) _routine = StartCoroutine(ShowQueue());
        }

        private IEnumerator ShowQueue()
        {
            while (_queue.Count > 0)
            {
                while (TimeScaleController.IsPaused) yield return null;

                AbilityType ability = _queue.Dequeue();
                if (headerText != null) headerText.text = header;
                if (nameText != null) nameText.text = ability.DisplayName();
                if (descriptionText != null) descriptionText.text = ability.Description();

                yield return Fade(0f, 1f);
                for (float t = 0f; t < visibleSeconds; t += Time.unscaledDeltaTime) yield return null;
                yield return Fade(1f, 0f);
            }
            _routine = null;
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

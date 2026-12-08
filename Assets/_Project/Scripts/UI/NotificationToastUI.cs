using System.Collections;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>Muestra en cola los avisos de <see cref="GameNotifications"/> (zona, objetos, velas, jefe).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class NotificationToastUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text detailText;
        [SerializeField, Min(0.5f)] private float visibleSeconds = 2.4f;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.3f;
        [Tooltip("Desplazamiento vertical de entrada (traslación de la UI).")]
        [SerializeField] private float slideDistance = 12f;

        private readonly Queue<(string, string)> _queue = new Queue<(string, string)>();
        private CanvasGroup _group;
        private RectTransform _rect;
        private Vector2 _basePosition;
        private Coroutine _routine;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _rect = (RectTransform)transform;
            _basePosition = _rect.anchoredPosition;
            _group.alpha = 0f;
        }

        private void OnEnable() => GameNotifications.Posted += OnPosted;

        private void OnDisable()
        {
            GameNotifications.Posted -= OnPosted;
            _queue.Clear();
            _routine = null;
            _group.alpha = 0f;
        }

        private void OnPosted(string title, string detail)
        {
            _queue.Enqueue((title, detail));
            if (_routine == null) _routine = StartCoroutine(Show());
        }

        private IEnumerator Show()
        {
            while (_queue.Count > 0)
            {
                (string title, string detail) = _queue.Dequeue();
                if (titleText != null) titleText.text = title;
                if (detailText != null)
                {
                    detailText.text = detail;
                    detailText.gameObject.SetActive(!string.IsNullOrEmpty(detail));
                }
                yield return Animate(0f, 1f);
                for (float t = 0f; t < visibleSeconds; t += Time.unscaledDeltaTime) yield return null;
                yield return Animate(1f, 0f);
            }
            _routine = null;
        }

        private IEnumerator Animate(float from, float to)
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Lerp(from, to, t / fadeSeconds);
                _group.alpha = k;
                _rect.anchoredPosition = _basePosition + Vector2.up * ((1f - k) * slideDistance);
                yield return null;
            }
            _group.alpha = to;
            _rect.anchoredPosition = _basePosition;
        }
    }
}

using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>Créditos finales que suben (traslación vertical constante) y vuelven al menú.</summary>
    public class CreditsController : MonoBehaviour
    {
        [SerializeField] private RectTransform scrollContent;
        [SerializeField, Min(1f)] private float scrollSpeed = 22f;
        [Tooltip("Posición Y final (anchoredPosition) a la que termina el desplazamiento.")]
        [SerializeField] private float endY = 900f;
        [SerializeField] private Button backButton;
        [SerializeField, Min(0f)] private float holdAtEnd = 4f;

        private float _endReachedAt = -1f;
        private bool _leaving;

        private void Awake()
        {
            if (backButton != null) backButton.onClick.AddListener(Leave);
        }

        private void Start()
        {
            AudioManager.PlayMusic(MusicTrack.Epilogue, 2f);
            SceneFlow.FadeInFromBlack(1.2f);
        }

        private void Update()
        {
            if (scrollContent == null || _leaving) return;
            float speed = scrollSpeed;
            Vector2 p = scrollContent.anchoredPosition;
            if (p.y < endY)
            {
                p.y = Mathf.Min(endY, p.y + speed * Time.deltaTime);
                scrollContent.anchoredPosition = p;
                return;
            }
            if (_endReachedAt < 0f) _endReachedAt = Time.time;
            if (Time.time - _endReachedAt > holdAtEnd) Leave();
        }

        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            SceneFlow.Load(SceneNames.MainMenu, 1.5f, 1f);
        }
    }
}

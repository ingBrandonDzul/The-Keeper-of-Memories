using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Créditos finales que suben (traslación vertical constante). Al terminar (o con SALTAR) se muestra la
    /// tarjeta de puntaje final, que tiene los botones para volver a jugar o ir al menú. Sin tarjeta, vuelve al menú.
    /// </summary>
    public class CreditsController : MonoBehaviour
    {
        [SerializeField] private RectTransform scrollContent;
        [SerializeField, Min(1f)] private float scrollSpeed = 22f;
        [Tooltip("Posición Y final (anchoredPosition) a la que termina el desplazamiento.")]
        [SerializeField] private float endY = 900f;
        [SerializeField] private Button backButton;
        [SerializeField, Min(0f)] private float holdAtEnd = 4f;
        [Tooltip("Tarjeta de puntaje final (opcional).")]
        [SerializeField] private FinalScoreScreenUI finalScore;
        [Tooltip("Los créditos se atenúan a este alfa cuando aparece la tarjeta.")]
        [SerializeField] private CanvasGroup scrollGroup;

        private float _endReachedAt = -1f;
        private bool _leaving;

        private void Awake()
        {
            if (backButton != null) backButton.onClick.AddListener(Skip);
        }

        private void Start()
        {
            AudioManager.PlayMusic(MusicTrack.Epilogue, 2f);
            SceneFlow.FadeInFromBlack(1.2f);
        }

        private void Update()
        {
            if (scrollContent == null || _leaving || (finalScore != null && finalScore.IsShown)) return;
            float speed = scrollSpeed;
            Vector2 p = scrollContent.anchoredPosition;
            if (p.y < endY)
            {
                p.y = Mathf.Min(endY, p.y + speed * Time.deltaTime);
                scrollContent.anchoredPosition = p;
                return;
            }
            if (_endReachedAt < 0f) _endReachedAt = Time.time;
            if (Time.time - _endReachedAt > holdAtEnd) Finish();
        }

        /// <summary>SALTAR: va directo a la tarjeta de puntaje (o al menú si ya está a la vista).</summary>
        public void Skip()
        {
            if (finalScore != null && !finalScore.IsShown) Finish();
            else Leave();
        }

        private void Finish()
        {
            if (finalScore == null)
            {
                Leave();
                return;
            }
            if (finalScore.IsShown) return;
            if (scrollGroup != null) scrollGroup.alpha = 0.15f;
            if (backButton != null) backButton.gameObject.SetActive(false);
            finalScore.Show();
        }

        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            SceneFlow.Load(SceneNames.MainMenu, 1.5f, 1f);
        }
    }
}

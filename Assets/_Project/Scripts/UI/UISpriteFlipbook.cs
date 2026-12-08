using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Anima una Image de la UI recorriendo los frames de una hoja de sprites (los mismos que usa el
    /// Animator en el mundo). Usa tiempo no escalado: sigue animando en menús y pantallas con el juego en pausa.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class UISpriteFlipbook : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames = System.Array.Empty<Sprite>();
        [SerializeField, Min(0.1f)] private float framesPerSecond = 6f;
        [Tooltip("Desfase inicial (s) para que dos personajes no respiren a la vez.")]
        [SerializeField] private float timeOffset;

        private Image _image;

        private void Awake() => _image = GetComponent<Image>();

        private void Update()
        {
            if (_image == null || frames == null || frames.Length == 0) return;
            int index = Mathf.FloorToInt((Time.unscaledTime + timeOffset) * framesPerSecond) % frames.Length;
            Sprite frame = frames[index];
            if (frame != null && _image.sprite != frame) _image.sprite = frame;
        }
    }
}

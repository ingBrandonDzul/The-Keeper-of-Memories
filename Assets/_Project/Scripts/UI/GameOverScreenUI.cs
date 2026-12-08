using System.Collections;
using System.Collections.Generic;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Pantalla de derrota: el juego se pausa, la pantalla se tiñe de tinta y un Libro Maldito absorbe las
    /// motas doradas (los recuerdos del Guardián). Muestra una frase de la historia, los puntos perdidos, el
    /// puntaje y los recuerdos recuperados. REINTENTAR recarga desde el último punto de control;
    /// MENÚ PRINCIPAL vuelve al menú. LevelController la crea desde Resources/KeeperGameOverScreen.
    /// </summary>
    public class GameOverScreenUI : MonoBehaviour
    {
        public const string ResourcePath = "KeeperGameOverScreen";

        [SerializeField] private CanvasGroup group;
        [SerializeField] private CanvasGroup detailsGroup;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text flavorText;
        [SerializeField] private TMP_Text penaltyText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text memoriesText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button menuButton;
        [Tooltip("Libro Maldito del centro: late (escala) mientras devora recuerdos.")]
        [SerializeField] private RectTransform tome;
        [SerializeField] private RectTransform moteLayer;
        [SerializeField] private Sprite moteSprite;
        [SerializeField] private Color memoryColor = new Color(0.91f, 0.77f, 0.41f);
        [SerializeField] private Color devouredColor = new Color(0.66f, 0.42f, 0.92f);
        [SerializeField, TextArea(1, 3)] private string[] flavorLines =
        {
            "El Devorador de Memorias se alimenta de tu olvido.",
            "Ella sigue esperando bajo el Árbol de los Susurros.",
            "Otra página de tu vida se pierde en la tinta.",
            "Un guardián sin recuerdos es solo una armadura vacía.",
        };

        private class Mote
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 From;
            public float Age;
            public float Life;
        }

        private readonly List<Mote> _motes = new List<Mote>();
        private bool _paused;
        private bool _leaving;
        private float _spawnDebt;

        public static bool IsOpen { get; private set; }

        private void Awake()
        {
            if (retryButton != null) retryButton.onClick.AddListener(Retry);
            if (menuButton != null) menuButton.onClick.AddListener(ToMenu);
            SetGroup(group, 0f, false);
            SetGroup(detailsGroup, 0f, false);
        }

        /// <summary>Muestra la pantalla y pausa el juego hasta que se elija una opción.</summary>
        public void Show()
        {
            IsOpen = true;
            if (!_paused)
            {
                _paused = true;
                TimeScaleController.PushPause();
            }
            Fill();
            StartCoroutine(Reveal());
        }

        private void Fill()
        {
            if (flavorText != null && flavorLines.Length > 0)
                flavorText.text = flavorLines[Random.Range(0, flavorLines.Length)];
            int lost = ScoreManager.LastDeathPenalty;
            if (penaltyText != null) penaltyText.text = lost > 0 ? $"-{lost} puntos" : "Sin puntos que perder";
            if (scoreText != null) scoreText.text = $"Puntaje {ScoreManager.Score:000000}   ·   Récord {ScoreManager.Record:000000}";
            if (memoriesText != null)
            {
                memoriesText.text = MemoryManager.HasInstance
                    ? $"Recuerdos recuperados {MemoryManager.Instance.RecoveredRequiredCount}/{MemoryManager.Instance.RequiredCount}   ·   Caídas {ScoreManager.Deaths}"
                    : $"Caídas {ScoreManager.Deaths}";
            }
        }

        private IEnumerator Reveal()
        {
            AudioManager.SetMusicDuck(0.3f);
            AudioManager.PlaySfx(Sfx.SealOpen, 0.7f, 0.6f);
            yield return Fade(group, 0f, 1f, 0.9f, false);
            SetGroup(group, 1f, true);

            // Título letra a letra (como si la tinta lo escribiera).
            if (titleText != null)
            {
                titleText.ForceMeshUpdate();
                int total = titleText.textInfo.characterCount;
                for (float shown = 0f; shown < total; shown += 22f * Time.unscaledDeltaTime)
                {
                    titleText.maxVisibleCharacters = Mathf.FloorToInt(shown);
                    yield return null;
                }
                titleText.maxVisibleCharacters = int.MaxValue;
            }
            yield return Fade(detailsGroup, 0f, 1f, 0.5f, true);
            if (retryButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(retryButton.gameObject);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (tome != null)
            {
                // Latido: escala 1 → 1.08 con un pulso doble, y un leve balanceo (rotación).
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 2.4f)), 6f);
                float s = 1f + 0.08f * beat;
                tome.localScale = new Vector3(s, s, 1f);
                tome.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 3f);
            }
            UpdateMotes(dt);
        }

        /// <summary>Las motas nacen en un anillo y espiralan hacia el libro, pasando de oro a púrpura.</summary>
        private void UpdateMotes(float dt)
        {
            if (moteLayer != null && tome != null && moteSprite != null && !_leaving)
            {
                _spawnDebt += 14f * dt;
                while (_spawnDebt >= 1f)
                {
                    _spawnDebt -= 1f;
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    float radius = Random.Range(140f, 230f);
                    _motes.Add(CreateMote(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f) * radius));
                }
            }
            // Centro del libro (su pivote está abajo) en coordenadas de la capa de motas.
            Vector2 target = tome != null && moteLayer != null
                ? (Vector2)moteLayer.InverseTransformPoint(tome.TransformPoint(tome.rect.center))
                : Vector2.zero;
            for (int i = _motes.Count - 1; i >= 0; i--)
            {
                Mote m = _motes[i];
                m.Age += dt;
                float k = m.Age / m.Life;
                if (k >= 1f)
                {
                    Destroy(m.Rect.gameObject);
                    _motes.RemoveAt(i);
                    continue;
                }
                float ease = k * k;
                Vector2 p = Vector2.Lerp(m.From, target, ease);
                // Rotación del punto alrededor del libro: espiral.
                float swirl = (1f - k) * 0.9f;
                Vector2 d = p - target;
                float cos = Mathf.Cos(swirl), sin = Mathf.Sin(swirl);
                m.Rect.anchoredPosition = target + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
                Color c = Color.Lerp(memoryColor, devouredColor, k);
                c.a = Mathf.Clamp01(k * 4f) * (1f - k * k);
                m.Image.color = c;
            }
        }

        private Mote CreateMote(Vector2 from)
        {
            var go = new GameObject("Devoured Memory", typeof(RectTransform));
            go.transform.SetParent(moteLayer, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            float size = Random.value < 0.25f ? 4f : 2f;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = from;
            var image = go.AddComponent<Image>();
            image.sprite = moteSprite;
            image.raycastTarget = false;
            image.color = new Color(0f, 0f, 0f, 0f);
            return new Mote { Rect = rect, Image = image, From = from, Life = Random.Range(1.6f, 2.8f) };
        }

        public void Retry()
        {
            if (!Leave()) return;
            SceneFlow.ReloadCurrent(0.8f);
        }

        public void ToMenu()
        {
            if (!Leave()) return;
            SceneFlow.Load(SceneNames.MainMenu, 1f, 1f);
        }

        private bool Leave()
        {
            if (_leaving || SceneFlow.IsTransitioning) return false;
            _leaving = true;
            SetGroup(detailsGroup, detailsGroup != null ? detailsGroup.alpha : 0f, false);
            Unpause();
            AudioManager.SetMusicDuck(1f);
            return true;
        }

        private void Unpause()
        {
            if (!_paused) return;
            _paused = false;
            TimeScaleController.PopPause();
        }

        private void OnDestroy()
        {
            Unpause();
            IsOpen = false;
        }

        private static IEnumerator Fade(CanvasGroup g, float from, float to, float seconds, bool interactive)
        {
            if (g == null) yield break;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetGroup(g, Mathf.Lerp(from, to, t / seconds), false);
                yield return null;
            }
            SetGroup(g, to, interactive);
        }

        private static void SetGroup(CanvasGroup g, float alpha, bool interactive)
        {
            if (g == null) return;
            g.alpha = alpha;
            g.interactable = interactive;
            g.blocksRaycasts = interactive || alpha > 0.01f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsOpen = false;
    }
}

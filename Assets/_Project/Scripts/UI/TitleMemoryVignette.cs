using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Escena de la pantalla de inicio: el Guardián a un lado y Ella (el Eco) al otro. Ella se desvanece y
    /// parpadea como un recuerdo que se escapa; de su figura salen motas doradas (sus recuerdos) que suben y
    /// se vuelven púrpura al ser devoradas. La cinta roja que los unía está rota y se deshilacha.
    /// Un texto que cambia cuenta en pocas líneas qué se perdió.
    /// </summary>
    public class TitleMemoryVignette : MonoBehaviour
    {
        [Header("Ella")]
        [SerializeField] private RectTransform her;
        [SerializeField] private Graphic herGraphic;
        [SerializeField, Range(0f, 1f)] private float herMinAlpha = 0.22f;
        [SerializeField, Range(0f, 1f)] private float herMaxAlpha = 0.85f;

        [Header("Cinta roja (rota)")]
        [Tooltip("Segmentos desde la mano de Ella (índice 0) hacia el Guardián.")]
        [SerializeField] private Graphic[] ribbonSegments = System.Array.Empty<Graphic>();

        [Header("Recuerdos que se escapan")]
        [SerializeField] private RectTransform moteLayer;
        [SerializeField] private Sprite moteSprite;
        [SerializeField, Min(0f)] private float motesPerSecond = 7f;
        [SerializeField] private Color memoryColor = new Color(0.91f, 0.77f, 0.41f);
        [SerializeField] private Color devouredColor = new Color(0.66f, 0.42f, 0.92f);

        [Header("Texto")]
        [SerializeField] private TMP_Text caption;
        [SerializeField, TextArea(1, 3)] private string[] captionLines = System.Array.Empty<string>();
        [SerializeField, Min(1f)] private float captionSeconds = 5.5f;

        private class Mote
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public float Size;
        }

        private readonly List<Mote> _motes = new List<Mote>();
        private readonly Stack<Mote> _pool = new Stack<Mote>();
        private Vector2 _herBase;
        private Color _herColor = Color.white;
        private float _flickerUntil;
        private float _spawnDebt;
        private int _captionIndex = -1;
        private float _captionStart;

        private void Awake()
        {
            if (her != null) _herBase = her.anchoredPosition;
            if (herGraphic != null) _herColor = herGraphic.color;
            if (caption != null) caption.alpha = 0f;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdateHer(t, dt);
            UpdateRibbon(t);
            UpdateMotes(dt);
            UpdateCaption(t);
        }

        /// <summary>Alfa que respira (senoidal) con parpadeos bruscos al azar, y un leve vaivén (traslación).</summary>
        private void UpdateHer(float t, float dt)
        {
            if (herGraphic != null)
            {
                float a = Mathf.Lerp(herMinAlpha, herMaxAlpha, 0.5f + 0.5f * Mathf.Sin(t * 0.8f));
                if (t < _flickerUntil) a *= 0.2f;
                else if (Random.value < dt * 0.35f) _flickerUntil = t + Random.Range(0.05f, 0.16f);
                herGraphic.color = new Color(_herColor.r, _herColor.g, _herColor.b, a);
            }
            if (her != null)
                her.anchoredPosition = _herBase + new Vector2(Mathf.Sin(t * 0.33f) * 4f, Mathf.Sin(t * 0.9f) * 2f);
        }

        /// <summary>Cada segmento tiembla con ruido Perlin y se apaga hacia el Guardián: el hilo se deshace.</summary>
        private void UpdateRibbon(float t)
        {
            int n = ribbonSegments.Length;
            for (int i = 0; i < n; i++)
            {
                Graphic g = ribbonSegments[i];
                if (g == null) continue;
                float along = n > 1 ? i / (float)(n - 1) : 0f;
                float noise = Mathf.PerlinNoise(i * 0.73f, t * 0.7f);
                float a = Mathf.Clamp01((1f - along * 1.15f) * 1.2f) * Mathf.Lerp(0.35f, 1f, noise);
                if (noise < 0.3f) a = 0f; // huecos que van y vienen
                Color c = g.color;
                g.color = new Color(c.r, c.g, c.b, a);
            }
        }

        private void UpdateMotes(float dt)
        {
            if (moteLayer != null && her != null && moteSprite != null)
            {
                _spawnDebt += motesPerSecond * dt;
                while (_spawnDebt >= 1f)
                {
                    _spawnDebt -= 1f;
                    Spawn();
                }
            }

            for (int i = _motes.Count - 1; i >= 0; i--)
            {
                Mote m = _motes[i];
                m.Age += dt;
                float k = m.Age / m.Life;
                if (k >= 1f)
                {
                    m.Rect.gameObject.SetActive(false);
                    _pool.Push(m);
                    _motes.RemoveAt(i);
                    continue;
                }
                // Suben y se curvan hacia arriba a la izquierda (donde el Devorador se los lleva).
                m.Velocity += new Vector2(-6f, 4f) * dt;
                m.Rect.anchoredPosition += m.Velocity * dt;
                Color c = Color.Lerp(memoryColor, devouredColor, Mathf.SmoothStep(0f, 1f, k * 1.4f));
                c.a = Mathf.Sin(k * Mathf.PI);
                m.Image.color = c;
                float s = m.Size * (1f - 0.5f * k);
                m.Rect.sizeDelta = new Vector2(s, s);
            }
        }

        private void Spawn()
        {
            Mote m = _pool.Count > 0 ? _pool.Pop() : CreateMote();
            m.Rect.gameObject.SetActive(true);
            Vector2 local = moteLayer.InverseTransformPoint(her.position);
            m.Rect.anchoredPosition = local + new Vector2(Random.Range(-16f, 16f), Random.Range(20f, 130f));
            m.Velocity = new Vector2(Random.Range(-10f, 6f), Random.Range(10f, 24f));
            m.Age = 0f;
            m.Life = Random.Range(2.5f, 4.5f);
            m.Size = Random.value < 0.2f ? 4f : 2f;
            _motes.Add(m);
        }

        private Mote CreateMote()
        {
            var go = new GameObject("Memory Mote", typeof(RectTransform));
            go.transform.SetParent(moteLayer, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var image = go.AddComponent<Image>();
            image.sprite = moteSprite;
            image.raycastTarget = false;
            return new Mote { Rect = rect, Image = image };
        }

        /// <summary>Las frases entran y salen con fundido; cada una dura <see cref="captionSeconds"/>.</summary>
        private void UpdateCaption(float t)
        {
            if (caption == null || captionLines.Length == 0) return;
            if (_captionIndex < 0 || t - _captionStart >= captionSeconds)
            {
                _captionIndex = (_captionIndex + 1) % captionLines.Length;
                _captionStart = t;
                caption.text = captionLines[_captionIndex];
            }
            float local = t - _captionStart;
            const float fade = 0.9f;
            caption.alpha = Mathf.Min(Mathf.Clamp01(local / fade), Mathf.Clamp01((captionSeconds - local) / fade));
        }
    }
}

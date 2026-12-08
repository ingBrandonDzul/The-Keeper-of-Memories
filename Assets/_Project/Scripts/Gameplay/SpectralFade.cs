using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>Translucidez que respira (Eco de Ella, fantasmas): alfa senoidal entre dos valores.</summary>
    public class SpectralFade : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] renderers;
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.35f;
        [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.75f;
        [SerializeField, Min(0.01f)] private float frequency = 0.4f;

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<SpriteRenderer>();
        }

        private void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f * frequency);
            float alpha = Mathf.Lerp(minAlpha, maxAlpha, k);
            foreach (SpriteRenderer r in renderers)
            {
                if (r == null) continue;
                Color c = r.color;
                c.a = alpha;
                r.color = c;
            }
        }
    }
}

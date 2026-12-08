using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Estela (afterimage): una copia congelada de un sprite en su posición, rotación y escala del mundo
    /// (la escala con signo conserva la orientación) que se desvanece y se encoge un poco.
    /// </summary>
    public class AfterImage : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Color _color;
        private float _life;
        private float _age;
        private Vector3 _scale;

        public static void Spawn(SpriteRenderer source, Color color, float lifetime)
        {
            if (source == null || source.sprite == null) return;
            var go = new GameObject("AfterImage");
            Transform t = source.transform;
            go.transform.SetPositionAndRotation(t.position, t.rotation);
            go.transform.localScale = t.lossyScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = source.sprite;
            r.sortingLayerID = source.sortingLayerID;
            r.sortingOrder = source.sortingOrder - 2;
            FxLibrary library = FxLibrary.Instance;
            if (library != null && library.unlitMaterial != null) r.sharedMaterial = library.unlitMaterial;
            r.color = color;
            var ghost = go.AddComponent<AfterImage>();
            ghost._renderer = r;
            ghost._color = color;
            ghost._life = Mathf.Max(0.05f, lifetime);
            ghost._scale = go.transform.localScale;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float k = _age / _life;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            _renderer.color = new Color(_color.r, _color.g, _color.b, _color.a * (1f - k) * (1f - k));
            float s = 1f - 0.08f * k;
            transform.localScale = new Vector3(_scale.x * s, _scale.y * s, _scale.z);
        }
    }
}

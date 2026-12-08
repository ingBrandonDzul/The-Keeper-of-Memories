using System.Collections.Generic;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Hojas que caen en el epílogo. Cada hoja es un sprite con GeometricTransform2D: traslación con
    /// velocidad constante (deriva y caída) y rotación constante o de balanceo. Al salir por abajo se
    /// recicla arriba (CaptureBasePose reinicia el origen de la transformación).
    /// </summary>
    public class LeafSpawner : MonoBehaviour
    {
        [SerializeField] private Sprite[] leafSprites;
        [SerializeField, Min(1)] private int count = 26;
        [SerializeField] private Vector2 area = new Vector2(22f, 12f);
        [SerializeField] private Vector2 fallVelocityMin = new Vector2(-0.7f, -0.6f);
        [SerializeField] private Vector2 fallVelocityMax = new Vector2(-0.2f, -1.3f);
        [SerializeField] private Color tint = new Color(0.85f, 0.75f, 0.45f, 1f);
        [SerializeField] private string sortingLayer = "Foreground";
        [SerializeField] private Material material;

        private readonly List<GeometricTransform2D> _leaves = new List<GeometricTransform2D>();

        private void Start()
        {
            if (leafSprites == null || leafSprites.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Leaf_{i}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(Random.Range(-area.x, area.x) * 0.5f, Random.Range(-area.y, area.y) * 0.5f, 0f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float s = Random.Range(0.8f, 1.5f);
                go.transform.localScale = new Vector3(s, s, 1f);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = leafSprites[i % leafSprites.Length];
                renderer.color = Color.Lerp(tint, Color.white, Random.value * 0.3f);
                renderer.sortingLayerName = sortingLayer;
                renderer.sortingOrder = 30;
                if (material != null) renderer.sharedMaterial = material;

                var transform2D = go.AddComponent<GeometricTransform2D>();
                Configure(transform2D);
                _leaves.Add(transform2D);
            }
        }

        private void Configure(GeometricTransform2D leaf)
        {
            leaf.Translation.mode = TranslationMode.Velocity;
            leaf.Translation.velocity = new Vector2(Random.Range(fallVelocityMin.x, fallVelocityMax.x),
                                                    Random.Range(fallVelocityMax.y, fallVelocityMin.y));
            if (Random.value < 0.5f)
            {
                leaf.Rotation.mode = RotationMode.Constant;
                leaf.Rotation.angularSpeed = Random.Range(-140f, 140f);
            }
            else
            {
                leaf.Rotation.mode = RotationMode.Oscillate;
                leaf.Rotation.amplitude = Random.Range(25f, 60f);
                leaf.Rotation.frequency = Random.Range(0.3f, 0.8f);
            }
        }

        private void LateUpdate()
        {
            float bottom = -area.y * 0.5f;
            foreach (GeometricTransform2D leaf in _leaves)
            {
                Vector3 p = leaf.transform.localPosition;
                if (p.y > bottom && p.x > -area.x * 0.5f - 2f) continue;
                leaf.transform.localPosition = new Vector3(Random.Range(-area.x * 0.3f, area.x * 0.6f), area.y * 0.5f, 0f);
                leaf.CaptureBasePose();
                Configure(leaf);
            }
        }
    }
}

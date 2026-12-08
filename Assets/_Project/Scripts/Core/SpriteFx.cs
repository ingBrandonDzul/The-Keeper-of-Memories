using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Ráfagas de partículas de sprite sin ParticleSystem (sin materiales que configurar).</summary>
    public static class SpriteFx
    {
        public static void Burst(Vector2 position, Color color, int count = 14, float speed = 3f, float lifetime = 0.8f,
                                 float gravity = -0.5f, float scale = 1f, Sprite sprite = null, string sortingLayer = "FX",
                                 float drag = 1.5f)
        {
            FxLibrary library = FxLibrary.Instance;
            if (sprite == null && library != null) sprite = library.mote;
            if (sprite == null) return;
            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float magnitude = speed * UnityEngine.Random.Range(0.4f, 1f);
                var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * magnitude;
                Spawn(sprite, position, velocity, gravity, UnityEngine.Random.Range(-180f, 180f),
                      lifetime * UnityEngine.Random.Range(0.7f, 1.2f), scale, scale * 0.3f, color, sortingLayer, drag);
            }
        }

        public static FxParticle Spawn(Sprite sprite, Vector2 position, Vector2 velocity, float gravity, float angularVelocity,
                                       float lifetime, float startScale, float endScale, Color color,
                                       string sortingLayer = "FX", float drag = 0f, int order = 20)
        {
            var go = new GameObject("FxParticle");
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = order;
            FxLibrary library = FxLibrary.Instance;
            if (library != null && library.unlitMaterial != null) renderer.sharedMaterial = library.unlitMaterial;
            var particle = go.AddComponent<FxParticle>();
            particle.Init(renderer, velocity, gravity, angularVelocity, lifetime, startScale, endScale, color, drag);
            return particle;
        }
    }
}

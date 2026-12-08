using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Emisor continuo de motas (objetos, portales, sellos).</summary>
    public class SpriteSparkleEmitter : MonoBehaviour
    {
        [SerializeField] private Color color = new Color(0.91f, 0.77f, 0.41f, 1f);
        [SerializeField, Min(0.1f)] private float rate = 6f;
        [SerializeField] private Vector2 area = new Vector2(0.6f, 0.6f);
        [SerializeField] private Vector2 velocity = new Vector2(0f, 0.6f);
        [SerializeField, Min(0.1f)] private float lifetime = 1.1f;
        [SerializeField, Min(0.1f)] private float scale = 1f;

        private float _accumulator;

        public void Configure(Color newColor, float newRate, Vector2 newArea, Vector2 newVelocity, float newLifetime = 1.1f)
        {
            color = newColor;
            rate = newRate;
            area = newArea;
            velocity = newVelocity;
            lifetime = newLifetime;
        }

        private void Update()
        {
            FxLibrary library = FxLibrary.Instance;
            if (library == null || library.mote == null) return;
            _accumulator += rate * Time.deltaTime;
            while (_accumulator >= 1f)
            {
                _accumulator -= 1f;
                Vector2 p = (Vector2)transform.position + new Vector2(UnityEngine.Random.Range(-area.x, area.x) * 0.5f,
                                                                      UnityEngine.Random.Range(-area.y, area.y) * 0.5f);
                Vector2 v = velocity + UnityEngine.Random.insideUnitCircle * 0.25f;
                SpriteFx.Spawn(library.mote, p, v, 0f, 0f, lifetime, scale, scale * 0.4f, color);
            }
        }
    }
}

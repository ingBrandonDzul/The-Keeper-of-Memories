using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Partícula de sprite mínima: velocidad, gravedad, giro, desvanecimiento y escala. Cada frame aplica
    /// la traslación (p += v·dt), la rotación (θ += ω·dt) y la escala (lerp) al Transform.
    /// </summary>
    public class FxParticle : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Vector2 _velocity;
        private float _gravity;
        private float _angularVelocity;
        private float _lifetime;
        private float _age;
        private float _startScale;
        private float _endScale;
        private Color _color;
        private float _drag;

        public void Init(SpriteRenderer spriteRenderer, Vector2 velocity, float gravity, float angularVelocity,
                         float lifetime, float startScale, float endScale, Color color, float drag)
        {
            _renderer = spriteRenderer;
            _velocity = velocity;
            _gravity = gravity;
            _angularVelocity = angularVelocity;
            _lifetime = Mathf.Max(0.05f, lifetime);
            _startScale = startScale;
            _endScale = endScale;
            _color = color;
            _drag = drag;
            _age = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            float k = _age / _lifetime;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            _velocity.y -= _gravity * dt;
            _velocity *= 1f / (1f + _drag * dt);
            transform.position += (Vector3)(_velocity * dt);
            transform.Rotate(0f, 0f, _angularVelocity * dt);
            float s = Mathf.Lerp(_startScale, _endScale, k);
            transform.localScale = new Vector3(s, s, 1f);
            Color c = _color;
            c.a *= 1f - k * k;
            _renderer.color = c;
        }
    }
}

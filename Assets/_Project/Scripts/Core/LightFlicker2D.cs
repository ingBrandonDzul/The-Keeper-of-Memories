using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Parpadeo suave de una Light 2D (velas: ±10 % según BLENDER_PIPELINE.md §4). Ruido Perlin con
    /// semilla propia para que dos velas no parpadeen a la vez.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class LightFlicker2D : MonoBehaviour
    {
        [SerializeField, Range(0f, 0.5f)] private float amount = 0.1f;
        [SerializeField, Min(0f)] private float speed = 7f;

        private Light2D _light;
        private float _baseIntensity;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light2D>();
            _baseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
            _light.intensity = _baseIntensity * (1f + noise * amount);
        }

        private void OnDisable()
        {
            if (_light != null) _light.intensity = _baseIntensity;
        }
    }
}

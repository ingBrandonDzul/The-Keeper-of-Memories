using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Sacudida de cámara por "trauma" (Squirrel Eiserloh, GDC 2016): el trauma (0–1) decae linealmente y
    /// el desplazamiento es trauma² · ruido Perlin, así los golpes pequeños apenas se notan y los grandes sí.
    /// CameraFollow2D suma <see cref="Sample"/> después de su suavizado.
    /// </summary>
    public static class CameraShake
    {
        private static float _trauma;
        private static float _time;

        /// <summary>Desplazamiento máximo en unidades con trauma 1.</summary>
        public static float MaxOffset { get; set; } = 0.5f;
        /// <summary>Trauma que se pierde por segundo.</summary>
        public static float Decay { get; set; } = 1.4f;
        public static float Trauma => _trauma;

        public static void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));

        public static Vector2 Sample(float deltaTime)
        {
            if (_trauma <= 0f) return Vector2.zero;
            _time += deltaTime * 25f;
            float shake = _trauma * _trauma;
            float x = Mathf.PerlinNoise(_time, 0.37f) * 2f - 1f;
            float y = Mathf.PerlinNoise(0.71f, _time) * 2f - 1f;
            _trauma = Mathf.Max(0f, _trauma - Decay * deltaTime);
            return new Vector2(x, y) * (MaxOffset * shake);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _trauma = 0f;
            _time = 0f;
        }
    }
}

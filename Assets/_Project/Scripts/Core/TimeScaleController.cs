using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Único punto que escribe <see cref="Time.timeScale"/>. Arbitra entre pausas (panel de memoria, menú)
    /// y hitstop para que un hitstop que termina no "despause" un panel abierto, ni al revés.
    /// </summary>
    public static class TimeScaleController
    {
        private static int _pauseRequests;
        private static float _hitStopScale = 1f;

        public static bool IsPaused => _pauseRequests > 0;
        public static bool IsInHitStop => _hitStopScale < 1f;

        /// <summary>Apila una petición de pausa. Cada Push necesita su Pop.</summary>
        public static void PushPause()
        {
            _pauseRequests++;
            Apply();
        }

        public static void PopPause()
        {
            _pauseRequests = Mathf.Max(0, _pauseRequests - 1);
            Apply();
        }

        public static void SetHitStop(float scale)
        {
            _hitStopScale = Mathf.Clamp01(scale);
            Apply();
        }

        public static void ClearHitStop()
        {
            _hitStopScale = 1f;
            Apply();
        }

        private static void Apply() => Time.timeScale = IsPaused ? 0f : _hitStopScale;

        // Con "Reload Domain" desactivado (por defecto en Unity 6.6) los estáticos sobreviven entre Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pauseRequests = 0;
            _hitStopScale = 1f;
        }
    }
}

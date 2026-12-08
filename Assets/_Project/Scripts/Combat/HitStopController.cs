using System.Collections;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Combat
{
    /// <summary>
    /// Congela el juego un instante en cada <see cref="CombatEvents.HitConfirmed"/>. Mide en tiempo real
    /// (Time.unscaledTime): una espera escalada nunca terminaría con timeScale 0. Un golpe que llega
    /// durante un hitstop activo solo lo alarga si termina más tarde: nunca lo reinicia ni lo acumula.
    /// Si no hay uno en la escena, se crea solo al arrancar.
    /// </summary>
    [DisallowMultipleComponent]
    public class HitStopController : MonoBehaviour
    {
        [Tooltip("Escala de tiempo durante el hitstop. 0 = congelado total.")]
        [SerializeField, Range(0f, 1f)] private float slowTimeScale;
        [Tooltip("Tope de seguridad: un hitstop más largo se siente como lag.")]
        [SerializeField, Min(0f)] private float maxDuration = 0.18f;
        [Tooltip("Opción de accesibilidad / ajustes del jugador.")]
        [SerializeField] private bool hitStopEnabled = true;

        private float _activeUntilRealtime;
        private Coroutine _routine;

        public bool HitStopEnabled
        {
            get => hitStopEnabled;
            set => hitStopEnabled = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<HitStopController>() != null) return;
            var go = new GameObject("[HitStop]");
            go.AddComponent<HitStopController>();
            DontDestroyOnLoad(go);
        }

        private void OnEnable() => CombatEvents.HitConfirmed += OnHitConfirmed;

        private void OnDisable()
        {
            CombatEvents.HitConfirmed -= OnHitConfirmed;
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
                TimeScaleController.ClearHitStop();
            }
            _activeUntilRealtime = 0f;
        }

        private void OnHitConfirmed(HitEvent hit) => Trigger(hit.HitStop);

        public void Trigger(float duration)
        {
            if (!hitStopEnabled || duration <= 0f) return;

            float end = Time.unscaledTime + Mathf.Min(duration, maxDuration);
            if (end <= _activeUntilRealtime) return;
            _activeUntilRealtime = end;

            if (_routine == null) _routine = StartCoroutine(HitStopRoutine());
        }

        private IEnumerator HitStopRoutine()
        {
            TimeScaleController.SetHitStop(slowTimeScale);
            while (Time.unscaledTime < _activeUntilRealtime)
                yield return null;
            TimeScaleController.ClearHitStop();
            _routine = null;
        }
    }
}

using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Reja de hierro que solo se abre con su palanca (<see cref="GateLever"/>), puesta al otro lado: un atajo
    /// que se desbloquea al volver por el camino largo. Una vez abierta queda abierta en la partida guardada.
    /// </summary>
    public class OneWayGate : MonoBehaviour
    {
        [SerializeField] private string gateId;
        [Tooltip("La parte que se mueve (barrotes y colisionador).")]
        [SerializeField] private Transform bars;
        [SerializeField] private Collider2D solid;
        [SerializeField, Min(0.1f)] private float liftHeight = 3.6f;
        [SerializeField, Min(0.05f)] private float liftSeconds = 0.9f;

        public bool IsOpen { get; private set; }
        public string SaveId => "gate:" + (string.IsNullOrEmpty(gateId) ? $"{gameObject.scene.name}_{name}" : gateId);

        private void Start()
        {
            if (PlayerProgress.IsCollected(SaveId)) OpenInstant();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            PlayerProgress.MarkCollected(SaveId);
            StartCoroutine(Lift());
        }

        private void OpenInstant()
        {
            IsOpen = true;
            if (bars != null) bars.localPosition += Vector3.up * liftHeight;
            if (solid != null) solid.enabled = false;
        }

        private IEnumerator Lift()
        {
            AudioManager.PlaySfxAt(Sfx.SealOpen, transform.position, 1f, 0.7f, 8f, 26f);
            CameraShake.AddTrauma(0.2f);
            Vector3 start = bars != null ? bars.localPosition : Vector3.zero;
            for (float t = 0f; t < liftSeconds; t += Time.deltaTime)
            {
                if (bars != null) bars.localPosition = start + Vector3.up * (liftHeight * Mathf.SmoothStep(0f, 1f, t / liftSeconds));
                yield return null;
            }
            if (bars != null) bars.localPosition = start + Vector3.up * liftHeight;
            if (solid != null) solid.enabled = false;
            AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 0.8f, 1.2f, 8f, 26f);
            GameNotifications.Post("Atajo abierto", "La reja de hierro se levanta");
        }
    }
}

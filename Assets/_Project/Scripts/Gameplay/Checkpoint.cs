using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Vela de punto de control: al tocarla se enciende (animación + luz cálida que crece), cura al
    /// jugador por completo y guarda la posición de reaparición. Las velas encendidas siguen encendidas
    /// al recargar la escena.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private string checkpointId;
        [SerializeField] private Animator animator;
        [SerializeField] private string unlitState = "unlit";
        [SerializeField] private string litState = "lit";
        [SerializeField] private Light2D flameLight;
        [SerializeField, Min(0f)] private float litIntensity = 1.6f;
        [SerializeField, Min(0f)] private float litRadius = 4.5f;
        [Tooltip("Desplazamiento del punto de reaparición respecto a la vela.")]
        [SerializeField] private Vector2 respawnOffset = new Vector2(0f, 0.1f);

        private bool _lit;
        private float _lightK;

        public string Id => string.IsNullOrEmpty(checkpointId) ? $"{gameObject.scene.name}_{name}" : checkpointId;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Start()
        {
            _lit = PlayerProgress.IsCheckpointLit(Id);
            _lightK = _lit ? 1f : 0f;
            PlayState(_lit ? litState : unlitState);
            ApplyLight();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.Health.IsAlive) return;

            bool firstTime = !_lit;
            _lit = true;
            PlayerProgress.SetCheckpoint(gameObject.scene.name, Id, (Vector2)transform.position + respawnOffset);
            if (player.Health.Current < player.Health.Max) player.Health.Heal(player.Health.Max);
            if (!firstTime) return;

            PlayState(litState);
            AudioManager.PlaySfx(Sfx.Checkpoint);
            SpriteFx.Burst((Vector2)transform.position + Vector2.up * 2f, new Color(1f, 0.75f, 0.4f), 16, 2.5f, 0.9f, -1f);
            GameNotifications.Post("Vela encendida", "Punto de control · vida restaurada");
        }

        private void Update()
        {
            if (flameLight == null) return;
            float target = _lit ? 1f : 0f;
            if (Mathf.Approximately(_lightK, target)) return;
            _lightK = Mathf.MoveTowards(_lightK, target, Time.deltaTime * 1.5f);
            ApplyLight();
        }

        private void ApplyLight()
        {
            if (flameLight == null) return;
            // La luz se enciende escalando radio e intensidad desde un rescoldo apenas visible.
            flameLight.intensity = Mathf.Lerp(0.15f, litIntensity, _lightK);
            flameLight.pointLightOuterRadius = Mathf.Lerp(0.8f, litRadius, _lightK);
        }

        private void PlayState(string state)
        {
            if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(state))
                animator.Play(state, 0, 0f);
        }
    }
}

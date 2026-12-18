using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Vela de descanso (punto de control). Al pasar junto a ella se enciende (animación + luz cálida que crece)
    /// y fija el punto de reaparición. Con Interactuar (E / Y) el Guardián descansa: recupera toda la vida,
    /// rellena la bolsa de pociones y la partida se guarda en disco (SaveSystem). El descanso se ve y se oye:
    /// la llama crece y late, suben motas doradas, suena un acorde y aparece "Partida guardada".
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class RestCandle : MonoBehaviour, IInteractable
    {
        [SerializeField] private string checkpointId;
        [Tooltip("Nombre visible en el mapa y en el aviso al descansar.")]
        [SerializeField] private string displayName = "Vela";
        [SerializeField] private Animator animator;
        [SerializeField] private string unlitState = "unlit";
        [SerializeField] private string litState = "lit";
        [SerializeField] private Light2D flameLight;
        [SerializeField, Min(0f)] private float litIntensity = 1.6f;
        [SerializeField, Min(0f)] private float litRadius = 4.5f;
        [Tooltip("Desplazamiento del punto de reaparición respecto a la vela.")]
        [SerializeField] private Vector2 respawnOffset = new Vector2(0f, 0.1f);
        [Tooltip("Cartel \"E · Descansar\": se muestra con el jugador cerca.")]
        [SerializeField] private GameObject restLabel;
        [SerializeField, Min(0.1f)] private float restCooldown = 1.2f;

        private bool _lit;
        private float _lightK;
        private bool _playerNear;
        private float _pulse;
        private float _nextRest;

        public string InteractionPrompt => "Descansar";
        public string Id => string.IsNullOrEmpty(checkpointId) ? $"{gameObject.scene.name}_{name}" : checkpointId;
        public string DisplayName => displayName;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Start()
        {
            _lit = PlayerProgress.IsCheckpointLit(Id);
            _lightK = _lit ? 1f : 0f;
            PlayState(_lit ? litState : unlitState);
            ApplyLight();
            RefreshLabel();
        }

        public bool CanInteract(GameObject interactor) => Time.time >= _nextRest;

        public void Interact(GameObject interactor)
        {
            if (Time.time < _nextRest) return;
            var player = interactor != null ? interactor.GetComponentInParent<PlayerController>() : null;
            if (player == null || !player.Health.IsAlive) return;
            _nextRest = Time.time + restCooldown;
            if (!_lit) Light(player, false);
            Rest(player);
        }

        private void Rest(PlayerController player)
        {
            PlayerProgress.SetCheckpoint(gameObject.scene.name, Id, (Vector2)transform.position + respawnOffset);
            PlayerProgress.Rest(player.Health);
            bool saved = SaveSystem.Save();

            AudioManager.PlaySfx(Sfx.Checkpoint, 1f, 0.95f);
            AudioManager.PlaySfx(Sfx.Heal, 0.8f, 0.9f);
            StopAllCoroutines();
            StartCoroutine(RestGlow());
            GameNotifications.Post(saved ? "Partida guardada" : "Descansas junto a la vela",
                $"{displayName} · vida y pociones restauradas ({PlayerProgress.Potions}/{PlayerProgress.MaxPotions})");
        }

        /// <summary>Calor del descanso: la llama crece y late, y suben motas doradas alrededor del Guardián.</summary>
        private IEnumerator RestGlow()
        {
            Vector2 flame = (Vector2)transform.position + Vector2.up * 2.2f;
            SpriteFx.Burst(flame, new Color(1f, 0.78f, 0.42f), 26, 3f, 1.1f, -1.2f);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                _pulse = Mathf.Sin(t / 1.6f * Mathf.PI);
                ApplyLight();
                if (Random.value < 0.35f)
                    SpriteFx.Burst(flame + new Vector2(Random.Range(-1.4f, 1.4f), Random.Range(-1.6f, 0.4f)),
                                   new Color(0.98f, 0.86f, 0.55f), 2, 0.8f, 1.2f, -0.9f);
                yield return null;
            }
            _pulse = 0f;
            ApplyLight();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.Health.IsAlive) return;
            _playerNear = true;
            RefreshLabel();
            if (!_lit) Light(player, true);
            else PlayerProgress.SetCheckpoint(gameObject.scene.name, Id, (Vector2)transform.position + respawnOffset);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerController>() == null) return;
            _playerNear = false;
            RefreshLabel();
        }

        /// <summary>Primera visita: se enciende, fija el punto de reaparición y cura (descansar además guarda).</summary>
        private void Light(PlayerController player, bool announce)
        {
            _lit = true;
            PlayerProgress.SetCheckpoint(gameObject.scene.name, Id, (Vector2)transform.position + respawnOffset);
            if (player.Health.Current < player.Health.Max) player.Health.Heal(player.Health.Max);
            PlayState(litState);
            AudioManager.PlaySfx(Sfx.Checkpoint);
            SpriteFx.Burst((Vector2)transform.position + Vector2.up * 2f, new Color(1f, 0.75f, 0.4f), 16, 2.5f, 0.9f, -1f);
            if (announce) GameNotifications.Post("Vela encendida", "E · Descansar: recupera vida y pociones y guarda la partida");
        }

        private void RefreshLabel()
        {
            if (restLabel != null) restLabel.SetActive(_playerNear);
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
            // La luz se enciende escalando radio e intensidad desde un rescoldo; al descansar late más fuerte.
            flameLight.intensity = Mathf.Lerp(0.15f, litIntensity, _lightK) * (1f + 0.9f * _pulse);
            flameLight.pointLightOuterRadius = Mathf.Lerp(0.8f, litRadius, _lightK) * (1f + 0.6f * _pulse);
        }

        private void PlayState(string state)
        {
            if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(state))
                animator.Play(state, 0, 0f);
        }
    }
}

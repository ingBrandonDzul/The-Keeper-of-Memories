using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Director de cada nivel jugable: coloca al jugador en el último punto de control, pone la música,
    /// anuncia el nombre de la zona, reinicia la escena al morir y da los datos del minimapa (extensión
    /// horizontal del nivel). También sacude la cámara en los golpes fuertes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LevelController : MonoBehaviour
    {
        [SerializeField] private string levelTitle = "";
        [SerializeField] private MusicTrack music = MusicTrack.Exploration;
        [Tooltip("Extremos horizontales del nivel (para el minimapa).")]
        [SerializeField] private float levelStartX = -10f;
        [SerializeField] private float levelEndX = 50f;
        [Tooltip("Segundos entre la muerte y la recarga desde el último punto de control.")]
        [SerializeField, Min(0.2f)] private float respawnDelay = 1.6f;
        [Tooltip("Al entrar al nivel se borra el punto de control de otro nivel.")]
        [SerializeField] private bool clearForeignCheckpoint = true;

        public static LevelController Current { get; private set; }
        public static event Action<LevelController> Started;

        public string LevelTitle => string.IsNullOrEmpty(levelTitle) ? SceneNames.LevelTitle(gameObject.scene.name) : levelTitle;
        public float LevelStartX => levelStartX;
        public float LevelEndX => levelEndX;
        public Transform Player { get; private set; }

        private bool _restarting;

        private void Awake() => Current = this;

        private void OnEnable()
        {
            PlayerEvents.Died += OnPlayerDied;
            CombatEvents.HitConfirmed += OnHit;
        }

        private void OnDisable()
        {
            PlayerEvents.Died -= OnPlayerDied;
            CombatEvents.HitConfirmed -= OnHit;
            if (Current == this) Current = null;
        }

        private void Start()
        {
            string scene = gameObject.scene.name;
            var player = FindAnyObjectByType<PlayerController>();
            Player = player != null ? player.transform : null;

            if (PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene != scene && clearForeignCheckpoint)
                PlayerProgress.ClearCheckpoint();
            if (player != null && PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene == scene)
            {
                player.transform.position = PlayerProgress.CheckpointPosition;
                player.Body.position = PlayerProgress.CheckpointPosition;
            }

            var follow = FindAnyObjectByType<CameraFollow2D>();
            if (follow != null && Player != null)
            {
                follow.SetTarget(Player);
                follow.SnapToTarget();
            }

            AudioManager.PlayMusic(music, 2f);
            if (!SceneFlow.IsTransitioning) SceneFlow.FadeInFromBlack(0.6f);
            GameNotifications.Post(LevelTitle, string.Empty);
            Started?.Invoke(this);
        }

        /// <summary>0 = inicio del nivel, 1 = final (para el minimapa).</summary>
        public float Progress01(float x) => Mathf.InverseLerp(levelStartX, levelEndX, x);

        private void OnPlayerDied()
        {
            if (_restarting) return;
            _restarting = true;
            StartCoroutine(RestartRoutine());
        }

        private IEnumerator RestartRoutine()
        {
            CameraShake.AddTrauma(0.5f);
            AudioManager.SetMusicDuck(0.4f);
            yield return new WaitForSecondsRealtime(respawnDelay);
            AudioManager.SetMusicDuck(1f);
            SceneFlow.ReloadCurrent();
        }

        private static void OnHit(HitEvent hit)
        {
            if (hit.Damage <= 0) CameraShake.AddTrauma(0.35f);           // purificación
            else if (hit.AttackerTeam == Team.Enemy) CameraShake.AddTrauma(0.3f); // el jugador recibe daño
            else CameraShake.AddTrauma(0.12f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(levelStartX, -5f), new Vector3(levelStartX, 12f));
            Gizmos.DrawLine(new Vector3(levelEndX, -5f), new Vector3(levelEndX, 12f));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            Started = null;
        }
    }
}

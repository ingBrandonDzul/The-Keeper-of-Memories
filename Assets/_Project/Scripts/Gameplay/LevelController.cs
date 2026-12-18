using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using KeeperOfMemories.UI;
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
        [Tooltip("Segundos entre la muerte y la pantalla de derrota (se ve caer al Guardián).")]
        [SerializeField, Min(0f)] private float gameOverDelay = 1.1f;
        [Tooltip("Mostrar la pantalla de derrota (Resources/KeeperGameOverScreen) en vez de recargar sola.")]
        [SerializeField] private bool showGameOverScreen = true;
        [Tooltip("Si el jugador cae por debajo de esta Y (fuera del mapa), vuelve al último punto seguro con daño.")]
        [SerializeField] private float fallKillY = -16f;
        [SerializeField, Min(0)] private int fallDamage = 20;
        [Tooltip("Al entrar al nivel se borra el punto de control de otro nivel.")]
        [SerializeField] private bool clearForeignCheckpoint = true;

        public static LevelController Current { get; private set; }
        public static event Action<LevelController> Started;

        public string LevelTitle => string.IsNullOrEmpty(levelTitle) ? SceneNames.LevelTitle(gameObject.scene.name) : levelTitle;
        public float LevelStartX => levelStartX;
        public float LevelEndX => levelEndX;
        public Transform Player { get; private set; }

        private bool _restarting;
        private PlayerController _player;
        private Vector2 _spawnPosition;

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
            _player = player;
            Player = player != null ? player.transform : null;
            if (player != null) _spawnPosition = player.transform.position;

            if (PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene != scene && clearForeignCheckpoint)
                PlayerProgress.ClearCheckpoint();
            SpawnPoint arrival = SpawnPoint.Find(SpawnPoint.Pending);
            SpawnPoint.Pending = null;
            if (player != null && arrival != null)
            {
                // Llegada por un portal con destino (backtracking): manda sobre el inicio de la escena.
                player.transform.position = arrival.transform.position;
                player.Body.position = arrival.transform.position;
                player.SetFacing(arrival.Facing);
                _spawnPosition = arrival.transform.position;
            }
            else if (player != null && PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene == scene)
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

        private void Update()
        {
            if (_restarting || _player == null || !_player.Health.IsAlive) return;
            if (_player.transform.position.y < fallKillY) RecoverFromFall();
        }

        /// <summary>
        /// Red de seguridad: si el jugador sale del mapa por un hueco del escenario, no cae para siempre.
        /// Vuelve al último punto de control de este nivel (o al inicio) y recibe un poco de daño.
        /// </summary>
        private void RecoverFromFall()
        {
            string scene = gameObject.scene.name;
            Vector2 safe = PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene == scene
                ? PlayerProgress.CheckpointPosition
                : _spawnPosition;
            _player.Body.linearVelocity = Vector2.zero;
            _player.Body.position = safe;
            _player.transform.position = safe;
            var follow = FindAnyObjectByType<CameraFollow2D>();
            if (follow != null) follow.SnapToTarget();
            GameNotifications.Post("Caíste al vacío", $"-{fallDamage} PV");
            _player.Health.TryTakeDamage(new DamageInfo(fallDamage, Vector2.zero, safe, Team.Enemy, gameObject));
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
            if (showGameOverScreen)
            {
                var prefab = Resources.Load<GameOverScreenUI>(GameOverScreenUI.ResourcePath);
                if (prefab != null)
                {
                    yield return new WaitForSecondsRealtime(gameOverDelay);
                    // La pantalla decide: reintentar (recarga desde el punto de control) o ir al menú.
                    Instantiate(prefab).Show();
                    yield break;
                }
            }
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

using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;
using UnityEngine.Events;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Salida o portal del nivel: al entrar el jugador, carga la siguiente escena del orden del juego
    /// (o la indicada). Puede empezar cerrado y abrirse con <see cref="Activate"/> (jefe derrotado, sello).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelExit : MonoBehaviour
    {
        [Tooltip("Vacío = la siguiente de SceneNames.Order.")]
        [SerializeField] private string targetScene;
        [Tooltip("Opcional: SpawnPoint de la escena destino donde aparece el jugador (vacío = su inicio).")]
        [SerializeField] private string targetSpawnId;
        [SerializeField] private bool startsActive = true;
        [Tooltip("Visual que solo se ve con la salida activa (portal).")]
        [SerializeField] private GameObject activeVisual;
        [SerializeField] private UnityEvent onActivated;

        private bool _active;
        private bool _used;

        public bool IsActive => _active;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Awake() => SetActive(startsActive, false);

        public void Activate() => SetActive(true, true);

        private void SetActive(bool value, bool notify)
        {
            _active = value;
            if (activeVisual != null) activeVisual.SetActive(value);
            if (!value || !notify) return;
            AudioManager.PlaySfx(Sfx.Portal);
            onActivated?.Invoke();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_active || _used || other.GetComponentInParent<PlayerController>() == null) return;
            _used = true;
            AudioManager.PlaySfx(Sfx.Portal);
            PlayerProgress.ClearCheckpoint();
            string next = string.IsNullOrEmpty(targetScene) ? SceneNames.Next(gameObject.scene.name) : targetScene;
            SpawnPoint.Pending = targetSpawnId;
            SceneFlow.Load(next, 1f, 0.9f);
        }
    }
}

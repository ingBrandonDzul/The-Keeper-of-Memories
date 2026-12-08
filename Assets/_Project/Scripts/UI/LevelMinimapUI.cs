using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Indicador de nivel con minimapa lineal: nombre de la zona y una barra con la posición del jugador
    /// (traslación del marcador según x normalizada entre el inicio y el final del nivel).
    /// </summary>
    public class LevelMinimapUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private RectTransform track;
        [SerializeField] private RectTransform playerMarker;
        [SerializeField] private RectTransform checkpointMarker;

        private void OnEnable() => LevelController.Started += OnLevelStarted;
        private void OnDisable() => LevelController.Started -= OnLevelStarted;

        private void Start()
        {
            if (LevelController.Current != null) OnLevelStarted(LevelController.Current);
        }

        private void OnLevelStarted(LevelController level)
        {
            if (levelText != null) levelText.text = level.LevelTitle;
        }

        private void LateUpdate()
        {
            LevelController level = LevelController.Current;
            if (level == null || track == null) return;
            float width = track.rect.width;
            Transform player = PlayerEvents.PlayerTransform;
            if (playerMarker != null && player != null)
                playerMarker.anchoredPosition = new Vector2(level.Progress01(player.position.x) * width, playerMarker.anchoredPosition.y);
            if (checkpointMarker != null)
            {
                bool show = PlayerProgress.HasCheckpoint && PlayerProgress.CheckpointScene == level.gameObject.scene.name;
                checkpointMarker.gameObject.SetActive(show);
                if (show)
                    checkpointMarker.anchoredPosition = new Vector2(level.Progress01(PlayerProgress.CheckpointPosition.x) * width,
                                                                    checkpointMarker.anchoredPosition.y);
            }
        }
    }
}

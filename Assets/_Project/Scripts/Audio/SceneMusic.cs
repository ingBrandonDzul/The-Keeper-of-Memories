using UnityEngine;

namespace KeeperOfMemories.Audio
{
    /// <summary>Pone la música de la escena al empezar (fundido cruzado con la anterior).</summary>
    public class SceneMusic : MonoBehaviour
    {
        [SerializeField] private MusicTrack track = MusicTrack.Exploration;
        [SerializeField, Min(0f)] private float fadeSeconds = 2f;

        public MusicTrack Track => track;

        private void Start() => AudioManager.PlayMusic(track, fadeSeconds);
    }
}

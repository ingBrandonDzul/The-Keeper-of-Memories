using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>Palanca que abre una <see cref="OneWayGate"/>. Se acciona con Interactuar (E).</summary>
    public class GateLever : MonoBehaviour, IInteractable
    {
        [SerializeField] private OneWayGate gate;
        [SerializeField] private SpriteRenderer leverRenderer;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;

        public string InteractionPrompt => "Accionar la palanca";

        private void Start() => Refresh();

        public bool CanInteract(GameObject interactor) => gate != null && !gate.IsOpen;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            AudioManager.PlaySfxAt(Sfx.SwordClang2, transform.position, 0.7f, 0.6f, 6f, 18f);
            gate.Open();
            Refresh(true);
        }

        private void Refresh(bool on = false)
        {
            if (leverRenderer == null) return;
            bool active = on || (gate != null && (gate.IsOpen || PlayerProgress.IsCollected(gate.SaveId)));
            Sprite sprite = active ? onSprite : offSprite;
            if (sprite != null) leverRenderer.sprite = sprite;
            else leverRenderer.flipX = active;
        }
    }
}

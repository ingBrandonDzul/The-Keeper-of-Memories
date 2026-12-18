using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Altar de la Promesa (Santuario): al leerlo dice cuánto falta para el Final Verdadero
    /// ("Recuerdos 3/4 · Misiones 1/2"). La llama del altar arde en dorado si ya se cumple.
    /// </summary>
    public class EndingShrine : MonoBehaviour, IInteractable
    {
        [SerializeField] private SpriteRenderer flame;
        [SerializeField] private UnityEngine.Rendering.Universal.Light2D glow;
        [SerializeField] private GameObject label;

        public string InteractionPrompt => "Leer el Altar de la Promesa";

        private void Start() => Refresh();

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            bool ready = EndingConditions.TrueEndingUnlocked;
            AudioManager.PlaySfx(ready ? Sfx.SealOpen : Sfx.UiClick, 0.8f, ready ? 1.2f : 0.9f);
            GameNotifications.Post(ready ? "La promesa puede cumplirse" : "Altar de la Promesa",
                                   EndingConditions.ProgressLine + (ready ? " · el alba te espera bajo el árbol" : " · recuerda y ayuda a los tuyos"));
            Refresh();
        }

        private void Refresh()
        {
            bool ready = EndingConditions.TrueEndingUnlocked;
            Color color = ready ? new Color(1f, 0.82f, 0.45f) : new Color(0.56f, 0.66f, 0.95f);
            if (flame != null) flame.color = color;
            if (glow != null) glow.color = color;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (label != null && other.GetComponentInParent<Player.PlayerController>() != null) label.SetActive(true);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (label != null && other.GetComponentInParent<Player.PlayerController>() != null) label.SetActive(false);
        }
    }
}

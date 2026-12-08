using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using KeeperOfMemories.UI;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Personaje con el que se habla (Archivero Ciego, Eco de Ella). Muestra un indicador "E" cuando el
    /// jugador está cerca y abre el DialogueUI al interactuar. Puede tener líneas distintas una vez
    /// revelada la verdad (todos los recuerdos recuperados).
    /// </summary>
    public class NpcDialogue : MonoBehaviour, IInteractable
    {
        [SerializeField] private string speakerName = "Archivero Ciego";
        [SerializeField, TextArea(2, 5)] private string[] lines = { "..." };
        [Tooltip("Opcional: se usan en lugar de las normales cuando MemoryManager.TruthRevealed es true.")]
        [SerializeField, TextArea(2, 5)] private string[] linesAfterTruth = System.Array.Empty<string>();
        [SerializeField] private string prompt = "Hablar";
        [SerializeField] private GameObject promptIndicator;
        [SerializeField, Min(0.5f)] private float promptRadius = 2.2f;
        [Tooltip("Animator opcional: estado 'talk' mientras habla, 'idle' después.")]
        [SerializeField] private Animator animator;
        [SerializeField] private Color nameColor = new Color(0.91f, 0.77f, 0.41f);

        private bool _talking;

        public string InteractionPrompt => prompt;

        public bool CanInteract(GameObject interactor) => !_talking && DialogueUI.HasInstance && !DialogueUI.Instance.IsOpen;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            bool truth = MemoryManager.HasInstance && MemoryManager.Instance.TruthRevealed;
            string[] chosen = truth && linesAfterTruth != null && linesAfterTruth.Length > 0 ? linesAfterTruth : lines;
            _talking = true;
            Play("talk");
            DialogueUI.Instance.Open(speakerName, nameColor, chosen, () =>
            {
                _talking = false;
                Play("idle");
            });
        }

        private void Update()
        {
            if (promptIndicator == null) return;
            Transform player = PlayerEvents.PlayerTransform;
            bool near = player != null && !_talking &&
                        ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude < promptRadius * promptRadius;
            if (promptIndicator.activeSelf != near) promptIndicator.SetActive(near);
        }

        private void Play(string state)
        {
            if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state)))
                animator.Play(state, 0, 0f);
        }
    }
}

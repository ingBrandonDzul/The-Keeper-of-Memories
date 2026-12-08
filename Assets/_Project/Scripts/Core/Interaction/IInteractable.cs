using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Algo con lo que el jugador interactúa con el botón Interactuar (sellos, atriles, puertas).</summary>
    public interface IInteractable
    {
        string InteractionPrompt { get; }
        bool CanInteract(GameObject interactor);
        void Interact(GameObject interactor);
    }
}

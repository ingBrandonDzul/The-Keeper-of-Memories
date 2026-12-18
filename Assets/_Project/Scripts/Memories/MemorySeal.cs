using System;
using KeeperOfMemories.Core;
using KeeperOfMemories.Gameplay;
using UnityEngine;
using UnityEngine.Events;

namespace KeeperOfMemories.Memories
{
    /// <summary>
    /// Sello de Memoria: bloquea un paso hasta que el jugador interactúa con la habilidad requerida
    /// (Memory Resonance por defecto) y, opcionalmente, un recuerdo concreto ya recuperado.
    /// Necesita un Collider2D trigger para que el PlayerInteractor lo detecte.
    /// </summary>
    [DisallowMultipleComponent]
    public class MemorySeal : MonoBehaviour, IInteractable
    {
        [Tooltip("Id para recordar el sello abierto entre escenas y en la partida guardada. Vacío = escena + nombre.")]
        [SerializeField] private string sealId;
        [SerializeField] private AbilityType requiredAbility = AbilityType.MemoryResonance;
        [Tooltip("Opcional: además de la habilidad, exige este recuerdo (sellos de la historia).")]
        [SerializeField] private MemorySO requiredMemory;
        [SerializeField] private string prompt = "Resonar";
        [Tooltip("Aviso del HUD si se intenta sin cumplir los requisitos.")]
        [SerializeField] private string rejectedHint = "Las runas no responden. Falta un recuerdo.";

        [Header("Mundo")]
        [Tooltip("Colisionador sólido que bloquea el paso; se desactiva al abrir.")]
        [SerializeField] private Collider2D blockingCollider;
        [SerializeField] private GameObject sealedVisual;
        [SerializeField] private GameObject openedVisual;

        [Header("Eventos")]
        [SerializeField] private UnityEvent onOpened;
        [Tooltip("El jugador lo intentó sin la habilidad: reproducir un 'rechazo' (sonido, destello rojo).")]
        [SerializeField] private UnityEvent onRejected;

        /// <summary>El sello se abrió (para la presentación: disolución de las runas).</summary>
        public event Action Opened;

        public bool IsOpen { get; private set; }
        public string InteractionPrompt => prompt;
        public AbilityType RequiredAbility => requiredAbility;
        public string SaveId => "seal:" + (string.IsNullOrEmpty(sealId) ? $"{gameObject.scene.name}_{name}" : sealId);
        /// <summary>Id corto del sello (marcadores del mapa).</summary>
        public string SealId => string.IsNullOrEmpty(sealId) ? $"{gameObject.scene.name}_{name}" : sealId;

        private void Awake()
        {
            // Abierto en una visita anterior: sin disolución, el paso ya está libre (en Awake, antes que la presentación).
            if (!PlayerProgress.IsCollected(SaveId)) return;
            IsOpen = true;
            AlreadyOpenAtStart = true;
        }

        private void Start() => ApplyVisuals();

        /// <summary>El sello ya estaba abierto al cargar la escena (la presentación oculta las runas sin animar).</summary>
        public bool AlreadyOpenAtStart { get; private set; }

        public bool CanInteract(GameObject interactor) => !IsOpen;

        public void Interact(GameObject interactor)
        {
            if (IsOpen) return;
            if (MeetsRequirements(interactor)) Open();
            else
            {
                onRejected?.Invoke();
                if (!string.IsNullOrEmpty(rejectedHint)) GameNotifications.Post("Sello de Memoria", rejectedHint);
            }
        }

        private bool MeetsRequirements(GameObject interactor)
        {
            var receiver = interactor != null ? interactor.GetComponentInParent<IProgressionReceiver>() : null;
            bool hasAbility = receiver != null
                ? receiver.HasAbility(requiredAbility)
                : MemoryManager.HasInstance && MemoryManager.Instance.HasAbility(requiredAbility);
            if (!hasAbility) return false;

            return requiredMemory == null ||
                   (MemoryManager.HasInstance && MemoryManager.Instance.IsUnlocked(requiredMemory));
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            PlayerProgress.MarkCollected(SaveId);
            ApplyVisuals();
            onOpened?.Invoke();
            Opened?.Invoke();
        }

        private void ApplyVisuals()
        {
            if (blockingCollider != null) blockingCollider.enabled = !IsOpen;
            if (sealedVisual != null) sealedVisual.SetActive(!IsOpen);
            if (openedVisual != null) openedVisual.SetActive(IsOpen);
        }
    }
}

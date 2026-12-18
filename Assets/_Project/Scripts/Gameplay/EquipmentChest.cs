using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Equipment;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    public enum ChestContent
    {
        Charm = 0,
        Weapon = 1,
        Coins = 2,
        Material = 3,
        /// <summary>Una ranura de amuleto más (hasta 8).</summary>
        CharmSlot = 4,
    }

    /// <summary>
    /// Cofre que se abre con Interactuar (E / Y): amuletos, armas, monedas, materiales o ranuras de amuleto.
    /// Se recuerda abierto entre escenas (PlayerProgress.MarkCollected), así que al volver por backtracking
    /// sigue vacío. Cambia del visual cerrado al abierto, suelta un destello y sube su luz.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EquipmentChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private string chestId;
        [SerializeField] private ChestContent content = ChestContent.Charm;
        [SerializeField] private CharmSO charm;
        [SerializeField] private WeaponSO weapon;
        [SerializeField, Min(0)] private int amount = 50;
        [Tooltip("Material: id de MaterialBag (star_iron, moon_flower…).")]
        [SerializeField] private string materialId;
        [SerializeField] private GameObject closedVisual;
        [SerializeField] private GameObject openVisual;
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private UnityEngine.Rendering.Universal.Light2D glow;
        [SerializeField, Min(0.5f)] private float promptRadius = 2f;

        private bool _opened;

        private string Id => string.IsNullOrEmpty(chestId) ? $"{gameObject.scene.name}_{name}" : chestId;
        public string InteractionPrompt => "Abrir";

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Start()
        {
            if (PlayerProgress.IsCollected(Id)) SetOpened(true, false);
        }

        public bool CanInteract(GameObject interactor) => !_opened;

        public void Interact(GameObject interactor)
        {
            if (_opened) return;
            SetOpened(true, true);
            PlayerProgress.MarkCollected(Id);
            Grant();
        }

        private void Grant()
        {
            Color color = new Color(0.91f, 0.77f, 0.41f);
            switch (content)
            {
                case ChestContent.Charm:
                    if (charm != null)
                    {
                        color = charm.Tint;
                        if (!CharmManager.Acquire(charm)) GameNotifications.Post(charm.DisplayName, "Ya lo tenías");
                    }
                    break;
                case ChestContent.Weapon:
                    if (weapon != null)
                    {
                        color = weapon.Tint;
                        if (!WeaponSystem.Acquire(weapon)) GameNotifications.Post(weapon.DisplayName, "Ya la tenías");
                    }
                    break;
                case ChestContent.Coins:
                    PlayerProgress.AddCoins(amount);
                    AudioManager.PlaySfx(Sfx.Coin, 1f, 0.9f);
                    GameNotifications.Post($"+{amount} monedas", $"Tienes {PlayerProgress.Coins}");
                    break;
                case ChestContent.Material:
                    MaterialBag.Add(materialId, Mathf.Max(1, amount));
                    break;
                case ChestContent.CharmSlot:
                    color = new Color(0.62f, 0.42f, 0.95f);
                    if (CharmManager.AddSlots(1) == 0) GameNotifications.Post("Ranura de amuleto", "Ya tienes todas");
                    break;
            }
            ScoreManager.Add(150);
            SpriteFx.Burst((Vector2)transform.position + Vector2.up * 0.8f, color, 24, 3.6f, 0.8f, -0.5f);
            CameraShake.AddTrauma(0.12f);
        }

        private void SetOpened(bool opened, bool animate)
        {
            _opened = opened;
            if (closedVisual != null) closedVisual.SetActive(!opened);
            if (openVisual != null) openVisual.SetActive(opened);
            if (promptIndicator != null) promptIndicator.SetActive(false);
            if (glow != null) glow.intensity = opened ? 0.25f : glow.intensity;
            if (animate) AudioManager.PlaySfx(Sfx.SealOpen, 0.7f, 1.3f);
        }

        private void Update()
        {
            if (_opened || promptIndicator == null) return;
            Transform player = PlayerEvents.PlayerTransform;
            bool near = player != null &&
                        ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude < promptRadius * promptRadius;
            if (promptIndicator.activeSelf != near) promptIndicator.SetActive(near);
        }
    }
}

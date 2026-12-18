using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Material u objeto de misión en el mundo (Hierro Estelar, Flor de Luna, el Relicario). Al tocarlo va a la
    /// MaterialBag, que avisa a las misiones por evento. Se recuerda recogido entre escenas.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class QuestItemPickup : MonoBehaviour
    {
        [SerializeField] private string itemId;
        [Tooltip("Id del material en la MaterialBag (star_iron, moon_flower, villager_locket).")]
        [SerializeField] private string materialId = MaterialBag.StarIron;
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int amount = 1;
        [SerializeField] private Color burstColor = new Color(0.75f, 0.85f, 1f);

        private string Id => string.IsNullOrEmpty(itemId) ? $"{gameObject.scene.name}_{name}" : itemId;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Start()
        {
            MaterialBag.RegisterName(materialId, displayName);
            if (PlayerProgress.IsCollected(Id)) Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.Health.IsAlive) return;
            PlayerProgress.MarkCollected(Id);
            MaterialBag.Add(materialId, amount);
            ScoreManager.Add(75);
            SpriteFx.Burst(transform.position, burstColor, 16, 3f, 0.6f, 0f);
            Destroy(gameObject);
        }
    }
}

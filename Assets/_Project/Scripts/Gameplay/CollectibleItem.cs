using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    public enum ItemType
    {
        /// <summary>Página Perdida: +PV máximos permanentes.</summary>
        LostPage = 0,
        /// <summary>Frasco de Éter: cura al instante.</summary>
        EtherFlask = 1,
        /// <summary>Fragmento de Reloj: ataques más rápidos.</summary>
        ClockShard = 2,
        /// <summary>Amuleto de Tinta: más daño en los ataques (permanente).</summary>
        InkAmulet = 3,
    }

    /// <summary>
    /// Objeto recogible. Flota con su GeometricTransform2D (traslación senoidal + pulso de escala) y
    /// emite motas; al tocarlo aplica su efecto, suena y estalla en partículas. Las Páginas y Fragmentos
    /// se recuerdan entre escenas; los Frascos reaparecen al recargar el nivel.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CollectibleItem : MonoBehaviour
    {
        [SerializeField] private ItemType type = ItemType.EtherFlask;
        [SerializeField] private string itemId;
        [SerializeField, Min(1)] private int healAmount = 50;

        public ItemType Type => type;
        private bool Persistent => type != ItemType.EtherFlask;
        private string Id => string.IsNullOrEmpty(itemId) ? $"{gameObject.scene.name}_{name}" : itemId;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        private void Start()
        {
            if (Persistent && PlayerProgress.IsCollected(Id)) Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.Health.IsAlive) return;

            Color color;
            switch (type)
            {
                case ItemType.LostPage:
                    PlayerProgress.AddLostPage();
                    player.Health.Heal(PlayerProgress.HealthPerLostPage);
                    color = new Color(0.93f, 0.88f, 0.72f);
                    AudioManager.PlaySfx(Sfx.ItemPickup);
                    GameNotifications.Post("Página Perdida", $"+{PlayerProgress.HealthPerLostPage} PV máximos");
                    break;
                case ItemType.EtherFlask:
                    if (player.Health.Current >= player.Health.Max) return; // con la vida llena se deja
                    player.Health.Heal(healAmount);
                    color = new Color(0.45f, 0.95f, 0.85f);
                    AudioManager.PlaySfx(Sfx.Heal);
                    GameNotifications.Post("Frasco de Éter", $"+{healAmount} PV");
                    // Espiral de partículas curativas alrededor del jugador.
                    SpriteFx.Burst((Vector2)player.transform.position + Vector2.up * 1.2f, color, 22, 2f, 1.1f, -2.5f);
                    break;
                case ItemType.InkAmulet:
                    PlayerProgress.AddInkAmulet();
                    color = new Color(0.62f, 0.42f, 0.95f);
                    AudioManager.PlaySfx(Sfx.ItemPickup, 1f, 0.85f);
                    GameNotifications.Post("Amuleto de Tinta",
                        $"Daño de ataque x{PlayerProgress.DamageMultiplier:0.00}");
                    break;
                default:
                    PlayerProgress.AddClockShard();
                    color = new Color(0.91f, 0.77f, 0.41f);
                    AudioManager.PlaySfx(Sfx.ItemPickup, 1f, 1.15f);
                    GameNotifications.Post("Fragmento de Reloj",
                        $"Velocidad de ataque x{PlayerProgress.AttackSpeedMultiplier:0.00}");
                    break;
            }

            ScoreManager.ItemCollected(type);
            if (Persistent) PlayerProgress.MarkCollected(Id);
            SpriteFx.Burst(transform.position, color, 18, 3.2f, 0.7f, 0f);
            Destroy(gameObject);
        }
    }
}

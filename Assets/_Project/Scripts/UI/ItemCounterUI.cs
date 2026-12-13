using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Inventario rápido del HUD: una fila de iconos (Página, Fragmento de Reloj, Amuleto de Tinta) con su
    /// cantidad, más la bolsa de Pociones de Éter (con la tecla para beber) y las Monedas de Memoria.
    /// Al cambiar una cantidad, su número da un salto. Si la escena es anterior a los iconos, usa una sola
    /// etiqueta compacta. El detalle de cada objeto está en el inventario (Tab) y en la pausa.
    /// </summary>
    public class ItemCounterUI : MonoBehaviour
    {
        [Tooltip("Etiqueta única (escenas antiguas). Se ignora si hay contadores por icono.")]
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text pageCount;
        [SerializeField] private TMP_Text shardCount;
        [SerializeField] private TMP_Text amuletCount;
        [Header("Bolsa y dinero")]
        [SerializeField] private TMP_Text potionCount;
        [Tooltip("Icono de la poción: se apaga si la bolsa está vacía.")]
        [SerializeField] private Image potionIcon;
        [SerializeField] private TMP_Text coinCount;

        private readonly int[] _last = { -1, -1, -1, -1, -1 };
        private readonly float[] _bumpAt = new float[5];

        private bool HasIcons => pageCount != null || shardCount != null || amuletCount != null;

        private void Awake()
        {
            if (label != null && !HasIcons)
            {
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private void OnEnable()
        {
            PlayerProgress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => PlayerProgress.Changed -= Refresh;

        private void Refresh()
        {
            if (HasIcons)
            {
                SetCount(0, pageCount, PlayerProgress.LostPages, "x");
                SetCount(1, shardCount, PlayerProgress.ClockShards, "x");
                SetCount(2, amuletCount, PlayerProgress.InkAmulets, "x");
                if (label != null) label.text = string.Empty;
            }
            else if (label != null)
            {
                label.text = $"Páginas {PlayerProgress.LostPages} · Reloj {PlayerProgress.ClockShards} · Tinta {PlayerProgress.InkAmulets}";
            }

            SetCount(3, potionCount, PlayerProgress.Potions, "x");
            if (potionCount != null)
                potionCount.text = $"x{PlayerProgress.Potions}<size=60%><color=#8A86A0>/{PlayerProgress.MaxPotions}</color></size>";
            if (potionIcon != null)
                potionIcon.color = PlayerProgress.Potions > 0 ? Color.white : new Color(0.45f, 0.45f, 0.55f, 0.6f);
            SetCount(4, coinCount, PlayerProgress.Coins, "");
        }

        private void SetCount(int slot, TMP_Text text, int count, string prefix)
        {
            if (text == null) return;
            text.text = prefix + count;
            if (_last[slot] >= 0 && count != _last[slot]) _bumpAt[slot] = Time.unscaledTime;
            _last[slot] = count;
        }

        private void Update()
        {
            Bump(0, pageCount);
            Bump(1, shardCount);
            Bump(2, amuletCount);
            Bump(3, potionCount);
            Bump(4, coinCount);
        }

        /// <summary>Salto de escala 1 → 1,35 → 1 en 0,25 s (sin(πt)).</summary>
        private void Bump(int slot, TMP_Text text)
        {
            if (text == null) return;
            float t = (Time.unscaledTime - _bumpAt[slot]) / 0.25f;
            float s = t >= 0f && t < 1f ? 1f + 0.35f * Mathf.Sin(t * Mathf.PI) : 1f;
            text.rectTransform.localScale = new Vector3(s, s, 1f);
        }
    }
}

using KeeperOfMemories.Gameplay;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Inventario del HUD: una fila de iconos (Página, Fragmento de Reloj, Amuleto de Tinta) con su cantidad.
    /// Si la escena es anterior a los iconos, usa una sola etiqueta compacta que nunca se parte en dos.
    /// El detalle de cada objeto (efecto acumulado) está en el inventario del menú de pausa.
    /// </summary>
    public class ItemCounterUI : MonoBehaviour
    {
        [Tooltip("Etiqueta única (escenas antiguas). Se ignora si hay contadores por icono.")]
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text pageCount;
        [SerializeField] private TMP_Text shardCount;
        [SerializeField] private TMP_Text amuletCount;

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
                SetCount(pageCount, PlayerProgress.LostPages);
                SetCount(shardCount, PlayerProgress.ClockShards);
                SetCount(amuletCount, PlayerProgress.InkAmulets);
                if (label != null) label.text = string.Empty;
                return;
            }
            if (label != null)
                label.text = $"Páginas {PlayerProgress.LostPages} · Reloj {PlayerProgress.ClockShards} · Tinta {PlayerProgress.InkAmulets}";
        }

        private static void SetCount(TMP_Text text, int count)
        {
            if (text != null) text.text = $"x{count}";
        }
    }
}

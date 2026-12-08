using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Avisos breves para el HUD ("Vela encendida", "Página Perdida: +20 PV máx.").</summary>
    public static class GameNotifications
    {
        /// <summary>(título, detalle)</summary>
        public static event Action<string, string> Posted;

        public static void Post(string title, string detail = "") => Posted?.Invoke(title, detail ?? string.Empty);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Posted = null;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Exploración Metroidvania: qué salas ha pisado el Guardián (MapRoomZone) y el porcentaje explorado del
    /// mundo entero (salas visitadas / salas del catálogo). Estático como PlayerProgress: sobrevive a los
    /// cambios de escena, se guarda con SaveSystem y se vacía en una partida nueva. El minimapa y el mapa
    /// completo (MinimapUI) leen de aquí el catálogo y el estado de los marcadores.
    /// </summary>
    public static class MapSystem
    {
        public const string CatalogResource = "Map/KeeperWorldMap";
        /// <summary>Puntos por sala nueva (las salas secretas valen el triple).</summary>
        public const int RoomPoints = 25;

        private static readonly HashSet<string> Visited = new HashSet<string>();
        private static MapCatalogSO _catalog;
        private static bool _subscribed;

        public static string CurrentRoomId { get; private set; }
        /// <summary>Sala nueva descubierta (id).</summary>
        public static event Action<MapRoomData> RoomDiscovered;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Visited.Clear();
            _catalog = null;
            _subscribed = false;
            CurrentRoomId = null;
            RoomDiscovered = null;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            PlayerProgress.GameReset += () =>
            {
                Visited.Clear();
                CurrentRoomId = null;
                Changed?.Invoke();
            };
        }

        public static MapCatalogSO Catalog
        {
            get
            {
                if (_catalog == null) _catalog = Resources.Load<MapCatalogSO>(CatalogResource);
                if (_catalog == null) _catalog = ScriptableObject.CreateInstance<MapCatalogSO>();
                return _catalog;
            }
        }

        public static IEnumerable<MapRoomData> RoomsIn(string scene) => Catalog.rooms.Where(r => r.scene == scene);
        public static IEnumerable<MapMarkerData> MarkersIn(string scene) => Catalog.markers.Where(m => m.scene == scene);
        public static MapRoomData FindRoom(string id) => Catalog.rooms.FirstOrDefault(r => r.id == id);
        public static bool IsVisited(string roomId) => !string.IsNullOrEmpty(roomId) && Visited.Contains(roomId);

        /// <summary>El Guardián entra en una sala. Devuelve true si es la primera vez.</summary>
        public static bool Visit(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return false;
            bool changedRoom = CurrentRoomId != roomId;
            CurrentRoomId = roomId;
            if (!Visited.Add(roomId))
            {
                if (changedRoom) Changed?.Invoke();
                return false;
            }
            MapRoomData room = FindRoom(roomId);
            if (room != null)
            {
                ScoreManager.Add(room.secret ? RoomPoints * 3 : RoomPoints);
                if (room.secret) GameNotifications.Post("¡Sala secreta!", $"{room.displayName} · exploración {ExplorationPercent:0}%");
                RoomDiscovered?.Invoke(room);
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Porcentaje del mundo explorado (0–100).</summary>
        public static float ExplorationPercent
        {
            get
            {
                List<MapRoomData> rooms = Catalog.rooms;
                if (rooms.Count == 0) return 0f;
                int visited = rooms.Count(r => Visited.Contains(r.id));
                return 100f * visited / rooms.Count;
            }
        }

        /// <summary>Porcentaje explorado de una zona (escena).</summary>
        public static float ScenePercent(string scene)
        {
            int total = 0, visited = 0;
            foreach (MapRoomData room in RoomsIn(scene))
            {
                total++;
                if (Visited.Contains(room.id)) visited++;
            }
            return total == 0 ? 0f : 100f * visited / total;
        }

        public static bool SceneHasRooms(string scene) => Catalog.rooms.Any(r => r.scene == scene);
        public static bool SceneVisited(string scene) => Catalog.rooms.Any(r => r.scene == scene && Visited.Contains(r.id));

        /// <summary>
        /// ¿Se dibuja el marcador? Velas y portales siempre que su sala se haya visitado; jefes, sellos,
        /// rejas y cortinas solo mientras sigan bloqueando (vivo / cerrado).
        /// </summary>
        public static bool IsMarkerPending(MapMarkerData marker)
        {
            switch (marker.type)
            {
                case MapMarkerType.Boss: return !PlayerProgress.IsBossDefeated(marker.id);
                case MapMarkerType.Seal: return !PlayerProgress.IsCollected("seal:" + marker.id);
                case MapMarkerType.Gate: return !PlayerProgress.IsCollected(marker.id);
                default: return true;
            }
        }

        /// <summary>Sala que contiene un punto (la más pequeña si hay varias).</summary>
        public static MapRoomData RoomAt(string scene, Vector2 point)
        {
            MapRoomData best = null;
            foreach (MapRoomData room in RoomsIn(scene))
                if (room.rect.Contains(point) && (best == null || room.rect.width * room.rect.height < best.rect.width * best.rect.height))
                    best = room;
            return best;
        }

        public static List<string> CaptureState() => Visited.ToList();

        public static void RestoreState(List<string> visited)
        {
            Visited.Clear();
            if (visited != null) Visited.UnionWith(visited.Where(v => !string.IsNullOrEmpty(v)));
            CurrentRoomId = null;
            Changed?.Invoke();
        }
    }
}

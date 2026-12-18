using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    public enum MapMarkerType
    {
        /// <summary>Vela de descanso (encendida o apagada).</summary>
        Candle = 0,
        /// <summary>Jefe de zona (se marca mientras siga vivo).</summary>
        Boss = 1,
        /// <summary>Sello de Memoria cerrado (camino bloqueado).</summary>
        Seal = 2,
        /// <summary>Reja de atajo cerrada.</summary>
        Gate = 3,
        /// <summary>Portal a otra zona.</summary>
        Portal = 4,
        /// <summary>Cortina de tinta (solo se cruza con Air Dash).</summary>
        Curtain = 5,
    }

    [Serializable]
    public class MapRoomData
    {
        public string id;
        public string scene;
        public string displayName;
        public Rect rect;
        [Tooltip("Sala oculta (tras un muro rompible o una cortina): no se dibuja hasta descubrirla.")]
        public bool secret;
    }

    [Serializable]
    public class MapMarkerData
    {
        public string scene;
        public string id;
        public MapMarkerType type;
        public Vector2 position;
        public string label;
    }

    /// <summary>
    /// Mapa del mundo: todas las salas y marcadores de todas las escenas, para calcular el porcentaje de
    /// exploración aunque las escenas no estén cargadas. Lo rellena Tools › Keeper of Memories (cada escena
    /// que se construye registra sus MapRoomZone, velas, sellos, rejas, portales y jefes).
    /// </summary>
    [CreateAssetMenu(fileName = "KeeperWorldMap", menuName = "Keeper of Memories/World Map", order = 30)]
    public class MapCatalogSO : ScriptableObject
    {
        public List<MapRoomData> rooms = new List<MapRoomData>();
        public List<MapMarkerData> markers = new List<MapMarkerData>();

        /// <summary>Sustituye las salas y marcadores de una escena (lo usa el constructor de escenas).</summary>
        public void ReplaceScene(string scene, IEnumerable<MapRoomData> sceneRooms, IEnumerable<MapMarkerData> sceneMarkers)
        {
            rooms.RemoveAll(r => r.scene == scene);
            markers.RemoveAll(m => m.scene == scene);
            rooms.AddRange(sceneRooms);
            markers.AddRange(sceneMarkers);
        }
    }
}

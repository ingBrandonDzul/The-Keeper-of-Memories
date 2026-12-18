using System;
using System.Collections.Generic;
using System.IO;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Quests;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KeeperOfMemories.Core
{
    /// <summary>Par id/valor (JsonUtility no serializa diccionarios).</summary>
    [Serializable]
    public struct SaveIdValue
    {
        public string id;
        public int value;

        public SaveIdValue(string id, int value)
        {
            this.id = id;
            this.value = value;
        }
    }

    /// <summary>
    /// Partida guardada completa (una sola ranura, JSON en Application.persistentDataPath). Cada sistema
    /// escribe y lee su propia sección: PlayerProgress, MemoryManager, CharmManager, WeaponSystem,
    /// QuestManager, MaterialBag, MapSystem y ScoreManager.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string savedAtUtc;
        /// <summary>Escena de la última vela encendida (donde continúa la partida).</summary>
        public string scene;
        public float playSeconds;
        public int difficulty;

        [Header("Resumen (para el menú: no se aplica al cargar)")]
        public int maxHealth;
        public float explorationPercent;
        public int memoriesRecovered;

        public ProgressSaveData progress = new ProgressSaveData();
        public MemorySaveData memories = new MemorySaveData();
        public CharmSaveData charms = new CharmSaveData();
        public WeaponSaveData weapons = new WeaponSaveData();
        public List<QuestSaveEntry> quests = new List<QuestSaveEntry>();
        public List<SaveIdValue> materials = new List<SaveIdValue>();
        public List<string> visitedRooms = new List<string>();
        public int score;
        public int deaths;
    }

    /// <summary>
    /// Guardado persistente. Las velas de descanso (RestCandle) llaman a <see cref="Save"/>; el Menú Principal
    /// muestra CONTINUAR si <see cref="HasSave"/> y llama a <see cref="ContinueGame"/>. Escritura atómica:
    /// primero a un .tmp y luego se sustituye el archivo, así un cierre a mitad no corrompe la partida.
    /// </summary>
    public static class SaveSystem
    {
        public const string FileName = "keeper_save.json";

        private static MemorySaveData _pendingMemories;
        private static float _sessionStart = -1f;
        private static float _playSecondsAtLoad;

        /// <summary>Se guardó la partida (para el aviso del HUD y el icono de guardado).</summary>
        public static event Action<SaveData> Saved;

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);
        public static bool HasSave => File.Exists(SavePath);

        /// <summary>Segundos jugados en esta partida (lo cargado más lo de esta sesión).</summary>
        public static float PlaySeconds => _playSecondsAtLoad + (_sessionStart >= 0f ? Time.realtimeSinceStartup - _sessionStart : 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pendingMemories = null;
            _sessionStart = -1f;
            _playSecondsAtLoad = 0f;
            Saved = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            PlayerProgress.GameReset -= OnGameReset;
            PlayerProgress.GameReset += OnGameReset;
        }

        private static void OnGameReset()
        {
            _playSecondsAtLoad = 0f;
            _sessionStart = Time.realtimeSinceStartup;
        }

        #region Guardar

        /// <summary>Captura el estado actual y lo escribe en disco. Devuelve false si falló la escritura.</summary>
        public static bool Save()
        {
            SaveData data = Capture();
            try
            {
                string json = JsonUtility.ToJson(data, true);
                string tmp = SavePath + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath) ?? Application.persistentDataPath);
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] No se pudo guardar en {SavePath}: {e.Message}");
                return false;
            }
            Saved?.Invoke(data);
            return true;
        }

        private static SaveData Capture()
        {
            var data = new SaveData
            {
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                scene = PlayerProgress.HasCheckpoint ? PlayerProgress.CheckpointScene : SceneManager.GetActiveScene().name,
                playSeconds = PlaySeconds,
                difficulty = (int)Difficulty.Current,
                progress = PlayerProgress.CaptureState(),
                charms = CharmManager.CaptureState(),
                weapons = WeaponSystem.CaptureState(),
                quests = QuestManager.CaptureState(),
                materials = MaterialBag.CaptureState(),
                visitedRooms = MapSystem.CaptureState(),
                score = ScoreManager.Score,
                deaths = ScoreManager.Deaths,
                explorationPercent = MapSystem.ExplorationPercent,
            };
            if (MemoryManager.HasInstance)
            {
                data.memories = MemoryManager.Instance.CaptureState();
                data.memoriesRecovered = MemoryManager.Instance.RecoveredRequiredCount;
            }
            else if (_pendingMemories != null) data.memories = _pendingMemories;

            Transform player = PlayerEvents.PlayerTransform;
            if (player != null && player.TryGetComponent(out Health health)) data.maxHealth = health.Max;
            return data;
        }

        #endregion

        #region Cargar

        /// <summary>Lee la partida sin aplicarla (resumen del menú). Null si no hay o está dañada.</summary>
        public static SaveData Peek()
        {
            if (!HasSave) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                return data != null && !string.IsNullOrEmpty(data.scene) ? data : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Partida ilegible ({e.Message}).");
                return null;
            }
        }

        /// <summary>
        /// CONTINUAR: reinicia el estado, aplica la partida guardada y carga la escena de la última vela.
        /// El jugador aparece junto a esa vela (LevelController usa el punto de control de PlayerProgress).
        /// </summary>
        public static bool ContinueGame()
        {
            SaveData data = Peek();
            if (data == null) return false;
            Apply(data);
            string scene = SceneNames.IsInBuild(data.scene) ? data.scene : SceneNames.Hub;
            SceneFlow.Load(scene, 1.2f, 1f);
            return true;
        }

        /// <summary>Aplica una partida a todos los sistemas (sin emitir avisos ni abrir paneles narrativos).</summary>
        public static void Apply(SaveData data)
        {
            if (data == null) return;
            PlayerProgress.NewGame();
            Difficulty.Current = (DifficultyLevel)data.difficulty;
            PlayerProgress.RestoreState(data.progress);
            CharmManager.RestoreState(data.charms);
            WeaponSystem.RestoreState(data.weapons);
            MaterialBag.RestoreState(data.materials);
            QuestManager.RestoreState(data.quests);
            MapSystem.RestoreState(data.visitedRooms);
            ScoreManager.RestoreState(data.score, data.deaths);

            if (MemoryManager.HasInstance)
            {
                MemoryManager.Instance.RestoreState(data.memories);
                _pendingMemories = null;
            }
            else _pendingMemories = data.memories;

            _playSecondsAtLoad = data.playSeconds;
            _sessionStart = Time.realtimeSinceStartup;
        }

        /// <summary>
        /// El MemoryManager de la primera escena jugable recoge los recuerdos cargados desde el menú
        /// (en el menú todavía no existe).
        /// </summary>
        public static bool TryConsumePendingMemories(out MemorySaveData data)
        {
            data = _pendingMemories;
            _pendingMemories = null;
            return data != null;
        }

        /// <summary>Borra la partida guardada (no se usa en el flujo normal; útil para pruebas).</summary>
        public static void Delete()
        {
            try
            {
                if (HasSave) File.Delete(SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] No se pudo borrar la partida: {e.Message}");
            }
        }

        #endregion

        /// <summary>"1 h 05 min" / "12 min".</summary>
        public static string FormatPlayTime(float seconds)
        {
            int minutes = Mathf.Max(0, Mathf.FloorToInt(seconds / 60f));
            return minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00} min" : $"{minutes} min";
        }
    }
}

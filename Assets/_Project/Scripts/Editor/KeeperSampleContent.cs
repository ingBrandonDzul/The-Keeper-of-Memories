using System;
using System.Collections.Generic;
using System.IO;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using KeeperOfMemories.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Contenido de ejemplo generado desde el menú Tools > Keeper of Memories:
    /// - los recuerdos del GDD como assets MemorySO;
    /// - una escena greybox jugable con los 4 Libros, un enemigo guardián y un Sello de Memoria.
    /// Se puede ejecutar varias veces: actualiza en lugar de duplicar.
    /// </summary>
    public static class KeeperSampleContent
    {
        private const string Root = "Assets/_Project";
        private const string MemoriesFolder = Root + "/ScriptableObjects/Memories";
        private const string PlaceholderFolder = Root + "/Art/Placeholder";
        private const string ScenesFolder = Root + "/Scenes";
        private const string WhiteSpritePath = PlaceholderFolder + "/px_white.png";
        private const string ScenePath = ScenesFolder + "/Greybox_Test.unity";
        private const int PixelsPerUnit = 32;

        private static readonly Color GroundColor = new Color(0.20f, 0.19f, 0.27f);
        private static readonly Color PlayerColor = new Color(0.82f, 0.84f, 0.95f);
        private static readonly Color GoldColor = new Color(0.91f, 0.77f, 0.41f);
        private static readonly Color InkColor = new Color(0.36f, 0.16f, 0.46f);
        private static readonly Color EnemyColor = new Color(0.69f, 0.15f, 0.23f);
        private static readonly Color SealColor = new Color(0.56f, 0.66f, 0.85f);

        #region Recuerdos

        [MenuItem("Tools/Keeper of Memories/Crear recuerdos de ejemplo", priority = 1)]
        public static void CreateSampleMemoriesMenu()
        {
            MemorySO[] memories = CreateSampleMemories();
            Debug.Log($"[Keeper] {memories.Length} recuerdos de ejemplo en {MemoriesFolder}.");
        }

        public static MemorySO[] CreateSampleMemories()
        {
            EnsureFolder(MemoriesFolder);

            var result = new List<MemorySO>
            {
                Memory("MEM_01_UnderTheTree", "mem_under_the_tree", "Bajo el árbol", MemoryKind.CursedTome,
                    CastleZone.SunkenArchives, 1, "Tome of Rain-Soaked Pages",
                    new[]
                    {
                        "«¿Otra vez practicando con esa espada de madera?» Su risa cruzaba las ramas del árbol que susurra.",
                        "«Si retrocedes un paso, verás venir el golpe», dijo, empujándome con suavidad. «No todo se gana avanzando.»",
                        "Recuerdo la sombra de las hojas en su rostro. Su nombre… todavía no.",
                    },
                    new[] { AbilityType.Backdash }, 0, true),

                Memory("MEM_02_ThePromise", "mem_the_promise", "La promesa", MemoryKind.CursedTome,
                    CastleZone.HallOfForgottenVows, 2, "Tome of Unsent Letters",
                    new[]
                    {
                        "Partía al amanecer. Ella ató una cinta roja en la rama más alta, más alta de lo que yo podía saltar.",
                        "«Cuando vuelvas, súbela tú. Prométeme que volveremos a vernos aquí, bajo este árbol.»",
                        "Lo juré. Las palabras pesaban menos que el aire… y aun así me sostuvieron.",
                    },
                    new[] { AbilityType.DoubleJump, AbilityType.PageGlide }, 0, true),

                Memory("MEM_03_SharedRoads", "mem_shared_roads", "Caminos compartidos", MemoryKind.CursedTome,
                    CastleZone.ClockworkScriptorium, 3, "Tome of Turning Gears",
                    new[]
                    {
                        "Cruzamos el paso de los relojes rotos. Ella contaba los segundos entre cada engranaje; yo solo la seguía.",
                        "«El tiempo no es el enemigo», decía. «Solo hay que saber cuándo lanzarse.»",
                        "Mapas a carbón, estrellas a las que pusimos nombre. Todo eso era mío. Todo eso me lo arrancaron.",
                    },
                    new[] { AbilityType.AirDash }, 0, true),

                Memory("MEM_04_TheLastPage", "mem_the_last_page", "La última página", MemoryKind.CursedTome,
                    CastleZone.HallOfForgottenVows, 4, "Tome of the Last Page",
                    new[]
                    {
                        "Volví. Tarde. La cinta roja seguía en la rama, descolorida por cien inviernos.",
                        "Ella me esperó bajo el árbol hasta su último día. Murió hace muchos años, con mi promesa entre las manos.",
                        "El Devorador no me robó su vida. Me robó su recuerdo. Y eso… eso sí puedo recuperarlo.",
                    },
                    new[] { AbilityType.MemoryResonance }, 0, true),

                Memory("PAGE_ArchivistDiary", "page_archivist_diary", "Diario del Archivero", MemoryKind.LoosePage,
                    CastleZone.SunkenArchives, 0, "Página suelta",
                    new[]
                    {
                        "Día 3 041. El agua sube un palmo cada vez que el Devorador se alimenta. Ya no recuerdo el rostro de mi hija.",
                        "Si alguien lee esto: los libros no mienten. Solo esperan a que alguien los recuerde.",
                    },
                    Array.Empty<AbilityType>(), 10, false),
            };

            AssetDatabase.SaveAssets();
            return result.ToArray();
        }

        private static MemorySO Memory(string fileName, string id, string title, MemoryKind kind, CastleZone zone,
                                       int order, string tome, string[] lines, AbilityType[] abilities,
                                       int bonusHealth, bool countsForTruth)
        {
            string path = $"{MemoriesFolder}/{fileName}.asset";
            var memory = AssetDatabase.LoadAssetAtPath<MemorySO>(path);
            bool isNew = memory == null;
            if (isNew) memory = ScriptableObject.CreateInstance<MemorySO>();

            memory.EditorConfigure(id, title, kind, zone, order, tome, lines, abilities, bonusHealth, countsForTruth);

            if (isNew) AssetDatabase.CreateAsset(memory, path);
            else EditorUtility.SetDirty(memory);
            return memory;
        }

        #endregion

        #region Escena greybox

        [MenuItem("Tools/Keeper of Memories/Construir escena Greybox", priority = 2)]
        public static void BuildGreyboxSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildGreyboxScene();
        }

        /// <summary>Punto de entrada también para batch mode: -executeMethod KeeperOfMemories.EditorTools.KeeperSampleContent.BuildGreyboxScene</summary>
        public static void BuildGreyboxScene()
        {
            // La escena va primero: NewScene(Single) descarga los assets sin usar, y las referencias a
            // assets creados antes quedarían destruidas (se guardarían como null).
            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            MemorySO[] memories = CreateSampleMemories();
            Sprite white = EnsureWhiteSprite();

            int groundLayer = EnsureLayer("Ground");
            int playerLayer = EnsureLayer("Player");
            int enemyLayer = EnsureLayer("Enemy");
            ConfigureLayerCollisions(playerLayer, enemyLayer);

            // --- Sistemas ---
            var systems = new GameObject("--- Systems ---");
            var manager = new GameObject("MemoryManager").AddComponent<MemoryManager>();
            manager.transform.SetParent(systems.transform);
            SetObjectArray(manager, "memoryDatabase", memories);
            new GameObject("HitStop", typeof(HitStopController)).transform.SetParent(systems.transform);
            new GameObject("DebugOverlay", typeof(MemoryDebugOverlay)).transform.SetParent(systems.transform);
            TryCreateGlobalLight2D(systems.transform);

            // --- Nivel (1 u = 1 tile = 32 px; el suelo principal está en y = 0) ---
            var level = new GameObject("--- Level ---").transform;
            Block("Floor_A", new Vector2(10f, -0.5f), new Vector2(40f, 1f), groundLayer, white, level);
            Block("Wall_Left", new Vector2(-10.5f, 5f), new Vector2(1f, 12f), groundLayer, white, level);
            Block("Platform_P1 (salto 3,5)", new Vector2(8f, 3.25f), new Vector2(4f, 0.5f), groundLayer, white, level);
            Block("Ledge_High (doble salto)", new Vector2(15f, 7.75f), new Vector2(4f, 0.5f), groundLayer, white, level);
            Block("Pit_Floor", new Vector2(33.25f, -6.5f), new Vector2(6.5f, 1f), groundLayer, white, level);
            Block("Pit_Step", new Vector2(33.25f, -2.75f), new Vector2(2f, 0.5f), groundLayer, white, level);
            Block("Floor_B (hueco 6,5: doble salto, planeo o air dash)",new Vector2(44.75f, -0.5f), new Vector2(16.5f, 1f), groundLayer, white, level);
            Block("Wall_Right", new Vector2(53.5f, 5f), new Vector2(1f, 12f), groundLayer, white, level);

            // --- Jugador ---
            PlayerController player = CreatePlayer(white, playerLayer, groundLayer, enemyLayer, new Vector2(0f, 0.05f));

            // --- Enemigo guardián + Libros ---
            Health guardian = CreatePatrolEnemy(white, enemyLayer, groundLayer, new Vector2(11f, 0f));
            CreateTome("Tome_I (Backdash)", memories[0], guardian, white, new Vector2(3f, 1.6f));
            CreateTome("Tome_II (Double Jump + Glide)", memories[1], null, white, new Vector2(8.5f, 4.9f));
            CreateTome("Tome_III (Air Dash)", memories[2], null, white, new Vector2(15.5f, 9.4f));
            CreateTome("Tome_IV (Memory Resonance)", memories[3], null, white, new Vector2(40f, 1.6f));
            CreateTome("Page_ArchivistDiary (+10 PV)", memories[4], null, white, new Vector2(33.25f, -5f));
            CreateSeal(white, groundLayer, new Vector2(49f, 0f));

            // --- Cámara ---
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.position = new Vector3(0f, 1.5f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 360f / 2f / PixelsPerUnit; // 5,625: 640×360 a 32 PPU
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.043f, 0.039f, 0.071f);
            var follow = cameraGo.AddComponent<CameraFollow2D>();
            SetObject(follow, "target", player.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Keeper] Escena greybox creada en {ScenePath}. Pulsa Play.");
        }

        private static PlayerController CreatePlayer(Sprite white, int playerLayer, int groundLayer, int enemyLayer, Vector2 position)
        {
            var go = new GameObject("Player") { layer = playerLayer };
            go.transform.position = position;

            go.AddComponent<Rigidbody2D>();
            var capsule = go.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.8f, 2.4f);
            capsule.offset = new Vector2(0f, 1.2f);

            var health = go.AddComponent<Health>();
            SetInt(health, "team", (int)Team.Player);
            SetInt(health, "maxHealth", 100);

            go.AddComponent<PlayerInputReader>();
            go.AddComponent<PlayerAbilities>();
            var combat = go.AddComponent<PlayerCombat>();
            SetInt(combat, "hittableLayers", (1 << enemyLayer) | 1); // enemigos + Default (libros, hurtboxes)
            var controller = go.AddComponent<PlayerController>();
            go.AddComponent<PlayerInteractor>();
            go.AddComponent<PlayerAnimator>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            Quad("Body", visual, white, new Vector2(0f, 1.2f), new Vector2(0.8f, 2.4f), PlayerColor, 10);
            Quad("Facing", visual, white, new Vector2(0.3f, 1.85f), new Vector2(0.25f, 0.25f), GoldColor, 11);

            SetObject(controller, "visualRoot", visual);
            SetInt(controller, "groundCheck.groundMask", 1 << groundLayer);
            return controller;
        }

        private static Health CreatePatrolEnemy(Sprite white, int enemyLayer, int groundLayer, Vector2 position)
        {
            var go = new GameObject("Enemy_InkDrowned") { layer = enemyLayer };
            go.transform.position = position;

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.9f, 1.2f);
            box.offset = new Vector2(0f, 0.6f);

            var health = go.AddComponent<Health>();
            SetInt(health, "maxHealth", 30);
            SetFloat(health, "invulnerabilityOnHit", 0.1f);
            var patrol = go.AddComponent<PatrolEnemy>();
            SetInt(patrol, "groundMask", 1 << groundLayer);

            // Hurtbox en la capa Default: la colisión Player-Enemy está desactivada para que el jugador
            // atraviese al enemigo, pero el trigger sí detecta al jugador.
            var hurtbox = new GameObject("Hurtbox", typeof(BoxCollider2D), typeof(ContactDamage));
            hurtbox.transform.SetParent(go.transform, false);
            var trigger = hurtbox.GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(0.8f, 1.1f);
            trigger.offset = new Vector2(0f, 0.6f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            Quad("Body", visual, white, new Vector2(0f, 0.6f), new Vector2(0.9f, 1.2f), EnemyColor, 5);
            Quad("Eye", visual, white, new Vector2(0.25f, 0.95f), new Vector2(0.2f, 0.2f), GoldColor, 6);
            SetObject(patrol, "visualRoot", visual);
            return health;
        }

        private static void CreateTome(string name, MemorySO memory, Health guardian, Sprite white, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(0.8f, 1f);

            var tome = go.AddComponent<CursedTome>();
            GameObject corrupted = Quad("Corrupted", go.transform, white, Vector2.zero, new Vector2(0.8f, 1f), InkColor, 4);
            GameObject purified = Quad("Purified", go.transform, white, Vector2.zero, new Vector2(0.8f, 1f), GoldColor, 4);
            purified.SetActive(false); // en el editor se ve el estado inicial (corrompido)

            SetObject(tome, "memory", memory);
            SetInt(tome, "corruption", 20);
            SetObject(tome, "guardian", guardian);
            SetObject(tome, "corruptedVisual", corrupted);
            SetObject(tome, "purifiedVisual", purified);
            SetObjectArray(tome, "collidersToDisable", new Object[] { trigger });
        }

        private static void CreateSeal(Sprite white, int groundLayer, Vector2 position)
        {
            var go = new GameObject("MemorySeal (Resonance)");
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(3f, 4f);
            trigger.offset = new Vector2(0f, 2f);

            var seal = go.AddComponent<MemorySeal>();
            GameObject barrier = Quad("Barrier", go.transform, white, new Vector2(0f, 3f), new Vector2(1f, 6f), SealColor, 3);
            barrier.layer = groundLayer;
            var barrierCollider = barrier.AddComponent<BoxCollider2D>();

            SetObject(seal, "blockingCollider", barrierCollider);
            SetObject(seal, "sealedVisual", barrier);
        }

        #endregion

        #region Utilidades

        private static void Block(string name, Vector2 center, Vector2 size, int layer, Sprite sprite, Transform parent)
        {
            GameObject go = Quad(name, parent, sprite, center, size, GroundColor, 0);
            go.layer = layer;
            go.AddComponent<BoxCollider2D>(); // tamaño 1×1 en local; la escala lo lleva al tamaño del bloque
        }

        private static GameObject Quad(string name, Transform parent, Sprite sprite, Vector2 localPosition,
                                       Vector2 size, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return go;
        }

        private static Sprite EnsureWhiteSprite()
        {
            EnsureFolder(PlaceholderFolder);
            if (!File.Exists(WhiteSpritePath))
            {
                var texture = new Texture2D(PixelsPerUnit, PixelsPerUnit, TextureFormat.RGBA32, false);
                var pixels = new Color32[PixelsPerUnit * PixelsPerUnit];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                texture.SetPixels32(pixels);
                File.WriteAllBytes(WhiteSpritePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(WhiteSpritePath, ImportAssetOptions.ForceUpdate);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(WhiteSpritePath);
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit) ||
                importer.filterMode != FilterMode.Point)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
        }

        private static int EnsureLayer(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = 6; i < layers.arraySize; i++)
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                slot.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }

            Debug.LogWarning($"[Keeper] No hay capas libres para '{layerName}'; se usa Default.");
            return 0;
        }

        private static void ConfigureLayerCollisions(int playerLayer, int enemyLayer)
        {
            if (playerLayer == 0 || enemyLayer == 0) return;
            Physics2D.IgnoreLayerCollision(playerLayer, enemyLayer, true);
            Object[] settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset");
            if (settings.Length > 0) EditorUtility.SetDirty(settings[0]);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Global Light 2D por reflexión: sin dependencia de compilación con URP.</summary>
        private static void TryCreateGlobalLight2D(Transform parent)
        {
            // Se busca en todos los ensamblados: según la versión de URP, Light2D vive en uno u otro.
            Type lightType = null;
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                lightType = assembly.GetType("UnityEngine.Rendering.Universal.Light2D");
                if (lightType != null) break;
            }
            if (lightType == null)
            {
                Debug.LogWarning("[Keeper] URP no encontrado: la escena no tendrá Global Light 2D.");
                return;
            }

            var go = new GameObject("Global Light 2D");
            go.transform.SetParent(parent, false);
            Component light = go.AddComponent(lightType);
            Type kindType = lightType.GetNestedType("LightType");
            if (kindType != null) lightType.GetProperty("lightType")?.SetValue(light, Enum.Parse(kindType, "Global"));
            lightType.GetProperty("intensity")?.SetValue(light, 1f);
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectArray(Object target, string property, IReadOnlyList<Object> values)
        {
            var so = new SerializedObject(target);
            SerializedProperty array = so.FindProperty(property);
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string property, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Tools > Keeper of Memories > Apply PixelArt Visuals.
    ///
    /// 1. Importa las hojas que generan Tools/generate_characters_blender.py y generate_tileset_blender.py
    ///    (BLENDER_PIPELINE.md §9): Point, sin compresión, 32 PPU, cortadas según su .json y con el
    ///    normal map como textura secundaria _NormalMap.
    /// 2. Crea los Animation Clips (con la duración por frame del .json) y los Animator Controllers del
    ///    jugador, el Centinela y el Libro Maldito.
    /// 3. Copia Greybox_Test en Castle_Demo y sustituye los rectángulos por el arte animado, el tileset,
    ///    el fondo parallax y las luces 2D (luna fría + velas cálidas). Greybox_Test no se toca.
    /// Se puede ejecutar varias veces: reimporta, sobrescribe los clips y reconstruye la escena demo.
    /// Batch: -executeMethod KeeperOfMemories.EditorTools.PixelArtVisuals.Apply
    /// </summary>
    public static class PixelArtVisuals
    {
        private const string ArtRoot = "Assets/_Project/Art";
        private const string SpritesRoot = ArtRoot + "/Sprites";
        private const string AnimationsRoot = ArtRoot + "/Animations";
        private const string PrefabsRoot = "Assets/_Project/Prefabs";
        private const string GreyboxScenePath = "Assets/_Project/Scenes/Greybox_Test.unity";
        private const string DemoScenePath = "Assets/_Project/Scenes/Castle_Demo.unity";
        private const string UrpMaterials = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/";
        private const int PixelsPerUnit = 32;

        private const string KeeperAsset = "chr_keeper";
        private const string SentinelAsset = "enm_archivesentinel";
        private const string TomeAsset = "prp_cursedtome";
        private const string TilesetAsset = "env_castlelibrary_tileset";
        private const string BackgroundAsset = "env_castlelibrary_bg_far";

        private static readonly string[] SortingLayers = { "Background", "Midground", "Gameplay", "FX", "Foreground", "UI" };

        private static readonly Color MoonColor = Hex("#8FA8D8");
        private static readonly Color CandleColor = Hex("#FFB050");
        private static readonly Color GoldColor = Hex("#E8C468");
        private static readonly Color CurseColor = Hex("#A86BEB");
        private static readonly Color AmbientColor = Hex("#3A4466");
        private static readonly Color PlayerAuraColor = Hex("#E6DCC0"); // plata con un toque de oro

        #region Datos de los .json

        // JsonUtility rellena estos campos por reflexión.
#pragma warning disable CS0649

        [Serializable]
        private class SheetMeta
        {
            public string asset;
            public string animation;
            public int cell_w;
            public int cell_h;
            public int frames;
            public int columns;
            public int rows;
            public int fps;
            /// <summary>Píxeles reales por unidad (32 × pixel_scale). 0 en hojas antiguas = 32.</summary>
            public int ppu;
            public float[] pivot;
            public bool normals;
            public bool loop;
            public float[] durations;
        }

        [Serializable]
        private class AtlasSprite
        {
            public string name;
            public string kind;
            public int x;
            public int y;
            public int w;
            public int h;
            public float[] pivot;
        }

        [Serializable]
        private class AtlasMeta
        {
            public string asset;
            public string type;
            public int width;
            public int height;
            public bool normals;
            public AtlasSprite[] sprites;
            public float[] pivot;
        }

        private sealed class Sheet
        {
            public SheetMeta Meta;
            public Sprite[] Frames;
        }
#pragma warning restore CS0649

        #endregion

        [MenuItem("Tools/Keeper of Memories/Apply PixelArt Visuals", priority = 20)]
        public static void ApplyMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply();
        }

        /// <summary>Abre Castle_Demo (también al lanzar el editor: -executeMethod ...PixelArtVisuals.OpenDemoScene).</summary>
        [MenuItem("Tools/Keeper of Memories/Abrir Castle_Demo", priority = 21)]
        public static void OpenDemoScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoScenePath) == null)
            {
                Debug.LogWarning("[Keeper] Castle_Demo no existe todavía: ejecuta Apply PixelArt Visuals.");
                return;
            }
            EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
        }

        public static void Apply()
        {
            // La escena va primero: abrir una escena descarga los assets sin usar, y las referencias a
            // los sprites o clips cargados antes se guardarían como null (igual que en KeeperSampleContent).
            Scene scene = OpenDemoSceneCopy();

            EnsureSortingLayers();
            Dictionary<string, Sheet> sheets = ImportAllSheets();
            Dictionary<string, Sprite> tiles = ImportAtlas($"{SpritesRoot}/Environment/CastleLibrary/{TilesetAsset}.png");
            Sprite background = ImportBackground($"{SpritesRoot}/Environment/CastleLibrary/{BackgroundAsset}.png");

            Dictionary<string, AnimationClip> clips = BuildClips(sheets);
            RuntimeAnimatorController keeperController = BuildKeeperController(clips);
            RuntimeAnimatorController sentinelController = BuildSentinelController(clips);
            RuntimeAnimatorController tomeCorrupted = BuildSingleStateController("Tome_Corrupted", TomeAsset, clips, $"{TomeAsset}_idle_float");
            RuntimeAnimatorController tomePurified = BuildSingleStateController("Tome_Purified", TomeAsset, clips, $"{TomeAsset}_purified");
            AssetDatabase.SaveAssets();

            var lit = AssetDatabase.LoadAssetAtPath<Material>(UrpMaterials + "Sprite-Lit-Default.mat");
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UrpMaterials + "Sprite-Unlit-Default.mat");

            ApplyToPlayer(sheets, keeperController, lit);
            ApplyToEnemies(sheets, sentinelController, lit);
            ApplyToTomes(sheets, tomeCorrupted, tomePurified, lit);
            ApplyLevelArt(tiles, background, lit, unlit);
            ApplyLighting();
            ApplyCamera();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, DemoScenePath);
            AddSceneToBuildFirst(DemoScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Keeper] Visuales pixel art aplicados: {sheets.Count} animaciones, {tiles.Count} tiles. Escena: {DemoScenePath}");
        }

        #region Escena

        private static Scene OpenDemoSceneCopy()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GreyboxScenePath) == null)
                KeeperSampleContent.BuildGreyboxScene();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoScenePath) != null)
                AssetDatabase.DeleteAsset(DemoScenePath);
            if (!AssetDatabase.CopyAsset(GreyboxScenePath, DemoScenePath))
                throw new InvalidOperationException($"No se pudo copiar {GreyboxScenePath} en {DemoScenePath}.");
            return EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
        }

        private static void AddSceneToBuildFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        internal static void EnsureSortingLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("m_SortingLayers");
            var random = new System.Random();
            foreach (string layerName in SortingLayers)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++)
                    exists |= layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == layerName;
                if (exists) continue;

                // Background va detrás de Default; el resto, delante y en el orden de la lista.
                int index = layerName == "Background" ? 0 : layers.arraySize;
                layers.InsertArrayElementAtIndex(index);
                SerializedProperty entry = layers.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("name").stringValue = layerName;
                entry.FindPropertyRelative("uniqueID").uintValue = (uint)random.Next(1, int.MaxValue);
                entry.FindPropertyRelative("locked").boolValue = false;
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Importación

        /// <summary>
        /// Importa las hojas animadas de una carpeta (p. ej. Sprites/Enemies/WhisperingWoods) y crea o actualiza
        /// sus clips, sin reconstruir Castle_Demo. Lo usa Build Expanded World. Devuelve cuántas hojas importó.
        /// </summary>
        internal static int ImportSheetsAndClips(string folder)
        {
            Dictionary<string, Sheet> sheets = ImportAllSheets(folder);
            BuildClips(sheets);
            AssetDatabase.SaveAssets();
            return sheets.Count;
        }

        /// <summary>Atlas de tiles de cualquier set: los sprites quedan con el nombre sin <paramref name="prefix"/>.</summary>
        internal static Dictionary<string, Sprite> ImportTileAtlas(string pngPath, string prefix) => ImportAtlas(pngPath, prefix);

        /// <summary>Sprite único a 32 PPU con pivote abajo al centro (fondos parallax y props grandes).</summary>
        internal static Sprite ImportWorldSprite(string pngPath) => ImportBackground(pngPath);

        private static Dictionary<string, Sheet> ImportAllSheets(string folder = SpritesRoot)
        {
            var result = new Dictionary<string, Sheet>();
            string root = Path.GetFullPath(folder);
            if (!Directory.Exists(root)) return result;

            foreach (string jsonFile in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                string json = File.ReadAllText(jsonFile);
                if (json.Contains("\"type\"")) continue; // atlas y fondos: se importan aparte
                var meta = JsonUtility.FromJson<SheetMeta>(json);
                if (meta == null || meta.frames <= 0) continue;

                string pngPath = ToAssetPath(Path.ChangeExtension(jsonFile, ".png"));
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath) == null) continue;
                Texture2D normal = meta.normals ? ImportNormalMap(pngPath.Replace(".png", "_n.png")) : null;

                Vector2 pivot = meta.pivot != null && meta.pivot.Length == 2 ? new Vector2(meta.pivot[0], meta.pivot[1]) : new Vector2(0.5f, 0.0625f);
                int sheetHeight = meta.rows * meta.cell_h;
                string baseName = $"{meta.asset}_{meta.animation}";
                var rects = new List<(string, Rect, Vector2)>();
                for (int i = 0; i < meta.frames; i++)
                {
                    int column = i % meta.columns;
                    int row = i / meta.columns;
                    var rect = new Rect(column * meta.cell_w, sheetHeight - (row + 1) * meta.cell_h, meta.cell_w, meta.cell_h);
                    rects.Add(($"{baseName}_{i}", rect, pivot));
                }
                ImportSpriteTexture(pngPath, rects, normal, meta.ppu > 0 ? meta.ppu : PixelsPerUnit);
                result[baseName] = new Sheet { Meta = meta, Frames = LoadSprites(pngPath, rects.Select(r => r.Item1)) };
            }
            return result;
        }

        private static Dictionary<string, Sprite> ImportAtlas(string pngPath, string prefix = "env_castlelibrary_")
        {
            var result = new Dictionary<string, Sprite>();
            string jsonPath = Path.ChangeExtension(pngPath, ".json");
            if (!File.Exists(jsonPath) || AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath) == null)
            {
                Debug.LogWarning($"[Keeper] Falta el tileset {pngPath}: ejecuta Tools/generate_tileset_blender.py.");
                return result;
            }
            var meta = JsonUtility.FromJson<AtlasMeta>(File.ReadAllText(jsonPath));
            Texture2D normal = meta.normals ? ImportNormalMap(pngPath.Replace(".png", "_n.png")) : null;
            var rects = meta.sprites.Select(s => (s.name, new Rect(s.x, s.y, s.w, s.h), new Vector2(s.pivot[0], s.pivot[1]))).ToList();
            ImportSpriteTexture(pngPath, rects, normal);
            Sprite[] sprites = LoadSprites(pngPath, rects.Select(r => r.Item1));
            foreach (Sprite sprite in sprites)
                if (sprite != null) result[sprite.name.Replace(prefix, "")] = sprite;
            return result;
        }

        private static Sprite ImportBackground(string pngPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath) == null) return null;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            string name = Path.GetFileNameWithoutExtension(pngPath);
            var rects = new List<(string, Rect, Vector2)> { (name, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0f)) };
            ImportSpriteTexture(pngPath, rects, null);
            return LoadSprites(pngPath, new[] { name })[0];
        }

        private static Texture2D ImportNormalMap(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Sprite Multiple con los rectángulos dados (bottom-left, en píxeles) y el normal map.</summary>
        /// <param name="ppu">Píxeles por unidad de la textura: 32 en el arte base, 96 en los personajes a 3× de
        /// detalle (el sprite mide lo mismo en el mundo, con el triple de píxeles).</param>
        private static void ImportSpriteTexture(string path, IList<(string name, Rect rect, Vector2 pivot)> sprites, Texture2D normalMap,
                                                int ppu = PixelsPerUnit)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // necesario para Draw Mode = Tiled
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            // Se conservan los spriteID existentes: clips y prefabs siguen apuntando a los mismos sprites.
            var existing = new Dictionary<string, SpriteRect>();
            foreach (SpriteRect old in provider.GetSpriteRects())
                existing[old.name] = old;

            var rects = new List<SpriteRect>();
            foreach ((string name, Rect rect, Vector2 pivot) in sprites)
            {
                SpriteRect spriteRect = existing.TryGetValue(name, out SpriteRect old) ? old : new SpriteRect { spriteID = GUID.Generate() };
                spriteRect.name = name;
                spriteRect.rect = rect;
                spriteRect.alignment = SpriteAlignment.Custom;
                spriteRect.pivot = pivot;
                spriteRect.border = Vector4.zero;
                rects.Add(spriteRect);
            }
            provider.SetSpriteRects(rects.ToArray());

            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            var secondary = provider.GetDataProvider<ISecondaryTextureDataProvider>();
            if (secondary != null)
            {
                secondary.textures = normalMap != null
                    ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normalMap } }
                    : Array.Empty<SecondarySpriteTexture>();
            }

            provider.Apply();
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadSprites(string path, IEnumerable<string> names)
        {
            Dictionary<string, Sprite> byName = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First());
            return names.Select(n => byName.TryGetValue(n, out Sprite s) ? s : null).ToArray();
        }

        private static string ToAssetPath(string fullPath)
        {
            string project = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            return fullPath.Replace('\\', '/').Replace(project, "");
        }

        #endregion

        #region Animación

        private static Dictionary<string, AnimationClip> BuildClips(Dictionary<string, Sheet> sheets)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (KeyValuePair<string, Sheet> pair in sheets)
            {
                SheetMeta meta = pair.Value.Meta;
                string folder = $"{AnimationsRoot}/{meta.asset}";
                EnsureFolder(folder);
                string path = $"{folder}/{pair.Key}.anim";

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                bool isNew = clip == null;
                if (isNew) clip = new AnimationClip { name = pair.Key };
                clip.frameRate = 100f; // las duraciones por frame son múltiplos de 0,01 s

                Sprite[] frames = pair.Value.Frames;
                var keys = new List<ObjectReferenceKeyframe>();
                float time = 0f;
                for (int i = 0; i < frames.Length; i++)
                {
                    keys.Add(new ObjectReferenceKeyframe { time = time, value = frames[i] });
                    time += FrameDuration(meta, i);
                }
                // Clave final con el último frame: así ese frame dura lo que le toca y el bucle cierra bien.
                keys.Add(new ObjectReferenceKeyframe { time = time, value = frames[frames.Length - 1] });

                var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = meta.loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                if (isNew) AssetDatabase.CreateAsset(clip, path);
                else EditorUtility.SetDirty(clip);
                clips[pair.Key] = clip;
            }
            return clips;
        }

        private static float FrameDuration(SheetMeta meta, int index)
        {
            if (meta.durations != null && meta.durations.Length == meta.frames) return meta.durations[index];
            return 1f / Mathf.Max(1, meta.fps);
        }

        private static AnimatorController CreateController(string asset, string name)
        {
            string folder = $"{AnimationsRoot}/{asset}";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, AnimationClip clip, Vector2 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.motion = clip;
            state.writeDefaultValues = false;
            if (clip == null) Debug.LogWarning($"[Keeper] El estado '{name}' no tiene clip: falta su hoja de sprites.");
            return state;
        }

        private static AnimatorStateTransition AnyTo(AnimatorStateMachine machine, AnimatorState target, bool toSelf = false)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(target);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.hasFixedDuration = true;
            transition.canTransitionToSelf = toSelf;
            return transition;
        }

        /// <summary>
        /// Controlador del Guardián con los parámetros de PlayerAnimator. State (PlayerStateId) decide casi
        /// todo con transiciones desde Any State; los golpes entran con el trigger Attack + AttackStep
        /// para que encadenar un golpe reinicie el clip aunque State siga en Attack.
        /// </summary>
        private static RuntimeAnimatorController BuildKeeperController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateController(KeeperAsset, "Keeper");
            controller.AddParameter("State", AnimatorControllerParameterType.Int);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("SpeedX", AnimatorControllerParameterType.Float);
            controller.AddParameter("VelocityY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Gliding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("AttackStep", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimationClip Clip(string anim) => clips.TryGetValue($"{KeeperAsset}_{anim}", out AnimationClip c) ? c : null;

            AnimatorState idle = AddState(machine, "Idle", Clip("idle"), new Vector2(300, 0));
            AnimatorState run = AddState(machine, "Run", Clip("run"), new Vector2(300, 60));
            AnimatorState jump = AddState(machine, "Jump", Clip("jump"), new Vector2(300, 120));
            AnimatorState fall = AddState(machine, "Fall", Clip("fall"), new Vector2(300, 180));
            AnimatorState backdash = AddState(machine, "Backdash", Clip("backdash"), new Vector2(300, 240));
            // Hoja propia de 3 frames con estela horizontal; si faltara, reutiliza el ápice del salto.
            AnimatorState airDash = AddState(machine, "AirDash", Clip("airdash") ?? Clip("jump"), new Vector2(300, 300));
            AnimatorState attack1 = AddState(machine, "Attack1", Clip("attack1"), new Vector2(560, 0));
            AnimatorState attack2 = AddState(machine, "Attack2", Clip("attack2"), new Vector2(560, 60));
            AnimatorState attack3 = AddState(machine, "Attack3", Clip("attack3"), new Vector2(560, 120));
            AnimatorState hurt = AddState(machine, "Hurt", Clip("hurt"), new Vector2(560, 200));
            AnimatorState dead = AddState(machine, "Dead", Clip("hurt"), new Vector2(560, 260));
            // Arco (de pie y en el aire) y poción. Si faltaran las hojas, reutilizan poses parecidas.
            AnimatorState shoot = AddState(machine, "Shoot", Clip("shoot") ?? Clip("attack3"), new Vector2(820, 0));
            AnimatorState shootAir = AddState(machine, "ShootAir", Clip("shoot_air") ?? Clip("shoot") ?? Clip("fall"), new Vector2(820, 60));
            AnimatorState drink = AddState(machine, "Drink", Clip("drink") ?? Clip("idle"), new Vector2(820, 120));
            machine.defaultState = idle;

            // Orden = prioridad: daño, golpes, y luego locomoción.
            AnyTo(machine, hurt, toSelf: true).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Hurt, "State");
            AnyTo(machine, dead).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Dead, "State");
            AnimatorState[] attacks = { attack1, attack2, attack3 };
            for (int step = 0; step < attacks.Length; step++)
            {
                AnimatorStateTransition toAttack = AnyTo(machine, attacks[step], toSelf: true);
                toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                toAttack.AddCondition(AnimatorConditionMode.Equals, step, "AttackStep");
            }
            AnimatorStateTransition toShoot = AnyTo(machine, shoot);
            toShoot.AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Shoot, "State");
            toShoot.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            AnimatorStateTransition toShootAir = AnyTo(machine, shootAir);
            toShootAir.AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Shoot, "State");
            toShootAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            AnyTo(machine, drink).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Drink, "State");
            AnyTo(machine, backdash).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Backdash, "State");
            AnyTo(machine, airDash).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.AirDash, "State");
            AnyTo(machine, idle).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Idle, "State");
            AnyTo(machine, run).AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Run, "State");
            AnimatorStateTransition toJump = AnyTo(machine, jump);
            toJump.AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Airborne, "State");
            toJump.AddCondition(AnimatorConditionMode.Greater, 0.05f, "VelocityY");
            AnimatorStateTransition toFall = AnyTo(machine, fall);
            toFall.AddCondition(AnimatorConditionMode.Equals, (int)PlayerStateId.Airborne, "State");
            toFall.AddCondition(AnimatorConditionMode.Less, 0.05f, "VelocityY");
            return controller;
        }

        private static RuntimeAnimatorController BuildSentinelController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateController(SentinelAsset, "ArchiveSentinel");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimationClip Clip(string anim) => clips.TryGetValue($"{SentinelAsset}_{anim}", out AnimationClip c) ? c : null;

            AnimatorState idle = AddState(machine, "Idle", Clip("idle"), new Vector2(300, 0));
            AnimatorState walk = AddState(machine, "Walk", Clip("walk"), new Vector2(300, 80));
            AnimatorState attack = AddState(machine, "Attack", Clip("attack"), new Vector2(560, 40));
            machine.defaultState = idle;

            AnimatorStateTransition toWalk = idle.AddTransition(walk);
            toWalk.hasExitTime = false;
            toWalk.duration = 0f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            AnimatorStateTransition toIdle = walk.AddTransition(idle);
            toIdle.hasExitTime = false;
            toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            AnyTo(machine, attack).AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            AnimatorStateTransition back = attack.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 1f;
            back.duration = 0f;
            return controller;
        }

        private static RuntimeAnimatorController BuildSingleStateController(string name, string asset,
            Dictionary<string, AnimationClip> clips, string clipKey)
        {
            AnimatorController controller = CreateController(asset, name);
            clips.TryGetValue(clipKey, out AnimationClip clip);
            controller.layers[0].stateMachine.defaultState =
                AddState(controller.layers[0].stateMachine, name, clip, new Vector2(300, 0));
            return controller;
        }

        #endregion

        #region Personajes

        private static GameObject ReplaceVisual(Transform visualRoot, string spriteName, Sprite firstFrame,
            RuntimeAnimatorController controller, Material material, string sortingLayer, int order, Vector2 localPosition)
        {
            for (int i = visualRoot.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(visualRoot.GetChild(i).gameObject);
            var go = new GameObject(spriteName);
            go.layer = visualRoot.gameObject.layer;
            go.transform.SetParent(visualRoot, false);
            go.transform.localPosition = localPosition;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = firstFrame;
            if (material != null) renderer.sharedMaterial = material;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = order;
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return go;
        }

        private static Sprite FirstFrame(Dictionary<string, Sheet> sheets, string key) =>
            sheets.TryGetValue(key, out Sheet sheet) && sheet.Frames.Length > 0 ? sheet.Frames[0] : null;

        private static void ApplyToPlayer(Dictionary<string, Sheet> sheets, RuntimeAnimatorController controller, Material lit)
        {
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null)
            {
                Debug.LogWarning("[Keeper] No hay PlayerController en la escena.");
                return;
            }
            Transform visual = player.transform.Find("Visual");
            ReplaceVisual(visual, "Sprite", FirstFrame(sheets, $"{KeeperAsset}_idle"), controller, lit, "Gameplay", 10, Vector2.zero);
            SaveAsPrefab(player.gameObject, "Player");
        }

        private static void ApplyToEnemies(Dictionary<string, Sheet> sheets, RuntimeAnimatorController controller, Material lit)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            foreach (PatrolEnemy enemy in Object.FindObjectsByType<PatrolEnemy>(FindObjectsSortMode.None))
            {
                GameObject go = enemy.gameObject;
                go.name = "Enemy_ArchiveSentinel";

                // Armadura flotante de ~2 u: colisionador y hurtbox a su altura.
                var box = go.GetComponent<BoxCollider2D>();
                if (box != null)
                {
                    box.size = new Vector2(1.0f, 1.9f);
                    box.offset = new Vector2(0f, 0.95f);
                }
                Transform hurtbox = go.transform.Find("Hurtbox");
                if (hurtbox != null && hurtbox.TryGetComponent(out BoxCollider2D trigger))
                {
                    trigger.size = new Vector2(0.9f, 1.8f);
                    trigger.offset = new Vector2(0f, 1.0f);
                }

                Transform visual = go.transform.Find("Visual");
                ReplaceVisual(visual, "Sprite", FirstFrame(sheets, $"{SentinelAsset}_idle"), controller, lit, "Gameplay", 5, Vector2.zero);

                // Sin "??": en el editor GetComponent puede devolver un null falso de Unity.
                var driver = go.GetComponent<EnemyAnimatorDriver>();
                if (driver == null) driver = go.AddComponent<EnemyAnimatorDriver>();
                SetObject(driver, "visualRoot", visual);
                SetInt(driver, "targetMask", playerLayer >= 0 ? 1 << playerLayer : ~0);

                // Brillo del farol espectral (sin dorado: los enemigos no lo usan).
                Light2D lantern = CreatePointLight("Lantern Light", visual, new Vector2(0.75f, 0.75f), Hex("#8FE3D0"), 0.7f, 1.8f);
                lantern.transform.localPosition = new Vector3(0.75f, 0.75f, 0f);
                SaveAsPrefab(go, "Enemy_ArchiveSentinel");
            }
        }

        private static void ApplyToTomes(Dictionary<string, Sheet> sheets, RuntimeAnimatorController corruptedController,
            RuntimeAnimatorController purifiedController, Material lit)
        {
            // El sprite tiene el pivote 8 px sobre el borde inferior de una celda de 96 px: el centro del
            // libro queda 1,25 u por encima del pivote, así que se baja para centrarlo en el trigger.
            var offset = new Vector2(0f, -1.25f);
            foreach (CursedTome tome in Object.FindObjectsByType<CursedTome>(FindObjectsSortMode.None))
            {
                Transform t = tome.transform;
                foreach (string childName in new[] { "Corrupted", "Purified" })
                {
                    Transform old = t.Find(childName);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }

                GameObject corrupted = CreateAnimatedSprite("Corrupted", t, FirstFrame(sheets, $"{TomeAsset}_idle_float"),
                    corruptedController, lit, offset);
                CreatePointLight("Curse Glow", corrupted.transform, Vector2.zero, CurseColor, 0.6f, 1.6f)
                    .transform.localPosition = -offset;
                GameObject purified = CreateAnimatedSprite("Purified", t, FirstFrame(sheets, $"{TomeAsset}_purified"),
                    purifiedController, lit, offset);
                CreatePointLight("Memory Glow", purified.transform, Vector2.zero, GoldColor, 1.0f, 2.6f)
                    .transform.localPosition = -offset;
                purified.SetActive(false); // en el editor se ve el estado inicial

                if (t.name.StartsWith("Page_")) t.localScale = new Vector3(0.7f, 0.7f, 1f); // las páginas sueltas son menores
                SetObject(tome, "corruptedVisual", corrupted);
                SetObject(tome, "purifiedVisual", purified);
            }

            // La barrera del Sello de Memoria sigue siendo un rectángulo: se lleva a la capa de juego.
            foreach (MemorySeal seal in Object.FindObjectsByType<MemorySeal>(FindObjectsSortMode.None))
                foreach (SpriteRenderer r in seal.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    r.sortingLayerName = "Gameplay";
                    if (lit != null) r.sharedMaterial = lit;
                }
        }

        private static GameObject CreateAnimatedSprite(string name, Transform parent, Sprite sprite,
            RuntimeAnimatorController controller, Material material, Vector2 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null) renderer.sharedMaterial = material;
            renderer.sortingLayerName = "Gameplay";
            renderer.sortingOrder = 4;
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            return go;
        }

        private static void SaveAsPrefab(GameObject go, string name)
        {
            EnsureFolder(PrefabsRoot);
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"{PrefabsRoot}/{name}.prefab", InteractionMode.AutomatedAction);
        }

        #endregion

        #region Nivel

        private static void ApplyLevelArt(Dictionary<string, Sprite> tiles, Sprite background, Material lit, Material unlit)
        {
            GameObject levelRoot = GameObject.Find("--- Level ---");
            var art = new GameObject("--- Level Art ---").transform;
            if (tiles.Count == 0) return;

            if (levelRoot != null)
            {
                foreach (Transform block in levelRoot.transform)
                {
                    // El colisionador del greybox se queda: solo cambia lo que se ve.
                    if (block.TryGetComponent(out SpriteRenderer greybox)) Object.DestroyImmediate(greybox);
                    Vector2 center = block.position;
                    Vector2 size = block.lossyScale;
                    var rect = new Rect(center - size / 2f, size);
                    DressBlock(block.name, rect, tiles, art, lit);
                    MatchColliderToArt(block, rect);
                }
            }

            // Decorado de la biblioteca (detrás del gameplay, sin colisión).
            var props = new GameObject("Props").transform;
            props.SetParent(art, false);
            foreach (float x in new[] { -6f, 4.5f, 20f, 27f, 42.5f, 51f })
                BuildColumn(x, 0f, 8, tiles, props, lit);
            foreach (float x in new[] { -8.5f, 18f, 44.5f })
                Prop("Bookshelf", tiles, "bookshelf", new Vector2(x, 0f), props, lit, -14);
            foreach (float x in new[] { 11.5f, 38f })
            {
                Prop("Window_Broken", tiles, "window_broken", new Vector2(x, 3.5f), props, lit, -16);
                Light2D moon = CreatePointLight("Moonlight", props, new Vector2(x, 5f), MoonColor, 0.8f, 7f);
                moon.pointLightInnerRadius = 1.5f;
            }
            foreach (float x in new[] { -3f, 7f, 24f, 47f })
            {
                Prop("Candelabra", tiles, "candelabra", new Vector2(x, 0f), props, lit, -12);
                // Velas algo más suaves y amplias: equilibradas con la luna fría y el aura del Guardián.
                Light2D candle = CreatePointLight("Candle Light", props, new Vector2(x, 1.75f), CandleColor, 1.25f, 4.5f);
                candle.gameObject.AddComponent<LightFlicker2D>();
            }

            if (background != null)
            {
                var bg = new GameObject("Background_Far (parallax 0.9)");
                bg.transform.SetParent(art, false);
                // Sigue a la cámara en vertical (factor Y = 1): se centra en ella con su pivote abajo.
                float height = background.rect.height / PixelsPerUnit;
                float cameraY = Camera.main != null ? Camera.main.transform.position.y : 1.5f;
                bg.transform.position = new Vector3(21f, cameraY - height / 2f, 0f);
                var renderer = bg.AddComponent<SpriteRenderer>();
                renderer.sprite = background;
                if (unlit != null) renderer.sharedMaterial = unlit;
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
                renderer.size = new Vector2(120f, height);
                renderer.sortingLayerName = "Background";
                renderer.color = new Color(0.8f, 0.8f, 0.9f);
                bg.AddComponent<ParallaxLayer>();
            }
        }

        /// <summary>
        /// Los suelos del greybox miden 1 u de alto, pero su relleno de ladrillo se dibuja hasta y = -9.
        /// Sin esto, las paredes del abismo se ven sólidas y no lo son: el jugador las atravesaba y caía al
        /// vacío. El colisionador se estira hasta donde llega el arte (mismo criterio que DressBlock).
        /// </summary>
        private static void MatchColliderToArt(Transform block, Rect rect)
        {
            bool isLedge = rect.height < 0.99f;
            bool isWall = rect.height > rect.width;
            const float artBottom = -9f;
            if (isLedge || isWall || rect.yMin <= artBottom) return;
            float height = rect.yMax - artBottom;
            block.position = new Vector3(rect.center.x, artBottom + height / 2f, block.position.z);
            block.localScale = new Vector3(rect.width, height, 1f);
        }

        /// <summary>Viste un bloque del greybox: cornisa si mide menos de 1 u de alto; si no, remate + relleno.</summary>
        private static void DressBlock(string name, Rect rect, Dictionary<string, Sprite> tiles, Transform parent, Material lit)
        {
            var root = new GameObject($"Art_{name}").transform;
            root.SetParent(parent, false);
            if (rect.height < 0.99f)
            {
                // Cornisa de media altura (sprites de 32×16): extremo, centro repetido, extremo.
                float y = rect.yMin + rect.height / 2f;
                float h = rect.height;
                if (rect.width >= 2f)
                {
                    Tiled("Ledge_L", tiles, "ledge_l", new Rect(rect.xMin, rect.yMin, 1f, h), root, lit, 0);
                    Tiled("Ledge_R", tiles, "ledge_r", new Rect(rect.xMax - 1f, rect.yMin, 1f, h), root, lit, 0);
                    if (rect.width > 2f)
                        Tiled("Ledge_M", tiles, "ledge_m", new Rect(rect.xMin + 1f, rect.yMin, rect.width - 2f, h), root, lit, 0);
                }
                else
                {
                    Tiled("Ledge_M", tiles, "ledge_m", rect, root, lit, 0);
                }
                return;
            }

            bool isWall = rect.height > rect.width;
            Tiled("Top", tiles, "floor_top_a", new Rect(rect.xMin, rect.yMax - 1f, rect.width, 1f), root, lit, 1);
            // El relleno baja más allá del colisionador en suelos para que no se vea el vacío bajo ellos.
            float bottom = isWall ? rect.yMin : Mathf.Min(rect.yMin, -9f);
            if (rect.yMax - 1f > bottom)
                Tiled("Fill", tiles, isWall ? "floor_fill_a" : "floor_fill_b",
                    new Rect(rect.xMin, bottom, rect.width, rect.yMax - 1f - bottom), root, lit, 0);
        }

        private static void BuildColumn(float x, float baseY, int shaftCount, Dictionary<string, Sprite> tiles, Transform parent, Material lit)
        {
            var root = new GameObject($"Column_{x:0.#}").transform;
            root.SetParent(parent, false);
            Tiled("Base", tiles, "column_base", new Rect(x - 0.5f, baseY, 1f, 1f), root, lit, -10);
            Tiled("Shaft", tiles, "column_shaft", new Rect(x - 0.5f, baseY + 1f, 1f, shaftCount), root, lit, -10);
            Tiled("Capital", tiles, "column_capital", new Rect(x - 0.5f, baseY + 1f + shaftCount, 1f, 1f), root, lit, -10);
        }

        private static void Prop(string name, Dictionary<string, Sprite> tiles, string key, Vector2 bottomCenter,
            Transform parent, Material lit, int order)
        {
            if (!tiles.TryGetValue(key, out Sprite sprite)) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenter; // pivote abajo-centro (ver el .json del atlas)
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (lit != null) renderer.sharedMaterial = lit;
            renderer.sortingLayerName = "Midground";
            renderer.sortingOrder = order;
        }

        private static void Tiled(string name, Dictionary<string, Sprite> tiles, string key, Rect rect,
            Transform parent, Material lit, int order)
        {
            if (!tiles.TryGetValue(key, out Sprite sprite) || rect.width <= 0f || rect.height <= 0f) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center; // los tiles tienen el pivote en el centro
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (lit != null) renderer.sharedMaterial = lit;
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = rect.size;
            renderer.sortingLayerName = "Midground";
            renderer.sortingOrder = order;
        }

        #endregion

        #region Luces y cámara

        private static void ApplyLighting()
        {
            // Luz global: sombra profunda azulada (§4). La intensidad sube de 0,35 a 0,6 porque el albedo
            // ya trae sus bandas de sombra horneadas: con 0,35 el Guardián no llegaba al 40 % de contraste
            // de silueta. Con las sorting layers nuevas hay que reasignárselas todas (abajo).
            foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (light.lightType != Light2D.LightType.Global) continue;
                light.color = AmbientColor;
                light.intensity = 0.55f;
            }

            // Relleno amplio de luna para que los personajes se lean en todo el nivel. Baja de 0,8 a 0,65:
            // con el aura del Guardián la silueta ya se separa del fondo y la luna no aplana las velas.
            GameObject systems = GameObject.Find("--- Systems ---");
            Light2D moonFill = CreatePointLight("Moon Fill", systems != null ? systems.transform : null,
                new Vector2(21f, 14f), MoonColor, 0.65f, 40f);
            moonFill.pointLightInnerRadius = 20f;

            AddPlayerAura();

            int[] allLayers = SortingLayer.layers.Select(l => l.id).ToArray();
            foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                light.targetSortingLayers = allLayers;
                EditorUtility.SetDirty(light);
            }
        }

        /// <summary>
        /// Aura/contorno 2D del Guardián: luz puntual plateado-dorada tenue que lo sigue (hija del jugador),
        /// con normal map preciso a poca distancia para que ilumine sobre todo los bordes (efecto rim).
        /// PlayerAuraLight la hace respirar y destellar. Se aplica también al prefab Player.
        /// </summary>
        internal static void AddPlayerAura()
        {
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            Transform old = player.transform.Find("Aura Light");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            Light2D aura = CreatePointLight("Aura Light", player.transform, Vector2.zero, PlayerAuraColor, 0.55f, 3.2f);
            aura.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            aura.pointLightInnerRadius = 0.6f;
            aura.falloffIntensity = 0.75f;
            var so = new SerializedObject(aura);
            SerializedProperty distance = so.FindProperty("m_NormalMapDistance");
            if (distance != null) distance.floatValue = 0.6f; // luz rasante: resalta el contorno
            so.ApplyModifiedPropertiesWithoutUndo();
            aura.gameObject.AddComponent<PlayerAuraLight>();

            if (PrefabUtility.IsPartOfPrefabInstance(player.gameObject))
                PrefabUtility.ApplyPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(player.gameObject), InteractionMode.AutomatedAction);
        }

        internal static Light2D CreatePointLight(string name, Transform parent, Vector2 position, Color color, float intensity, float radius)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = Mathf.Min(radius * 0.2f, 0.5f);
            light.targetSortingLayers = SortingLayer.layers.Select(l => l.id).ToArray();

            // Calidad del normal map y distancia solo son accesibles serializadas.
            var so = new SerializedObject(light);
            SerializedProperty quality = so.FindProperty("m_NormalMapQuality");
            if (quality != null) quality.intValue = (int)Light2D.NormalMapQuality.Accurate;
            SerializedProperty distance = so.FindProperty("m_NormalMapDistance");
            if (distance != null) distance.floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return light;
        }

        private static void ApplyCamera()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            camera.backgroundColor = Hex("#0B0A12");
            var pixelPerfect = camera.GetComponent<PixelPerfectCamera>();
            if (pixelPerfect == null) pixelPerfect = camera.gameObject.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = PixelsPerUnit;
            pixelPerfect.refResolutionX = 640;
            pixelPerfect.refResolutionY = 360;
            // Sin "Upscale Render Texture": esa opción dibuja todo a 640×360 y borraría el detalle extra de los
            // personajes (96 PPU). Así cada píxel del arte base mide un número entero de píxeles de pantalla
            // (zoom de Pixel Perfect) y los personajes conservan su resolución completa.
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.None;
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
        }

        #endregion

        #region Utilidades

        internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string property, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }
}

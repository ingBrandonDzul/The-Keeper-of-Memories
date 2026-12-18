using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Tools > Keeper of Memories > Build Full Game Setup.
    ///
    /// Monta el juego completo a partir de los assets generados por los scripts de Tools/:
    ///  1. PixelArtVisuals.Apply: importa todas las hojas de sprites (Blender), crea los clips y reconstruye
    ///     Castle_Demo (Nivel 1) con arte, luces (aura del Guardián incluida) y cámara pixel perfect.
    ///  2. Importa la UI, los fondos, el audio y la fuente pixel gótica (TMP_FontAsset), y crea los
    ///     catálogos de Resources (KeeperAudioLibrary, KeeperFxLibrary) y los Animator Controllers nuevos.
    ///  3. Construye las escenas: MainMenu, IntroStory, Village_Oakhaven (Hub), Forest_WhisperingWoods,
    ///     Castle_Demo (ampliado), Level2_ClockworkScriptorium, Level3_SanctumOfTheDevourer,
    ///     Epilogue_WhisperingTree y Credits, y las registra en Build Settings (ver ExpandedWorld).
    ///  4. Regenera los .csproj para poder verificar con <c>dotnet build</c>.
    /// Batch: Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod
    ///        KeeperOfMemories.EditorTools.KeeperGameBuilder.BatchBuild
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ArtRoot = Root + "/Art";
        private const string SpritesRoot = ArtRoot + "/Sprites";
        private const string UiRoot = ArtRoot + "/UI";
        private const string AnimRoot = ArtRoot + "/Animations";
        private const string AudioRoot = Root + "/Audio";
        private const string ScenesRoot = Root + "/Scenes";
        private const string PrefabsRoot = Root + "/Prefabs";
        private const string ResourcesRoot = Root + "/Resources";
        private const string MemoriesFolder = Root + "/ScriptableObjects/Memories";
        private const string FontTtfPath = UiRoot + "/Fonts/KeeperGothic.ttf";
        private const string FontAssetPath = UiRoot + "/Fonts/KeeperGothic SDF.asset";
        private const string UrpMaterials = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/";
        private const string LitMaterialPath = UrpMaterials + "Sprite-Lit-Default.mat";
        private const string UnlitMaterialPath = UrpMaterials + "Sprite-Unlit-Default.mat";
        private const int WorldPpu = 32;
        private const int UiPpu = 100;

        private static readonly string[] SceneOrder =
        {
            SceneNames.MainMenu, SceneNames.IntroStory, SceneNames.Hub, SceneNames.Forest, SceneNames.Level1,
            SceneNames.Level2, SceneNames.Level3, SceneNames.Epilogue, SceneNames.Credits,
        };

        private static string ScenePath(string name) => $"{ScenesRoot}/{name}.unity";

        #region Entradas

        [MenuItem("Tools/Keeper of Memories/Build Full Game Setup", priority = 0)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu), OpenSceneMode.Single);
            EditorUtility.DisplayDialog("The Keeper of Memories",
                $"Juego montado: {SceneOrder.Length} escenas en Build Settings.\nAbre MainMenu y pulsa Play.", "OK");
        }

        /// <summary>Para batch mode: sale con código 1 si algo falla.</summary>
        public static void BatchBuild()
        {
            try
            {
                BuildAll();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Batch mode: reconstruye solo la escena MainMenu (más rápido que el montaje completo).</summary>
        public static void BatchBuildMainMenu()
        {
            try
            {
                BuildMainMenu();
                AssetDatabase.SaveAssets();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Batch mode: reconstruye el Menú Principal y los Créditos (textos de créditos y controles).</summary>
        public static void BatchBuildMenuAndCredits()
        {
            try
            {
                BuildAudioLibrary();
                BuildMainMenu();
                BuildCredits();
                AssetDatabase.SaveAssets();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            Log("1/4 Visuales pixel art (Nivel 1, hojas de sprites, clips)");
            PixelArtVisuals.Apply();

            Log("2/4 UI, audio, fuente, catálogos y controladores");
            ImportUiArt();
            ImportWorldSingles();
            ImportExpandedArt();
            ImportMetroidvaniaArt();
            ImportAudio();
            ImportVoice();
            BuildFontAsset();
            BuildAudioLibrary();
            BuildFxLibrary();
            BuildControllers();
            BuildExpandedControllers();
            BuildInkBoltPrefab();
            BuildRpgData();
            AssetDatabase.SaveAssets();

            Log("3/4 Escenas");
            AugmentLevel1();
            BuildVillage();
            BuildForest();
            LinkCastleToForest();
            ExpandCastleLabyrinth();
            BuildLevel2();
            BuildLevel3();
            BuildOpenWorld(); // OpenWorld · Fase 1: cámara, zonas de cámara y parallax de 4 capas
            BuildEpilogue();
            BuildMainMenu();
            BuildIntroStory();
            BuildCredits();
            BuildGameOverScreenPrefab();

            Log("4/4 Build Settings y proyectos C#");
            RegisterScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SyncSolution();
            Log("Listo.");
        }

        private static void Log(string message) => Debug.Log($"[KeeperGameBuilder] {message}");

        #endregion

        #region Importación

        private static readonly Dictionary<string, Vector4> UiBorders = new Dictionary<string, Vector4>
        {
            { "ui_button_normal", new Vector4(18, 8, 18, 8) },
            { "ui_button_hover", new Vector4(18, 8, 18, 8) },
            { "ui_button_pressed", new Vector4(18, 8, 18, 8) },
            { "ui_panel_frame", new Vector4(10, 10, 10, 10) },
            { "ui_hud_frame", new Vector4(6, 6, 6, 6) },
            { "ui_portrait_frame", new Vector4(10, 10, 10, 10) },
            { "ui_slot", new Vector4(8, 8, 8, 8) },
            { "ui_slot_selected", new Vector4(8, 8, 8, 8) },
        };

        /// <summary>Sprites de UI: un sprite por textura, 100 PPU (1 px = 1 unidad del canvas 640×360), Point.</summary>
        private static void ImportUiArt()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png")) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                UiBorders.TryGetValue(name, out Vector4 border);
                ImportSingle(path, UiPpu, new Vector2(0.5f, 0.5f), border, SpriteMeshType.FullRect);
            }
        }

        /// <summary>Fondos, árbol, hojas y motas sin .json (generate_ui_art.py): sprite único a 32 PPU.</summary>
        private static void ImportWorldSingles()
        {
            var bottom = new Vector2(0.5f, 0f);
            var center = new Vector2(0.5f, 0.5f);
            ImportSingle($"{SpritesRoot}/Environment/ClockworkScriptorium/env_clockwork_bg_far.png", WorldPpu, bottom, Vector4.zero, SpriteMeshType.FullRect);
            ImportSingle($"{SpritesRoot}/Environment/Sanctum/env_sanctum_bg_far.png", WorldPpu, bottom, Vector4.zero, SpriteMeshType.FullRect);
            ImportSingle($"{SpritesRoot}/Environment/WhisperingTree/env_dawn_bg_far.png", WorldPpu, bottom, Vector4.zero, SpriteMeshType.FullRect);
            ImportSingle($"{SpritesRoot}/Environment/WhisperingTree/env_whispering_tree.png", WorldPpu, bottom, Vector4.zero, SpriteMeshType.Tight);
            foreach (string fx in new[] { "fx_leaf_a", "fx_leaf_b", "fx_mote" })
                ImportSingle($"{SpritesRoot}/FX/{fx}.png", WorldPpu, center, Vector4.zero, SpriteMeshType.FullRect);
        }

        private static void ImportSingle(string path, int ppu, Vector2 pivot, Vector4 border, SpriteMeshType meshType)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"[KeeperGameBuilder] Falta {path}: ejecuta Tools/generate_ui_art.py.");
                return;
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteBorder = border;
            settings.spriteMeshType = meshType;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void ImportAudio()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) continue;
                bool music = Path.GetFileName(path).StartsWith("mus_");
                importer.forceToMono = true;
                importer.loadInBackground = music;
                AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                sample.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                sample.quality = 0.7f;
                importer.defaultSampleSettings = sample;
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// TMP_FontAsset de la fuente pixel (raster, sin suavizado): muestreo a 40 pt (cada píxel de la fuente
        /// = 4 texels) y filtro Point; en la UI se usa a 10/20/30 pt para que encaje en la rejilla de 640×360.
        /// Se fija como fuente por defecto de TMP Settings.
        /// </summary>
        private static void BuildFontAsset()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontTtfPath);
            if (font == null)
            {
                Debug.LogWarning("[KeeperGameBuilder] Falta KeeperGothic.ttf: ejecuta Tools/generate_pixel_font.py.");
                return;
            }
            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(FontTtfPath);
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            importer.SaveAndReimport();

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) != null) AssetDatabase.DeleteAsset(FontAssetPath);
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 40, 2, GlyphRenderMode.RASTER_HINTED, 512, 512,
                                                                    AtlasPopulationMode.Dynamic, false);
            if (fontAsset == null) throw new InvalidOperationException("No se pudo crear el TMP_FontAsset de KeeperGothic.");
            fontAsset.name = "KeeperGothic SDF";
            const string charset = " !\"#%&'()*+,-./0123456789:;<=>?ABCDEFGHIJKLMNOPQRSTUVWXYZ[]_abcdefghijklmnopqrstuvwxyz" +
                                   "¡¿«»·©´ÁÉÍÓÚÜÑáéíóúüñ–—…▸►◂";
            fontAsset.TryAddCharacters(charset, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[KeeperGameBuilder] Glifos que faltan en la fuente: '{missing}'");

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            foreach (Texture2D atlas in fontAsset.atlasTextures)
            {
                if (atlas == null) continue;
                atlas.name = "KeeperGothic Atlas";
                atlas.filterMode = FilterMode.Point;
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "KeeperGothic Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();

            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                SerializedProperty defaultFont = so.FindProperty("m_defaultFontAsset");
                if (defaultFont != null) defaultFont.objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildAudioLibrary()
        {
            EnsureFolder(ResourcesRoot);
            string path = $"{ResourcesRoot}/KeeperAudioLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(path);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, path);
            }

            AudioClip Clip(string folder, string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/{folder}/{name}.wav");
            library.music = new[]
            {
                new AudioLibrary.MusicEntry { track = MusicTrack.Menu, clip = Clip("Music", "mus_menu_theme"), volume = 0.75f },
                new AudioLibrary.MusicEntry { track = MusicTrack.Intro, clip = Clip("Music", "mus_intro_story"), volume = 0.75f },
                new AudioLibrary.MusicEntry { track = MusicTrack.Exploration, clip = Clip("Music", "mus_exploration"), volume = 0.6f },
                new AudioLibrary.MusicEntry { track = MusicTrack.Boss, clip = Clip("Music", "mus_boss_battle"), volume = 0.7f },
                new AudioLibrary.MusicEntry { track = MusicTrack.BossPhaseTwo, clip = Clip("Music", "mus_boss_phase2"), volume = 0.7f },
                new AudioLibrary.MusicEntry { track = MusicTrack.Epilogue, clip = Clip("Music", "mus_epilogue"), volume = 0.75f },
            };

            AudioLibrary.SfxEntry Sfx(Sfx id, string name, float volume, float pitch = 0.05f, float interval = 0.03f) =>
                new AudioLibrary.SfxEntry { sfx = id, clip = Clip("SFX", name), volume = volume, pitchVariance = pitch, minInterval = interval };
            library.sfx = new[]
            {
                Sfx(Audio.Sfx.SwordSlash, "sfx_sword_slash", 0.7f, 0.08f),
                Sfx(Audio.Sfx.HitImpact, "sfx_hit_impact", 0.8f, 0.08f),
                Sfx(Audio.Sfx.Jump, "sfx_jump", 0.5f),
                Sfx(Audio.Sfx.Land, "sfx_land", 0.45f, 0.05f, 0.08f),
                Sfx(Audio.Sfx.Dash, "sfx_dash", 0.6f),
                Sfx(Audio.Sfx.Purify, "sfx_purify", 0.9f, 0f, 0.5f),
                Sfx(Audio.Sfx.ItemPickup, "sfx_item_pickup", 0.75f, 0.02f),
                Sfx(Audio.Sfx.Heal, "sfx_heal", 0.75f, 0.02f),
                Sfx(Audio.Sfx.BossRoar, "sfx_boss_roar", 1f, 0.03f, 0.4f),
                Sfx(Audio.Sfx.PlayerHurt, "sfx_player_hurt", 0.85f, 0.06f),
                Sfx(Audio.Sfx.EnemyDeath, "sfx_enemy_death", 0.75f, 0.08f),
                Sfx(Audio.Sfx.InkShot, "sfx_ink_shot", 0.55f, 0.1f, 0.06f),
                Sfx(Audio.Sfx.Checkpoint, "sfx_checkpoint", 0.8f, 0f, 0.3f),
                Sfx(Audio.Sfx.SealOpen, "sfx_seal_open", 0.9f, 0f, 0.5f),
                Sfx(Audio.Sfx.Portal, "sfx_portal", 0.8f, 0.02f, 0.3f),
                Sfx(Audio.Sfx.UiClick, "sfx_ui_click", 0.6f, 0.03f),
                Sfx(Audio.Sfx.UiHover, "sfx_ui_hover", 0.35f, 0.05f, 0.05f),
                Sfx(Audio.Sfx.Typewriter, "sfx_typewriter", 0.35f, 0.15f, 0.03f),
                Sfx(Audio.Sfx.Footstep1, "sfx_footstep_1", 0.42f, 0.08f, 0.05f),
                Sfx(Audio.Sfx.Footstep2, "sfx_footstep_2", 0.42f, 0.08f, 0.05f),
                Sfx(Audio.Sfx.SlashHeavy, "sfx_slash_heavy", 0.75f, 0.05f, 0.05f),
                Sfx(Audio.Sfx.RisingSlash, "sfx_rising_slash", 0.7f, 0.05f, 0.05f),
                Sfx(Audio.Sfx.Plunge, "sfx_plunge", 0.65f, 0.03f, 0.1f),
                Sfx(Audio.Sfx.Shockwave, "sfx_shockwave", 0.9f, 0.04f, 0.1f),
                Sfx(Audio.Sfx.Glide, "sfx_glide", 0.4f, 0.08f, 0.25f),
                Sfx(Audio.Sfx.BossSlash, "sfx_boss_slash", 0.9f, 0.05f, 0.1f),
                Sfx(Audio.Sfx.VoxAttack1, "vox_attack_1", 0.5f, 0.06f, 0.03f),
                Sfx(Audio.Sfx.VoxAttack2, "vox_attack_2", 0.5f, 0.06f, 0.03f),
                Sfx(Audio.Sfx.VoxAttack3, "vox_attack_3", 0.5f, 0.06f, 0.03f),
                Sfx(Audio.Sfx.VoxAttackHeavy, "vox_attack_heavy", 0.6f, 0.04f, 0.03f),
                Sfx(Audio.Sfx.VoxJump, "vox_jump", 0.38f, 0.06f, 0.03f),
                Sfx(Audio.Sfx.VoxDash, "vox_dash", 0.4f, 0.06f, 0.03f),
                Sfx(Audio.Sfx.VoxHurt1, "vox_hurt_1", 0.65f, 0.05f, 0.03f),
                Sfx(Audio.Sfx.VoxHurt2, "vox_hurt_2", 0.65f, 0.05f, 0.03f),
                Sfx(Audio.Sfx.VoxDeath, "vox_death", 0.75f, 0.0f, 0.5f),
                Sfx(Audio.Sfx.VoxBossGrowl, "vox_boss_growl", 0.85f, 0.06f, 0.25f),
                Sfx(Audio.Sfx.LightShot, "sfx_light_shot", 0.6f, 0.08f, 0.05f),
                Sfx(Audio.Sfx.TransformBurst, "sfx_transform", 1.0f, 0.0f, 0.5f),
                Sfx(Audio.Sfx.TransformEnd, "sfx_transform_end", 0.7f, 0.0f, 0.5f),
                Sfx(Audio.Sfx.VoxTransform, "vox_transform", 0.85f, 0.0f, 0.5f),
                Sfx(Audio.Sfx.Footstep3, "sfx_footstep_3", 0.42f, 0.08f, 0.05f),
                Sfx(Audio.Sfx.Footstep4, "sfx_footstep_4", 0.42f, 0.08f, 0.05f),
                Sfx(Audio.Sfx.HeavyStep, "sfx_heavy_step", 0.8f, 0.06f, 0.08f),
                Sfx(Audio.Sfx.SwordClang1, "sfx_sword_clang_1", 0.6f, 0.05f, 0.04f),
                Sfx(Audio.Sfx.SwordClang2, "sfx_sword_clang_2", 0.6f, 0.05f, 0.04f),
                Sfx(Audio.Sfx.SwordClang3, "sfx_sword_clang_3", 0.6f, 0.05f, 0.04f),
                Sfx(Audio.Sfx.SwordSlash2, "sfx_sword_slash_2", 0.7f, 0.08f),
                Sfx(Audio.Sfx.SwordSlash3, "sfx_sword_slash_3", 0.7f, 0.08f),
                Sfx(Audio.Sfx.BowDraw, "sfx_bow_draw", 0.5f, 0.06f, 0.05f),
                Sfx(Audio.Sfx.BowShot, "sfx_bow_shot", 0.75f, 0.06f, 0.05f),
                Sfx(Audio.Sfx.Coin, "sfx_coin", 0.55f, 0.08f, 0.04f),
                Sfx(Audio.Sfx.PotionDrink, "sfx_potion_drink", 0.8f, 0.03f, 0.3f),
            };
            int missing = library.music.Count(m => m.clip == null) + library.sfx.Count(s => s.clip == null);
            if (missing > 0) Debug.LogWarning($"[KeeperGameBuilder] {missing} clips de audio sin encontrar: ejecuta Tools/generate_audio_assets.py.");
            EditorUtility.SetDirty(library);
        }

        private static void BuildFxLibrary()
        {
            EnsureFolder(ResourcesRoot);
            string path = $"{ResourcesRoot}/KeeperFxLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<FxLibrary>(path);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<FxLibrary>();
                AssetDatabase.CreateAsset(library, path);
            }
            library.mote = LoadSprite($"{SpritesRoot}/FX/fx_mote.png");
            library.leaves = new[] { LoadSprite($"{SpritesRoot}/FX/fx_leaf_a.png"), LoadSprite($"{SpritesRoot}/FX/fx_leaf_b.png") };
            library.inkBolt = SheetFrame("fx_inkbolt", "idle");
            library.lightArrow = SheetFrames("fx_lightarrow", "idle");
            library.coin = SheetFrames("itm_coin", "idle");
            library.potion = SheetFrames("itm_etherflask", "idle");
            library.unlitMaterial = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            EditorUtility.SetDirty(library);
        }

        #endregion

        #region Animación

        /// <summary>
        /// Controladores de los assets nuevos: un estado por animación, con el nombre de la animación y sin
        /// transiciones (los scripts eligen el estado con Animator.Play).
        /// </summary>
        private static void BuildControllers()
        {
            StateController("prp_memoryseal", "MemorySeal", "idle", "dissolve");
            StateController("enm_spectrallibrarian", "SpectralLibrarian", "idle", "attack");
            StateController("enm_gargoyleknight", "GargoyleKnight", "idle", "walk", "windup", "charge", "jump");
            StateController("npc_blindarchivist", "BlindArchivist", "idle", "talk");
            StateController("npc_echoofher", "EchoOfHer", "idle");
            StateController("itm_lostpage", "LostPage", "idle");
            StateController("itm_etherflask", "EtherFlask", "idle");
            StateController("itm_clockshard", "ClockShard", "idle");
            StateController("itm_inkamulet", "InkAmulet", "idle");
            StateController("itm_coin", "Coin", "idle");
            StateController("prp_checkpoint", "Checkpoint", "unlit", "lit");
            StateController("fx_inkbolt", "InkBolt", "idle");
            StateController("fx_orbitbook", "OrbitBook", "idle");
            StateController("bos_memorydevourer", "MemoryDevourer", "idle", "attack_slash", "summon", "enrage_transform");
            AssetDatabase.SaveAssets();
        }

        private static string ControllerPath(string asset, string name) => $"{AnimRoot}/{asset}/{name}.controller";

        private static void StateController(string asset, string name, params string[] animations)
        {
            string folder = $"{AnimRoot}/{asset}";
            EnsureFolder(folder);
            string path = ControllerPath(asset, name);
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            for (int i = 0; i < animations.Length; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{folder}/{asset}_{animations[i]}.anim");
                if (clip == null) Debug.LogWarning($"[KeeperGameBuilder] Falta el clip {asset}_{animations[i]}.");
                AnimatorState state = machine.AddState(animations[i], new Vector3(300f, 60f * i, 0f));
                state.motion = clip;
                state.writeDefaultValues = false;
                if (i == 0) machine.defaultState = state;
            }
        }

        #endregion

        #region Build Settings

        private static void RegisterScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (string scene in SceneOrder)
            {
                string path = ScenePath(scene);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    throw new InvalidOperationException($"No se generó la escena {path}.");
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            // Greybox_Test queda fuera del juego (sigue disponible como escena de pruebas).
            EditorBuildSettings.scenes = scenes.ToArray();
            Log("Build Settings: " + string.Join(" → ", SceneOrder));
        }

        /// <summary>Regenera los .csproj/.sln (necesarios para dotnet build fuera de Unity).</summary>
        private static void SyncSolution()
        {
            Type codeEditor = Type.GetType("Unity.CodeEditor.CodeEditor, UnityEditor");
            object current = codeEditor?.GetProperty("CurrentEditor")?.GetValue(null);
            current?.GetType().GetMethod("SyncAll")?.Invoke(current, null);
            Type syncVs = Type.GetType("UnityEditor.SyncVS, UnityEditor");
            syncVs?.GetMethod("SyncSolution", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.Invoke(null, null);
        }

        #endregion
    }
}

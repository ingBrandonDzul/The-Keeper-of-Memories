using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using KeeperOfMemories.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>Niveles jugables: Los Archivos Hundidos (Castle_Demo), el Scriptorium y el Santuario.</summary>
    public static partial class KeeperGameBuilder
    {
        private static readonly string[] ArchivistLines =
        {
            "¿Pasos? Hacía siglos que nadie caminaba por los Archivos Hundidos.",
            "No necesito ojos para saber quién eres, Guardián. Tu espada aún huele a ceniza y a lluvia.",
            "El Devorador te arrancó los recuerdos y los encerró en Libros Malditos. Golpéalos: cada uno te devolverá algo.",
            "El Sello del fondo solo se abre con un recuerdo: «La promesa». Su libro duerme sobre la plataforma alta.",
            "Y cuando todo termine, no olvides el árbol. Hiciste una promesa bajo sus ramas.",
        };

        private static readonly string[] ArchivistTruthLines =
        {
            "Ahora lo sabes. Ella se fue hace muchos inviernos...",
            "Pero la promesa sigue esperando bajo el árbol. Ve, Guardián.",
        };

        private static readonly string[] EchoLines =
        {
            "...¿Eres tú? Te escucho entre los engranajes, como un latido.",
            "Dos libros más guardan tus últimos recuerdos. Uno te enseñará a cruzar el aire; el otro, a hacer resonar la memoria.",
            "El Sello responde a la Resonancia. Recuerda... y se abrirá.",
        };

        private static readonly string[] EchoTruthLines =
        {
            "Ya lo recuerdas todo, ¿verdad? Yo me fui hace muchos inviernos.",
            "No llores por mí todavía. El Devorador aguarda en su santuario, tras el portal.",
            "Después... búscame bajo el árbol. Allí te esperaré, como prometimos.",
        };

        #region Nivel 1 — Los Archivos Hundidos (Castle_Demo)

        /// <summary>
        /// Amplía Castle_Demo (que PixelArtVisuals reconstruye desde Greybox_Test) sin cambiar su trazado:
        /// los Libros III y IV pasan al Nivel 2 (en su lugar hay una Página Perdida y un Fragmento de Reloj),
        /// el Sello pide el recuerdo «La promesa» (Libro II), y se añaden velas, Archivero, plataforma móvil,
        /// libros flotantes, HUD, director de nivel y el portal al Scriptorium.
        /// </summary>
        private static void AugmentLevel1()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath(SceneNames.Level1), OpenSceneMode.Single);
            Log("Escena Castle_Demo (Nivel 1)");
            Dictionary<string, Sprite> tiles = Tiles();
            Color tint = Color.white;

            GameObject systemsGo = GameObject.Find("--- Systems ---");
            Transform systems = systemsGo != null ? systemsGo.transform : new GameObject("--- Systems ---").transform;
            Transform debug = systems.Find("DebugOverlay");
            if (debug != null) Object.DestroyImmediate(debug.gameObject);
            EventSystemObject(systems);

            MemorySO promise = Memory("MEM_02");
            foreach (CursedTome tome in Object.FindObjectsByType<CursedTome>(FindObjectsInactive.Include))
            {
                string id = tome.Memory != null ? tome.Memory.name : string.Empty;
                if (id.StartsWith("MEM_03") || id.StartsWith("MEM_04")) Object.DestroyImmediate(tome.gameObject);
            }

            var content = new GameObject("--- Keeper Content ---").transform;
            Item(content, ItemType.LostPage, new Vector2(15.5f, 9.3f), "L1_page_high");
            Item(content, ItemType.ClockShard, new Vector2(40f, 1.4f), "L1_shard");
            Item(content, ItemType.EtherFlask, new Vector2(24f, 1.2f), "L1_flask");
            Item(content, ItemType.InkAmulet, new Vector2(8f, 4.7f), "L1_amulet");       // sobre Platform_P1

            foreach (MemorySeal seal in Object.FindObjectsByType<MemorySeal>(FindObjectsInactive.Include))
            {
                seal.gameObject.name = "MemorySeal (La promesa)";
                Set(seal, "requiredAbility", AbilityType.None);
                Set(seal, "requiredMemory", promise);
                Set(seal, "prompt", "Resonar con la Promesa");
                Set(seal, "rejectedHint", "Las runas piden un recuerdo: «La promesa».");
                Set(seal, "sealId", "L1_seal_promise");
                DressSeal(seal);
            }

            CreateCheckpoint(content, new Vector2(2.5f, 0f), "L1_entrada");
            CreateCheckpoint(content, new Vector2(26f, 0f), "L1_abismo");
            CreateCheckpoint(content, new Vector2(42f, 0f), "L1_sello");

            Npc(content, "NPC_BlindArchivist", "npc_blindarchivist", "BlindArchivist", new Vector2(-7f, 0f), 1,
                "Archivero Ciego", ArchivistLines, ArchivistTruthLines, false);

            // Traslación: plataforma oscura sobre el abismo y libros que flotan.
            MovingPlatform("Dark Platform (traslación)", new Vector2(31.6f, 0.75f), 2.2f, new Vector2(3.3f, 0f), 2.6f, content, tiles,
                           new Color(0.72f, 0.62f, 0.9f));
            FloatingBook(content, new Vector2(5f, 6f), 0f);
            FloatingBook(content, new Vector2(21f, 5.5f), 1.3f);
            FloatingBook(content, new Vector2(46f, 6.5f), 2.1f);

            Portal(content, new Vector2(51.5f, 0f), null, true, Gold);

            LevelDirector(systems, MusicTrack.Exploration, -10f, 53f);
            Camera camera = Camera.main;
            if (camera != null)
            {
                var follow = camera.GetComponent<CameraFollow2D>();
                if (follow != null) Set(follow, "bounds", new Rect(-0.5f, -2f, 44f, 12f));
                if (camera.GetComponent<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            }
            BuildHud(false);
            RetargetLights();
            SaveScene(scene, SceneNames.Level1);
        }

        #endregion

        #region Nivel 2 — El Scriptorium de Engranajes

        private static void BuildLevel2()
        {
            Scene scene = NewScene(SceneNames.Level2);
            Dictionary<string, Sprite> tiles = Tiles();
            var stone = new Color(0.92f, 0.82f, 0.7f);
            var dark = new Color(0.62f, 0.52f, 0.78f);

            Transform systems = GameplaySystems(PixelArtVisuals.Hex("#4A4058"), 0.55f);
            LevelDirector(systems, MusicTrack.Exploration, -9f, 147f);
            Light2D fill = PointLight("Moon Fill", systems, new Vector2(50f, 22f), Moon, 0.5f, 80f);
            fill.pointLightInnerRadius = 40f;

            var level = new GameObject("--- Level ---").transform;
            Block("Wall_Left", new Rect(-10f, -9f, 1f, 30f), level, tiles, stone);
            // v1.0: Floor_A es una losa sobre el Túnel Olvidado (y −6); el pozo de la entrada (x −6…−3) baja a él.
            Block("Floor_A_West", new Rect(-9f, -1.5f, 3f, 1.5f), level, tiles, stone);
            Block("Floor_A", new Rect(-3f, -1.5f, 23f, 1.5f), level, tiles, stone);
            Block("Tunnel_Floor", new Rect(-9f, -10f, 29f, 4f), level, tiles, stone);
            Block("Pit_Floor", new Rect(20f, -9f, 10f, 3f), level, tiles, stone);
            Block("Pit_Step", new Rect(23.5f, -3.25f, 2f, 0.5f), level, tiles, stone);
            Block("Floor_B", new Rect(30f, -9f, 37f, 9f), level, tiles, stone);
            Block("Ledge_Page", new Rect(35.5f, 3.75f, 3f, 0.5f), level, tiles, stone);
            Block("Ledge_Climb_1", new Rect(56.5f, 2.25f, 3f, 0.5f), level, tiles, stone);
            Block("Ledge_Climb_2", new Rect(60.5f, 4.75f, 3f, 0.5f), level, tiles, stone);
            Block("Upper_Floor", new Rect(67f, -9f, 44f, 17f), level, tiles, stone);
            Block("Wall_Right", new Rect(147f, -9f, 1f, 40f), level, tiles, stone);
            BuildScriptoriumLabyrinth(level, tiles, stone);

            // Plataformas oscuras móviles (traslación interpolada con PingPong).
            MovingPlatform("Dark Platform H", new Vector2(21.8f, 1f), 3f, new Vector2(4.4f, 0f), 3f, level, tiles, dark);
            MovingPlatform("Dark Platform V (rescate)", new Vector2(28.6f, -5.5f), 2f, new Vector2(0f, 6.5f), 3.5f, level, tiles, dark);
            MovingPlatform("Dark Platform V (subida)", new Vector2(65.2f, 5.25f), 2.4f, new Vector2(0f, 2.5f), 2.4f, level, tiles, dark);

            var deco = new GameObject("--- Decor ---").transform;
            Color gearTint = new Color(0.78f, 0.66f, 0.5f);
            // Rotación: engranajes gigantes engranados (el pequeño gira al doble y en sentido contrario).
            foreach ((Vector2 p, float speed) in new[] { (new Vector2(4f, 7f), 10f), (new Vector2(27f, 8f), -8f), (new Vector2(50f, 9f), 12f),
                                                         (new Vector2(78f, 15f), -10f), (new Vector2(100f, 15f), 9f) })
            {
                Gear(deco, true, p, speed, "Midground", -22, gearTint);
                Gear(deco, false, p + new Vector2(4.6f, -2.6f), -speed * 2f, "Midground", -21, gearTint * 0.9f);
                PointLight("Gear Glow", deco, p, Candle, 0.35f, 6f);
            }
            foreach (float x in new[] { -5f, 10f, 32f, 59f }) Column(deco, x, 0f, 8, tiles, stone);
            foreach (float x in new[] { 72f, 95f }) Column(deco, x, 8f, 8, tiles, stone);
            foreach (Vector2 p in new[] { new Vector2(-2f, 0f), new Vector2(18f, 0f), new Vector2(40f, 0f), new Vector2(69f, 8f), new Vector2(94f, 8f) })
                CandleProp(deco, p, tiles, stone);
            foreach (Vector2 p in new[] { new Vector2(12f, 4f), new Vector2(46f, 4.5f), new Vector2(84f, 12.5f) })
            {
                Prop("Window_Broken", deco, tiles.GetValueOrDefault("window_broken"), p, "Midground", -16, Lit, stone);
                PointLight("Moonlight", deco, p + Vector2.up * 1.5f, Moon, 0.8f, 7f).pointLightInnerRadius = 1.5f;
            }
            FloatingBook(deco, new Vector2(8f, 5f), 0f);
            FloatingBook(deco, new Vector2(30f, 4f), 0.7f);
            FloatingBook(deco, new Vector2(63f, 9f), 1.4f);
            FloatingBook(deco, new Vector2(88f, 12f), 2.2f);
            ParallaxBackground(deco, LoadSprite($"{SpritesRoot}/Environment/ClockworkScriptorium/env_clockwork_bg_far.png"), 50f, 1.5f, 260f,
                               new Color(0.85f, 0.82f, 0.9f));

            var content = new GameObject("--- Content ---").transform;
            CreateCheckpoint(content, new Vector2(2f, 0f), "L2_entrada");
            CreateCheckpoint(content, new Vector2(33f, 0f), "L2_salon");
            CreateCheckpoint(content, new Vector2(70f, 8f), "L2_galeria");
            Item(content, ItemType.EtherFlask, new Vector2(25f, -5.2f), "L2_flask_pit");
            Item(content, ItemType.LostPage, new Vector2(37f, 5.4f), "L2_page");
            Item(content, ItemType.ClockShard, new Vector2(74f, 9.3f), "L2_shard");
            Item(content, ItemType.EtherFlask, new Vector2(90f, 9.2f), "L2_flask_upper");
            Item(content, ItemType.InkAmulet, new Vector2(62f, 6.4f), "L2_amulet");      // premio de Ledge_Climb_2

            var enemies = new GameObject("--- Enemies ---").transform;
            CreateSpecter(enemies, new Vector2(14f, 2.5f));
            Health gargoyleA = CreateGargoyle(enemies, new Vector2(44f, 0.05f), 4f);
            CreateSpecter(enemies, new Vector2(52f, 3.5f));
            CreateSpecter(enemies, new Vector2(80f, 10.5f));
            Health gargoyleB = CreateGargoyle(enemies, new Vector2(86f, 8.05f), 3f);

            CreateTome(content, "Tome_III (Air Dash)", Memory("MEM_03"), gargoyleA, new Vector2(48f, 1.6f));
            CreateTome(content, "Tome_IV (Memory Resonance)", Memory("MEM_04"), gargoyleB, new Vector2(92f, 9.6f));
            Npc(content, "NPC_EchoOfHer", "npc_echoofher", "EchoOfHer", new Vector2(97f, 8f), -1, "Eco de Ella", EchoLines, EchoTruthLines, true);
            NewSeal(content, new Vector2(101f, 8f), AbilityType.MemoryResonance, null, "Resonar",
                    "Las runas no responden. Necesitas la Resonancia de la Memoria.", "L2_seal_resonance");
            Portal(content, new Vector2(144f, 8f), null, true, Crimson);

            PlayerController player = SpawnPlayer(new Vector2(0f, 0.05f));
            Camera camera = CreateCamera(NightBg, new Vector3(0f, 1.5f, -10f), true);
            FollowCamera(camera, player.transform, new Rect(-0.5f, -3f, 138f, 22f));
            BuildHud(false);
            RetargetLights();
            SaveScene(scene, SceneNames.Level2);
        }

        #endregion

        #region Nivel 3 — El Santuario del Devorador

        private static void BuildLevel3()
        {
            Scene scene = NewScene(SceneNames.Level3);
            Dictionary<string, Sprite> tiles = Tiles();
            var stone = new Color(0.78f, 0.64f, 0.82f);

            Transform systems = GameplaySystems(PixelArtVisuals.Hex("#3A2C4A"), 0.5f);
            LevelDirector(systems, MusicTrack.Exploration, -8f, 42f);

            var level = new GameObject("--- Arena ---").transform;
            Block("Wall_Left", new Rect(-9f, -9f, 1f, 30f), level, tiles, stone);
            Block("Floor", new Rect(-8f, -9f, 50f, 9f), level, tiles, stone);
            Block("Wall_Right", new Rect(42f, -9f, 1f, 30f), level, tiles, stone);
            Block("Ledge_Left", new Rect(3f, 3.25f, 4f, 0.5f), level, tiles, stone);
            Block("Ledge_Right", new Rect(31f, 3.25f, 4f, 0.5f), level, tiles, stone);
            MovingPlatform("Dark Platform (traslación)", new Vector2(11f, 6.5f), 3f, new Vector2(12f, 0f), 4.5f, level, tiles,
                           new Color(0.6f, 0.4f, 0.7f));

            var deco = new GameObject("--- Decor ---").transform;
            // Pilares colosales (columnas del tileset a doble ancho) y vitrales rotos con luz de color.
            foreach (float x in new[] { -5f, 9f, 25f, 39f }) Column(deco, x, 0f, 10, tiles, stone, 2f);
            (Vector2 pos, Color color)[] glass =
            {
                (new Vector2(3f, 6f), Crimson), (new Vector2(17f, 7f), Curse), (new Vector2(31f, 6f), Gold),
            };
            foreach ((Vector2 pos, Color color) in glass)
            {
                Prop("Stained_Glass_Broken", deco, tiles.GetValueOrDefault("window_broken"), pos, "Midground", -16, Lit,
                     Color.Lerp(stone, color, 0.35f), 2f);
                Light2D light = PointLight("Stained Glass Light", deco, pos + Vector2.up * 3f, color, 1.1f, 7f);
                light.pointLightInnerRadius = 2f;
                light.gameObject.AddComponent<LightFlicker2D>();
            }
            CandleProp(deco, new Vector2(-6.5f, 0f), tiles, stone);
            CandleProp(deco, new Vector2(40.5f, 0f), tiles, stone);
            var embers = new GameObject("Embers");
            embers.transform.SetParent(deco, false);
            embers.transform.position = new Vector3(17f, 5f, 0f);
            embers.AddComponent<SpriteSparkleEmitter>().Configure(new Color(0.8f, 0.2f, 0.25f, 0.8f), 5f, new Vector2(46f, 10f), new Vector2(0.2f, 0.4f), 2.5f);
            ParallaxBackground(deco, LoadSprite($"{SpritesRoot}/Environment/Sanctum/env_sanctum_bg_far.png"), 17f, 5.2f, 120f,
                               new Color(0.85f, 0.8f, 0.9f), 0.95f);

            var content = new GameObject("--- Content ---").transform;
            CreateCheckpoint(content, new Vector2(-3f, 0f), "L3_umbral");
            Item(content, ItemType.EtherFlask, new Vector2(5f, 4.6f), "L3_flask_a");
            Item(content, ItemType.EtherFlask, new Vector2(33f, 4.6f), "L3_flask_b");
            MemoryDevourerBoss(content, new Vector2(30f, 0.05f));
            EndingShrineAt(content, new Vector2(0.5f, 0f));
            Transform sanctumRooms = RoomsRoot(content);
            MapRoom(sanctumRooms, "L3_umbral", "Umbral del Santuario", new Rect(-8f, 0f, 12f, 14f));
            MapRoom(sanctumRooms, "L3_nave", "Nave del Devorador", new Rect(4f, 0f, 38f, 14f));

            PlayerController player = SpawnPlayer(new Vector2(-6f, 0.05f));
            Camera camera = CreateCamera(PixelArtVisuals.Hex("#0A0610"), new Vector3(1f, 5.2f, -10f), true);
            FollowCamera(camera, player.transform, new Rect(1f, 5.2f, 31f, 0f));
            BuildHud(true);
            RetargetLights();
            SaveScene(scene, SceneNames.Level3);
        }

        /// <summary>
        /// Jefe: raíz con Rigidbody2D + Health + MemoryDevourer; hijo "Scaler" con GeometricTransform2D (escala
        /// interpolada en la Fase 2) que contiene colisionador, hurtbox, sprite y aura: todo crece con S(s, s).
        /// </summary>
        private static void MemoryDevourerBoss(Transform parent, Vector2 position)
        {
            var go = new GameObject("Boss_MemoryDevourer") { layer = EnemyLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var health = go.AddComponent<Health>();
            Set(health, "maxHealth", 380);
            Set(health, "team", Team.Enemy);
            Set(health, "invulnerabilityOnHit", 0.08f);

            var scaler = new GameObject("Scaler") { layer = EnemyLayer };
            scaler.transform.SetParent(go.transform, false);
            var transform2D = scaler.AddComponent<GeometricTransform2D>();
            transform2D.Scaling.mode = ScalingMode.None;
            transform2D.Scaling.curve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.6f, 1.08f), new Keyframe(1f, 1f, 0f, 0f));
            var box = scaler.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.4f, 4.6f);
            box.offset = new Vector2(0f, 2.3f);
            box.sharedMaterial = new PhysicsMaterial2D("BossNoFriction") { friction = 0f };
            Hurtbox(go, scaler.transform, new Vector2(2.2f, 4.4f), new Vector2(0f, 2.3f), 16);

            Transform visual = Visual(scaler);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame("bos_memorydevourer", "idle"),
                Controller("bos_memorydevourer", "MemoryDevourer"), Vector2.zero, "Gameplay", 6, Lit);
            Light2D aura = PointLight("Aura", scaler.transform, position + Vector2.up * 2.6f, Curse, 1f, 6f);
            aura.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            aura.pointLightInnerRadius = 1f;

            var flash = go.AddComponent<HitFlash>();
            var boss = go.AddComponent<MemoryDevourer>();
            Set(boss, "animator", sprite.GetComponent<Animator>());
            Set(boss, "visualRoot", visual);
            Set(boss, "scaler", transform2D);
            Set(boss, "aura", aura);
            Set(boss, "hitFlash", flash);
            Set(boss, "projectilePrefab", AssetDatabase.LoadAssetAtPath<InkProjectile>($"{PrefabsRoot}/InkBolt.prefab"));
            Set(boss, "groundMask", GroundMask);
            Set(boss, "playerMask", PlayerMask);
            Set(boss, "arenaTriggerX", 4f);
            Set(boss, "phaseTwoScale", 2f);
        }

        #endregion

        /// <summary>Las luces nuevas iluminan todas las sorting layers (las capas se crearon después de algunas).</summary>
        private static void RetargetLights()
        {
            int[] layers = SortingLayer.layers.Select(l => l.id).ToArray();
            foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include))
                light.targetSortingLayers = layers;
        }
    }
}

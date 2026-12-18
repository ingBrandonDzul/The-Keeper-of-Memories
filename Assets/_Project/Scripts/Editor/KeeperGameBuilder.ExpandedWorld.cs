using System;
using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Player;
using KeeperOfMemories.Quests;
using KeeperOfMemories.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Tools > Keeper of Memories > Build Expanded World (GDD §3, v0.9).
    ///
    /// Monta el mundo ampliado sin tocar los niveles que ya funcionan:
    ///  1. Importa el arte nuevo (Tools/generate_tileset_blender.py --only village,forest,stalker y
    ///     generate_characters_blender.py --only villagers) y crea sus clips y controladores.
    ///  2. Crea los datos del RPG ligero en Resources (amuletos, armas, misiones).
    ///  3. Construye Village_Oakhaven (Hub, Nivel 0) y Forest_WhisperingWoods (Nivel I), con NPCs, cofres,
    ///     Root Stalkers, objetos de misión y portales enlazados con puntos de aparición.
    ///  4. Enlaza Castle_Demo con el bosque (portal de vuelta), hace que la Intro lleve a la Aldea y registra
    ///     las escenas en Build Settings en el orden del juego.
    /// Batch: Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod
    ///        KeeperOfMemories.EditorTools.KeeperGameBuilder.BatchBuildExpandedWorld
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string VillageArt = SpritesRoot + "/Environment/Village";
        private const string ForestArt = SpritesRoot + "/Environment/Forest";
        private const string StalkerAsset = "enm_rootstalker";
        private const string StalkerTarget = "root_stalker";

        private static readonly Color VillageLantern = PixelArtVisuals.Hex("#FFB86A");
        private static readonly Color ForestMoon = PixelArtVisuals.Hex("#9FB8FF");
        private static readonly Color TreeGold = PixelArtVisuals.Hex("#F2C46A");
        private static readonly Color Spore = PixelArtVisuals.Hex("#6FD8C8");

        #region Entradas

        [MenuItem("Tools/Keeper of Memories/Build Expanded World", priority = 2)]
        public static void BuildExpandedWorldMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildExpandedWorld();
            EditorSceneManager.OpenScene(ScenePath(SceneNames.Hub), OpenSceneMode.Single);
            EditorUtility.DisplayDialog("The Keeper of Memories",
                "Mundo ampliado montado: Aldea de Oakhaven y Bosque de los Susurros.\n" +
                "Orden: MainMenu → IntroStory → Aldea → Bosque → Castillo → Scriptorium → Santuario → Epílogo → Créditos.",
                "OK");
        }

        /// <summary>Para batch mode: sale con código 1 si algo falla.</summary>
        public static void BatchBuildExpandedWorld()
        {
            try
            {
                BuildExpandedWorld();
                Debug.Log("[KeeperGameBuilder] OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Monta solo lo nuevo; Build Full Game Setup llama a las mismas piezas dentro de BuildAll.</summary>
        public static void BuildExpandedWorld()
        {
            Log("Mundo ampliado 1/4: arte, clips y controladores");
            PixelArtVisuals.EnsureSortingLayers();
            ImportExpandedArt();
            ImportMetroidvaniaArt();
            BuildExpandedControllers();

            Log("Mundo ampliado 2/4: datos RPG");
            BuildRpgData();

            Log("Mundo ampliado 3/4: escenas");
            BuildVillage();
            BuildForest();
            LinkCastleToForest();
            // v1.0 Metroidvania: laberinto del castillo, Scriptorium con su jefe, Santuario con el Altar de la
            // Promesa, epílogo con dos finales y menú con CONTINUAR.
            ExpandCastleLabyrinth();
            BuildLevel2();
            BuildLevel3();
            BuildOpenWorld(); // OpenWorld · Fase 1: cámara, zonas de cámara y parallax de 4 capas
            BuildEpilogue();
            BuildMainMenu();
            PointIntroToHub();

            Log("Mundo ampliado 4/4: Build Settings");
            RegisterScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SyncSolution();
            Log("Mundo ampliado listo.");
        }

        #endregion

        #region Arte

        private static void ImportExpandedArt()
        {
            PixelArtVisuals.ImportTileAtlas($"{VillageArt}/env_village_tileset.png", "env_village_");
            PixelArtVisuals.ImportTileAtlas($"{ForestArt}/env_forest_tileset.png", "env_forest_");
            foreach (string single in new[]
                     {
                         $"{VillageArt}/env_village_bg_far.png", $"{VillageArt}/env_village_castle_far.png",
                         $"{ForestArt}/env_forest_bg_far.png", $"{ForestArt}/env_forest_whispering_tree.png",
                     })
                PixelArtVisuals.ImportWorldSprite(single);
            int sheets = PixelArtVisuals.ImportSheetsAndClips($"{SpritesRoot}/Enemies/WhisperingWoods");
            sheets += PixelArtVisuals.ImportSheetsAndClips($"{SpritesRoot}/Characters/NPC");
            Log($"Hojas del mundo ampliado importadas: {sheets}");
        }

        private static void BuildExpandedControllers()
        {
            StateController(StalkerAsset, "RootStalker", "buried", "emerge", "walk", "windup", "lunge", "burrow");
            foreach ((string asset, string name) in VillagerControllers)
                StateController(asset, name, "idle", "talk");
            AssetDatabase.SaveAssets();
        }

        private static readonly (string asset, string name)[] VillagerControllers =
        {
            ("npc_blacksmith", "Blacksmith"), ("npc_herbalist", "Herbalist"), ("npc_villager", "Villager"), ("npc_elder", "Elder"),
        };

        /// <summary>Tiles de un set (se cargan después de abrir la escena), con las mismas claves que el castillo.</summary>
        private static Dictionary<string, Sprite> SetTiles(string folder, string asset)
        {
            var result = new Dictionary<string, Sprite>();
            foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath($"{folder}/{asset}_tileset.png").OfType<Sprite>())
                result[s.name.Replace(asset + "_", "")] = s;
            if (result.Count == 0) Debug.LogWarning($"[KeeperGameBuilder] Falta {asset}_tileset: ejecuta Tools/generate_tileset_blender.py.");
            return result;
        }

        private static Dictionary<string, Sprite> WithTop(Dictionary<string, Sprite> tiles, string topKey)
        {
            var copy = new Dictionary<string, Sprite>(tiles);
            if (tiles.TryGetValue(topKey, out Sprite top)) copy["floor_top_a"] = top;
            return copy;
        }

        #endregion

        #region Piezas comunes

        private static GameObject SetProp(Transform parent, Dictionary<string, Sprite> tiles, string key, Vector2 bottomCenter,
                                          int order, Color? tint = null, string layer = "Midground", float scale = 1f)
        {
            if (!tiles.TryGetValue(key, out Sprite sprite))
            {
                Debug.LogWarning($"[KeeperGameBuilder] Falta el sprite '{key}' del set.");
                return null;
            }
            return Prop(key, parent, sprite, bottomCenter, layer, order, Lit, tint, scale);
        }

        private static void Lantern(Transform parent, Dictionary<string, Sprite> tiles, float x, float groundY)
        {
            SetProp(parent, tiles, "lantern", new Vector2(x, groundY), -8);
            Light2D light = PointLight("Lantern Light", parent, new Vector2(x + 0.28f, groundY + 1.95f), VillageLantern, 1.1f, 4.5f);
            light.gameObject.AddComponent<LightFlicker2D>();
        }

        /// <summary>Muro invisible de suelo (pasarela del puente: el sprite ya dibuja el tablero).</summary>
        private static GameObject SolidCollider(string name, Rect rect, Transform parent)
        {
            var go = new GameObject(name) { layer = GroundLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            go.AddComponent<BoxCollider2D>().size = rect.size;
            return go;
        }

        private static void SpawnAt(Transform parent, string id, Vector2 position, int facing)
        {
            var go = new GameObject($"Spawn_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var spawn = go.AddComponent<SpawnPoint>();
            Set(spawn, "spawnId", id);
            Set(spawn, "facing", facing);
        }

        private static LevelExit LinkedPortal(Transform parent, string name, Vector2 position, string target, string spawnId, Color color,
                                              string label)
        {
            LevelExit exit = Portal(parent, position, target, true, color);
            exit.gameObject.name = name;
            Set(exit, "targetSpawnId", spawnId);
            WorldLabel(exit.transform, label, new Vector2(0f, 4.4f), color).name = "Destination";
            return exit;
        }

        private static GameObject VillageNpc(Transform parent, string name, string asset, string controller, Vector2 position, int facing,
                                             NpcRole role, string speaker, Color nameColor, string[] greeting, string[] afterQuest,
                                             QuestSO quest, string prompt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.4f, 2.4f);
            trigger.offset = new Vector2(0f, 1.2f);
            Transform visual = Visual(go);
            visual.localScale = new Vector3(facing, 1f, 1f);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame(asset, "idle"), Controller(asset, controller),
                Vector2.zero, "Gameplay", 3, Lit);
            PointLight("Warm Light", go.transform, position + new Vector2(0.4f * facing, 1.5f), Candle, 0.55f, 2.6f);

            GameObject indicator = WorldLabel(go.transform, $"▸ E  {prompt}", new Vector2(0f, 2.9f), Gold);
            indicator.SetActive(false);
            GameObject marker = WorldLabel(go.transform, string.Empty, new Vector2(0f, 2.4f), Gold);
            marker.name = "Quest Marker";
            var markerText = marker.GetComponent<TMPro.TextMeshPro>();
            markerText.fontSize = 6.25f;

            var npc = go.AddComponent<NPCInteractable>();
            Set(npc, "role", role);
            Set(npc, "speakerName", speaker);
            Set(npc, "nameColor", nameColor);
            Set(npc, "greetingLines", greeting);
            Set(npc, "afterQuestLines", afterQuest ?? Array.Empty<string>());
            Set(npc, "quest", quest);
            Set(npc, "prompt", prompt);
            Set(npc, "promptIndicator", indicator);
            Set(npc, "questMarker", markerText);
            Set(npc, "animator", sprite.GetComponent<Animator>());
            return go;
        }

        private static EquipmentChest Chest(Transform parent, Dictionary<string, Sprite> villageTiles, string id, Vector2 position,
                                            ChestContent content, CharmSO charm = null, WeaponSO weapon = null, int amount = 0,
                                            string materialId = null)
        {
            var go = new GameObject($"Chest_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.2f, 1.2f);
            trigger.offset = new Vector2(0f, 0.5f);

            GameObject closed = Prop("Closed", go.transform, villageTiles.GetValueOrDefault("chest_closed"), position, "Gameplay", 2, Lit);
            GameObject open = Prop("Open", go.transform, villageTiles.GetValueOrDefault("chest_open"), position, "Gameplay", 2, Lit);
            open.SetActive(false);
            Color glowColor = content == ChestContent.Weapon ? Curse : content == ChestContent.Charm ? Gold : Teal;
            Light2D glow = PointLight("Chest Glow", go.transform, position + Vector2.up * 0.6f, glowColor, 0.9f, 2.2f);
            var sparkle = go.AddComponent<SpriteSparkleEmitter>();
            sparkle.Configure(glowColor, 2f, new Vector2(0.8f, 0.4f), new Vector2(0f, 0.6f));
            GameObject indicator = WorldLabel(go.transform, "▸ E  Abrir", new Vector2(0f, 1.6f), Gold);
            indicator.SetActive(false);

            var chest = go.AddComponent<EquipmentChest>();
            Set(chest, "chestId", id);
            Set(chest, "content", content);
            Set(chest, "charm", charm);
            Set(chest, "weapon", weapon);
            Set(chest, "amount", amount);
            Set(chest, "materialId", materialId ?? string.Empty);
            Set(chest, "closedVisual", closed);
            Set(chest, "openVisual", open);
            Set(chest, "promptIndicator", indicator);
            Set(chest, "glow", glow);
            return chest;
        }

        private static void QuestPickup(Transform parent, Dictionary<string, Sprite> forestTiles, string spriteKey, string materialId,
                                        string displayName, string id, Vector2 position, Color glow)
        {
            var go = new GameObject($"Quest_{materialId}_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.6f;
            var pickup = go.AddComponent<QuestItemPickup>();
            Set(pickup, "itemId", id);
            Set(pickup, "materialId", materialId);
            Set(pickup, "displayName", displayName);
            Set(pickup, "amount", 1);
            Set(pickup, "burstColor", glow);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            Renderer(visual, forestTiles.GetValueOrDefault(spriteKey), "Gameplay", 8, Unlit);
            var float2D = visual.AddComponent<GeometricTransform2D>();
            float2D.Translation.mode = TranslationMode.Sine;
            float2D.Translation.amplitude = new Vector2(0f, 0.12f);
            float2D.Translation.frequency = 0.5f;
            PointLight("Pickup Glow", go.transform, position, glow, 0.7f, 1.6f);
            go.AddComponent<SpriteSparkleEmitter>().Configure(glow, 2.5f, new Vector2(0.6f, 0.5f), new Vector2(0f, 0.3f));
        }

        private static Health CreateRootStalker(Transform parent, Vector2 position)
        {
            var go = new GameObject("Enemy_RootStalker") { layer = EnemyLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.1f, 1.9f);
            box.offset = new Vector2(0f, 0.95f);
            box.sharedMaterial = new PhysicsMaterial2D("RootStalkerNoFriction") { friction = 0f };
            Health health = EnemyHealth(go, 45);
            Transform visual = Visual(go);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame(StalkerAsset, "buried"),
                Controller(StalkerAsset, "RootStalker"), Vector2.zero, "Gameplay", 5, Lit);
            Hurtbox(go, go.transform, new Vector2(1f, 1.7f), new Vector2(0f, 0.95f), 14);
            GameObject hurtbox = go.transform.Find("Hurtbox").gameObject;

            var stalker = go.AddComponent<RootStalker>();
            Set(stalker, "animator", sprite.GetComponent<Animator>());
            Set(stalker, "visualRoot", visual);
            Set(stalker, "hurtbox", hurtbox);
            Set(stalker, "groundMask", GroundMask);
            go.AddComponent<QuestTarget>().EditorSetId(StalkerTarget);
            go.AddComponent<HitFlash>();
            PointLight("Eye Glow", go.transform, position + new Vector2(0.35f, 1.5f), PixelArtVisuals.Hex("#C59BFF"), 0.45f, 1.2f)
                .transform.localPosition = new Vector3(0.35f, 1.5f, 0f);
            return health;
        }

        private static void ParallaxProp(Transform parent, Sprite sprite, Vector2 bottomCenter, float factor, Color tint, int order)
        {
            if (sprite == null) return;
            var go = new GameObject($"Background_Prop (parallax {factor})");
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenter;
            Renderer(go, sprite, "Background", order, Unlit, tint);
            var parallax = go.AddComponent<ParallaxLayer>();
            Set(parallax, "factor", new Vector2(factor, 1f));
        }

        #endregion

        #region Nivel 0 — La Aldea de Oakhaven (Hub)

        private static void BuildVillage()
        {
            Scene scene = NewScene(SceneNames.Hub);
            Dictionary<string, Sprite> tiles = SetTiles(VillageArt, "env_village");
            Dictionary<string, Sprite> cobble = WithTop(tiles, "floor_top_b");
            Color earth = Color.white;

            Transform systems = GameplaySystems(PixelArtVisuals.Hex("#6A5A7A"), 0.62f);
            LevelDirector(systems, MusicTrack.Intro, -12f, 72f);
            Light2D dusk = PointLight("Dusk Fill", systems, new Vector2(30f, 18f), PixelArtVisuals.Hex("#FFB070"), 0.35f, 70f);
            dusk.pointLightInnerRadius = 30f;

            // ---------------------------------------------------------------- terreno
            var level = new GameObject("--- Level ---").transform;
            Block("Wall_Left", new Rect(-13f, -9f, 1f, 30f), level, tiles, earth);
            Block("Ground_West", new Rect(-12f, -9f, 12f, 9f), level, tiles, earth);
            Block("Ground_Square (adoquín)", new Rect(0f, -9f, 55f, 9f), level, cobble, earth);
            Block("Creek_Bed", new Rect(55f, -5f, 6f, 2.5f), level, tiles, new Color(0.55f, 0.65f, 0.85f));
            SolidCollider("Bridge_Deck", new Rect(55f, -0.5f, 6f, 0.5f), level);
            Block("Ground_East", new Rect(61f, -9f, 11f, 9f), level, tiles, earth);
            Block("Wall_Right", new Rect(72f, -9f, 1f, 30f), level, tiles, earth);
            // Pasarelas sobre los tejados: la alta solo se alcanza con el Doble Salto (vuelta desde el castillo).
            Block("Walkway_Low", new Rect(24f, 2.75f, 3f, 0.5f), level, tiles, earth);
            Block("Walkway_High (doble salto)", new Rect(28.5f, 8.25f, 3f, 0.5f), level, tiles, earth);

            // ---------------------------------------------------------------- decorado
            var deco = new GameObject("--- Decor ---").transform;
            ParallaxBackground(deco, LoadSprite($"{VillageArt}/env_village_bg_far.png"), 30f, 2.5f, 160f, Color.white);
            ParallaxProp(deco, LoadSprite($"{VillageArt}/env_village_castle_far.png"), new Vector2(66f, -1.5f), 0.92f,
                         new Color(0.85f, 0.82f, 0.95f), 2);
            SetProp(deco, tiles, "cabin_ruined", new Vector2(-6f, 0f), -14);
            SetProp(deco, tiles, "signpost", new Vector2(2.5f, 0f), -6);
            SetProp(deco, tiles, "well", new Vector2(8f, 0f), -6);
            SetProp(deco, tiles, "cabin_large", new Vector2(17f, 0f), -14);
            SetProp(deco, tiles, "anvil", new Vector2(20.8f, 0f), -5);
            SetProp(deco, tiles, "cabin_small", new Vector2(31f, 0f), -14);
            SetProp(deco, tiles, "herb_stall", new Vector2(35.2f, 0f), -6);
            SetProp(deco, tiles, "cabin_small", new Vector2(46f, 0f), -14, new Color(0.9f, 0.85f, 0.95f));
            foreach (float x in new[] { 49.5f, 51.5f, 53.5f }) SetProp(deco, tiles, "fence", new Vector2(x, 0f), -5);
            SetProp(deco, tiles, "bridge", new Vector2(58f, -1.69f), -4);
            SetProp(deco, tiles, "fence", new Vector2(63f, 0f), -5);
            SetProp(deco, tiles, "signpost", new Vector2(66f, 0f), -6);
            foreach (float x in new[] { -1.5f, 11.5f, 25.5f, 40f, 53.8f, 69f }) Lantern(deco, tiles, x, 0f);
            Light2D forge = PointLight("Forge Glow", deco, new Vector2(18.5f, 1.2f), PixelArtVisuals.Hex("#FF7A3A"), 1.4f, 5f);
            forge.gameObject.AddComponent<LightFlicker2D>();
            WorldLabel(deco, "Oakhaven", new Vector2(2.5f, 2.6f), Parchment).name = "Sign_Village";
            WorldLabel(deco, "Bosque de los Susurros ▸", new Vector2(66f, 2.6f), Parchment).name = "Sign_Forest";

            // ---------------------------------------------------------------- habitantes, cofres y portales
            var content = new GameObject("--- Content ---").transform;
            SpawnAt(content, "start", new Vector2(-6f, 0.05f), 1);
            SpawnAt(content, "from_forest", new Vector2(64.5f, 0.05f), -1);
            CreateCheckpoint(content, new Vector2(-1.5f, 0f), "HUB_cabana");

            VillageNpc(content, "NPC_Blacksmith", "npc_blacksmith", "Blacksmith", new Vector2(22f, 0f), -1, NpcRole.Blacksmith,
                "Bram, el Herrero", PixelArtVisuals.Hex("#E8A050"),
                new[]
                {
                    "Bram, herrero de Oakhaven. O de lo que queda de ella.",
                    "Tráeme monedas y Hierro Estelar y templaré tu arma hasta que corte recuerdos.",
                },
                new[] { "La fragua vuelve a cantar gracias a ti. ¿Qué forjamos hoy?" },
                QuestAsset("quest_star_iron"), "Herrería");
            VillageNpc(content, "NPC_Herbalist", "npc_herbalist", "Herbalist", new Vector2(37f, 0f), -1, NpcRole.Herbalist,
                "Ilse, la Herbolaria", PixelArtVisuals.Hex("#8FE3D0"),
                new[]
                {
                    "Pasa, pasa. Huele a hierbabuena y a lluvia, ¿verdad?",
                    "Puedo agrandar tu bolsa de pociones y hacer que curen más. Todo tiene un precio, claro.",
                },
                new[] { "Las Flores de Luna ya están macerando. Tus pociones nunca fueron tan fuertes." },
                QuestAsset("quest_moon_flowers"), "Herbolaria");
            VillageNpc(content, "NPC_Villager_Marta", "npc_villager", "Villager", new Vector2(44f, 0f), 1, NpcRole.Villager,
                "Marta, la Aldeana", PixelArtVisuals.Hex("#E8C468"),
                new[] { "La aldea se quedó en silencio cuando el castillo se tragó la luz." },
                new[] { "Cada noche miro el retrato de mi hija. Gracias por devolvérmelo, Guardián." },
                QuestAsset("quest_villager_locket"), "Hablar");
            VillageNpc(content, "NPC_Elder_Tobias", "npc_elder", "Elder", new Vector2(62.5f, 0f), -1, NpcRole.Villager,
                "Tobías, el Anciano", PixelArtVisuals.Hex("#C9D2E3"),
                new[]
                {
                    "El camino del bosque lleva al castillo. Nadie que lo cruzó volvió igual.",
                    "Bajo el Árbol de los Susurros os vi una vez, a ella y a ti. Lo recuerdo aunque tú no.",
                },
                new[] { "El bosque vuelve a respirar. Ve con cuidado, muchacho." },
                QuestAsset("quest_restless_roots"), "Hablar");

            Chest(content, tiles, "HUB_chest_ribbon", new Vector2(6f, 0f), ChestContent.Charm, charm: CharmAsset("charm_red_ribbon"));
            Chest(content, tiles, "HUB_chest_coins", new Vector2(25.5f, 3.25f), ChestContent.Coins, amount: 60);
            Chest(content, tiles, "HUB_chest_quill", new Vector2(30f, 8.75f), ChestContent.Charm, charm: CharmAsset("charm_scribe_quill"));

            LinkedPortal(content, "Portal_ToForest", new Vector2(70f, 0f), SceneNames.Forest, "from_village", ForestMoon, "Bosque ▸");
            Transform villageRooms = RoomsRoot(content);
            MapRoom(villageRooms, "HUB_plaza", "Plaza de Oakhaven", new Rect(-12f, -2f, 28f, 16f));
            MapRoom(villageRooms, "HUB_mercado", "Calle del Mercado", new Rect(16f, -2f, 28f, 16f));
            MapRoom(villageRooms, "HUB_molino", "Camino del Molino", new Rect(44f, -2f, 28f, 16f));

            PlayerController player = SpawnPlayer(new Vector2(-6f, 0.05f));
            Camera camera = CreateCamera(PixelArtVisuals.Hex("#2B2645"), new Vector3(-6f, 2.5f, -10f), true);
            FollowCamera(camera, player.transform, new Rect(-12.5f, -2.5f, 84.5f, 15f));
            BuildHud(false);
            RetargetLights();
            SaveScene(scene, SceneNames.Hub);
        }

        #endregion

        #region Nivel I — El Bosque de los Susurros

        private static void BuildForest()
        {
            Scene scene = NewScene(SceneNames.Forest);
            Dictionary<string, Sprite> tiles = SetTiles(ForestArt, "env_forest");
            Dictionary<string, Sprite> mossy = WithTop(tiles, "floor_top_b");
            Dictionary<string, Sprite> village = SetTiles(VillageArt, "env_village");
            Color soil = Color.white;

            Transform systems = GameplaySystems(PixelArtVisuals.Hex("#3A4A6A"), 0.5f);
            LevelController forestDirector = LevelDirector(systems, MusicTrack.Exploration, -12f, 168f);
            Set(forestDirector, "fallKillY", -24f);
            Light2D moonFill = PointLight("Moon Fill", systems, new Vector2(60f, 24f), ForestMoon, 0.45f, 90f);
            moonFill.pointLightInnerRadius = 40f;

            // ---------------------------------------------------------------- terreno
            var level = new GameObject("--- Level ---").transform;
            Block("Wall_Left", new Rect(-13f, -18f, 1f, 43f), level, tiles, soil);
            // v1.0: el suelo es una corteza de 4 u sobre las Cavernas de las Raíces (y −14). El hueco del
            // Hollow_A es ahora el Pozo de las Raíces (x 22–28) y otro hueco (x 44–48) cae a la Bolsa de la Reja.
            Block("Floor_A", new Rect(-12f, -4f, 34f, 4f), level, tiles, soil);
            Block("Floor_B (Árbol)", new Rect(28f, -4f, 16f, 4f), level, tiles, soil);
            Block("Floor_B2 (Árbol)", new Rect(48f, -4f, 20f, 4f), level, tiles, soil);
            Block("Floor_C (loma)", new Rect(68f, -9f, 22f, 10.5f), level, mossy, soil);
            Block("Floor_D", new Rect(90f, -9f, 22f, 9f), level, tiles, soil);
            Block("Hollow_B", new Rect(112f, -5f, 4f, 2.5f), level, mossy, soil);
            Block("Floor_E", new Rect(116f, -9f, 52f, 9f), level, tiles, soil);
            Block("Wall_Right", new Rect(168f, -9f, 1f, 34f), level, tiles, soil);

            Block("Root_Ledge_1", new Rect(12f, 2.75f, 3f, 0.5f), level, tiles, soil);
            Block("Root_Ledge_2", new Rect(45f, 2.75f, 3f, 0.5f), level, tiles, soil);
            Block("Root_Ledge_3", new Rect(84f, 4.25f, 3f, 0.5f), level, tiles, soil);
            Block("Root_Ledge_4", new Rect(100f, 2.75f, 3f, 0.5f), level, tiles, soil);
            // Árbol de los Susurros: la rama baja se alcanza de un salto; la copa pide el Doble Salto (5,5 u).
            Block("Tree_Branch_Low", new Rect(53.5f, 2.75f, 3f, 0.5f), level, tiles, soil);
            Block("Tree_Crown (doble salto)", new Rect(57f, 8.25f, 6f, 0.5f), level, tiles, soil);
            Block("Tree_Crown_Top", new Rect(61.5f, 11.5f, 3f, 0.5f), level, tiles, soil);
            BuildForestLabyrinth(level, tiles, mossy, village);

            // ---------------------------------------------------------------- decorado
            var deco = new GameObject("--- Decor ---").transform;
            ParallaxBackground(deco, LoadSprite($"{ForestArt}/env_forest_bg_far.png"), 60f, 3f, 220f, Color.white);
            foreach ((float x, float y) in new[] { (-4f, 0f), (8f, 0f), (19f, 0f), (33f, 0f), (42f, 0f), (74f, 1.5f), (88f, 1.5f),
                                                   (96f, 0f), (108f, 0f), (121f, 0f) })
                SetProp(deco, tiles, "trunk_ancient", new Vector2(x, y), -16, new Color(0.85f, 0.85f, 0.95f));
            foreach ((float x, float y) in new[] { (-4f, 6.2f), (8f, 6.4f), (19f, 6.1f), (33f, 6.3f), (42f, 6.2f), (74f, 7.6f),
                                                   (88f, 7.7f), (96f, 6.2f), (108f, 6.3f), (121f, 6.1f) })
                SetProp(deco, tiles, "foliage_dark", new Vector2(x, y), -15);
            foreach ((float x, float y) in new[] { (3f, 0f), (16f, 0f), (37f, 0f), (70f, 1.5f), (80f, 1.5f), (104.5f, 0f), (126f, 0f) })
                SetProp(deco, tiles, "bush", new Vector2(x, y), -3);
            foreach ((float x, float y) in new[] { (6f, 0f), (30f, 0f), (50f, 0f), (78f, 1.5f), (92f, 0f), (118f, 0f) })
            {
                SetProp(deco, tiles, "mushrooms", new Vector2(x, y), -4);
                PointLight("Spore Glow", deco, new Vector2(x, y + 0.5f), Spore, 0.7f, 2.2f);
            }
            foreach (float x in new[] { 94.5f, 96.8f, 98.6f }) SetProp(deco, tiles, "gravestone", new Vector2(x, 0f), -5);
            SetProp(deco, tiles, "root_arch", new Vector2(106f, 0f), -12);

            // El Árbol de los Susurros (hojas doradas y rojizas): la luz cálida es la de la memoria.
            Prop("Whispering_Tree", deco, LoadSprite($"{ForestArt}/env_forest_whispering_tree.png"), new Vector2(60f, 0f),
                 "Midground", -18, Lit);
            Light2D treeGlow = PointLight("Tree Glow", deco, new Vector2(60f, 10.5f), TreeGold, 1.3f, 9f);
            treeGlow.pointLightInnerRadius = 3f;
            PointLight("Ribbon Glow", deco, new Vector2(59.45f, 11f), Crimson, 0.8f, 2.4f);
            foreach (Vector2 p in new[] { new Vector2(24f, 4.5f), new Vector2(66f, 6f), new Vector2(113.5f, 4f) })
                FloatingBook(deco, p, p.x * 0.1f);

            // ---------------------------------------------------------------- contenido
            var content = new GameObject("--- Content ---").transform;
            SpawnAt(content, "from_village", new Vector2(-6.5f, 0.05f), 1);
            SpawnAt(content, "from_castle", new Vector2(163f, 0.05f), -1);
            CreateCheckpoint(content, new Vector2(1f, 0f), "FOR_entrada");
            CreateCheckpoint(content, new Vector2(50.5f, 0f), "FOR_arbol");
            CreateCheckpoint(content, new Vector2(91.5f, 0f), "FOR_tumbas");

            Color starGlow = PixelArtVisuals.Hex("#9FB8FF");
            Color moonGlow = PixelArtVisuals.Hex("#CFE0FF");
            string ironName = MaterialBag.DisplayName(MaterialBag.StarIron);
            string flowerName = MaterialBag.DisplayName(MaterialBag.MoonFlower);
            foreach ((string id, Vector2 p) in new[] { ("1", new Vector2(9f, 0.8f)), ("2", new Vector2(13.5f, 4.1f)), ("3", new Vector2(40f, 0.8f)),
                                                       ("4", new Vector2(72f, 2.3f)), ("5", new Vector2(85.5f, 5.6f)), ("6", new Vector2(120f, 0.8f)) })
                QuestPickup(content, tiles, "item_stariron", MaterialBag.StarIron, ironName, $"FOR_stariron_{id}", p, starGlow);
            foreach ((string id, Vector2 p) in new[] { ("1", new Vector2(18f, 0.8f)), ("2", new Vector2(23f, -6.2f)), ("3", new Vector2(48.5f, 0.8f)),
                                                       ("4", new Vector2(82f, 2.3f)), ("5", new Vector2(101.5f, 4.1f)), ("6", new Vector2(114f, -1.7f)) })
                QuestPickup(content, tiles, "item_moonflower", MaterialBag.MoonFlower, flowerName, $"FOR_moonflower_{id}", p, moonGlow);
            QuestPickup(content, tiles, "item_locket", MaterialBag.VillagerLocket, MaterialBag.DisplayName(MaterialBag.VillagerLocket),
                        "FOR_locket", new Vector2(97.7f, 0.9f), Gold);

            Chest(content, village, "FOR_chest_thorns", new Vector2(46.5f, 3.25f), ChestContent.Charm, charm: CharmAsset("charm_thorn_echo"));
            Chest(content, village, "FOR_chest_scythe", new Vector2(106f, 0f), ChestContent.Weapon, weapon: WeaponAsset("ash_scythe"));
            Chest(content, village, "FOR_chest_slot", new Vector2(58.5f, 8.75f), ChestContent.CharmSlot, amount: 1);
            Chest(content, village, "FOR_chest_ironheart", new Vector2(63f, 12f), ChestContent.Charm, charm: CharmAsset("charm_iron_heart"));
            Chest(content, village, "FOR_chest_oath", new Vector2(128f, 0f), ChestContent.Charm, charm: CharmAsset("charm_oath_seal"));
            Chest(content, village, "FOR_chest_iron", new Vector2(86f, 4.75f), ChestContent.Material, amount: 1, materialId: MaterialBag.StarIron);

            var enemies = new GameObject("--- Enemies ---").transform;
            foreach (Vector2 p in new[] { new Vector2(14f, 0.05f), new Vector2(34f, 0.05f), new Vector2(38f, 0.05f), new Vector2(77f, 1.55f),
                                          new Vector2(93f, 0.05f), new Vector2(103f, 0.05f), new Vector2(119f, 0.05f) })
                CreateRootStalker(enemies, p);
            CreateSpecter(enemies, new Vector2(66f, 4f));

            LinkedPortal(content, "Portal_ToVillage", new Vector2(-9.5f, 0f), SceneNames.Hub, "from_forest", Gold, "◂ Oakhaven");
            LinkedPortal(content, "Portal_ToCastle", new Vector2(165.8f, 0f), SceneNames.Level1, "from_forest", Crimson, "Castillo ▸");

            PlayerController player = SpawnPlayer(new Vector2(-6.5f, 0.05f));
            Camera camera = CreateCamera(PixelArtVisuals.Hex("#141A2A"), new Vector3(-6f, 3f, -10f), true);
            FollowCamera(camera, player.transform, new Rect(-12.5f, -12.5f, 170.5f, 30f));
            BuildHud(false);
            RetargetLights();
            SaveScene(scene, SceneNames.Forest);
        }

        #endregion

        #region Enlaces con lo que ya existe

        /// <summary>Castle_Demo: punto de llegada desde el bosque y portal de vuelta (backtracking).</summary>
        private static void LinkCastleToForest()
        {
            string path = ScenePath(SceneNames.Level1);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Debug.LogWarning("[KeeperGameBuilder] Castle_Demo no existe: ejecuta Build Full Game Setup primero.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            GameObject old = GameObject.Find("--- World Links ---");
            if (old != null) Object.DestroyImmediate(old);
            var links = new GameObject("--- World Links ---").transform;
            SpawnAt(links, "from_forest", new Vector2(0f, 0.05f), 1);
            LinkedPortal(links, "Portal_ToForest", new Vector2(-9f, 0f), SceneNames.Forest, "from_castle", ForestMoon, "◂ Bosque");
            RetargetLights();
            SaveScene(scene, SceneNames.Level1);
        }

        /// <summary>La Intro ya no salta al castillo: lleva a la Aldea (el Guardián despierta en la cabaña en ruinas).</summary>
        private static void PointIntroToHub()
        {
            string path = ScenePath(SceneNames.IntroStory);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (IntroStoryController intro in Object.FindObjectsByType<IntroStoryController>(FindObjectsInactive.Include))
                Set(intro, "nextScene", SceneNames.Hub);
            SaveScene(scene, SceneNames.IntroStory);
        }

        #endregion
    }
}

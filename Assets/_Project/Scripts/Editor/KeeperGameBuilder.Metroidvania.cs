using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Rediseño Metroidvania (v1.0): piezas comunes para los niveles laberínticos y el catálogo del mapa.
    ///  · Salas del mapa (MapRoomZone) y registro automático en Resources/Map/KeeperWorldMap.asset al guardar
    ///    cada escena (salas + velas, jefes, sellos, rejas, cortinas y portales como marcadores).
    ///  · Muros agrietados (BreakableWall), rejas de un solo sentido con palanca (OneWayGate + GateLever),
    ///    Cortinas de Tinta (InkCurtain, puerta del Impulso Aéreo) y arenas de jefe (BossArena + rastrillos).
    ///  · Jefes de zona: el Guardián de las Raíces (Bosque) y el Autómata del Juramento (Scriptorium).
    ///  · Castle_Demo ampliado: Galería Alta (Doble Salto), ala este con cripta, reja-atajo, terraza con cortina
    ///    y relicario tras un Sello de Resonancia (vuelta atrás con las habilidades del Nivel 2).
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string MetroArt = SpritesRoot + "/Props/Metroidvania";
        private const string MapCatalogPath = ResourcesRoot + "/Map/KeeperWorldMap.asset";
        private const string RootWardenAsset = "bos_rootwarden";
        private const string OathbreakerAsset = "bos_oathbreaker";
        private const string RootSpikeAsset = "fx_rootspike";

        private static readonly Color SecretShade = PixelArtVisuals.Hex("#0B0912");
        private static readonly Color AmberEyes = PixelArtVisuals.Hex("#FFB04F");
        private static readonly Color VisorBlue = PixelArtVisuals.Hex("#8FB4FF");

        #region Arte

        /// <summary>Props de Tools/generate_metroidvania_props.py y hojas de los jefes de zona (Blender).</summary>
        private static void ImportMetroidvaniaArt()
        {
            AssetDatabase.Refresh();
            foreach (string name in new[] { "prp_cracked_wall", "prp_gate_bars", "prp_arena_gate", "prp_ink_curtain", "prp_lever_off",
                                            "prp_lever_on", "prp_solid" })
                ImportPropSprite($"{MetroArt}/{name}.png");
            int sheets = PixelArtVisuals.ImportSheetsAndClips($"{SpritesRoot}/Bosses/RootWarden");
            sheets += PixelArtVisuals.ImportSheetsAndClips($"{SpritesRoot}/Bosses/Oathbreaker");
            sheets += PixelArtVisuals.ImportSheetsAndClips($"{SpritesRoot}/FX");
            StateController(RootWardenAsset, "RootWarden", "idle", "slam_roots", "charge", "hurt");
            StateController(OathbreakerAsset, "Oathbreaker", "idle", "shield_block", "heavy_slash", "leap_smash", "guard_break");
            AssetDatabase.SaveAssets();
            Log($"Arte Metroidvania importado ({sheets} hojas).");
        }

        /// <summary>Sprite único a 32 PPU, pivote centrado y malla FullRect (para dibujarlo en mosaico).</summary>
        private static void ImportPropSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"[KeeperGameBuilder] Falta {path}: ejecuta Tools/generate_metroidvania_props.py.");
                return;
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = WorldPpu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Sprite MetroSprite(string name) => LoadSprite($"{MetroArt}/{name}.png");

        #endregion

        #region Piezas

        /// <summary>Sala del mapa: trigger en Ignore Raycast que la marca como visitada al entrar el Guardián.</summary>
        private static void MapRoom(Transform parent, string id, string displayName, Rect rect, bool secret = false)
        {
            var go = new GameObject($"Room_{id}") { layer = 2 };
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = rect.size;
            var zone = go.AddComponent<MapRoomZone>();
            Set(zone, "roomId", id);
            Set(zone, "displayName", displayName);
            Set(zone, "secret", secret);
        }

        private static Transform RoomsRoot(Transform parent)
        {
            var rooms = new GameObject("Map Rooms").transform;
            rooms.SetParent(parent, false);
            return rooms;
        }

        /// <summary>Muro agrietado: sólido en Ground, golpeable por un hijo trigger en Default; tapa opcional de la sala secreta.</summary>
        private static BreakableWall CrackedWall(Transform parent, string id, Rect rect, Rect? secretRoom = null)
        {
            var go = new GameObject($"CrackedWall_{id}") { layer = GroundLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            var solid = go.AddComponent<BoxCollider2D>();
            solid.size = rect.size;
            GameObject visual = TiledSprite("Visual", go.transform, MetroSprite("prp_cracked_wall"), rect, "Midground", 2, Lit, Color.white);
            visual.transform.localPosition = Vector3.zero;

            var hit = new GameObject("Hit", typeof(BoxCollider2D));
            hit.transform.SetParent(go.transform, false);
            var hitBox = hit.GetComponent<BoxCollider2D>();
            hitBox.isTrigger = true;
            hitBox.size = rect.size + new Vector2(0.3f, 0f);

            var wall = go.AddComponent<BreakableWall>();
            Set(wall, "wallId", id);
            Set(wall, "solid", solid);
            Set(wall, "visuals", new Object[] { visual.GetComponent<SpriteRenderer>() });
            if (secretRoom.HasValue)
            {
                // La tapa va en Foreground: oculta la sala (y lo que hay en ella) hasta romper el muro.
                GameObject cover = TiledSprite($"SecretCover_{id}", parent, MetroSprite("prp_solid"), secretRoom.Value, "Foreground", 40,
                                               Unlit, SecretShade);
                Set(wall, "secretCover", new Object[] { cover.GetComponent<SpriteRenderer>() });
            }
            else Set(wall, "secretCover", new Object[0]);
            return wall;
        }

        /// <summary>Reja de hierro de un solo sentido (x = borde izquierdo) y su palanca.</summary>
        private static OneWayGate IronGate(Transform parent, string id, float x, float bottom, float height, Vector2 leverPosition)
        {
            var go = new GameObject($"Gate_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector2(x + 0.5f, bottom);
            var bars = new GameObject("Bars") { layer = GroundLayer };
            bars.transform.SetParent(go.transform, false);
            bars.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            var solid = bars.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.9f, height);
            GameObject art = TiledSprite("Art", bars.transform, MetroSprite("prp_gate_bars"), new Rect(-0.5f, -height / 2f, 1f, height), "Midground", -1,
                                         Lit, Color.white);
            art.transform.localPosition = Vector3.zero;
            var gate = go.AddComponent<OneWayGate>();
            Set(gate, "gateId", id);
            Set(gate, "bars", bars.transform);
            Set(gate, "solid", solid);
            Set(gate, "liftHeight", height - 0.4f);

            var lever = new GameObject($"Lever_{id}");
            lever.transform.SetParent(parent, false);
            lever.transform.position = leverPosition + new Vector2(0f, 0.75f);
            var trigger = lever.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.2f, 1.6f);
            SpriteRenderer leverArt = Renderer(lever, MetroSprite("prp_lever_off"), "Gameplay", 2, Lit);
            var gateLever = lever.AddComponent<GateLever>();
            Set(gateLever, "gate", gate);
            Set(gateLever, "leverRenderer", leverArt);
            Set(gateLever, "offSprite", MetroSprite("prp_lever_off"));
            Set(gateLever, "onSprite", MetroSprite("prp_lever_on"));
            PointLight("Lever Rune", lever.transform, leverPosition + Vector2.up * 0.3f, Candle, 0.4f, 1.6f);
            return gate;
        }

        /// <summary>Cortina de Tinta (puerta del Impulso Aéreo): sólida salvo durante el AirDash.</summary>
        private static InkCurtain InkCurtainAt(Transform parent, string id, Rect rect)
        {
            var go = new GameObject($"InkCurtain_{id}") { layer = GroundLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            var solid = go.AddComponent<BoxCollider2D>();
            solid.size = rect.size;
            GameObject art = TiledSprite("Art", go.transform, MetroSprite("prp_ink_curtain"), rect, "Gameplay", 6, Unlit, Color.white);
            art.transform.localPosition = Vector3.zero;
            var curtain = go.AddComponent<InkCurtain>();
            Set(curtain, "solid", solid);
            Set(curtain, "visuals", new Object[] { art.GetComponent<SpriteRenderer>() });
            PointLight("Ink Glow", go.transform, rect.center, Curse, 0.6f, 3f);
            return curtain;
        }

        /// <summary>Rastrillo de arena (x = borde izquierdo): BossArena lo baja al empezar el combate.</summary>
        private static Transform ArenaGate(Transform parent, string name, float x, float bottom, float height)
        {
            var go = new GameObject(name) { layer = GroundLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector2(x + 0.5f, bottom);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1f, height);
            box.offset = new Vector2(0f, height / 2f);
            GameObject art = TiledSprite("Art", go.transform, MetroSprite("prp_arena_gate"), new Rect(-0.5f, 0f, 1f, height), "Gameplay", 7, Lit,
                                         Color.white);
            art.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            return go.transform;
        }

        private static void BossArenaZone(Transform parent, string name, Rect trigger, ZoneBoss boss, Transform[] gates, float gateHeight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = trigger.center;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = trigger.size;
            var arena = go.AddComponent<BossArena>();
            Set(arena, "boss", boss);
            Set(arena, "gates", gates.Cast<Object>().ToArray());
            Set(arena, "gateHeight", gateHeight);
        }

        private static GameObject BossBody(Transform parent, string name, Vector2 position, int maxHealth, Vector2 size)
        {
            var go = new GameObject(name) { layer = EnemyLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var health = go.AddComponent<Health>();
            Set(health, "maxHealth", maxHealth);
            Set(health, "team", Team.Enemy);
            Set(health, "invulnerabilityOnHit", 0.08f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.offset = new Vector2(0f, size.y / 2f);
            box.sharedMaterial = new PhysicsMaterial2D(name + "NoFriction") { friction = 0f };
            return go;
        }

        private static void ZoneBossCommon(Object boss, string id, string bossName, string title, Animator animator, Transform visual,
                                           HitFlash flash, int coins, string rewardText)
        {
            Set(boss, "bossId", id);
            Set(boss, "bossName", bossName);
            Set(boss, "bossTitle", title);
            Set(boss, "animator", animator);
            Set(boss, "visualRoot", visual);
            Set(boss, "hitFlash", flash);
            Set(boss, "groundMask", GroundMask);
            Set(boss, "playerMask", PlayerMask);
            Set(boss, "rewardCoins", coins);
            Set(boss, "rewardText", rewardText);
        }

        private static RootWarden RootWardenBoss(Transform parent, Vector2 position)
        {
            GameObject go = BossBody(parent, "Boss_RootWarden", position, 300, new Vector2(3.4f, 4.8f));
            Hurtbox(go, go.transform, new Vector2(3.2f, 4.4f), new Vector2(0f, 2.3f), 16);
            Transform visual = Visual(go);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame(RootWardenAsset, "idle"), Controller(RootWardenAsset, "RootWarden"),
                                               Vector2.zero, "Gameplay", 6, Lit);
            Light2D eyes = PointLight("Amber Eyes", go.transform, position + new Vector2(-1.6f, 3.9f), AmberEyes, 0.8f, 2.6f);
            eyes.transform.localPosition = new Vector3(-1.6f, 3.9f, 0f);
            var flash = go.AddComponent<HitFlash>();
            var boss = go.AddComponent<RootWarden>();
            ZoneBossCommon(boss, "BOSS_ROOTWARDEN", "El Guardián de las Raíces", "Coloso del Bosque de los Susurros",
                           sprite.GetComponent<Animator>(), visual, flash, 150, "+1 ranura de amuleto");
            Set(boss, "spikeFrames", Enumerable.Range(0, 4).Select(i => SheetFrame(RootSpikeAsset, "emerge", i)).Cast<Object>().ToArray());
            Set(boss, "telegraphSprite", MetroSprite("prp_solid"));
            Set(boss, "eyeGlow", eyes);
            return boss;
        }

        private static OathbreakerAutomaton OathbreakerBoss(Transform parent, Vector2 position)
        {
            GameObject go = BossBody(parent, "Boss_Oathbreaker", position, 340, new Vector2(2.6f, 4.8f));
            Hurtbox(go, go.transform, new Vector2(2.4f, 4.4f), new Vector2(0f, 2.3f), 14);
            Transform visual = Visual(go);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame(OathbreakerAsset, "idle"), Controller(OathbreakerAsset, "Oathbreaker"),
                                               Vector2.zero, "Gameplay", 6, Lit);
            Light2D visor = PointLight("Visor", go.transform, position + new Vector2(-0.3f, 4.1f), VisorBlue, 0.8f, 2.4f);
            visor.transform.localPosition = new Vector3(-0.3f, 4.1f, 0f);
            var flash = go.AddComponent<HitFlash>();
            var boss = go.AddComponent<OathbreakerAutomaton>();
            ZoneBossCommon(boss, "BOSS_OATHBREAKER", "El Autómata del Juramento", "Armadura sin dueño del Scriptorium",
                           sprite.GetComponent<Animator>(), visual, flash, 200, "+1 ranura de amuleto");
            Set(boss, "visorGlow", visor);
            return boss;
        }

        /// <summary>Altar de la Promesa (Santuario): informa del progreso hacia el Final Verdadero.</summary>
        private static void EndingShrineAt(Transform parent, Vector2 position)
        {
            var go = new GameObject("Altar de la Promesa");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(2f, 3f);
            trigger.offset = new Vector2(0f, 1.5f);
            GameObject flame = AnimatedSprite("Flame", go.transform, SheetFrame("prp_checkpoint", "lit"), Controller("prp_checkpoint", "Checkpoint"),
                                              Vector2.zero, "Gameplay", 2, Lit);
            Light2D glow = PointLight("Altar Glow", go.transform, position + Vector2.up * 2.4f, Moon, 1.1f, 4f);
            GameObject label = WorldLabel(go.transform, "E · Leer el altar", new Vector2(0f, 3.6f), Parchment);
            label.SetActive(false);
            var shrine = go.AddComponent<EndingShrine>();
            Set(shrine, "flame", flame.GetComponent<SpriteRenderer>());
            Set(shrine, "glow", glow);
            Set(shrine, "label", label);
        }

        private static void SetLevelBounds(float endX, float fallKillY)
        {
            LevelController level = Object.FindFirstObjectByType<LevelController>();
            if (level == null) return;
            Set(level, "levelEndX", endX);
            Set(level, "fallKillY", fallKillY);
        }

        #endregion

        #region Catálogo del mapa

        /// <summary>
        /// Lee las salas y marcadores de la escena abierta y los escribe en el catálogo (lo llama SaveScene):
        /// así el mapa siempre coincide con lo que el constructor acaba de levantar.
        /// </summary>
        private static void RegisterMapScene(Scene scene, string sceneName)
        {
            EnsureFolder(ResourcesRoot + "/Map");
            var catalog = AssetDatabase.LoadAssetAtPath<MapCatalogSO>(MapCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<MapCatalogSO>();
                AssetDatabase.CreateAsset(catalog, MapCatalogPath);
            }

            var rooms = new List<MapRoomData>();
            var markers = new List<MapMarkerData>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MapRoomZone zone in root.GetComponentsInChildren<MapRoomZone>(true))
                    rooms.Add(new MapRoomData { id = zone.RoomId, scene = sceneName, displayName = zone.DisplayName, rect = zone.WorldRect, secret = zone.Secret });

                foreach (RestCandle candle in root.GetComponentsInChildren<RestCandle>(true))
                    markers.Add(Marker(sceneName, new SerializedObject(candle).FindProperty("checkpointId").stringValue, MapMarkerType.Candle,
                                       candle.transform.position, "Vela"));
                foreach (ZoneBoss boss in root.GetComponentsInChildren<ZoneBoss>(true))
                    markers.Add(Marker(sceneName, boss.BossId, MapMarkerType.Boss, boss.transform.position, boss.BossName));
                foreach (MemoryDevourer devourer in root.GetComponentsInChildren<MemoryDevourer>(true))
                    markers.Add(Marker(sceneName, "BOSS_DEVOURER", MapMarkerType.Boss, devourer.transform.position, "El Devorador de Memorias"));
                foreach (MemorySeal seal in root.GetComponentsInChildren<MemorySeal>(true))
                    markers.Add(Marker(sceneName, seal.SealId, MapMarkerType.Seal, seal.transform.position, "Sello de Memoria"));
                foreach (OneWayGate gate in root.GetComponentsInChildren<OneWayGate>(true))
                    markers.Add(Marker(sceneName, gate.SaveId, MapMarkerType.Gate, gate.transform.position, "Reja"));
                foreach (InkCurtain curtain in root.GetComponentsInChildren<InkCurtain>(true))
                    markers.Add(Marker(sceneName, curtain.name, MapMarkerType.Curtain, (Vector2)curtain.transform.position + Vector2.down * 1.5f,
                                       "Cortina de Tinta"));
                foreach (LevelExit exit in root.GetComponentsInChildren<LevelExit>(true))
                    markers.Add(Marker(sceneName, exit.name, MapMarkerType.Portal, exit.transform.position, "Portal"));
            }
            catalog.ReplaceScene(sceneName, rooms, markers);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private static MapMarkerData Marker(string scene, string id, MapMarkerType type, Vector2 position, string label) =>
            new MapMarkerData { scene = scene, id = id, type = type, position = position, label = label };

        #endregion

        #region Bosque de los Susurros — cavernas, copa y arena

        /// <summary>
        /// Capas del Bosque (lo llama BuildForest con la corteza ya hueca):
        ///  · Cavernas de las Raíces (y −14): Pozo de las Raíces (x 22–28) con repisas para volver; Escondite
        ///    tras un muro agrietado (oeste); Bolsa de la Reja (cae por el hueco x 44–48, la palanca abre el atajo
        ///    a las Cavernas del Este); Galería de Esporas tras una Cortina de Tinta y Corazón de la Raíz tras un
        ///    Sello de Resonancia (vuelta atrás desde el Scriptorium).
        ///  · Ruta de las Ramas: desde la copa del Árbol (Doble Salto) hasta el Nido del Búho.
        ///  · Arena del Guardián de las Raíces (x 133–159): rastrillos, techo y el jefe; tras ella, el castillo.
        /// </summary>
        private static void BuildForestLabyrinth(Transform level, Dictionary<string, Sprite> tiles, Dictionary<string, Sprite> mossy,
                                                 Dictionary<string, Sprite> village)
        {
            Color soil = Color.white;
            var root = new GameObject("--- Labyrinth ---").transform;
            var content = new GameObject("Content").transform;
            content.SetParent(root, false);
            Transform rooms = RoomsRoot(root);

            // ---- Cavernas
            Block("Cavern_Floor", new Rect(-12f, -18f, 80f, 4f), level, mossy, soil);
            Block("Cavern_East_Wall", new Rect(68f, -18f, 2f, 9f), level, tiles, soil);
            Block("Root_Shaft_Ledge_1", new Rect(26f, -11f, 2f, 0.5f), level, tiles, soil);
            Block("Root_Shaft_Ledge_2", new Rect(22f, -7.5f, 2f, 0.5f), level, tiles, soil);
            Block("Root_Shaft_Ledge_3", new Rect(26f, -4f, 2f, 0.5f), level, tiles, soil);
            Block("Heart_Wall", new Rect(56f, -6f, 1f, 2f), level, tiles, soil); // dintel sobre la cortina
            CrackedWall(level, "FOR_wall_cavern", new Rect(-5f, -14f, 1f, 10f), new Rect(-12f, -14f, 7f, 10f));
            IronGate(level, "FOR_gate_pocket", 40f, -14f, 10f, new Vector2(43.5f, -14f));
            InkCurtainAt(level, "FOR_curtain_spores", new Rect(56f, -14f, 1f, 8f));
            NewSeal(content, new Vector2(62.5f, -14f), AbilityType.MemoryResonance, null, "Resonar",
                    "La raíz duerme. Despiértala con la Resonancia de la Memoria.", "FOR_seal_root").gameObject.name = "MemorySeal (Corazón de la Raíz)";

            CreateCheckpoint(content, new Vector2(10f, -14f), "FOR_cavernas");
            Chest(content, village, "FOR_chest_hideout", new Vector2(-9f, -14f), ChestContent.Material, amount: 2, materialId: MaterialBag.StarIron);
            Item(content, ItemType.LostPage, new Vector2(-7f, -12.6f), "FOR_page_hideout");
            Item(content, ItemType.EtherFlask, new Vector2(46f, -12.8f), "FOR_flask_pocket");
            Chest(content, village, "FOR_chest_pocket", new Vector2(52f, -14f), ChestContent.Coins, amount: 80);
            Item(content, ItemType.LostPage, new Vector2(59.5f, -12.6f), "FOR_page_spores");
            Chest(content, village, "FOR_chest_heart", new Vector2(65.5f, -14f), ChestContent.CharmSlot, amount: 1);
            CreateRootStalker(content, new Vector2(4f, -13.95f));
            CreateRootStalker(content, new Vector2(34f, -13.95f));
            foreach (float x in new[] { 2f, 16f, 32f, 58f })
            {
                SetProp(content, tiles, "mushrooms", new Vector2(x, -14f), -4);
                PointLight("Spore Glow", content, new Vector2(x, -13.5f), Spore, 0.8f, 3f);
            }
            foreach (float x in new[] { 6f, 30f, 50f })
                PointLight("Cavern Fill", content, new Vector2(x, -9f), ForestMoon, 0.35f, 12f);

            // ---- Ruta de las Ramas y Nido del Búho
            Block("Canopy_1", new Rect(67f, 15f, 3f, 0.5f), level, tiles, soil);
            Block("Canopy_2", new Rect(73f, 17.5f, 3f, 0.5f), level, tiles, soil);
            Block("Owl_Nest", new Rect(80f, 18f, 12f, 1f), level, mossy, soil);
            Chest(content, village, "FOR_chest_nest", new Vector2(86f, 19f), ChestContent.Coins, amount: 120);
            Item(content, ItemType.LostPage, new Vector2(90f, 20.3f), "FOR_page_nest");
            Item(content, ItemType.InkAmulet, new Vector2(82f, 20.3f), "FOR_amulet_nest");
            PointLight("Nest Glow", content, new Vector2(86f, 21f), TreeGold, 0.7f, 5f);

            // ---- Arena del Guardián de las Raíces
            Block("Arena_Ceiling", new Rect(131f, 14f, 30f, 1f), level, tiles, soil);
            Transform gateWest = ArenaGate(level, "Arena_Gate_W", 133f, 0f, 14f);
            Transform gateEast = ArenaGate(level, "Arena_Gate_E", 158f, 0f, 14f);
            RootWarden warden = RootWardenBoss(content, new Vector2(150f, 0.05f));
            BossArenaZone(content, "Arena_RootWarden", new Rect(135f, 0f, 21f, 10f), warden, new[] { gateWest, gateEast }, 14f);
            CreateCheckpoint(content, new Vector2(125f, 0f), "FOR_arena");
            foreach (float x in new[] { 137f, 146f, 154f }) SetProp(content, tiles, "trunk_ancient", new Vector2(x, 0f), -16, new Color(0.7f, 0.7f, 0.8f));
            PointLight("Arena Glow", content, new Vector2(146f, 9f), AmberEyes, 0.6f, 16f);

            // ---- Salas del mapa
            MapRoom(rooms, "FOR_linde", "Linde del Bosque", new Rect(-12f, 0f, 34f, 13f));
            MapRoom(rooms, "FOR_claro", "Claro del Pozo", new Rect(22f, 0f, 22f, 13f));
            MapRoom(rooms, "FOR_arbol", "Árbol de los Susurros", new Rect(44f, 0f, 24f, 13f));
            MapRoom(rooms, "FOR_copa", "Copa del Árbol", new Rect(53f, 8f, 13f, 7f));
            MapRoom(rooms, "FOR_ramas", "Ruta de las Ramas", new Rect(66f, 13f, 14f, 8f));
            MapRoom(rooms, "FOR_nido", "Nido del Búho", new Rect(80f, 19f, 12f, 5f));
            MapRoom(rooms, "FOR_loma", "La Loma", new Rect(68f, 1.5f, 22f, 11.5f));
            MapRoom(rooms, "FOR_tumbas", "Cementerio Olvidado", new Rect(90f, 0f, 26f, 13f));
            MapRoom(rooms, "FOR_hondonada", "Hondonada", new Rect(116f, 0f, 17f, 13f));
            MapRoom(rooms, "FOR_arena", "Arena del Guardián de las Raíces", new Rect(133f, 0f, 26f, 14f));
            MapRoom(rooms, "FOR_senda", "Senda al Castillo", new Rect(159f, 0f, 9f, 13f));
            MapRoom(rooms, "FOR_pozo", "Pozo de las Raíces", new Rect(22f, -14f, 6f, 14f));
            MapRoom(rooms, "FOR_cavernas", "Cavernas Hundidas", new Rect(-4f, -14f, 26f, 10f));
            MapRoom(rooms, "FOR_escondite", "Escondite de las Raíces", new Rect(-12f, -14f, 7f, 10f), true);
            MapRoom(rooms, "FOR_cav_este", "Cavernas del Este", new Rect(28f, -14f, 12f, 10f));
            MapRoom(rooms, "FOR_bolsa", "Bolsa de la Reja", new Rect(41f, -14f, 15f, 14f));
            MapRoom(rooms, "FOR_esporas", "Galería de Esporas", new Rect(57f, -14f, 5.5f, 10f));
            MapRoom(rooms, "FOR_corazon", "Corazón de la Raíz", new Rect(63f, -14f, 5f, 10f));
        }

        #endregion

        #region Scriptorium — túnel, torre del reloj y Sala del Juramento

        /// <summary>
        /// Capas del Scriptorium (lo llama BuildLevel2):
        ///  · Túnel Olvidado bajo la entrada: se entra rompiendo el muro agrietado del pozo de engranajes; la
        ///    palanca abre la reja que da al pozo de la entrada (atajo de vuelta).
        ///  · Torre del Reloj (Doble Salto) con la Galería del Reloj y una cámara tras una Cortina de Tinta.
        ///  · Sala del Juramento (x 113–139): el Autómata del Juramento guarda el portal al Santuario.
        /// </summary>
        private static void BuildScriptoriumLabyrinth(Transform level, Dictionary<string, Sprite> tiles, Color stone)
        {
            Dictionary<string, Sprite> village = SetTiles(VillageArt, "env_village");
            var root = new GameObject("--- Labyrinth ---").transform;
            var content = new GameObject("Content").transform;
            content.SetParent(root, false);
            Transform rooms = RoomsRoot(root);

            // ---- Túnel Olvidado
            Block("Entry_Shaft_Ledge", new Rect(-4.2f, -3.5f, 1.2f, 0.5f), level, tiles, stone);
            CrackedWall(level, "L2_wall_tunnel", new Rect(19f, -6f, 1f, 4.5f), new Rect(0f, -6f, 19f, 4.5f));
            IronGate(level, "L2_gate_tunnel", -1f, -6f, 4.5f, new Vector2(1.5f, -6f));
            Item(content, ItemType.LostPage, new Vector2(-8f, -4.8f), "L2_page_tunnel");
            Item(content, ItemType.ClockShard, new Vector2(9f, -4.6f), "L2_shard_tunnel");
            Chest(content, village, "L2_chest_tunnel", new Vector2(14f, -6f), ChestContent.Material, amount: 2, materialId: MaterialBag.StarIron);
            PointLight("Tunnel Fill", content, new Vector2(8f, -4f), Candle, 0.4f, 9f);

            // ---- Torre del Reloj
            Block("Tower_Step_1", new Rect(74f, 11.5f, 3f, 0.5f), level, tiles, stone);
            Block("Tower_Step_2", new Rect(79f, 15f, 3f, 0.5f), level, tiles, stone);
            Block("Clock_Gallery", new Rect(84f, 18f, 20f, 1f), level, tiles, stone);
            Block("Clock_Gallery_Roof", new Rect(84f, 23.5f, 21f, 1f), level, tiles, stone);
            Block("Clock_Gallery_End", new Rect(104f, 19f, 1f, 11f), level, tiles, stone);
            InkCurtainAt(level, "L2_curtain_clock", new Rect(98f, 19f, 1f, 4.5f));
            CreateCheckpoint(content, new Vector2(86f, 19f), "L2_torre");
            Item(content, ItemType.LostPage, new Vector2(91f, 20.4f), "L2_page_clock");
            Chest(content, village, "L2_chest_clock", new Vector2(102.8f, 19f), ChestContent.CharmSlot, amount: 1);
            CreateSpecter(content, new Vector2(94f, 21.5f));
            PointLight("Clock Fill", content, new Vector2(92f, 21f), Candle, 0.5f, 9f);

            // ---- Sala del Juramento
            Block("Oath_Hall_Floor", new Rect(111f, -9f, 36f, 17f), level, tiles, stone);
            Block("Oath_Hall_Roof", new Rect(111f, 22f, 36f, 1f), level, tiles, stone);
            Transform gateWest = ArenaGate(level, "Arena_Gate_W", 113f, 8f, 14f);
            Transform gateEast = ArenaGate(level, "Arena_Gate_E", 138f, 8f, 14f);
            OathbreakerAutomaton automaton = OathbreakerBoss(content, new Vector2(130f, 8.05f));
            BossArenaZone(content, "Arena_Oathbreaker", new Rect(115f, 8f, 22f, 10f), automaton, new[] { gateWest, gateEast }, 14f);
            CreateCheckpoint(content, new Vector2(107.5f, 8f), "L2_antesala");
            foreach (float x in new[] { 118f, 126f, 134f }) Column(content, x, 8f, 8, tiles, stone);
            PointLight("Oath Glow", content, new Vector2(126f, 16f), VisorBlue, 0.6f, 16f);

            // ---- Salas del mapa
            MapRoom(rooms, "L2_vestibulo", "Vestíbulo del Scriptorium", new Rect(-9f, 0f, 29f, 12f));
            MapRoom(rooms, "L2_pozo_entrada", "Pozo de la Entrada", new Rect(-9f, -6f, 8f, 4.5f));
            MapRoom(rooms, "L2_tunel", "Túnel Olvidado", new Rect(0f, -6f, 19f, 4.5f), true);
            MapRoom(rooms, "L2_engranajes", "Pozo de Engranajes", new Rect(20f, -6f, 10f, 18f));
            MapRoom(rooms, "L2_salon", "Salón de los Relojes", new Rect(30f, 0f, 37f, 12f));
            MapRoom(rooms, "L2_galeria", "Galería Superior", new Rect(67f, 8f, 44f, 10f));
            MapRoom(rooms, "L2_torre", "Escalera de la Torre", new Rect(72f, 11f, 12f, 8f));
            MapRoom(rooms, "L2_reloj", "Galería del Reloj", new Rect(84f, 19f, 14f, 4.5f));
            MapRoom(rooms, "L2_camara", "Cámara del Copista", new Rect(99f, 19f, 5f, 4.5f), true);
            MapRoom(rooms, "L2_juramento", "Sala del Juramento", new Rect(113f, 8f, 26f, 14f));
            MapRoom(rooms, "L2_antecamara", "Antecámara del Santuario", new Rect(139f, 8f, 8f, 14f));
        }

        #endregion

        #region Castle_Demo — los Archivos Hundidos, ampliados

        /// <summary>
        /// Laberinto de Castle_Demo. Idempotente: rehace "--- Labyrinth ---" cada vez.
        ///  · Galería Alta (y 18, sobre Ledge_High: Doble Salto) con un muro agrietado y el Escondite del Copista.
        ///  · Ala este (tras el Sello de la Promesa): pasillo, pozo de ascenso con reja-atajo, caída a la Cripta
        ///    (portal al Scriptorium), terraza con Cortina de Tinta (Impulso Aéreo, Nivel 2) y Relicario tras un
        ///    Sello de Resonancia (Nivel 2). Las dos últimas piden volver con habilidades nuevas.
        /// </summary>
        private static void ExpandCastleLabyrinth()
        {
            string path = ScenePath(SceneNames.Level1);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Log("Castle_Demo: laberinto");
            Dictionary<string, Sprite> tiles = Tiles();
            Dictionary<string, Sprite> village = SetTiles(VillageArt, "env_village");
            Color stone = Color.white;

            GameObject old = GameObject.Find("--- Labyrinth ---");
            if (old != null) Object.DestroyImmediate(old);
            GameObject wallRight = GameObject.Find("Wall_Right");
            if (wallRight != null) Object.DestroyImmediate(wallRight);
            // El portal antiguo al Scriptorium (al fondo del salón) se muda a la Cripta.
            foreach (LevelExit exit in Object.FindObjectsByType<LevelExit>(FindObjectsInactive.Include))
                if (Vector2.Distance(exit.transform.position, new Vector2(51.5f, 0f)) < 1f) Object.DestroyImmediate(exit.gameObject);

            var root = new GameObject("--- Labyrinth ---").transform;
            var level = new GameObject("Geometry").transform;
            level.SetParent(root, false);
            var content = new GameObject("Content").transform;
            content.SetParent(root, false);
            Transform rooms = RoomsRoot(root);

            // ---- Galería Alta
            Block("Wall_Left_Upper", new Rect(-11f, 11f, 1f, 16f), level, tiles, stone);
            Block("Ceiling", new Rect(-11f, 26f, 65f, 1f), level, tiles, stone);
            Block("Wall_Right_Upper", new Rect(53f, 8f, 1f, 19f), level, tiles, stone);
            Block("Gallery_Step_1", new Rect(20f, 10.75f, 3f, 0.5f), level, tiles, stone);
            Block("Gallery_Step_2", new Rect(25f, 14.25f, 3f, 0.5f), level, tiles, stone);
            Block("Gallery_Floor", new Rect(29f, 17f, 17f, 1f), level, tiles, stone);
            Block("Hideout_Floor", new Rect(47f, 17f, 6f, 1f), level, tiles, stone);
            CrackedWall(level, "L1_wall_gallery", new Rect(46f, 18f, 1f, 8f), new Rect(47f, 18f, 6f, 8f));
            CreateCheckpoint(content, new Vector2(31f, 18f), "L1_galeria");
            Item(content, ItemType.ClockShard, new Vector2(38f, 19.4f), "L1_shard_gallery");
            Item(content, ItemType.LostPage, new Vector2(50f, 19.3f), "L1_page_hideout");
            Chest(content, village, "L1_chest_hideout", new Vector2(51.8f, 18f), ChestContent.Material, amount: 2, materialId: MaterialBag.StarIron);
            CreateSpecter(content, new Vector2(40f, 21f));
            FloatingBook(content, new Vector2(34f, 22f), 0.4f);
            FloatingBook(content, new Vector2(43f, 23f), 1.1f);

            // ---- Ala este
            Block("Shaft_West_Wall", new Rect(52f, -18f, 2f, 17f), level, tiles, stone);
            Block("Shaft_Ledge_1", new Rect(56f, -11f, 2f, 0.5f), level, tiles, stone);
            Block("Shaft_Ledge_2", new Rect(54f, -7.5f, 2f, 0.5f), level, tiles, stone);
            Block("Shaft_Ledge_3", new Rect(56f, -4f, 2f, 0.5f), level, tiles, stone);
            Block("East_Corridor", new Rect(58f, -9.5f, 10f, 9.5f), level, tiles, stone);
            Block("East_Ceiling", new Rect(53f, 8f, 51f, 1f), level, tiles, stone);
            Block("Terrace", new Rect(75f, -4f, 28f, 4f), level, tiles, stone);
            Block("Crypt_Floor", new Rect(53f, -18f, 50f, 4f), level, tiles, stone);
            Block("Wall_East", new Rect(103f, -18f, 1f, 27f), level, tiles, stone);

            IronGate(level, "L1_gate_crypt", 58f, -14f, 4.5f, new Vector2(61.5f, -14f));
            InkCurtainAt(level, "L1_curtain_vault", new Rect(90f, 0f, 1f, 8f));
            NewSeal(content, new Vector2(84f, -14f), AbilityType.MemoryResonance, null, "Resonar",
                    "Las runas no responden. Vuelve con la Resonancia de la Memoria.", "L1_seal_reliquary").gameObject.name = "MemorySeal (Relicario)";

            CreateCheckpoint(content, new Vector2(71.5f, -14f), "L1_cripta");
            Portal(content, new Vector2(78.5f, -14f), null, true, Gold).gameObject.name = "Portal_ToScriptorium";
            Item(content, ItemType.EtherFlask, new Vector2(64f, -12.8f), "L1_flask_tunnel");
            Item(content, ItemType.LostPage, new Vector2(98f, -12.6f), "L1_page_reliquary");
            Chest(content, village, "L1_chest_reliquary", new Vector2(94f, -14f), ChestContent.Coins, amount: 150);
            Chest(content, village, "L1_chest_vault", new Vector2(97f, 0f), ChestContent.Weapon, weapon: WeaponAsset("oath_sword"));
            Item(content, ItemType.InkAmulet, new Vector2(100.5f, 1.4f), "L1_amulet_vault");
            CreateSpecter(content, new Vector2(82f, 3.5f));
            CreateGargoyle(content, new Vector2(80f, -13.95f), 2.5f);
            CandleProp(content, new Vector2(66f, 0f), tiles, stone);
            CandleProp(content, new Vector2(88f, -14f), tiles, stone);
            PointLight("Crypt Fill", content, new Vector2(80f, -9f), Moon, 0.5f, 14f);
            PointLight("Gallery Fill", content, new Vector2(36f, 22f), Moon, 0.5f, 14f);

            // ---- Salas del mapa
            MapRoom(rooms, "L1_vestibulo", "Vestíbulo de los Archivos", new Rect(-10f, -2f, 20f, 13f));
            MapRoom(rooms, "L1_lectura", "Sala de Lectura", new Rect(10f, -2f, 20f, 13f));
            MapRoom(rooms, "L1_abismo", "El Abismo", new Rect(30f, -8f, 6.5f, 19f));
            MapRoom(rooms, "L1_sello", "Salón del Sello", new Rect(36.5f, -2f, 16.5f, 13f));
            MapRoom(rooms, "L1_galeria", "Galería Alta", new Rect(17f, 11f, 29f, 15f));
            MapRoom(rooms, "L1_escondite", "Escondite del Copista", new Rect(47f, 18f, 6f, 8f), true);
            MapRoom(rooms, "L1_pasillo", "Pasillo Este", new Rect(53f, 0f, 22f, 8f));
            MapRoom(rooms, "L1_pozo", "Pozo de Ascenso", new Rect(54f, -14f, 4f, 14f));
            MapRoom(rooms, "L1_tunel", "Túnel de la Reja", new Rect(58f, -14f, 10f, 4.5f));
            MapRoom(rooms, "L1_caida", "Caída a la Cripta", new Rect(68f, -14f, 7f, 14f));
            MapRoom(rooms, "L1_cripta", "Cripta de los Copistas", new Rect(75f, -14f, 9f, 10f));
            MapRoom(rooms, "L1_relicario", "Relicario de la Resonancia", new Rect(84f, -14f, 19f, 10f));
            MapRoom(rooms, "L1_terraza", "Terraza de Tinta", new Rect(75f, 0f, 15f, 8f));
            MapRoom(rooms, "L1_boveda", "Bóveda Sellada", new Rect(91f, 0f, 12f, 8f), true);

            SetLevelBounds(103f, -24f);
            Camera camera = Camera.main;
            if (camera != null && camera.TryGetComponent(out CameraFollow2D follow))
                Set(follow, "bounds", new Rect(-0.5f, -12.5f, 93f, 35f));
            GameObject hud = GameObject.Find("HUD Canvas");
            if (hud != null) Object.DestroyImmediate(hud);
            BuildHud(false);
            RetargetLights();
            SaveScene(scene, SceneNames.Level1);
        }

        #endregion
    }
}

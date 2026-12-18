using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>Utilidades de escena compartidas por los niveles y los menús.</summary>
    public static partial class KeeperGameBuilder
    {
        // Paleta (GDD §4)
        private static readonly Color Moon = PixelArtVisuals.Hex("#8FA8D8");
        private static readonly Color Candle = PixelArtVisuals.Hex("#FFB050");
        private static readonly Color Gold = PixelArtVisuals.Hex("#E8C468");
        private static readonly Color Curse = PixelArtVisuals.Hex("#A86BEB");
        private static readonly Color Crimson = PixelArtVisuals.Hex("#C8283A");
        private static readonly Color Parchment = PixelArtVisuals.Hex("#EDE0BF");
        private static readonly Color Silver = PixelArtVisuals.Hex("#C9D2E3");
        private static readonly Color NightBg = PixelArtVisuals.Hex("#0B0A12");

        private static int GroundLayer => LayerMask.NameToLayer("Ground");
        private static int PlayerLayer => LayerMask.NameToLayer("Player");
        private static int EnemyLayer => LayerMask.NameToLayer("Enemy");
        private static LayerMask GroundMask => 1 << GroundLayer;
        private static LayerMask PlayerMask => 1 << PlayerLayer;

        #region Assets (se cargan después de abrir cada escena: abrir otra descarga los no usados)

        private static Material Lit => AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
        private static Material Unlit => AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) Debug.LogWarning($"[KeeperGameBuilder] Sprite no encontrado: {path}");
            return sprite;
        }

        private static Sprite UiSprite(string name) =>
            LoadSprite(name.StartsWith("icon_") ? $"{UiRoot}/Icons/{name}.png" : name.StartsWith("intro_") ? $"{UiRoot}/Story/{name}.png" : $"{UiRoot}/{name}.png");

        private static readonly Dictionary<string, string> SheetFolders = new Dictionary<string, string>
        {
            { "chr_keeper", "Characters/Keeper" },
            { "prp_memoryseal", "Props/MemorySeal" },
            { "prp_checkpoint", "Props/Checkpoint" },
            { "prp_cursedtome", "Props/CursedTome" },
            { "enm_spectrallibrarian", "Enemies/ClockworkScriptorium" },
            { "enm_gargoyleknight", "Enemies/ClockworkScriptorium" },
            { "npc_blindarchivist", "Characters/NPC" },
            { "npc_echoofher", "Characters/NPC" },
            { "itm_lostpage", "Props/Items" },
            { "itm_etherflask", "Props/Items" },
            { "itm_clockshard", "Props/Items" },
            { "itm_inkamulet", "Props/Items" },
            { "itm_coin", "Props/Items" },
            { "fx_lightarrow", "FX" },
            { "env_clockwork_gear_large", "Environment/ClockworkScriptorium" },
            { "env_clockwork_gear_small", "Environment/ClockworkScriptorium" },
            { "fx_inkbolt", "FX" },
            { "fx_orbitbook", "FX" },
            { "bos_memorydevourer", "Bosses/MemoryDevourer" },
            { "enm_rootstalker", "Enemies/WhisperingWoods" },
            { "npc_blacksmith", "Characters/NPC" },
            { "npc_herbalist", "Characters/NPC" },
            { "npc_villager", "Characters/NPC" },
            { "npc_elder", "Characters/NPC" },
            { "bos_rootwarden", "Bosses/RootWarden" },
            { "bos_oathbreaker", "Bosses/Oathbreaker" },
            { "fx_rootspike", "FX" },
        };

        /// <summary>Frame de una hoja cortada por PixelArtVisuals: {asset}_{anim}_{i}.</summary>
        private static Sprite SheetFrame(string asset, string anim, int index = 0)
        {
            string path = $"{SpritesRoot}/{SheetFolders[asset]}/{asset}_{anim}.png";
            string spriteName = $"{asset}_{anim}_{index}";
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == spriteName);
            if (sprite == null) Debug.LogWarning($"[KeeperGameBuilder] Frame no encontrado: {spriteName}");
            return sprite;
        }

        private static RuntimeAnimatorController Controller(string asset, string name) =>
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath(asset, name));

        private static Dictionary<string, Sprite> Tiles()
        {
            var result = new Dictionary<string, Sprite>();
            foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath($"{SpritesRoot}/Environment/CastleLibrary/env_castlelibrary_tileset.png").OfType<Sprite>())
                result[s.name.Replace("env_castlelibrary_", "")] = s;
            return result;
        }

        private static MemorySO Memory(string id)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MemorySO", new[] { MemoriesFolder }))
            {
                var memory = AssetDatabase.LoadAssetAtPath<MemorySO>(AssetDatabase.GUIDToAssetPath(guid));
                if (memory != null && (memory.name.StartsWith(id) || memory.Id == id)) return memory;
            }
            Debug.LogWarning($"[KeeperGameBuilder] Recuerdo no encontrado: {id}");
            return null;
        }

        private static MemorySO[] AllMemories() =>
            AssetDatabase.FindAssets("t:MemorySO", new[] { MemoriesFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<MemorySO>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).OrderBy(m => m.name).ToArray();

        #endregion

        #region Propiedades serializadas

        private static void Set(Object target, string path, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(path);
            if (p == null) throw new ArgumentException($"{target.GetType().Name}.{path} no existe.");
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case Enum e: p.intValue = Convert.ToInt32(e); break;
                case LayerMask m: p.intValue = m.value; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector2 v: p.vector2Value = v; break;
                case Vector3 v3: p.vector3Value = v3; break;
                case Color c: p.colorValue = c; break;
                case Rect r: p.rectValue = r; break;
                case string[] lines:
                    p.arraySize = lines.Length;
                    for (int i = 0; i < lines.Length; i++) p.GetArrayElementAtIndex(i).stringValue = lines[i];
                    break;
                case Object[] objects:
                    p.arraySize = objects.Length;
                    for (int i = 0; i < objects.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
                    break;
                default: throw new ArgumentException($"Tipo no soportado para {path}: {value.GetType().Name}");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Escena base

        private static Scene NewScene(string name)
        {
            EnsureFolder(ScenesRoot);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Log($"Escena {name}");
            return scene;
        }

        private static void SaveScene(Scene scene, string name)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            RegisterMapScene(scene, name);
            if (!EditorSceneManager.SaveScene(scene, ScenePath(name)))
                throw new InvalidOperationException($"No se pudo guardar {name}.");
        }

        private static Camera CreateCamera(Color background, Vector3 position, bool follow)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = position;
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 360f / 2f / WorldPpu;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            go.AddComponent<AudioListener>();
            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = WorldPpu;
            pixelPerfect.refResolutionX = 640;
            pixelPerfect.refResolutionY = 360;
            // Sin render texture a 640×360: los personajes tienen 3× de detalle (96 PPU) y se verían a 32.
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.None;
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
            if (follow) go.AddComponent<CameraFollow2D>();
            return camera;
        }

        private static Light2D GlobalLight(Transform parent, Color color, float intensity)
        {
            var go = new GameObject("Global Light 2D");
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = color;
            light.intensity = intensity;
            light.targetSortingLayers = SortingLayer.layers.Select(l => l.id).ToArray();
            return light;
        }

        private static Light2D PointLight(string name, Transform parent, Vector2 position, Color color, float intensity, float radius)
        {
            Light2D light = PixelArtVisuals.CreatePointLight(name, parent, position, color, intensity, radius);
            light.transform.position = position;
            return light;
        }

        private static void EventSystemObject(Transform parent)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(parent, false);
        }

        /// <summary>Sistemas de una escena jugable: memorias (para jugar la escena suelta), hitstop, eventos UI.</summary>
        private static Transform GameplaySystems(Color ambient, float ambientIntensity)
        {
            var systems = new GameObject("--- Systems ---").transform;
            var manager = new GameObject("MemoryManager").AddComponent<MemoryManager>();
            manager.transform.SetParent(systems, false);
            Set(manager, "memoryDatabase", AllMemories().Cast<Object>().ToArray());
            new GameObject("HitStop", typeof(HitStopController)).transform.SetParent(systems, false);
            EventSystemObject(systems);
            GlobalLight(systems, ambient, ambientIntensity);
            return systems;
        }

        private static LevelController LevelDirector(Transform parent, MusicTrack music, float startX, float endX)
        {
            var go = new GameObject("LevelController");
            go.transform.SetParent(parent, false);
            var level = go.AddComponent<LevelController>();
            Set(level, "music", music);
            Set(level, "levelStartX", startX);
            Set(level, "levelEndX", endX);
            return level;
        }

        private static PlayerController SpawnPlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsRoot}/Player.prefab");
            if (prefab == null) throw new InvalidOperationException("Falta Prefabs/Player.prefab (lo crea PixelArtVisuals.Apply).");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = position;
            return go.GetComponent<PlayerController>();
        }

        private static void FollowCamera(Camera camera, Transform target, Rect bounds)
        {
            var follow = camera.GetComponent<CameraFollow2D>();
            Set(follow, "target", target);
            Set(follow, "bounds", bounds);
        }

        #endregion

        #region Geometría

        private static SpriteRenderer Renderer(GameObject go, Sprite sprite, string layer, int order, Material material, Color? color = null)
        {
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingLayerName = layer;
            r.sortingOrder = order;
            if (material != null) r.sharedMaterial = material;
            if (color.HasValue) r.color = color.Value;
            return r;
        }

        private static GameObject TiledSprite(string name, Transform parent, Sprite sprite, Rect rect, string layer, int order, Material material, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            if (sprite == null || rect.width <= 0f || rect.height <= 0f) return go;
            SpriteRenderer r = Renderer(go, sprite, layer, order, material, tint);
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            r.size = rect.size;
            return go;
        }

        /// <summary>
        /// Bloque sólido (capa Ground) vestido con el tileset del castillo: cornisa si mide 0,5 de alto,
        /// remate + relleno si no. <paramref name="fillBottom"/> prolonga el relleno hacia abajo.
        /// </summary>
        private static GameObject Block(string name, Rect rect, Transform parent, Dictionary<string, Sprite> tiles, Color tint,
                                        float fillBottom = float.NaN)
        {
            var go = new GameObject(name) { layer = GroundLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = rect.size;
            Material lit = Lit;

            if (rect.height < 0.99f)
            {
                float w = rect.width;
                if (w >= 2f)
                {
                    TiledChild(go.transform, "Ledge_L", tiles, "ledge_l", new Rect(rect.xMin, rect.yMin, 1f, rect.height), lit, tint, 0);
                    TiledChild(go.transform, "Ledge_R", tiles, "ledge_r", new Rect(rect.xMax - 1f, rect.yMin, 1f, rect.height), lit, tint, 0);
                    if (w > 2f) TiledChild(go.transform, "Ledge_M", tiles, "ledge_m", new Rect(rect.xMin + 1f, rect.yMin, w - 2f, rect.height), lit, tint, 0);
                }
                else TiledChild(go.transform, "Ledge_M", tiles, "ledge_m", rect, lit, tint, 0);
                return go;
            }

            bool wall = rect.height > rect.width;
            TiledChild(go.transform, "Top", tiles, wall ? "wall_a" : "floor_top_a", new Rect(rect.xMin, rect.yMax - 1f, rect.width, 1f), lit, tint, 1);
            float bottom = float.IsNaN(fillBottom) ? rect.yMin : Mathf.Min(rect.yMin, fillBottom);
            if (rect.yMax - 1f > bottom)
                TiledChild(go.transform, "Fill", tiles, wall ? "wall_b" : "floor_fill_b", new Rect(rect.xMin, bottom, rect.width, rect.yMax - 1f - bottom), lit, tint, 0);
            return go;
        }

        private static void TiledChild(Transform parent, string name, Dictionary<string, Sprite> tiles, string key, Rect rect, Material lit, Color tint, int order)
        {
            if (!tiles.TryGetValue(key, out Sprite sprite)) return;
            TiledSprite(name, parent, sprite, rect, "Midground", order, lit, tint);
        }

        /// <summary>
        /// Plataforma oscura móvil: Rigidbody2D cinemático + GeometricTransform2D (traslación PingPong) que
        /// transporta al jugador. Cornisa del tileset teñida de violeta y una luz tenue debajo.
        /// </summary>
        private static GameObject MovingPlatform(string name, Vector2 center, float width, Vector2 travel, float duration,
                                                 Transform parent, Dictionary<string, Sprite> tiles, Color tint)
        {
            GameObject go = Block(name, new Rect(center.x - width / 2f, center.y - 0.25f, width, 0.5f), parent, tiles, tint);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var transform2D = go.AddComponent<GeometricTransform2D>();
            transform2D.Translation.mode = TranslationMode.PingPong;
            transform2D.Translation.offset = travel;
            transform2D.Translation.duration = duration;
            transform2D.Translation.holdTime = 0.5f;
            transform2D.Translation.easeInOut = true;
            Light2D glow = PointLight("Platform Glow", go.transform, center + Vector2.down * 0.4f, Curse, 0.6f, 2.2f);
            glow.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            return go;
        }

        private static void Column(Transform parent, float x, float baseY, int shafts, Dictionary<string, Sprite> tiles, Color tint, float width = 1f, int order = -10)
        {
            var root = new GameObject($"Column_{x:0.#}").transform;
            root.SetParent(parent, false);
            Material lit = Lit;
            float h = 1f;
            TiledSprite("Base", root, tiles.GetValueOrDefault("column_base"), new Rect(x - width / 2f, baseY, width, h), "Midground", order, lit, tint);
            TiledSprite("Shaft", root, tiles.GetValueOrDefault("column_shaft"), new Rect(x - width / 2f, baseY + h, width, shafts), "Midground", order, lit, tint);
            TiledSprite("Capital", root, tiles.GetValueOrDefault("column_capital"), new Rect(x - width / 2f, baseY + h + shafts, width, h), "Midground", order, lit, tint);
        }

        private static GameObject Prop(string name, Transform parent, Sprite sprite, Vector2 position, string layer, int order, Material material, Color? tint = null, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            if (sprite != null) Renderer(go, sprite, layer, order, material, tint);
            return go;
        }

        private static void CandleProp(Transform parent, Vector2 position, Dictionary<string, Sprite> tiles, Color tint)
        {
            Prop("Candelabra", parent, tiles.GetValueOrDefault("candelabra"), position, "Midground", -12, Lit, tint);
            Light2D candle = PointLight("Candle Light", parent, position + Vector2.up * 1.75f, Candle, 1.2f, 4.5f);
            candle.gameObject.AddComponent<LightFlicker2D>();
        }

        private static void ParallaxBackground(Transform parent, Sprite sprite, float centerX, float cameraY, float width, Color tint, float factor = 0.9f)
        {
            if (sprite == null) return;
            var bg = new GameObject($"Background_Far (parallax {factor})");
            bg.transform.SetParent(parent, false);
            float height = sprite.rect.height / WorldPpu;
            bg.transform.position = new Vector3(centerX, cameraY - height / 2f, 0f);
            SpriteRenderer r = Renderer(bg, sprite, "Background", 0, Unlit, tint);
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            r.size = new Vector2(width, height);
            var parallax = bg.AddComponent<ParallaxLayer>();
            Set(parallax, "factor", new Vector2(factor, 1f));
        }

        /// <summary>Engranaje de fondo que gira (rotación constante con GeometricTransform2D).</summary>
        private static GameObject Gear(Transform parent, bool large, Vector2 position, float degreesPerSecond, string layer, int order, Color tint, float scale = 1f)
        {
            Sprite sprite = SheetFrame(large ? "env_clockwork_gear_large" : "env_clockwork_gear_small", "idle");
            GameObject go = Prop(large ? "Gear_Large" : "Gear_Small", parent, sprite, position, layer, order, Lit, tint, scale);
            var transform2D = go.AddComponent<GeometricTransform2D>();
            transform2D.Rotation.mode = RotationMode.Constant;
            transform2D.Rotation.angularSpeed = degreesPerSecond;
            return go;
        }

        /// <summary>Libro flotante decorativo: traslación senoidal vertical + leve balanceo.</summary>
        private static void FloatingBook(Transform parent, Vector2 position, float phase)
        {
            var go = new GameObject("Floating Book");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Renderer(go, SheetFrame("fx_orbitbook", "idle"), "Midground", -4, Lit, new Color(0.8f, 0.8f, 0.9f));
            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = Controller("fx_orbitbook", "OrbitBook");
            var transform2D = go.AddComponent<GeometricTransform2D>();
            transform2D.Translation.mode = TranslationMode.Sine;
            transform2D.Translation.amplitude = new Vector2(0f, 0.35f);
            transform2D.Translation.frequency = 0.35f;
            transform2D.Rotation.mode = RotationMode.Oscillate;
            transform2D.Rotation.amplitude = 8f;
            transform2D.Rotation.frequency = 0.25f;
            Set(transform2D, "timeOffset", phase);
        }

        #endregion

        #region Personajes y objetos

        private static GameObject AnimatedSprite(string name, Transform parent, Sprite firstFrame, RuntimeAnimatorController controller,
                                                 Vector2 localPosition, string layer, int order, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            Renderer(go, firstFrame, layer, order, material);
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return go;
        }

        private static Transform Visual(GameObject owner)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(owner.transform, false);
            visual.gameObject.layer = owner.layer;
            return visual;
        }

        private static void Hurtbox(GameObject owner, Transform parent, Vector2 size, Vector2 offset, int damage)
        {
            var hurtbox = new GameObject("Hurtbox", typeof(BoxCollider2D), typeof(ContactDamage));
            hurtbox.transform.SetParent(parent, false);
            var trigger = hurtbox.GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = size;
            trigger.offset = offset;
            var contact = hurtbox.GetComponent<ContactDamage>();
            Set(contact, "damage", damage);
            Set(contact, "ownerHealth", owner.GetComponent<Health>());
        }

        private static Health EnemyHealth(GameObject go, int max)
        {
            var health = go.AddComponent<Health>();
            Set(health, "maxHealth", max);
            Set(health, "team", Team.Enemy);
            Set(health, "invulnerabilityOnHit", 0.1f);
            return health;
        }

        private static Health CreateSpecter(Transform parent, Vector2 position)
        {
            var go = new GameObject("Enemy_SpectralLibrarian") { layer = EnemyLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.3f, 2.2f);
            box.offset = new Vector2(0f, 1.6f);
            box.isTrigger = true;
            Health health = EnemyHealth(go, 40);
            Transform visual = Visual(go);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame("enm_spectrallibrarian", "idle"),
                Controller("enm_spectrallibrarian", "SpectralLibrarian"), Vector2.zero, "Gameplay", 5, Lit);
            Hurtbox(go, go.transform, new Vector2(1.1f, 2f), new Vector2(0f, 1.6f), 12);

            // Libros en órbita: T(c) · R(ω·t) · T(r, 0), cada uno con un desfase de 120°.
            for (int i = 0; i < 3; i++)
            {
                var book = new GameObject($"Orbit Book {i}");
                book.transform.SetParent(go.transform, false);
                book.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                Renderer(book, SheetFrame("fx_orbitbook", "idle"), "Gameplay", 6, Lit);
                book.AddComponent<Animator>().runtimeAnimatorController = Controller("fx_orbitbook", "OrbitBook");
                var orbit = book.AddComponent<GeometricTransform2D>();
                orbit.Rotation.mode = RotationMode.Orbit;
                orbit.Rotation.orbitRadius = 1.5f;
                orbit.Rotation.orbitSpeed = 80f;
                orbit.Rotation.orbitFlatten = 0.55f;
                orbit.Rotation.keepUpright = true;
                Set(orbit, "timeOffset", i * 120f / 80f);
            }
            PointLight("Specter Glow", go.transform, position + new Vector2(0f, 1.6f), Moon, 0.7f, 2.4f).transform.localPosition = new Vector3(0f, 1.6f, 0f);

            var specter = go.AddComponent<Enemies.SpecterLibrarian>();
            Set(specter, "animator", sprite.GetComponent<Animator>());
            Set(specter, "visualRoot", visual);
            Set(specter, "projectilePrefab", AssetDatabase.LoadAssetAtPath<InkProjectile>($"{PrefabsRoot}/InkBolt.prefab"));
            Set(specter, "groundMask", GroundMask);
            go.AddComponent<HitFlash>();
            return health;
        }

        private static Health CreateGargoyle(Transform parent, Vector2 position, float patrolRange)
        {
            var go = new GameObject("Enemy_GargoyleKnight") { layer = EnemyLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.5f, 2.6f);
            box.offset = new Vector2(0f, 1.3f);
            box.sharedMaterial = new PhysicsMaterial2D("GargoyleNoFriction") { friction = 0f };
            Health health = EnemyHealth(go, 90);
            Transform visual = Visual(go);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame("enm_gargoyleknight", "idle"),
                Controller("enm_gargoyleknight", "GargoyleKnight"), Vector2.zero, "Gameplay", 5, Lit);
            Hurtbox(go, go.transform, new Vector2(1.4f, 2.4f), new Vector2(0f, 1.3f), 18);
            var knight = go.AddComponent<Enemies.GargoyleKnight>();
            Set(knight, "animator", sprite.GetComponent<Animator>());
            Set(knight, "visualRoot", visual);
            Set(knight, "groundMask", GroundMask);
            Set(knight, "patrolRange", patrolRange);
            go.AddComponent<HitFlash>();
            PointLight("Eye Glow", go.transform, position + new Vector2(0.3f, 2.2f), Crimson, 0.5f, 1.4f).transform.localPosition = new Vector3(0.3f, 2.2f, 0f);
            return health;
        }

        private static void CreateCheckpoint(Transform parent, Vector2 position, string id)
        {
            var go = new GameObject($"Checkpoint_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.6f, 2.6f);
            trigger.offset = new Vector2(0f, 1.3f);
            GameObject sprite = AnimatedSprite("Candle", go.transform, SheetFrame("prp_checkpoint", "unlit"),
                Controller("prp_checkpoint", "Checkpoint"), Vector2.zero, "Gameplay", 2, Lit);
            Light2D flame = PointLight("Flame Light", go.transform, position + new Vector2(0f, 2.4f), Candle, 0.15f, 0.8f);
            flame.gameObject.AddComponent<LightFlicker2D>();
            // Vela de descanso: E restaura vida y pociones, y guarda la partida en disco.
            var candle = go.AddComponent<Gameplay.RestCandle>();
            Set(candle, "checkpointId", id);
            Set(candle, "displayName", CandleName(id));
            Set(candle, "animator", sprite.GetComponent<Animator>());
            Set(candle, "flameLight", flame);
            GameObject rest = WorldLabel(go.transform, "E · Descansar", new Vector2(0f, 3.4f), Candle);
            rest.name = "Rest Prompt";
            rest.SetActive(false);
            Set(candle, "restLabel", rest);
        }

        /// <summary>Nombre legible de una vela a partir de su id (FOR_arbol → "Vela del Árbol").</summary>
        private static string CandleName(string id)
        {
            string key = id.Contains("_") ? id.Substring(id.IndexOf('_') + 1) : id;
            switch (key)
            {
                case "entrada": return "Vela de la Entrada";
                case "arbol": return "Vela del Árbol";
                case "tumbas": return "Vela de las Tumbas";
                case "abismo": return "Vela del Abismo";
                case "sello": return "Vela del Sello";
                case "cavernas": return "Vela de las Cavernas";
                case "arena": return "Vela de la Arena";
                case "galeria": return "Vela de la Galería";
                case "cripta": return "Vela de la Cripta";
                case "torre": return "Vela de la Torre";
                case "plaza": return "Vela de la Plaza";
                case "santuario": return "Vela del Santuario";
                default: return "Vela de Descanso";
            }
        }

        private static void Item(Transform parent, ItemType type, Vector2 position, string id)
        {
            (string asset, string controller, Color glow) = type switch
            {
                ItemType.LostPage => ("itm_lostpage", "LostPage", Parchment),
                ItemType.EtherFlask => ("itm_etherflask", "EtherFlask", new Color(0.45f, 0.95f, 0.85f)),
                ItemType.InkAmulet => ("itm_inkamulet", "InkAmulet", new Color(0.62f, 0.42f, 0.95f)),
                _ => ("itm_clockshard", "ClockShard", Gold),
            };

            var go = new GameObject($"Item_{type}_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.6f;
            var item = go.AddComponent<CollectibleItem>();
            Set(item, "type", type);
            Set(item, "itemId", id);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            Renderer(visual, SheetFrame(asset, "idle"), "Gameplay", 8, Unlit);
            visual.AddComponent<Animator>().runtimeAnimatorController = Controller(asset, controller);
            // Traslación senoidal (flotar) + pulso de escala.
            var transform2D = visual.AddComponent<GeometricTransform2D>();
            transform2D.Translation.mode = TranslationMode.Sine;
            transform2D.Translation.amplitude = new Vector2(0f, 0.18f);
            transform2D.Translation.frequency = 0.6f;
            transform2D.Scaling.mode = ScalingMode.Pulse;
            transform2D.Scaling.pulseMin = new Vector2(0.94f, 0.94f);
            transform2D.Scaling.pulseMax = new Vector2(1.06f, 1.06f);
            transform2D.Scaling.frequency = 1.2f;
            PointLight("Item Glow", go.transform, position, glow, 0.8f, 1.8f);
            var sparkle = go.AddComponent<SpriteSparkleEmitter>();
            sparkle.Configure(glow, 3f, new Vector2(0.8f, 0.6f), new Vector2(0f, 0.5f));
        }

        private static GameObject Npc(Transform parent, string name, string asset, string controller, Vector2 position, int facing,
                                      string speaker, string[] lines, string[] afterTruth, bool spectral)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.4f, 2.6f);
            trigger.offset = new Vector2(0f, 1.3f);
            Transform visual = Visual(go);
            visual.localScale = new Vector3(facing, 1f, 1f);
            GameObject sprite = AnimatedSprite("Sprite", visual, SheetFrame(asset, "idle"), Controller(asset, controller),
                Vector2.zero, "Gameplay", 3, spectral ? Unlit : Lit);
            if (spectral)
            {
                // Casi opaca: el rediseño ya se lee como espectral por el brillo; antes (35–75 %) se perdía.
                sprite.GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, 0.9f);
                var fade = go.AddComponent<SpectralFade>();
                Set(fade, "renderers", new Object[] { sprite.GetComponent<SpriteRenderer>() });
                Set(fade, "minAlpha", 0.78f);
                Set(fade, "maxAlpha", 0.97f);
                var floatT = visual.gameObject.AddComponent<GeometricTransform2D>();
                floatT.Translation.mode = TranslationMode.Sine;
                floatT.Translation.amplitude = new Vector2(0f, 0.15f);
                floatT.Translation.frequency = 0.3f;
                PointLight("Echo Glow", go.transform, position + Vector2.up * 1.6f, new Color(0.8f, 0.88f, 1f), 0.9f, 3f);
            }
            else
            {
                PointLight("Lantern", go.transform, position + new Vector2(0.7f * facing, 1.3f), Candle, 1f, 3f)
                    .gameObject.AddComponent<LightFlicker2D>();
            }

            GameObject indicator = WorldLabel(go.transform, "▸ E", new Vector2(0f, 3.4f), Gold);
            indicator.SetActive(false);
            var dialogue = go.AddComponent<NpcDialogue>();
            Set(dialogue, "speakerName", speaker);
            Set(dialogue, "lines", lines);
            Set(dialogue, "linesAfterTruth", afterTruth ?? Array.Empty<string>());
            Set(dialogue, "promptIndicator", indicator);
            Set(dialogue, "animator", sprite.GetComponent<Animator>());
            return go;
        }

        /// <summary>Texto TMP en el mundo (indicadores "▸ E"): 1 píxel de fuente = 1 píxel del mundo.</summary>
        private static GameObject WorldLabel(Transform parent, string text, Vector2 localPosition, Color color)
        {
            var go = new GameObject("Prompt", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FontAssetPath);
            tmp.text = text;
            tmp.fontSize = 3.125f; // em de 10 px de fuente = 10/32 u
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            ((RectTransform)go.transform).sizeDelta = new Vector2(4f, 1f);
            tmp.sortingLayerID = SortingLayer.NameToID("FX");
            tmp.sortingOrder = 50;
            go.AddComponent<GeometricTransform2D>().Translation.mode = TranslationMode.Sine;
            go.GetComponent<GeometricTransform2D>().Translation.amplitude = new Vector2(0f, 0.1f);
            go.GetComponent<GeometricTransform2D>().Translation.frequency = 1f;
            return go;
        }

        /// <summary>
        /// Viste un Sello de Memoria con la hoja animada (runas que brillan y se disuelven), un círculo de
        /// runas giratorio y una luz; alarga la barrera a 12 u para que no se pueda saltar por encima.
        /// </summary>
        private static void DressSeal(MemorySeal seal)
        {
            Transform t = seal.transform;
            foreach (string old in new[] { "SealVisual", "RuneCircle", "Seal Glow" })
            {
                Transform child = t.Find(old);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            Transform barrier = t.Find("Barrier");
            if (barrier != null)
            {
                if (barrier.TryGetComponent(out SpriteRenderer quad)) Object.DestroyImmediate(quad);
                barrier.localPosition = new Vector3(0f, 6f, 0f);
                barrier.localScale = new Vector3(1f, 12f, 1f);
            }

            GameObject visual = AnimatedSprite("SealVisual", t, SheetFrame("prp_memoryseal", "idle"),
                Controller("prp_memoryseal", "MemorySeal"), Vector2.zero, "Gameplay", 3, Lit);

            var rune = new GameObject("RuneCircle");
            rune.transform.SetParent(t, false);
            rune.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            rune.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            Renderer(rune, UiSprite("ui_rune_circle"), "Gameplay", 4, Unlit, new Color(0.56f, 0.66f, 0.95f, 0.55f));
            // Rotación constante (runas giratorias) + pulso de escala.
            var spin = rune.AddComponent<GeometricTransform2D>();
            spin.Rotation.mode = RotationMode.Constant;
            spin.Rotation.angularSpeed = 25f;
            spin.Scaling.mode = ScalingMode.Pulse;
            spin.Scaling.pulseMin = new Vector2(0.95f, 0.95f);
            spin.Scaling.pulseMax = new Vector2(1.05f, 1.05f);
            spin.Scaling.frequency = 0.5f;

            Light2D glow = PointLight("Seal Glow", t, (Vector2)t.position + Vector2.up * 3.5f, Moon, 1.3f, 5f);
            glow.transform.localPosition = new Vector3(0f, 3.5f, 0f);

            var sealVisual = seal.GetComponent<MemorySealVisual>();
            if (sealVisual == null) sealVisual = seal.gameObject.AddComponent<MemorySealVisual>();
            Set(sealVisual, "animator", visual.GetComponent<Animator>());
            Set(sealVisual, "runeCircle", rune.transform);
            Set(sealVisual, "glow", glow);
            // El sello no oculta el sprite al abrirse: la disolución termina en los postes vacíos.
            Set(seal, "sealedVisual", null);
        }

        private static MemorySeal NewSeal(Transform parent, Vector2 position, AbilityType ability, MemorySO memory, string prompt, string hint, string id = null)
        {
            var go = new GameObject("MemorySeal");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(3f, 4f);
            trigger.offset = new Vector2(0f, 2f);
            var seal = go.AddComponent<MemorySeal>();
            var barrier = new GameObject("Barrier") { layer = GroundLayer };
            barrier.transform.SetParent(go.transform, false);
            var collider = barrier.AddComponent<BoxCollider2D>();
            Set(seal, "requiredAbility", ability);
            Set(seal, "requiredMemory", memory);
            Set(seal, "prompt", prompt);
            Set(seal, "rejectedHint", hint);
            Set(seal, "blockingCollider", collider);
            if (!string.IsNullOrEmpty(id)) Set(seal, "sealId", id);
            DressSeal(seal);
            return seal;
        }

        /// <summary>Portal: círculos de runas que giran en sentidos opuestos y laten (rotación + escala).</summary>
        private static LevelExit Portal(Transform parent, Vector2 position, string target, bool startsActive, Color color)
        {
            var go = new GameObject("Portal_Exit");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.6f, 3.4f);
            trigger.offset = new Vector2(0f, 1.8f);

            var visual = new GameObject("Portal Visual");
            visual.transform.SetParent(go.transform, false);
            for (int i = 0; i < 2; i++)
            {
                var ring = new GameObject(i == 0 ? "Ring Outer" : "Ring Inner");
                ring.transform.SetParent(visual.transform, false);
                ring.transform.localPosition = new Vector3(0f, 1.9f, 0f);
                float s = i == 0 ? 3f : 2f;
                ring.transform.localScale = new Vector3(s, s, 1f);
                Renderer(ring, UiSprite("ui_rune_circle"), "Gameplay", 6 + i, Unlit, new Color(color.r, color.g, color.b, i == 0 ? 0.8f : 0.6f));
                var spin = ring.AddComponent<GeometricTransform2D>();
                spin.Rotation.mode = RotationMode.Constant;
                spin.Rotation.angularSpeed = i == 0 ? 40f : -70f;
                spin.Scaling.mode = ScalingMode.Pulse;
                spin.Scaling.pulseMin = new Vector2(0.92f, 0.92f);
                spin.Scaling.pulseMax = new Vector2(1.08f, 1.08f);
                spin.Scaling.frequency = 0.7f + i * 0.3f;
            }
            Light2D light = PointLight("Portal Light", visual.transform, position + Vector2.up * 1.9f, color, 1.6f, 5f);
            light.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            var sparkle = visual.AddComponent<SpriteSparkleEmitter>();
            sparkle.Configure(color, 8f, new Vector2(2f, 3f), new Vector2(0f, 0.8f));
            visual.transform.localPosition = Vector3.zero;

            var exit = go.AddComponent<LevelExit>();
            Set(exit, "targetScene", target ?? string.Empty);
            Set(exit, "startsActive", startsActive);
            Set(exit, "activeVisual", visual);
            return exit;
        }

        private static GameObject CreateTome(Transform parent, string name, MemorySO memory, Health guardian, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var trigger = go.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(0.8f, 1f);
            var tome = go.AddComponent<CursedTome>();
            var offset = new Vector2(0f, -1.25f);
            GameObject corrupted = AnimatedSprite("Corrupted", go.transform, SheetFrame("prp_cursedtome", "idle_float"),
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/prp_cursedtome/Tome_Corrupted.controller"), offset, "Gameplay", 4, Lit);
            PointLight("Curse Glow", corrupted.transform, position, Curse, 0.6f, 1.6f).transform.localPosition = -offset;
            GameObject purified = AnimatedSprite("Purified", go.transform, SheetFrame("prp_cursedtome", "purified"),
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/prp_cursedtome/Tome_Purified.controller"), offset, "Gameplay", 4, Lit);
            PointLight("Memory Glow", purified.transform, position, Gold, 1f, 2.6f).transform.localPosition = -offset;
            purified.SetActive(false);
            Set(tome, "memory", memory);
            Set(tome, "corruption", 20);
            Set(tome, "guardian", guardian);
            Set(tome, "corruptedVisual", corrupted);
            Set(tome, "purifiedVisual", purified);
            Set(tome, "collidersToDisable", new Object[] { trigger });
            return go;
        }

        /// <summary>Proyectil de tinta (prefab): kinemático + trigger, sprite animado y luz violeta.</summary>
        private static void BuildInkBoltPrefab()
        {
            EnsureFolder(PrefabsRoot);
            var go = new GameObject("InkBolt");
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            var circle = go.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            circle.radius = 0.28f;
            var projectile = go.AddComponent<InkProjectile>();
            Set(projectile, "groundMask", GroundMask);
            var sprite = new GameObject("Sprite");
            sprite.transform.SetParent(go.transform, false);
            Renderer(sprite, SheetFrame("fx_inkbolt", "idle"), "FX", 10, Unlit);
            sprite.AddComponent<Animator>().runtimeAnimatorController = Controller("fx_inkbolt", "InkBolt");
            var light = sprite.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = Curse;
            light.intensity = 0.9f;
            light.pointLightOuterRadius = 1.4f;
            light.pointLightInnerRadius = 0.2f;
            light.targetSortingLayers = SortingLayer.layers.Select(l => l.id).ToArray();
            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsRoot}/InkBolt.prefab");
            Object.DestroyImmediate(go);
        }

        private static void EnsureFolder(string path) => PixelArtVisuals.EnsureFolder(path);

        #endregion
    }
}

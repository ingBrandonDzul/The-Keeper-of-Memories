using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Quests;
using UnityEditor;
using UnityEngine;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Datos del RPG ligero (GDD §4.9–4.11): los 6 Amuletos, las 3 Armas y las 4 Misiones de Oakhaven como
    /// ScriptableObjects dentro de Resources (CharmManager, WeaponSystem y QuestManager los cargan por carpeta).
    /// Se pueden regenerar sin perder referencias: si el asset ya existe se reescriben sus valores.
    /// </summary>
    public static partial class KeeperGameBuilder
    {
        private const string CharmsFolder = ResourcesRoot + "/" + CharmManager.ResourcesFolder;
        private const string WeaponsFolder = ResourcesRoot + "/" + WeaponSystem.ResourcesFolder;
        private const string QuestsFolder = ResourcesRoot + "/" + QuestManager.ResourcesFolder;

        private static T DataAsset<T>(string folder, string file) where T : ScriptableObject
        {
            EnsureFolder(folder);
            string path = $"{folder}/{file}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static CharmSO CharmAsset(string id) => AssetDatabase.LoadAssetAtPath<CharmSO>($"{CharmsFolder}/{id}.asset");
        private static WeaponSO WeaponAsset(string id) => AssetDatabase.LoadAssetAtPath<WeaponSO>($"{WeaponsFolder}/{id}.asset");
        private static QuestSO QuestAsset(string id) => AssetDatabase.LoadAssetAtPath<QuestSO>($"{QuestsFolder}/{id}.asset");

        private static void BuildRpgData()
        {
            Log("Datos RPG: amuletos, armas y misiones");

            // ---------------------------------------------------------------- Amuletos (3 ranuras al empezar, hasta 8)
            void Charm(string id, string icon, string title, string text, int cost, string hex,
                       float attackSpeed = 0f, float damage = 0f, float dash = 0f, float coins = 0f, float regen = 0f,
                       int maxHealth = 0, float reduction = 0f, CharmHurtEffect onHurt = CharmHurtEffect.None,
                       float power = 0f, float radius = 2.5f)
            {
                var charm = DataAsset<CharmSO>(CharmsFolder, id);
                charm.name = id;
                charm.EditorConfigure(id, title, text, cost, PixelArtVisuals.Hex(hex), attackSpeed, damage, dash, coins, regen,
                                      maxHealth, reduction, onHurt, power, radius);
                charm.EditorSetIcon(UiSprite(icon));
                EditorUtility.SetDirty(charm);
            }

            Charm("charm_red_ribbon", "icon_airdash", "Cinta Roja Desgastada",
                  "Un jirón de la cinta que ataste al árbol. Tus esquivas y dashes llegan más lejos.", 1, "#C8283A", dash: 0.3f);
            Charm("charm_scribe_quill", "icon_glide", "Pluma del Escriba",
                  "La pluma con la que el Archivero copiaba los nombres. Tu espada encadena golpes más deprisa.", 2, "#EDE0BF",
                  attackSpeed: 0.2f);
            Charm("charm_amber_tear", "icon_heart", "Lágrima de Ámbar",
                  "Resina antigua que aún guarda calor. Tras unos segundos sin recibir daño recuperas vida poco a poco.", 2,
                  "#E8A050", regen: 0.5f);
            Charm("charm_thorn_echo", "icon_resonance", "Eco de Espinas",
                  "Las raíces del bosque recuerdan el dolor. Al recibir un golpe estalla una onda de espinas a tu alrededor.", 2,
                  "#5E9A58", onHurt: CharmHurtEffect.ThornBurst, power: 15f, radius: 2.5f);
            Charm("charm_oath_seal", "icon_memory", "Sello del Juramento",
                  "El lacre de una promesa cumplida. Más daño y las Monedas de Memoria rinden mucho más.", 3, "#E8C468",
                  damage: 0.1f, coins: 0.4f);
            Charm("charm_iron_heart", "icon_level", "Corazón de Hierro",
                  "Un corazón de forja que late despacio. Más vida máxima y recibes menos daño.", 3, "#8A8FA0",
                  maxHealth: 30, reduction: 0.15f);

            // ---------------------------------------------------------------- Armas (C / R3 para cambiar en tiempo real)
            void Weapon(string id, string title, string text, string hex, int damage, float speed, float reach, float hitStop,
                        float knockback, float perUpgrade)
            {
                var weapon = DataAsset<WeaponSO>(WeaponsFolder, id);
                weapon.name = id;
                weapon.EditorConfigure(id, title, text, PixelArtVisuals.Hex(hex), damage, speed, reach, hitStop, knockback, perUpgrade);
                weapon.EditorSetIcon(UiSprite("icon_sword"));
                EditorUtility.SetDirty(weapon);
            }

            Weapon(WeaponSystem.DefaultWeaponId, "Espada del Juramento",
                   "La hoja con la que juraste volver. Equilibrada: ni lenta ni frágil.", "#C9D2E3", 10, 1f, 1.8f, 0.05f, 3.5f, 0.12f);
            Weapon("ash_scythe", "Guadaña de Ceniza",
                   "Forjada con la ceniza del primer incendio del Archivo. Alcance enorme y golpes que derriban, pero lenta.",
                   "#A86BEB", 14, 0.75f, 2.9f, 0.08f, 6f, 0.12f);
            Weapon("silver_daggers", "Dagas de Plata",
                   "Un par de dagas de la guardia de Oakhaven. Muy rápidas y de alcance corto: castigan a quien se queda cerca.",
                   "#8FE3D0", 6, 1.6f, 1.1f, 0.03f, 2f, 0.1f);

            // ---------------------------------------------------------------- Misiones de Oakhaven
            void Quest(string id, string title, string text, string giver, QuestObjective type, string target, int amount,
                       bool consume, string[] offer, string[] progress, string[] complete, int coins, string charm = null,
                       string weapon = null, int slots = 0, int potionCapacity = 0, int score = 250)
            {
                var quest = DataAsset<QuestSO>(QuestsFolder, id);
                quest.name = id;
                quest.EditorConfigure(id, title, text, giver, type, target, amount, consume, offer, progress, complete, coins,
                                      charm != null ? CharmAsset(charm) : null, weapon != null ? WeaponAsset(weapon) : null,
                                      slots, potionCapacity, score);
                EditorUtility.SetDirty(quest);
            }

            Quest("quest_villager_locket", "El Relicario de la Aldeana",
                  "Marta perdió el relicario con el retrato de su hija en el Bosque de los Susurros. Búscalo entre las raíces.",
                  "Marta, la Aldeana", QuestObjective.Deliver, MaterialBag.VillagerLocket, 1, true,
                  new[]
                  {
                      "Guardián... ¿de verdad eres tú? Pensé que el castillo te había tragado como a todos.",
                      "Perdí mi relicario en el bosque, cuando huíamos de las raíces que caminan. Dentro está el retrato de mi hija.",
                      "Es lo único que me queda de ella. Si lo encuentras... tráemelo, por favor.",
                  },
                  new[] { "El relicario brillaba como una lágrima de oro. Lo perdí cerca de las tumbas del bosque." },
                  new[]
                  {
                      "Mi relicario... Aún huele a ella.",
                      "Tú también perdiste a alguien, ¿verdad? Lo veo en tus ojos. Toma: era de mi marido. Que te dé suerte.",
                  },
                  120, charm: "charm_amber_tear", score: 400);

            Quest("quest_star_iron", "Hierro Estelar para el Herrero",
                  "Bram, el Herrero, necesita Hierro Estelar del bosque para volver a encender su fragua.",
                  "Bram, el Herrero", QuestObjective.Collect, MaterialBag.StarIron, 3, true,
                  new[]
                  {
                      "La fragua lleva años fría. Sin Hierro Estelar no puedo templar nada que aguante a esas bestias.",
                      "En el bosque hay rocas caídas del cielo, con cristales azules. Tráeme tres trozos.",
                      "Y a cambio te forjaré algo que la Espada del Juramento envidiará.",
                  },
                  new[] { "Llevas {progress}. Tres trozos, Guardián: el bosque los esconde junto a las raíces." },
                  new[]
                  {
                      "¡Por las barbas de mi padre! Escucha cómo canta el metal.",
                      "Con esto forjé un par de dagas de plata para la guardia que nunca volvió. Ahora son tuyas.",
                  },
                  80, weapon: "silver_daggers", score: 350);

            Quest("quest_moon_flowers", "Flores de Luna para la Herbolaria",
                  "Ilse, la Herbolaria, necesita Flores de Luna del Bosque de los Susurros para sus elixires.",
                  "Ilse, la Herbolaria", QuestObjective.Collect, MaterialBag.MoonFlower, 4, true,
                  new[]
                  {
                      "Las Flores de Luna solo abren de noche, en el bosque. Su brillo cura heridas que ninguna hierba cierra.",
                      "Tráeme cuatro y te coseré una bolsa nueva para tus Pociones de Éter.",
                  },
                  new[] { "Llevas {progress}. Búscalas donde la luz de la luna toca el suelo." },
                  new[]
                  {
                      "Qué pétalos tan blancos... aún están frías.",
                      "Aquí tienes la bolsa: cabe una poción más. Y llévate también estas monedas, las vas a necesitar.",
                  },
                  100, potionCapacity: 1, score: 350);

            Quest("quest_restless_roots", "Raíces Inquietas",
                  "El anciano Tobías pide que acabes con los Root Stalkers que acechan el camino del bosque.",
                  "Tobías, el Anciano", QuestObjective.Defeat, "root_stalker", 5, false,
                  new[]
                  {
                      "Las raíces del bosque se levantan y caminan. Se llevaron a mi nieto cuando fue a por leña.",
                      "Dicen que el Devorador les dio hambre de recuerdos. Acaba con cinco de esas cosas, Guardián.",
                  },
                  new[] { "Llevas {progress}. Se esconden bajo tierra: espera a que asomen las astas." },
                  new[]
                  {
                      "El camino vuelve a estar en silencio. Gracias, muchacho.",
                      "Este sello era de la orden de los Guardianes. Te dejará llevar un amuleto más.",
                  },
                  150, slots: 1, score: 500);

            AssetDatabase.SaveAssets();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using KeeperOfMemories.Quests;
using UnityEngine;

namespace KeeperOfMemories.UI
{
    /// <summary>
    /// Pantalla de Equipo (Inventario › casilla del arma › Confirmar): elegir arma, equipar y quitar amuletos
    /// según las ranuras libres, leer el diario de misiones y ver los materiales. Usa <see cref="ChoiceMenuUI"/>.
    /// </summary>
    public static class EquipmentMenuUI
    {
        public static void Open() =>
            ChoiceMenuUI.Show("Equipo del Guardián", Summary(), RootOptions);

        private static string Summary()
        {
            WeaponSO weapon = WeaponSystem.Equipped;
            int level = WeaponSystem.GetUpgradeLevel(weapon);
            return $"{weapon.DisplayName}{(level > 0 ? $" +{level}" : string.Empty)}  ·  Amuletos {CharmManager.UsedSlots}/{CharmManager.Slots} ranuras" +
                   $"  ·  {PlayerProgress.Coins} monedas";
        }

        private static IReadOnlyList<ChoiceOption> RootOptions()
        {
            int active = QuestManager.Active.Count();
            return new List<ChoiceOption>
            {
                new ChoiceOption("Armas", OpenWeapons, "Cambia de arma. También en tiempo real con C (clic del stick derecho).",
                                 $"{WeaponSystem.Owned.Count}/{Mathf.Max(WeaponSystem.Owned.Count, WeaponSystem.Catalog.Count)}"),
                new ChoiceOption("Amuletos", OpenCharms,
                                 "Cada amuleto ocupa ranuras. Empiezas con 3 y puedes llegar a 8 con misiones y cofres.",
                                 $"{CharmManager.UsedSlots}/{CharmManager.Slots} ranuras"),
                new ChoiceOption("Diario de misiones", OpenQuests, "Encargos de los aldeanos de Oakhaven.",
                                 active > 0 ? $"{active} en curso" : string.Empty),
                new ChoiceOption("Materiales", OpenMaterials, "Hierro Estelar, Flores de Luna y recuerdos que llevas encima."),
                new ChoiceOption("Cerrar", null, null, null, true, true),
            };
        }

        #region Armas

        private static void OpenWeapons() =>
            ChoiceMenuUI.Show("Armas", "Confirmar para empuñarla", WeaponOptions, Open);

        private static IReadOnlyList<ChoiceOption> WeaponOptions()
        {
            var options = new List<ChoiceOption>();
            IReadOnlyList<WeaponSO> catalog = WeaponSystem.Catalog.Count > 0 ? WeaponSystem.Catalog : WeaponSystem.Owned;
            foreach (WeaponSO weapon in catalog)
            {
                if (weapon == null) continue;
                bool owned = WeaponSystem.IsOwned(weapon);
                bool equipped = WeaponSystem.IsEquipped(weapon);
                int level = WeaponSystem.GetUpgradeLevel(weapon);
                WeaponSO target = weapon;
                options.Add(new ChoiceOption(
                    owned ? (level > 0 ? $"{weapon.DisplayName} +{level}" : weapon.DisplayName) : "??? (sin encontrar)",
                    () => WeaponSystem.Equip(target),
                    owned ? $"{weapon.Description}\n{weapon.StatSummary(level)}" : "Está en algún cofre del mundo.",
                    equipped ? "Empuñada" : string.Empty, owned, false, owned ? weapon.Tint : (Color?)null));
            }
            options.Add(new ChoiceOption("Volver", Open));
            return options;
        }

        #endregion

        #region Amuletos

        private static void OpenCharms() =>
            ChoiceMenuUI.Show("Amuletos", CharmSubtitle(), CharmOptions, Open);

        private static string CharmSubtitle() =>
            $"Ranuras {CharmManager.UsedSlots}/{CharmManager.Slots} (máximo {CharmManager.MaxSlots})  ·  Confirmar equipa o quita";

        private static IReadOnlyList<ChoiceOption> CharmOptions()
        {
            var options = new List<ChoiceOption>();
            IEnumerable<CharmSO> list = CharmManager.Catalog.Count > 0 ? CharmManager.Catalog : CharmManager.Owned;
            foreach (CharmSO charm in list)
            {
                if (charm == null) continue;
                bool owned = CharmManager.IsOwned(charm);
                bool equipped = CharmManager.IsEquipped(charm);
                CharmSO target = charm;
                options.Add(new ChoiceOption(
                    owned ? charm.DisplayName : "??? (sin encontrar)",
                    () =>
                    {
                        if (!CharmManager.ToggleEquip(target, out string reason)) ChoiceMenuUI.Flash(reason);
                    },
                    owned ? $"{charm.Description}\n{charm.EffectSummary}  ·  {charm.SlotCost} ranura(s)" : "Un cofre, un encargo… sigue buscando.",
                    equipped ? $"Equipado {charm.SlotCost}" : $"{charm.SlotCost} ranura(s)", owned, false,
                    owned ? charm.Tint : (Color?)null));
            }
            options.Add(new ChoiceOption("Volver", Open));
            return options;
        }

        #endregion

        #region Misiones y materiales

        private static void OpenQuests() =>
            ChoiceMenuUI.Show("Diario de misiones", "Encargos aceptados y cumplidos", QuestOptions, Open);

        private static IReadOnlyList<ChoiceOption> QuestOptions()
        {
            var options = new List<ChoiceOption>();
            foreach (QuestSO quest in QuestManager.Active)
            {
                bool ready = QuestManager.CanTurnIn(quest);
                options.Add(new ChoiceOption(quest.Title, null,
                    $"{quest.Description}\n{QuestManager.Objective(quest)}  ·  Recompensa: {quest.RewardSummary}",
                    ready ? "¡Lista!" : QuestManager.ProgressLabel(quest), true, false,
                    ready ? new Color(0.55f, 0.95f, 0.7f) : (Color?)null));
            }
            foreach (QuestSO quest in QuestManager.Completed)
                options.Add(new ChoiceOption(quest.Title, null, $"Cumplida. {quest.GiverName} te lo agradece.", "Cumplida", false));
            if (options.Count == 0)
                options.Add(new ChoiceOption("Sin encargos todavía", null, "Habla con los aldeanos de Oakhaven.", null, false));
            options.Add(new ChoiceOption("Volver", Open));
            return options;
        }

        private static void OpenMaterials() =>
            ChoiceMenuUI.Show("Materiales", "Lo que llevas en el morral", MaterialOptions, Open);

        private static IReadOnlyList<ChoiceOption> MaterialOptions()
        {
            var options = MaterialBag.All.Where(p => p.Value > 0)
                .Select(p => new ChoiceOption(MaterialBag.DisplayName(p.Key), null, MaterialDescription(p.Key), $"x{p.Value}"))
                .ToList();
            if (options.Count == 0)
                options.Add(new ChoiceOption("Morral vacío", null, "El Bosque de los Susurros esconde Hierro Estelar y Flores de Luna.", null, false));
            options.Add(new ChoiceOption("Volver", Open));
            return options;
        }

        private static string MaterialDescription(string id)
        {
            switch (id)
            {
                case MaterialBag.StarIron: return "Metal caído del cielo. El Herrero lo usa para forjar tus armas.";
                case MaterialBag.MoonFlower: return "Florece solo bajo la luna. La Herbolaria destila con ella sus pociones.";
                case MaterialBag.VillagerLocket: return "Un relicario con un retrato borroso. Alguien en la aldea lo echa de menos.";
                default: return string.Empty;
            }
        }

        #endregion
    }
}

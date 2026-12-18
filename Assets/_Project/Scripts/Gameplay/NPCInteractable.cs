using System;
using System.Collections.Generic;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Quests;
using KeeperOfMemories.UI;
using TMPro;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    public enum NpcRole
    {
        /// <summary>Aldeano: conversa y, si tiene un encargo, lo ofrece y lo recibe.</summary>
        Villager = 0,
        /// <summary>Herrero: forja el arma equipada (más daño) a cambio de monedas y Hierro Estelar.</summary>
        Blacksmith = 1,
        /// <summary>Herbolaria: agranda la bolsa de pociones y hace que curen más.</summary>
        Herbalist = 2,
    }

    /// <summary>
    /// Habitante de Oakhaven con el que se interactúa (E / Y). Habla con el DialogueUI, ofrece y entrega su
    /// misión secundaria (QuestManager) y, si es Herrero o Herbolaria, abre su menú de servicios
    /// (ChoiceMenuUI). Sobre la cabeza muestra "!" si tiene un encargo nuevo y "?" si ya puedes entregarlo.
    /// </summary>
    public class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private NpcRole role = NpcRole.Villager;
        [SerializeField] private string speakerName = "Aldeana";
        [SerializeField] private Color nameColor = new Color(0.91f, 0.77f, 0.41f);
        [SerializeField, TextArea(2, 5)] private string[] greetingLines = { "..." };
        [Tooltip("Opcional: lo que dice cuando su encargo ya está cumplido.")]
        [SerializeField, TextArea(2, 5)] private string[] afterQuestLines = Array.Empty<string>();
        [SerializeField] private QuestSO quest;

        [Header("Herrero")]
        [SerializeField, Min(0)] private int forgeBaseCost = 60;
        [SerializeField, Min(0)] private int forgeCostPerLevel = 45;
        [Tooltip("Hierro Estelar por nivel de forja (el primer nivel solo cuesta monedas).")]
        [SerializeField, Min(0)] private int starIronPerLevel = 1;

        [Header("Herbolaria")]
        [SerializeField, Min(0)] private int capacityBaseCost = 80;
        [SerializeField, Min(0)] private int capacityCostPerLevel = 60;
        [Tooltip("Flores de Luna por cada casilla extra de la bolsa.")]
        [SerializeField, Min(0)] private int moonFlowersPerCapacity = 1;
        [SerializeField, Min(0)] private int healBaseCost = 60;
        [SerializeField, Min(0)] private int healCostPerLevel = 40;

        [Header("Presentación")]
        [SerializeField] private string prompt = "Hablar";
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private TMP_Text questMarker;
        [SerializeField, Min(0.5f)] private float promptRadius = 2.4f;
        [Tooltip("Animator opcional: estado 'talk' mientras habla, 'idle' después.")]
        [SerializeField] private Animator animator;

        private bool _busy;
        private bool _greeted;
        private float _readyAt;

        public NpcRole Role => role;
        public QuestSO Quest => quest;
        public string InteractionPrompt => prompt;

        public bool CanInteract(GameObject interactor) =>
            !_busy && Time.unscaledTime >= _readyAt && !ChoiceMenuUI.IsOpen &&
            (!DialogueUI.HasInstance || !DialogueUI.Instance.IsOpen);

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;

            if (quest != null && QuestManager.CanTurnIn(quest))
            {
                Say(quest.CompleteLines, () =>
                {
                    QuestManager.TurnIn(quest);
                    if (role != NpcRole.Villager) OpenServices();
                });
                return;
            }

            if (role == NpcRole.Villager)
            {
                TalkAboutQuest(null);
                return;
            }

            if (!_greeted)
            {
                _greeted = true;
                Say(greetingLines, OpenServices);
            }
            else OpenServices();
        }

        #region Diálogo y misión

        /// <summary>Ofrece, recuerda o agradece la misión según su estado; sin misión, solo saluda.</summary>
        private void TalkAboutQuest(Action then)
        {
            if (quest == null)
            {
                Say(greetingLines, then);
                return;
            }
            switch (QuestManager.GetState(quest))
            {
                case QuestState.NotStarted:
                    Say(quest.OfferLines, () =>
                    {
                        QuestManager.Start(quest);
                        then?.Invoke();
                    });
                    break;
                case QuestState.Active:
                    string progress = QuestManager.ProgressLabel(quest);
                    var lines = new List<string>();
                    foreach (string line in quest.ProgressLines) lines.Add(line.Replace("{progress}", progress));
                    Say(lines.ToArray(), then);
                    break;
                case QuestState.ReadyToTurnIn:
                    Say(quest.CompleteLines, () =>
                    {
                        QuestManager.TurnIn(quest);
                        then?.Invoke();
                    });
                    break;
                default:
                    Say(afterQuestLines != null && afterQuestLines.Length > 0 ? afterQuestLines : greetingLines, then);
                    break;
            }
        }

        private void Say(string[] lines, Action then)
        {
            if (lines == null || lines.Length == 0 || !DialogueUI.HasInstance)
            {
                if (lines != null && lines.Length > 0) GameNotifications.Post(speakerName, lines[0]);
                then?.Invoke();
                return;
            }
            _busy = true;
            Play("talk");
            DialogueUI.Instance.Open(speakerName, nameColor, lines, () =>
            {
                _busy = false;
                _readyAt = Time.unscaledTime + 0.3f;
                Play("idle");
                then?.Invoke();
            });
        }

        #endregion

        #region Servicios

        private void OpenServices()
        {
            string title = role == NpcRole.Blacksmith ? $"Forja de {speakerName}" : $"Botica de {speakerName}";
            ChoiceMenuUI.Show(title, Wallet(), ServiceOptions, () => _readyAt = Time.unscaledTime + 0.3f);
        }

        private static string Wallet() =>
            $"Monedas {PlayerProgress.Coins}  ·  Hierro Estelar {MaterialBag.Count(MaterialBag.StarIron)}  ·  " +
            $"Flores de Luna {MaterialBag.Count(MaterialBag.MoonFlower)}";

        private IReadOnlyList<ChoiceOption> ServiceOptions()
        {
            var options = new List<ChoiceOption>();
            if (role == NpcRole.Blacksmith) AddForgeOptions(options);
            else AddHerbalistOptions(options);

            if (quest != null)
            {
                QuestState state = QuestManager.GetState(quest);
                string tag = state == QuestState.NotStarted ? "Nuevo" : state == QuestState.ReadyToTurnIn ? "¡Listo!"
                           : state == QuestState.Active ? QuestManager.ProgressLabel(quest) : "Cumplido";
                options.Add(new ChoiceOption($"Encargo: {quest.Title}", () => TalkAboutQuest(OpenServices),
                    $"{quest.Description}\nRecompensa: {quest.RewardSummary}", tag, true, true));
            }
            options.Add(new ChoiceOption("Hablar", () => Say(greetingLines, OpenServices), null, null, true, true));
            options.Add(new ChoiceOption("Despedirse", () => _readyAt = Time.unscaledTime + 0.3f, null, null, true, true));
            return options;
        }

        private void AddForgeOptions(List<ChoiceOption> options)
        {
            foreach (WeaponSO weapon in WeaponSystem.Owned)
            {
                int level = WeaponSystem.GetUpgradeLevel(weapon);
                WeaponSO target = weapon;
                if (!WeaponSystem.CanUpgrade(weapon))
                {
                    options.Add(new ChoiceOption($"{weapon.DisplayName} +{level}", null,
                        "Ya no admite más forja: la hoja está en su mejor momento.", "Máximo", false));
                    continue;
                }
                int coins = ForgeCost(level);
                int iron = ForgeIron(level);
                string price = iron > 0 ? $"{coins} mon. + {iron} hierro" : $"{coins} mon.";
                options.Add(new ChoiceOption($"Forjar {weapon.DisplayName} +{level} ▸ +{level + 1}", () => Forge(target),
                    $"Daño del primer golpe {weapon.DamageAtLevel(level)} ▸ {weapon.DamageAtLevel(level + 1)}  ·  " +
                    $"cuesta {coins} monedas{(iron > 0 ? $" y {iron} Hierro Estelar" : string.Empty)}.",
                    price, true));
            }
        }

        private int ForgeCost(int level) => forgeBaseCost + forgeCostPerLevel * level;
        private int ForgeIron(int level) => level == 0 ? 0 : starIronPerLevel;

        private void Forge(WeaponSO weapon)
        {
            int level = WeaponSystem.GetUpgradeLevel(weapon);
            int coins = ForgeCost(level);
            int iron = ForgeIron(level);
            if (PlayerProgress.Coins < coins) { ChoiceMenuUI.Flash($"Te faltan {coins - PlayerProgress.Coins} monedas."); return; }
            if (MaterialBag.Count(MaterialBag.StarIron) < iron)
            {
                ChoiceMenuUI.Flash("Falta Hierro Estelar: lo esconde el Bosque de los Susurros.");
                return;
            }
            PlayerProgress.TrySpendCoins(coins);
            MaterialBag.TrySpend(MaterialBag.StarIron, iron);
            WeaponSystem.Upgrade(weapon);
            AudioManager.PlaySfx(Sfx.SwordClang3, 1f, 0.85f);
            AudioManager.PlaySfx(Sfx.HeavyStep, 0.6f, 1.3f);
            ChoiceMenuUI.Flash($"{weapon.DisplayName} +{WeaponSystem.GetUpgradeLevel(weapon)}: daño {weapon.DamageAtLevel(WeaponSystem.GetUpgradeLevel(weapon))}.");
        }

        private void AddHerbalistOptions(List<ChoiceOption> options)
        {
            int capLevel = PlayerProgress.PotionCapacityUpgrades;
            if (capLevel < PlayerProgress.MaxPotionCapacityUpgrades)
            {
                int coins = capacityBaseCost + capacityCostPerLevel * capLevel;
                options.Add(new ChoiceOption($"Bolsa más grande ({PlayerProgress.MaxPotions} ▸ {PlayerProgress.MaxPotions + 1})",
                    () => BuyCapacity(coins),
                    $"Una casilla más para Pociones de Éter. Cuesta {coins} monedas y {moonFlowersPerCapacity} Flor de Luna.",
                    $"{coins} mon. + {moonFlowersPerCapacity} flor"));
            }
            else options.Add(new ChoiceOption("Bolsa más grande", null, "Tu bolsa ya no da para más.", "Máximo", false));

            int healLevel = PlayerProgress.PotionHealUpgrades;
            if (healLevel < PlayerProgress.MaxPotionHealUpgrades)
            {
                int coins = healBaseCost + healCostPerLevel * healLevel;
                options.Add(new ChoiceOption($"Destilado potente ({PlayerProgress.PotionHeal} ▸ {PlayerProgress.PotionHeal + PlayerProgress.PotionHealPerUpgrade} PV)",
                    () => BuyHeal(coins), $"Cada poción cura {PlayerProgress.PotionHealPerUpgrade} PV más. Cuesta {coins} monedas.",
                    $"{coins} mon."));
            }
            else options.Add(new ChoiceOption("Destilado potente", null, "No se puede destilar más fuerte.", "Máximo", false));

            options.Add(new ChoiceOption("Rellenar la bolsa", BuyRefill,
                $"Llena la bolsa de pociones ({PlayerProgress.Potions}/{PlayerProgress.MaxPotions}) por {RefillCost} monedas.",
                PlayerProgress.PotionsFull ? "Llena" : $"{RefillCost} mon.", !PlayerProgress.PotionsFull));
        }

        private int RefillCost => Mathf.Max(0, PlayerProgress.MaxPotions - PlayerProgress.Potions) * (PlayerProgress.PotionPrice - 5);

        private void BuyCapacity(int coins)
        {
            if (PlayerProgress.Coins < coins) { ChoiceMenuUI.Flash($"Te faltan {coins - PlayerProgress.Coins} monedas."); return; }
            if (MaterialBag.Count(MaterialBag.MoonFlower) < moonFlowersPerCapacity)
            {
                ChoiceMenuUI.Flash("Necesito una Flor de Luna: crecen en los claros del bosque.");
                return;
            }
            PlayerProgress.TrySpendCoins(coins);
            MaterialBag.TrySpend(MaterialBag.MoonFlower, moonFlowersPerCapacity);
            PlayerProgress.UpgradePotionCapacity();
            AudioManager.PlaySfx(Sfx.Heal);
            ChoiceMenuUI.Flash($"Tu bolsa guarda ahora {PlayerProgress.MaxPotions} pociones.");
        }

        private void BuyHeal(int coins)
        {
            if (!PlayerProgress.TrySpendCoins(coins)) { ChoiceMenuUI.Flash($"Te faltan {coins - PlayerProgress.Coins} monedas."); return; }
            PlayerProgress.UpgradePotionHeal();
            AudioManager.PlaySfx(Sfx.PotionDrink, 0.7f, 1.1f);
            ChoiceMenuUI.Flash($"Cada poción cura ahora {PlayerProgress.PotionHeal} PV.");
        }

        private void BuyRefill()
        {
            int cost = RefillCost;
            if (!PlayerProgress.TrySpendCoins(cost)) { ChoiceMenuUI.Flash($"Te faltan {cost - PlayerProgress.Coins} monedas."); return; }
            PlayerProgress.RefillPotions();
            AudioManager.PlaySfx(Sfx.Heal);
            ChoiceMenuUI.Flash("Bolsa llena.");
        }

        #endregion

        #region Presentación

        private void Update()
        {
            Transform player = PlayerEvents.PlayerTransform;
            bool near = player != null && !_busy &&
                        ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude < promptRadius * promptRadius;
            if (promptIndicator != null && promptIndicator.activeSelf != near) promptIndicator.SetActive(near);

            if (questMarker == null) return;
            string marker = string.Empty;
            if (quest != null)
            {
                QuestState state = QuestManager.GetState(quest);
                marker = state == QuestState.NotStarted ? "!" : state == QuestState.ReadyToTurnIn ? "?" : string.Empty;
            }
            if (questMarker.text != marker) questMarker.text = marker;
        }

        private void Play(string state)
        {
            if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state)))
                animator.Play(state, 0, 0f);
        }

        #endregion
    }
}

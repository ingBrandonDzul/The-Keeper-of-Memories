using System;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Memories
{
    public enum CastleZone
    {
        SunkenArchives = 0,
        HallOfForgottenVows = 1,
        ClockworkScriptorium = 2,
        SanctumOfTheDevourer = 3,
        WhisperingTree = 4,
    }

    public enum MemoryKind
    {
        /// <summary>Recuerdo central: Libro Maldito mayor, con habilidad y jefe guardián.</summary>
        CursedTome = 0,
        /// <summary>Lore opcional; suele dar PV máximos.</summary>
        LoosePage = 1,
    }

    /// <summary>
    /// Un recuerdo recuperable. Datos de diseño de solo lectura en ejecución: el estado de "desbloqueado"
    /// vive en el MemoryManager, nunca aquí (los cambios en Play a un asset persisten en el Editor).
    /// </summary>
    [CreateAssetMenu(fileName = "MEM_NewMemory", menuName = "Keeper of Memories/Memory", order = 0)]
    public class MemorySO : ScriptableObject
    {
        [Header("Identidad")]
        [Tooltip("Id estable para el guardado. No lo cambies tras publicar: las partidas lo referencian.")]
        [SerializeField] private string memoryId;
        [SerializeField] private string title;
        [SerializeField] private MemoryKind kind = MemoryKind.CursedTome;
        [SerializeField] private CastleZone zone;
        [Tooltip("Orden cronológico en la vida del protagonista (para el diario de memorias).")]
        [SerializeField, Min(0)] private int chronologicalOrder;

        [Header("Libro Maldito")]
        [SerializeField] private string tomeName;

        [Header("Narrativa")]
        [SerializeField, TextArea(2, 6)] private string[] lines = Array.Empty<string>();
        [SerializeField] private Sprite illustration;
        [SerializeField] private AudioClip stinger;

        [Header("Progresión")]
        [SerializeField] private AbilityType[] grantedAbilities = Array.Empty<AbilityType>();
        [SerializeField, Min(0)] private int bonusMaxHealth;
        [Tooltip("Cuenta para la Revelación: al reunir todos los recuerdos marcados se dispara MemoryEvents.TruthRevealed.")]
        [SerializeField] private bool requiredForTruth = true;

        public string Id => string.IsNullOrEmpty(memoryId) ? name : memoryId;
        public string Title => title;
        public MemoryKind Kind => kind;
        public CastleZone Zone => zone;
        public int ChronologicalOrder => chronologicalOrder;
        public string TomeName => tomeName;
        public string[] Lines => lines;
        public Sprite Illustration => illustration;
        public AudioClip Stinger => stinger;
        public AbilityType[] GrantedAbilities => grantedAbilities;
        public int BonusMaxHealth => bonusMaxHealth;
        public bool RequiredForTruth => requiredForTruth;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(memoryId)) memoryId = name;
        }

#if UNITY_EDITOR
        /// <summary>Solo para herramientas de Editor que generan contenido de ejemplo.</summary>
        public void EditorConfigure(string id, string memoryTitle, MemoryKind memoryKind, CastleZone memoryZone,
                                    int order, string tome, string[] narrativeLines, AbilityType[] abilities,
                                    int bonusHealth, bool countsForTruth)
        {
            memoryId = id;
            title = memoryTitle;
            kind = memoryKind;
            zone = memoryZone;
            chronologicalOrder = order;
            tomeName = tome;
            lines = narrativeLines ?? Array.Empty<string>();
            grantedAbilities = abilities ?? Array.Empty<AbilityType>();
            bonusMaxHealth = bonusHealth;
            requiredForTruth = countsForTruth;
        }
#endif
    }
}

namespace KeeperOfMemories.Core
{
    /// <summary>Habilidades de progresión Metroidvania. Solo se obtienen purificando Libros Malditos.</summary>
    public enum AbilityType
    {
        None = 0,
        Backdash = 1,
        DoubleJump = 2,
        PageGlide = 3,
        AirDash = 4,
        MemoryResonance = 5,
    }

    public static class AbilityTypeExtensions
    {
        public static string DisplayName(this AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Backdash: return "Backdash";
                case AbilityType.DoubleJump: return "Doble Salto";
                case AbilityType.PageGlide: return "Planeo de Páginas";
                case AbilityType.AirDash: return "Air Dash";
                case AbilityType.MemoryResonance: return "Resonancia de Memoria";
                default: return string.Empty;
            }
        }

        public static string Description(this AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Backdash: return "Dash en el suelo: retrocede sin girarte. Cancela la recuperación de un ataque.";
                case AbilityType.DoubleJump: return "Pulsa Salto en el aire para saltar otra vez.";
                case AbilityType.PageGlide: return "Sin saltos restantes, mantén Salto en el aire para planear.";
                case AbilityType.AirDash: return "Dash en el aire: avanza en horizontal, una vez por salto.";
                case AbilityType.MemoryResonance: return "Interactúa con los Sellos de Memoria para abrirlos.";
                default: return string.Empty;
            }
        }
    }
}

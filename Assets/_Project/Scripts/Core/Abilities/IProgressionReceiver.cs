namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Lo que el sistema de memorias necesita del jugador, sin depender del namespace Player.
    /// Lo implementa <c>PlayerAbilities</c>.
    /// </summary>
    public interface IProgressionReceiver
    {
        bool HasAbility(AbilityType ability);
        void GrantAbility(AbilityType ability);

        /// <summary>Idempotente: recibe el total de PV extra acumulado, no un incremento.</summary>
        void SetBonusMaxHealth(int totalBonus);
    }
}

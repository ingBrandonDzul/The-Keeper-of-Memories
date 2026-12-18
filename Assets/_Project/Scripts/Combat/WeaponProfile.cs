namespace KeeperOfMemories.Combat
{
    /// <summary>
    /// Cómo modifica el arma equipada cada golpe cuerpo a cuerpo, en factores sobre el combo base (la Espada del
    /// Juramento = todo 1). Lo calcula <c>WeaponSystem</c> a partir de un <c>WeaponSO</c> y lo aplica
    /// <c>PlayerCombat</c>: así el combate no depende de los assets de equipo.
    /// </summary>
    public readonly struct WeaponProfile
    {
        /// <summary>Daño de cada golpe del combo (incluye las mejoras del Herrero).</summary>
        public readonly float DamageFactor;
        /// <summary>Velocidad de las fases del golpe: >1 golpes más rápidos.</summary>
        public readonly float SpeedFactor;
        /// <summary>Ancho del hitbox hacia delante.</summary>
        public readonly float ReachFactor;
        /// <summary>Duración del hitstop de cada impacto.</summary>
        public readonly float HitStopFactor;
        /// <summary>Fuerza del retroceso que reciben los enemigos.</summary>
        public readonly float KnockbackFactor;

        public WeaponProfile(float damage, float speed, float reach, float hitStop, float knockback)
        {
            DamageFactor = damage;
            SpeedFactor = speed;
            ReachFactor = reach;
            HitStopFactor = hitStop;
            KnockbackFactor = knockback;
        }

        public static WeaponProfile Default => new WeaponProfile(1f, 1f, 1f, 1f, 1f);
    }
}

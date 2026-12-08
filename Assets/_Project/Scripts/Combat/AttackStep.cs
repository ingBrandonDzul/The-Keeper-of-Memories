using System;
using UnityEngine;

namespace KeeperOfMemories.Combat
{
    /// <summary>
    /// Un golpe del combo. Los tiempos están en segundos y se convierten a ticks fijos al usarlos.
    /// El arte se anima a partir de estos tiempos (ver BLENDER_PIPELINE.md §6), no al revés.
    /// </summary>
    [Serializable]
    public class AttackStep
    {
        public string name = "Attack";
        [Min(0)] public int damage = 10;

        [Header("Fases (s)")]
        [Min(0f)] public float startup = 0.06f;
        [Min(0.02f)] public float active = 0.08f;
        [Min(0f)] public float recovery = 0.18f;
        [Tooltip("Tiempo mínimo dentro de la recuperación antes de que un ataque en cola encadene el siguiente.")]
        [Min(0f)] public float comboLinkDelay = 0.04f;

        [Header("Hitbox (relativo a los pies, mirando a la derecha)")]
        public Vector2 hitboxOffset = new Vector2(1.1f, 1.3f);
        public Vector2 hitboxSize = new Vector2(1.8f, 1.1f);

        [Header("Impacto")]
        public Vector2 knockback = new Vector2(4f, 2f);
        [Min(0f)] public float hitStop = 0.05f;
        [Tooltip("Avance hacia delante en el suelo durante arranque y fase activa (u/s).")]
        [Min(0f)] public float lungeSpeed = 1.5f;

        public float TotalDuration => startup + active + recovery;

        public AttackStep() { }

        public AttackStep(string name, int damage, float startup, float active, float recovery,
                          Vector2 hitboxOffset, Vector2 hitboxSize, Vector2 knockback, float hitStop, float lungeSpeed)
        {
            this.name = name;
            this.damage = damage;
            this.startup = startup;
            this.active = active;
            this.recovery = recovery;
            this.hitboxOffset = hitboxOffset;
            this.hitboxSize = hitboxSize;
            this.knockback = knockback;
            this.hitStop = hitStop;
            this.lungeSpeed = lungeSpeed;
        }
    }
}

using System;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>Acciones del jugador que interesan al audio y a los FX (no a la lógica de juego).</summary>
    public enum PlayerAction
    {
        Jump = 0,
        AirJump = 1,
        Land = 2,
        Attack = 3,
        Backdash = 4,
        AirDash = 5,
        Hurt = 6,
        Respawn = 7,
        /// <summary>Tercer golpe del combo (suelo o aire): tajo pesado y grito fuerte.</summary>
        AttackFinisher = 8,
        RisingSlash = 9,
        Plunge = 10,
        /// <summary>La picada toca el suelo y suelta la onda de choque.</summary>
        PlungeLand = 11,
        Footstep = 12,
        Glide = 13,
        Death = 14,
        /// <summary>Suelta la cuerda: sale la Flecha de Luz (arma a distancia).</summary>
        Shoot = 15,
        /// <summary>Empieza la Ascensión del Guardián (transformación).</summary>
        TransformStart = 16,
        TransformEnd = 17,
        /// <summary>La espada del Guardián acertó a un enemigo (choque metálico).</summary>
        SwordHit = 18,
        /// <summary>Tensa el arco (empieza la animación de disparo).</summary>
        BowDraw = 19,
        /// <summary>Saca una poción y empieza a beber.</summary>
        DrinkStart = 20,
        /// <summary>Traga la poción: en este instante cura.</summary>
        Drink = 21,
    }

    /// <summary>
    /// Bus de eventos del jugador. Los sistemas (memorias, UI, cámara) escuchan aquí, nunca al
    /// PlayerController directamente, así que el orden de Awake/OnEnable entre objetos no importa.
    /// </summary>
    public static class PlayerEvents
    {
        public static event Action<IProgressionReceiver> Spawned;
        public static event Action<IProgressionReceiver> Despawned;
        public static event Action<int, int> HealthChanged;
        public static event Action Died;
        /// <summary>(acción, posición del jugador)</summary>
        public static event Action<PlayerAction, Vector2> ActionPerformed;
        /// <summary>(Resonancia 0..1, transformado). La barra de la transformación escucha aquí.</summary>
        public static event Action<float, bool> ResonanceChanged;

        /// <summary>Transform del jugador vivo (para cámaras, enemigos y UI que no lo referencian).</summary>
        public static Transform PlayerTransform { get; private set; }

        /// <summary>Último valor conocido, para UI que se activa después del primer evento.</summary>
        public static int LastHealth { get; private set; }
        public static int LastMaxHealth { get; private set; }

        public static void RaiseSpawned(IProgressionReceiver player)
        {
            if (player is Component component) PlayerTransform = component.transform;
            Spawned?.Invoke(player);
        }

        public static void RaiseDespawned(IProgressionReceiver player)
        {
            if (player is Component component && PlayerTransform == component.transform) PlayerTransform = null;
            Despawned?.Invoke(player);
        }

        public static void RaiseAction(PlayerAction action, Vector2 position) => ActionPerformed?.Invoke(action, position);

        public static void RaiseHealthChanged(int current, int max)
        {
            LastHealth = current;
            LastMaxHealth = max;
            HealthChanged?.Invoke(current, max);
        }

        public static void RaiseDied() => Died?.Invoke();

        public static void RaiseResonanceChanged(float normalized, bool transformed)
        {
            LastResonance = normalized;
            LastTransformed = transformed;
            ResonanceChanged?.Invoke(normalized, transformed);
        }

        public static float LastResonance { get; private set; }
        public static bool LastTransformed { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Spawned = null;
            Despawned = null;
            HealthChanged = null;
            Died = null;
            ActionPerformed = null;
            ResonanceChanged = null;
            PlayerTransform = null;
            LastResonance = 0f;
            LastTransformed = false;
            LastHealth = 0;
            LastMaxHealth = 0;
        }
    }
}

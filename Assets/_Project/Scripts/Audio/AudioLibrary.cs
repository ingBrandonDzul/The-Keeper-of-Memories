using System;
using UnityEngine;

namespace KeeperOfMemories.Audio
{
    public enum MusicTrack
    {
        None = 0,
        Menu = 1,
        Intro = 2,
        Exploration = 3,
        Boss = 4,
        Epilogue = 5,
        /// <summary>Segunda fase del Devorador: un semitono más alto, más rápido y con doble bombo.</summary>
        BossPhaseTwo = 6,
    }

    public enum Sfx
    {
        SwordSlash = 0,
        HitImpact = 1,
        Jump = 2,
        Land = 3,
        Dash = 4,
        Purify = 5,
        ItemPickup = 6,
        Heal = 7,
        BossRoar = 8,
        PlayerHurt = 9,
        EnemyDeath = 10,
        InkShot = 11,
        Checkpoint = 12,
        SealOpen = 13,
        Portal = 14,
        UiClick = 15,
        UiHover = 16,
        Typewriter = 17,

        // Movimiento
        Footstep1 = 18,
        Footstep2 = 19,
        SlashHeavy = 20,
        RisingSlash = 21,
        Plunge = 22,
        Shockwave = 23,
        Glide = 24,
        BossSlash = 25,

        // Voz del Guardián (gritos sintetizados por formantes) y del jefe
        VoxAttack1 = 26,
        VoxAttack2 = 27,
        VoxAttack3 = 28,
        VoxAttackHeavy = 29,
        VoxJump = 30,
        VoxDash = 31,
        VoxHurt1 = 32,
        VoxHurt2 = 33,
        VoxDeath = 34,
        VoxBossGrowl = 35,

        // Flecha de Luz (antes Pluma de Luz) y Ascensión del Guardián
        LightShot = 36,
        TransformBurst = 37,
        TransformEnd = 38,
        VoxTransform = 39,

        // Pasos de bota, pisadas de armadura y golpes de espada
        Footstep3 = 40,
        Footstep4 = 41,
        HeavyStep = 42,
        SwordClang1 = 43,
        SwordClang2 = 44,
        SwordClang3 = 45,
        SwordSlash2 = 46,
        SwordSlash3 = 47,

        // Arco, dinero y pociones
        BowDraw = 48,
        BowShot = 49,
        Coin = 50,
        PotionDrink = 51,
    }

    /// <summary>
    /// Catálogo de audio (los .wav que genera Tools/generate_audio_assets.py). Vive en
    /// Resources/KeeperAudioLibrary para que el AudioManager se cree solo en cualquier escena.
    /// </summary>
    [CreateAssetMenu(fileName = "KeeperAudioLibrary", menuName = "Keeper of Memories/Audio Library", order = 10)]
    public class AudioLibrary : ScriptableObject
    {
        [Serializable]
        public class MusicEntry
        {
            public MusicTrack track;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.7f;
        }

        [Serializable]
        public class SfxEntry
        {
            public Sfx sfx;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.8f;
            [Range(0f, 0.3f)] public float pitchVariance = 0.05f;
            [Tooltip("Separación mínima entre dos reproducciones (s): evita apilar el mismo sonido.")]
            [Min(0f)] public float minInterval = 0.03f;
        }

        public MusicEntry[] music = Array.Empty<MusicEntry>();
        public SfxEntry[] sfx = Array.Empty<SfxEntry>();

        public MusicEntry Find(MusicTrack track)
        {
            foreach (MusicEntry entry in music)
                if (entry != null && entry.track == track) return entry;
            return null;
        }

        public SfxEntry Find(Sfx id)
        {
            foreach (SfxEntry entry in sfx)
                if (entry != null && entry.sfx == id) return entry;
            return null;
        }
    }
}

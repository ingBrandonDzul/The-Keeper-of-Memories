using System.Collections;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KeeperOfMemories.Audio
{
    /// <summary>
    /// Música con fundido cruzado entre dos AudioSource en bucle y efectos con un grupo de fuentes.
    /// Se crea solo al cargar la primera escena (Resources/KeeperAudioLibrary) y persiste entre escenas.
    /// Escucha los buses de eventos para sonar sin que el jugador, los enemigos o la UI lo referencien:
    /// PlayerEvents.ActionPerformed (salto, golpe, dash, daño), CombatEvents (impactos, muertes) y
    /// MemoryEvents (purificación de un recuerdo).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class AudioManager : PersistentSingleton<AudioManager>
    {
        private const int SfxVoices = 12;

        [SerializeField] private AudioLibrary library;
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.9f;

        private AudioSource[] _music;
        private int _activeMusic;
        private AudioSource[] _voices;
        private int _nextVoice;
        private float[] _lastPlayed;
        private Coroutine _fade;
        private MusicTrack _currentTrack = MusicTrack.None;
        private float _currentTrackVolume = 1f;
        private float _duck = 1f;
        private AudioSource _voiceSource;
        private AudioSource _gruntSource;
        private Sfx _lastFootstep = Sfx.Footstep4;
        private Sfx _lastSlash = Sfx.SwordSlash3;
        private Sfx _lastClang = Sfx.SwordClang3;
        private Sfx _lastAttackGrunt = Sfx.VoxAttack3;
        private Sfx _lastHurtGrunt = Sfx.VoxHurt2;

        public MusicTrack CurrentTrack => _currentTrack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => Ensure();

        /// <summary>Devuelve el AudioManager, creándolo si hace falta.</summary>
        public static AudioManager Ensure()
        {
            if (HasInstance) return Instance;
            var go = new GameObject("AudioManager");
            var manager = go.AddComponent<AudioManager>();
            if (manager.library == null) manager.library = Resources.Load<AudioLibrary>("KeeperAudioLibrary");
            if (manager.library == null) Debug.LogWarning("[Audio] Falta Resources/KeeperAudioLibrary: ejecuta Build Full Game Setup.");
            return manager;
        }

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicate) return;
            if (library == null) library = Resources.Load<AudioLibrary>("KeeperAudioLibrary");

            _music = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                _music[i] = gameObject.AddComponent<AudioSource>();
                _music[i].loop = true;
                _music[i].playOnAwake = false;
                _music[i].volume = 0f;
                _music[i].ignoreListenerPause = true;
            }
            _voices = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
            }
            // Los gritos del Guardián van por una fuente propia: uno nuevo corta al anterior, como una garganta.
            _gruntSource = gameObject.AddComponent<AudioSource>();
            _gruntSource.playOnAwake = false;
            _lastPlayed = new float[64];
            for (int i = 0; i < _lastPlayed.Length; i++) _lastPlayed[i] = -10f;
        }

        private void OnEnable()
        {
            PlayerEvents.ActionPerformed += OnPlayerAction;
            CombatEvents.HitConfirmed += OnHitConfirmed;
            CombatEvents.EnemyKilled += OnEnemyKilled;
            MemoryEvents.MemoryUnlocked += OnMemoryUnlocked;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureListener();
        }

        private void OnDisable()
        {
            PlayerEvents.ActionPerformed -= OnPlayerAction;
            CombatEvents.HitConfirmed -= OnHitConfirmed;
            CombatEvents.EnemyKilled -= OnEnemyKilled;
            MemoryEvents.MemoryUnlocked -= OnMemoryUnlocked;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureListener();

        /// <summary>Exactamente un AudioListener: el de la cámara de la escena o, si no hay, uno propio.</summary>
        private void EnsureListener()
        {
            if (IsDuplicate) return;
            var own = GetComponent<AudioListener>();
            foreach (AudioListener listener in FindObjectsByType<AudioListener>())
            {
                if (listener == own || !listener.isActiveAndEnabled) continue;
                if (own != null) Destroy(own);
                return;
            }
            if (own == null) gameObject.AddComponent<AudioListener>();
        }

        #region API estática

        public static void PlaySfx(Sfx id, float volumeScale = 1f, float pitch = 1f)
        {
            AudioManager manager = Ensure();
            if (manager != null) manager.Play(id, volumeScale, pitch);
        }

        /// <summary>
        /// Efecto con distancia: suena completo cerca de la cámara y se apaga a lo lejos (pasos de los
        /// enemigos, que no deben oírse al otro lado del nivel).
        /// </summary>
        public static void PlaySfxAt(Sfx id, Vector2 position, float volumeScale = 1f, float pitch = 1f,
                                     float fullRange = 7f, float silentRange = 15f)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                float distance = Vector2.Distance(cam.transform.position, position);
                volumeScale *= 1f - Mathf.InverseLerp(fullRange, silentRange, distance);
            }
            if (volumeScale <= 0.01f) return;
            PlaySfx(id, volumeScale, pitch);
        }

        public static void PlayMusic(MusicTrack track, float fadeSeconds = 1.5f)
        {
            AudioManager manager = Ensure();
            if (manager != null) manager.CrossfadeTo(track, fadeSeconds);
        }

        public static void StopMusic(float fadeSeconds = 1.5f) => PlayMusic(MusicTrack.None, fadeSeconds);

        /// <summary>Baja la música temporalmente (rugido del jefe, paneles de memoria). 1 = sin atenuar.</summary>
        public static void SetMusicDuck(float factor)
        {
            if (!HasInstance) return;
            Instance._duck = Mathf.Clamp01(factor);
            Instance.ApplyMusicVolume();
        }

        /// <summary>
        /// Narración de las cinemáticas (voz clonada): una sola fuente dedicada, la música baja mientras habla.
        /// Devuelve la duración del clip en segundos (0 si no hay clip).
        /// </summary>
        public static float PlayVoice(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return 0f;
            AudioManager manager = Ensure();
            if (manager == null) return 0f;
            if (manager._voiceSource == null)
            {
                manager._voiceSource = manager.gameObject.AddComponent<AudioSource>();
                manager._voiceSource.playOnAwake = false;
                manager._voiceSource.ignoreListenerPause = true;
            }
            manager._voiceSource.Stop();
            manager._voiceSource.clip = clip;
            manager._voiceSource.volume = Mathf.Clamp01(volume) * manager.masterVolume;
            manager._voiceSource.Play();
            SetMusicDuck(0.45f);
            return clip.length;
        }

        /// <summary>Corta la narración en curso; con <paramref name="restoreMusic"/> la música vuelve a su volumen.</summary>
        public static void StopVoice(bool restoreMusic = true)
        {
            if (!HasInstance) return;
            if (Instance._voiceSource != null) Instance._voiceSource.Stop();
            if (restoreMusic) SetMusicDuck(1f);
        }

        public static bool IsVoicePlaying => HasInstance && Instance._voiceSource != null && Instance._voiceSource.isPlaying;

        #endregion

        #region Efectos

        private void Play(Sfx id, float volumeScale, float pitch)
        {
            if (library == null || _voices == null) return;
            AudioLibrary.SfxEntry entry = library.Find(id);
            if (entry == null || entry.clip == null) return;

            int index = (int)id;
            if (index >= 0 && index < _lastPlayed.Length)
            {
                if (Time.unscaledTime - _lastPlayed[index] < entry.minInterval) return;
                _lastPlayed[index] = Time.unscaledTime;
            }

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.clip = entry.clip;
            voice.volume = entry.volume * volumeScale * sfxVolume * masterVolume;
            voice.pitch = pitch * (1f + Random.Range(-entry.pitchVariance, entry.pitchVariance));
            voice.Play();
        }

        private void OnPlayerAction(PlayerAction action, Vector2 position)
        {
            switch (action)
            {
                case PlayerAction.Jump:
                    Play(Sfx.Jump, 0.8f, 1f);
                    Grunt(Sfx.VoxJump, 0.45f, 1f, 0.8f);
                    break;
                case PlayerAction.AirJump:
                    Play(Sfx.Jump, 0.8f, 1.18f);
                    Grunt(Sfx.VoxJump, 0.7f, 1.12f, 0.85f);
                    break;
                case PlayerAction.Land: Play(Sfx.Land, 0.6f, 1f); break;
                case PlayerAction.Footstep:
                    _lastFootstep = NextVariant(_lastFootstep, Sfx.Footstep1, Sfx.Footstep2, Sfx.Footstep3, Sfx.Footstep4);
                    Play(_lastFootstep, 1f, 1f);
                    break;
                case PlayerAction.SwordHit:
                    _lastClang = NextVariant(_lastClang, Sfx.SwordClang1, Sfx.SwordClang2, Sfx.SwordClang3);
                    Play(_lastClang, 1f, 1f);
                    break;
                case PlayerAction.Attack:
                    _lastSlash = NextVariant(_lastSlash, Sfx.SwordSlash, Sfx.SwordSlash2, Sfx.SwordSlash3);
                    Play(_lastSlash, 1f, 1f);
                    Grunt(NextAttackGrunt(), 0.7f, 1f, 1f);
                    break;
                case PlayerAction.AttackFinisher:
                    Play(Sfx.SwordSlash, 0.8f, 0.9f);
                    Play(Sfx.SlashHeavy, 1f, 1f);
                    Grunt(Sfx.VoxAttackHeavy, 1f, 1f, 1f);
                    break;
                case PlayerAction.RisingSlash:
                    Play(Sfx.RisingSlash, 1f, 1f);
                    Grunt(Sfx.VoxAttack2, 1f, 1.1f, 1f);
                    break;
                case PlayerAction.Plunge:
                    Play(Sfx.Plunge, 1f, 1f);
                    Grunt(Sfx.VoxAttackHeavy, 1f, 0.92f, 1f);
                    break;
                case PlayerAction.PlungeLand: Play(Sfx.Shockwave, 1f, 1f); break;
                case PlayerAction.Glide: Play(Sfx.Glide, 1f, 1f); break;
                case PlayerAction.Backdash:
                    Play(Sfx.Dash, 0.9f, 0.92f);
                    Grunt(Sfx.VoxDash, 0.8f, 1f, 0.9f);
                    break;
                case PlayerAction.AirDash:
                    Play(Sfx.Dash, 1f, 1.1f);
                    Grunt(Sfx.VoxDash, 0.8f, 1.08f, 0.9f);
                    break;
                case PlayerAction.Hurt:
                    Play(Sfx.PlayerHurt, 1f, 1f);
                    _lastHurtGrunt = _lastHurtGrunt == Sfx.VoxHurt1 ? Sfx.VoxHurt2 : Sfx.VoxHurt1;
                    Grunt(_lastHurtGrunt, 1f, 1f, 1f);
                    break;
                case PlayerAction.Death:
                    Grunt(Sfx.VoxDeath, 1f, 1f, 1f);
                    break;
                case PlayerAction.Respawn: Play(Sfx.Checkpoint, 0.7f, 1f); break;
                case PlayerAction.BowDraw: Play(Sfx.BowDraw, 1f, 1f); break;
                case PlayerAction.Shoot:
                    Play(Sfx.BowShot, 1f, 1f);
                    Play(Sfx.LightShot, 0.45f, 1.1f);
                    Grunt(Sfx.VoxDash, 0.3f, 1.15f, 0.7f);
                    break;
                case PlayerAction.Drink: Play(Sfx.PotionDrink, 1f, 1f); break;
                case PlayerAction.TransformStart:
                    Play(Sfx.TransformBurst, 1f, 1f);
                    Grunt(Sfx.VoxTransform, 1f, 1f, 1f);
                    break;
                case PlayerAction.TransformEnd: Play(Sfx.TransformEnd, 1f, 1f); break;
            }
        }

        /// <summary>Una variante al azar distinta de la anterior (pasos, cortes y choques no se repiten seguidos).</summary>
        private static Sfx NextVariant(Sfx last, params Sfx[] options)
        {
            Sfx next;
            do next = options[Random.Range(0, options.Length)];
            while (next == last && options.Length > 1);
            return next;
        }

        /// <summary>Uno de los tres gritos de ataque, nunca el mismo dos veces seguidas.</summary>
        private Sfx NextAttackGrunt()
        {
            Sfx next;
            do next = (Sfx)Random.Range((int)Sfx.VoxAttack1, (int)Sfx.VoxAttack3 + 1);
            while (next == _lastAttackGrunt);
            _lastAttackGrunt = next;
            return next;
        }

        /// <summary>
        /// Grito del Guardián con probabilidad <paramref name="chance"/> (no grita en cada salto o golpe:
        /// cansaría). Usa la fuente de voz del jugador, así que corta el grito anterior.
        /// </summary>
        private void Grunt(Sfx id, float chance, float pitch, float volumeScale)
        {
            if (_gruntSource == null || library == null || Random.value > chance) return;
            AudioLibrary.SfxEntry entry = library.Find(id);
            if (entry == null || entry.clip == null) return;
            _gruntSource.Stop();
            _gruntSource.clip = entry.clip;
            _gruntSource.volume = entry.volume * volumeScale * sfxVolume * masterVolume;
            _gruntSource.pitch = pitch * (1f + Random.Range(-entry.pitchVariance, entry.pitchVariance));
            _gruntSource.Play();
        }

        private void OnHitConfirmed(HitEvent hit)
        {
            if (hit.Damage <= 0) return; // la purificación de un libro tiene su propio acorde
            if (hit.AttackerTeam == Team.Player) Play(Sfx.HitImpact, 1f, 1f);
        }

        private void OnEnemyKilled(GameObject enemy, Vector2 position) => Play(Sfx.EnemyDeath, 0.9f, 1f);

        private void OnMemoryUnlocked(MemorySO memory) => Play(Sfx.Purify, 1f, 1f);

        #endregion

        #region Música

        private void CrossfadeTo(MusicTrack track, float seconds)
        {
            if (_music == null || track == _currentTrack) return;
            _currentTrack = track;
            AudioLibrary.MusicEntry entry = track == MusicTrack.None || library == null ? null : library.Find(track);

            AudioSource from = _music[_activeMusic];
            _activeMusic = 1 - _activeMusic;
            AudioSource to = _music[_activeMusic];
            if (entry != null && entry.clip != null)
            {
                to.clip = entry.clip;
                to.volume = 0f;
                to.Play();
                _currentTrackVolume = entry.volume;
            }
            else
            {
                to.Stop();
                to.clip = null;
            }

            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Crossfade(from, to, Mathf.Max(0.01f, seconds)));
        }

        private IEnumerator Crossfade(AudioSource from, AudioSource to, float seconds)
        {
            float fromStart = from.volume;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds;
                // Fundido de potencia constante (cos/sin) para que el volumen percibido no baje a mitad.
                from.volume = fromStart * Mathf.Cos(k * Mathf.PI * 0.5f);
                to.volume = TargetMusicVolume * Mathf.Sin(k * Mathf.PI * 0.5f);
                yield return null;
            }
            from.volume = 0f;
            from.Stop();
            to.volume = to.clip != null ? TargetMusicVolume : 0f;
            _fade = null;
        }

        private float TargetMusicVolume => _currentTrackVolume * musicVolume * masterVolume * _duck;

        private void ApplyMusicVolume()
        {
            if (_fade != null || _music == null) return;
            AudioSource active = _music[_activeMusic];
            if (active.clip != null) active.volume = TargetMusicVolume;
        }

        #endregion
    }
}

using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Jefe final: El Devorador de Memorias.
    /// Fase 1: camina hacia el jugador, tajo de garra (aviso en rojo) e invocación de un anillo de tinta.
    /// Fase 2 (vida ≤ 50 %): transformación — la matriz de escala S(s, s) del hijo "Scaler" se interpola
    /// de 1 a <see cref="phaseTwoScale"/> (GeometricTransform2D.ScaleTo), con sacudida de cámara, tinte
    /// carmesí y un aura de luz 2D que crece. Como colisionadores e hitbox cuelgan del Scaler, el alcance
    /// de los ataques crece con la escala. Escala respecto a los pies: el pivote no se despega del suelo.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public class MemoryDevourer : MonoBehaviour
    {
        [SerializeField] private string bossName = "El Devorador de Memorias";
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private GeometricTransform2D scaler;
        [SerializeField] private Light2D aura;
        [SerializeField] private HitFlash hitFlash;
        [SerializeField] private InkProjectile projectilePrefab;
        [SerializeField] private LayerMask groundMask = 1;
        [SerializeField] private LayerMask playerMask;

        [Header("Combate")]
        [Tooltip("El combate empieza cuando el jugador pasa de esta X.")]
        [SerializeField] private float arenaTriggerX = 6f;
        [SerializeField, Min(0f)] private float walkSpeed = 1.6f;
        [SerializeField, Min(0f)] private float slashRange = 3.6f;
        [SerializeField] private Vector2 slashOffset = new Vector2(2.2f, 1.8f);
        [SerializeField] private Vector2 slashSize = new Vector2(3.2f, 3.2f);
        [SerializeField, Min(0)] private int slashDamage = 22;
        [SerializeField, Min(0)] private int projectileDamage = 14;
        [SerializeField, Min(0.2f)] private float idleBetweenAttacks = 1.1f;

        [Header("Fase 2")]
        [SerializeField, Range(1f, 3f)] private float phaseTwoScale = 2f;
        [SerializeField, Min(0.1f)] private float transformSeconds = 2.2f;
        [SerializeField] private Color crimson = new Color(0.78f, 0.16f, 0.22f, 1f);
        [SerializeField, Min(0f)] private float auraRadiusPhaseTwo = 12f;
        [SerializeField, Min(0f)] private float auraIntensityPhaseTwo = 2.2f;
        [SerializeField] private Color auraColorPhaseTwo = new Color(0.85f, 0.15f, 0.2f, 1f);
        [SerializeField, Min(1f)] private float phaseTwoSpeedMultiplier = 1.35f;

        [Header("Final")]
        [SerializeField, Min(0f)] private float defeatSequenceSeconds = 3.5f;
        [Tooltip("Escena a cargar tras la derrota. Vacío = la siguiente del orden.")]
        [SerializeField] private string nextScene = "";

        private Rigidbody2D _body;
        private Health _health;
        private SpriteRenderer[] _renderers;
        private bool _fightStarted;
        private bool _phaseTwo;
        private bool _transforming;
        private bool _busy;
        private bool _dead;
        private float _nextAction;
        private int _facing = -1;
        private int _attackCount;
        private float _baseAuraRadius;
        private float _baseAuraIntensity;
        private Color _baseAuraColor;

        public bool IsPhaseTwo => _phaseTwo;
        private float SpeedMultiplier => _phaseTwo ? phaseTwoSpeedMultiplier : 1f;
        private float ScaleFactor => scaler != null ? scaler.CurrentScaleFactor.x : 1f;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            _body.freezeRotation = true;
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            if (aura != null)
            {
                _baseAuraRadius = aura.pointLightOuterRadius;
                _baseAuraIntensity = aura.intensity;
                _baseAuraColor = aura.color;
            }
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            _health.Changed += OnHealthChanged;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            _health.Changed -= OnHealthChanged;
        }

        private void Start()
        {
            EnemyUtility.Face(visualRoot, _facing);
            EnemyUtility.Play(animator, "idle");
        }

        private Transform Player => PlayerEvents.PlayerTransform;

        private void Update()
        {
            if (_dead) return;
            if (!_fightStarted)
            {
                if (Player != null && Player.position.x > arenaTriggerX) StartFight();
                return;
            }
            if (_busy || _transforming || Time.time < _nextAction || Player == null) return;

            float dx = Player.position.x - transform.position.x;
            _facing = dx >= 0f ? 1 : -1;
            EnemyUtility.Face(visualRoot, _facing);

            // Patrón: cada tercer ataque es invocación; si no, tajo si está cerca.
            _attackCount++;
            if (_attackCount % 3 == 0) StartCoroutine(Summon());
            else if (Mathf.Abs(dx) <= slashRange * ScaleFactor) StartCoroutine(Slash());
            else StartCoroutine(Approach());
        }

        private void FixedUpdate()
        {
            if (_dead || _busy || _transforming) _body.linearVelocity = new Vector2(0f, _body.linearVelocity.y);
        }

        private void StartFight()
        {
            _fightStarted = true;
            _nextAction = Time.time + 1.2f;
            BossEvents.RaiseFightStarted(bossName);
            BossEvents.RaiseHealthChanged(1f);
            AudioManager.PlayMusic(MusicTrack.Boss, 1.2f);
            AudioManager.PlaySfx(Sfx.BossRoar);
            CameraShake.AddTrauma(0.6f);
            GameNotifications.Post(bossName, "Guardián del último recuerdo");
        }

        #region Ataques

        private IEnumerator Approach()
        {
            _busy = true;
            EnemyUtility.Play(animator, "idle");
            float until = Time.time + 1.4f;
            float nextStep = 0f;
            while (Time.time < until && Player != null && !_transforming && !_dead)
            {
                float dx = Player.position.x - transform.position.x;
                if (Mathf.Abs(dx) <= slashRange * ScaleFactor * 0.85f) break;
                _facing = dx >= 0f ? 1 : -1;
                EnemyUtility.Face(visualRoot, _facing);
                _body.linearVelocity = new Vector2(_facing * walkSpeed * SpeedMultiplier * Mathf.Sqrt(ScaleFactor), _body.linearVelocity.y);
                if (Time.time >= nextStep)
                {
                    // Pisadas del Devorador: más graves y lentas cuanto más grande es (fase 2).
                    nextStep = Time.time + 0.5f * Mathf.Sqrt(ScaleFactor) / SpeedMultiplier;
                    AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 1f, 0.75f / Mathf.Sqrt(ScaleFactor), 10f, 22f);
                    CameraShake.AddTrauma(0.05f * ScaleFactor);
                }
                yield return new WaitForFixedUpdate();
            }
            _body.linearVelocity = new Vector2(0f, _body.linearVelocity.y);
            _busy = false;
            _nextAction = Time.time + 0.1f;
        }

        private IEnumerator Slash()
        {
            _busy = true;
            float speed = SpeedMultiplier;
            EnemyUtility.Play(animator, "attack_slash", true);
            if (animator != null) animator.speed = speed;
            AudioManager.PlaySfx(Sfx.VoxBossGrowl, 1f, _phaseTwo ? 0.85f : 1f);
            // Frames 0–1 (0,16 + 0,18 s): aviso. Frame 2 (0,06 s): golpe. 3–5: recuperación.
            yield return new WaitForSeconds(0.34f / speed);
            if (!_dead && !_transforming)
            {
                AudioManager.PlaySfx(Sfx.BossSlash, 1f, _phaseTwo ? 0.85f : 1f);
                DoSlashHit();
                CameraShake.AddTrauma(0.15f * ScaleFactor);
            }
            yield return new WaitForSeconds(0.42f / speed);
            if (animator != null) animator.speed = 1f;
            if (!_dead) EnemyUtility.Play(animator, "idle");
            _busy = false;
            _nextAction = Time.time + idleBetweenAttacks / (speed * Difficulty.BossAggression);
        }

        private void DoSlashHit()
        {
            float s = ScaleFactor;
            Vector2 center = (Vector2)transform.position + new Vector2(slashOffset.x * _facing, slashOffset.y) * s;
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, slashSize * s, 0f, playerMask.value != 0 ? playerMask.value : ~0);
            foreach (Collider2D hit in hits)
            {
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || target.Team != Team.Player || !target.IsAlive) continue;
                Vector2 point = hit.ClosestPoint(center);
                var info = new DamageInfo(slashDamage, new Vector2(_facing * 7f, 7f), point, Team.Enemy, gameObject, 0.08f);
                if (target.TryTakeDamage(info))
                    CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Enemy, point, slashDamage, 0.08f));
                break;
            }
            SpriteFx.Burst(center, _phaseTwo ? crimson : new Color(0.66f, 0.42f, 0.92f), 10, 3f * s, 0.4f, 0f);
        }

        private IEnumerator Summon()
        {
            _busy = true;
            EnemyUtility.Play(animator, "summon", true);
            AudioManager.PlaySfx(Sfx.InkShot, 1f, 0.7f);
            AudioManager.PlaySfx(Sfx.VoxBossGrowl, 0.9f, 0.75f);
            yield return new WaitForSeconds(0.56f);
            if (!_dead && !_transforming) FireRing();
            yield return new WaitForSeconds(0.3f);
            if (!_dead) EnemyUtility.Play(animator, "idle");
            _busy = false;
            _nextAction = Time.time + idleBetweenAttacks / (SpeedMultiplier * Difficulty.BossAggression);
        }

        /// <summary>Anillo de proyectiles: direcciones obtenidas rotando (1, 0) por 360°/n — R(k·360/n).</summary>
        private void FireRing()
        {
            if (projectilePrefab == null) return;
            int count = _phaseTwo ? 12 : 8;
            float offsetAngle = _phaseTwo ? 15f : 0f;
            Vector2 origin = (Vector2)transform.position + Vector2.up * 2.6f * ScaleFactor;
            for (int i = 0; i < count; i++)
            {
                Matrix3x3 rotation = Matrix3x3.Rotation(offsetAngle + i * 360f / count);
                Vector2 direction = rotation.MultiplyVector(Vector2.right);
                if (direction.y < -0.6f) continue; // no hacia el suelo
                InkProjectile projectile = Instantiate(projectilePrefab, origin + direction * 0.8f, Quaternion.identity);
                projectile.Configure(projectileDamage, groundMask);
                projectile.Launch(direction, _phaseTwo ? 6.5f : 5f, 0.15f);
            }
        }

        #endregion

        #region Fase 2

        private void OnHealthChanged(int current, int max)
        {
            BossEvents.RaiseHealthChanged(max > 0 ? (float)current / max : 0f);
            if (_phaseTwo || _dead || current <= 0 || current > max / 2) return;
            // Se cortan los ataques en curso antes de empezar (no desde dentro de la propia corrutina).
            StopAllCoroutines();
            _busy = false;
            StartCoroutine(TransformToPhaseTwo());
        }

        private IEnumerator TransformToPhaseTwo()
        {
            _phaseTwo = true;
            _transforming = true;
            _health.GrantInvulnerability(transformSeconds + 0.5f);
            if (animator != null) animator.speed = 1f;
            EnemyUtility.Play(animator, "enrage_transform", true);
            AudioManager.PlaySfx(Sfx.BossRoar, 1f, 0.85f);
            // Tema de la fase 2 (más rápido y un semitono arriba); entra bajo el rugido y sube al terminar.
            AudioManager.PlayMusic(MusicTrack.BossPhaseTwo, 1.5f);
            AudioManager.SetMusicDuck(0.5f);
            BossEvents.RaisePhaseTwo();
            GameNotifications.Post("¡El Devorador se transforma!", "Su forma verdadera despierta");

            Vector2 startScale = scaler != null ? scaler.CurrentScaleFactor : Vector2.one;
            if (scaler != null) scaler.ScaleTo(new Vector2(phaseTwoScale, phaseTwoScale), transformSeconds);

            for (float t = 0f; t < transformSeconds; t += Time.deltaTime)
            {
                float k = t / transformSeconds;
                // Tinte carmesí interpolado: c(t) = (1 − k)·blanco + k·carmesí
                Color tint = Color.Lerp(Color.white, crimson, k);
                ApplyTint(tint);
                if (aura != null)
                {
                    aura.pointLightOuterRadius = Mathf.Lerp(_baseAuraRadius, auraRadiusPhaseTwo, k);
                    aura.intensity = Mathf.Lerp(_baseAuraIntensity, auraIntensityPhaseTwo, k) * (1f + 0.25f * Mathf.Sin(t * 30f));
                    aura.color = Color.Lerp(_baseAuraColor, auraColorPhaseTwo, k);
                }
                CameraShake.AddTrauma(Time.deltaTime * 1.6f);
                if (Random.value < 0.3f)
                    SpriteFx.Burst((Vector2)transform.position + new Vector2(Random.Range(-2f, 2f), Random.Range(0.5f, 4f)) * Mathf.Lerp(startScale.x, phaseTwoScale, k),
                                   crimson, 3, 2.5f, 0.7f, -1f);
                yield return null;
            }
            ApplyTint(crimson);
            CameraShake.AddTrauma(0.8f);
            AudioManager.SetMusicDuck(1f);
            _transforming = false;
            _busy = false;
            _nextAction = Time.time + 0.6f;
        }

        private void ApplyTint(Color tint)
        {
            if (hitFlash != null) hitFlash.SetBaseColor(tint);
            else
                foreach (SpriteRenderer r in _renderers)
                    if (r != null) r.color = new Color(tint.r, tint.g, tint.b, r.color.a);
        }

        #endregion

        #region Daño y derrota

        private void OnDamaged(DamageInfo info)
        {
            if (!_fightStarted) StartFight();
        }

        private void OnDied(DamageInfo info)
        {
            if (_dead) return;
            _dead = true;
            StopAllCoroutines();
            if (animator != null) animator.speed = 0.4f;
            foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
                if (col.isTrigger) col.enabled = false;
            CombatEvents.RaiseEnemyKilled(gameObject, transform.position);
            BossEvents.RaiseHealthChanged(0f);
            BossEvents.RaiseDefeated();
            StartCoroutine(DefeatSequence());
        }

        private IEnumerator DefeatSequence()
        {
            AudioManager.PlaySfx(Sfx.BossRoar, 1f, 0.6f);
            AudioManager.StopMusic(2.5f);
            GameNotifications.Post("El Devorador de Memorias cae", "Los recuerdos robados vuelven a casa");
            Color gold = new Color(0.91f, 0.77f, 0.41f);
            for (float t = 0f; t < defeatSequenceSeconds; t += Time.deltaTime)
            {
                float k = t / defeatSequenceSeconds;
                ApplyTint(Color.Lerp(crimson, gold, k));
                foreach (SpriteRenderer r in _renderers)
                    if (r != null) r.color = new Color(r.color.r, r.color.g, r.color.b, 1f - k * k);
                if (aura != null) aura.color = Color.Lerp(auraColorPhaseTwo, gold, k);
                CameraShake.AddTrauma(Time.deltaTime * 0.8f);
                if (Random.value < 0.5f)
                    SpriteFx.Burst((Vector2)transform.position + new Vector2(Random.Range(-2f, 2f), Random.Range(0.5f, 5f)) * ScaleFactor,
                                   gold, 4, 3f, 1f, -1.2f);
                yield return null;
            }
            AudioManager.PlaySfx(Sfx.Purify);
            yield return new WaitForSeconds(1.2f);
            string target = string.IsNullOrEmpty(nextScene) ? SceneNames.Next(gameObject.scene.name) : nextScene;
            SceneFlow.Load(target, 1.6f, 1.4f, new Color(0.96f, 0.93f, 0.85f));
        }

        #endregion

        private void OnDrawGizmosSelected()
        {
            float s = Application.isPlaying ? ScaleFactor : 1f;
            Gizmos.color = new Color(0.78f, 0.16f, 0.22f, 0.6f);
            Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(slashOffset.x * _facing, slashOffset.y) * s, slashSize * s);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(arenaTriggerX, transform.position.y - 1f), new Vector3(arenaTriggerX, transform.position.y + 8f));
        }
    }
}

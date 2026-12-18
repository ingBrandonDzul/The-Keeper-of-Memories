using System;
using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Base de los jefes de zona (Guardián de las Raíces, Autómata del Juramento). Se encarga de lo común:
    /// arranque del combate (lo pide <see cref="BossArena"/> o el primer golpe), barra de vida (BossEvents),
    /// cambio a la Fase 2 al 50 %, derrota persistente (PlayerProgress.MarkBossDefeated, que se guarda en disco),
    /// recompensas y la secuencia de muerte. Cada jefe solo decide sus ataques en <see cref="ChooseAttack"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public abstract class ZoneBoss : MonoBehaviour
    {
        [Header("Identidad")]
        [SerializeField] protected string bossId = "BOSS";
        [SerializeField] protected string bossName = "Jefe";
        [SerializeField] protected string bossTitle = "";

        [Header("Referencias")]
        [SerializeField] protected Animator animator;
        [SerializeField] protected Transform visualRoot;
        [SerializeField] protected HitFlash hitFlash;
        [SerializeField] protected LayerMask groundMask = 1;
        [SerializeField] protected LayerMask playerMask;

        [Header("Ritmo")]
        [SerializeField, Min(0.1f)] protected float idleBetweenAttacks = 1.2f;
        [SerializeField, Min(1f)] protected float phaseTwoSpeedMultiplier = 1.3f;
        [SerializeField] protected Color phaseTwoTint = new Color(1f, 0.78f, 0.7f, 1f);

        [Header("Recompensa")]
        [SerializeField, Min(0)] private int rewardCoins = 150;
        [SerializeField, Min(0)] private int rewardScore = 2500;
        [SerializeField, Min(0)] private int rewardCharmSlots = 1;
        [SerializeField] private string rewardText = "+1 ranura de amuleto";
        [SerializeField, Min(0.5f)] private float defeatSeconds = 2.8f;

        protected Rigidbody2D Body;
        protected Health Health;
        protected SpriteRenderer[] Renderers;
        protected bool Started;
        protected bool PhaseTwo;
        protected bool Dead;
        protected bool Busy;
        protected float NextAction;
        protected int Facing = -1;
        protected int AttackCount;

        /// <summary>Instancia: la arena reabre sus puertas al oírlo.</summary>
        public event Action Defeated;

        public string BossId => bossId;
        public string BossName => bossName;
        public bool IsFighting => Started && !Dead;
        public bool IsDead => Dead;
        protected float SpeedMultiplier => PhaseTwo ? phaseTwoSpeedMultiplier : 1f;
        protected Transform Player => PlayerEvents.PlayerTransform;

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Health = GetComponent<Health>();
            Body.freezeRotation = true;
            Renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        protected virtual void OnEnable()
        {
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
            Health.Changed += OnHealthChanged;
        }

        protected virtual void OnDisable()
        {
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
            Health.Changed -= OnHealthChanged;
        }

        protected virtual void Start()
        {
            if (PlayerProgress.IsBossDefeated(bossId))
            {
                Destroy(gameObject);
                return;
            }
            EnemyUtility.Face(visualRoot, Facing);
            Play("idle");
        }

        protected virtual void Update()
        {
            if (!Started || Dead || Busy || Time.time < NextAction || Player == null) return;
            AttackCount++;
            ChooseAttack(Player.position.x - transform.position.x);
        }

        protected virtual void FixedUpdate()
        {
            if (Dead || (!Busy && Started)) Body.linearVelocity = new Vector2(0f, Body.linearVelocity.y);
        }

        /// <summary>Elige y lanza el siguiente ataque (una corrutina que pone Busy y llama a <see cref="EndAttack"/>).</summary>
        protected abstract void ChooseAttack(float dxToPlayer);

        /// <summary>Animación que se congela a media velocidad durante la derrota.</summary>
        protected virtual string DeathState => "hurt";

        /// <summary>Lo que cambia al pasar a la Fase 2. Se llama con los ataques en curso ya cortados.</summary>
        protected abstract IEnumerator PhaseTwoRoutine();

        public void StartFight()
        {
            if (Started || Dead) return;
            Started = true;
            NextAction = Time.time + 1.4f;
            BossEvents.RaiseFightStarted(bossName);
            BossEvents.RaiseHealthChanged(Health.Max > 0 ? (float)Health.Current / Health.Max : 1f);
            AudioManager.PlayMusic(MusicTrack.Boss, 1.2f);
            AudioManager.PlaySfx(Sfx.BossRoar, 1f, 0.9f);
            CameraShake.AddTrauma(0.55f);
            GameNotifications.Post(bossName, bossTitle);
            OnFightStarted();
        }

        protected virtual void OnFightStarted() { }

        #region Ayudas para los ataques

        protected void Play(string state, bool restart = false) => EnemyUtility.Play(animator, state, restart);

        protected void FacePlayer()
        {
            if (Player == null) return;
            Facing = Player.position.x >= transform.position.x ? 1 : -1;
            EnemyUtility.Face(visualRoot, Facing);
        }

        protected void SetFacing(int facing)
        {
            Facing = facing >= 0 ? 1 : -1;
            EnemyUtility.Face(visualRoot, Facing);
        }

        protected void EndAttack(float extraPause = 0f)
        {
            if (animator != null) animator.speed = 1f;
            if (!Dead) Play("idle");
            Busy = false;
            NextAction = Time.time + (idleBetweenAttacks + extraPause) / (SpeedMultiplier * Difficulty.BossAggression);
        }

        /// <summary>Golpe en una caja del mundo contra el jugador. Devuelve si acertó.</summary>
        protected bool HitBox(Vector2 center, Vector2 size, int damage, Vector2 knockback, float hitStop = 0.08f)
        {
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, playerMask.value != 0 ? playerMask.value : ~0);
            foreach (Collider2D hit in hits)
            {
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || target.Team != Team.Player || !target.IsAlive) continue;
                Vector2 point = hit.ClosestPoint(center);
                var info = new DamageInfo(damage, knockback, point, Team.Enemy, gameObject, hitStop);
                if (!target.TryTakeDamage(info)) return false;
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Enemy, point, damage, hitStop));
                return true;
            }
            return false;
        }

        protected bool WallAhead(float distance, float height = 1f)
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * height;
            return Physics2D.Raycast(origin, Vector2.right * Facing, distance, groundMask).collider != null;
        }

        protected bool Grounded()
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.2f;
            return Physics2D.Raycast(origin, Vector2.down, 0.35f, groundMask).collider != null;
        }

        protected void ApplyTint(Color tint)
        {
            if (hitFlash != null) hitFlash.SetBaseColor(tint);
            else
                foreach (SpriteRenderer r in Renderers)
                    if (r != null) r.color = new Color(tint.r, tint.g, tint.b, r.color.a);
        }

        #endregion

        #region Vida, fase 2 y derrota

        private void OnDamaged(DamageInfo info)
        {
            if (!Started) StartFight();
        }

        private void OnHealthChanged(int current, int max)
        {
            BossEvents.RaiseHealthChanged(max > 0 ? (float)current / max : 0f);
            if (PhaseTwo || Dead || !Started || current <= 0 || current > max / 2) return;
            PhaseTwo = true;
            StopAllCoroutines();
            Busy = true;
            if (animator != null) animator.speed = 1f;
            StartCoroutine(PhaseTwoWrapper());
        }

        private IEnumerator PhaseTwoWrapper()
        {
            Health.GrantInvulnerability(1.2f);
            BossEvents.RaisePhaseTwo();
            AudioManager.PlayMusic(MusicTrack.BossPhaseTwo, 1.2f);
            AudioManager.PlaySfx(Sfx.BossRoar, 1f, 0.8f);
            CameraShake.AddTrauma(0.7f);
            ApplyTint(phaseTwoTint);
            yield return PhaseTwoRoutine();
            EndAttack(-0.6f);
        }

        private void OnDied(DamageInfo info)
        {
            if (Dead) return;
            Dead = true;
            Busy = true;
            StopAllCoroutines();
            OnDefeatedCleanup();
            if (animator != null) animator.speed = 0.5f;
            Play(DeathState, true);
            foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
                if (col.isTrigger) col.enabled = false;

            PlayerProgress.MarkBossDefeated(bossId);
            CombatEvents.RaiseEnemyKilled(gameObject, transform.position);
            if (rewardCoins > 0) PlayerProgress.AddCoins(rewardCoins);
            if (rewardScore > 0) ScoreManager.Add(rewardScore);
            if (rewardCharmSlots > 0) CharmManager.AddSlots(rewardCharmSlots, false);
            BossEvents.RaiseHealthChanged(0f);
            BossEvents.RaiseDefeated();
            Defeated?.Invoke();
            StartCoroutine(DefeatSequence());
        }

        /// <summary>Para que cada jefe apague lo suyo (raíces activas, filtros de daño…).</summary>
        protected virtual void OnDefeatedCleanup() { }

        private IEnumerator DefeatSequence()
        {
            AudioManager.PlaySfx(Sfx.BossRoar, 1f, 0.55f);
            AudioManager.StopMusic(2f);
            CameraShake.AddTrauma(0.8f);
            GameNotifications.Post($"{bossName} cae", $"+{rewardCoins} monedas · {rewardText}");
            Color gold = new Color(0.91f, 0.77f, 0.41f);
            for (float t = 0f; t < defeatSeconds; t += Time.deltaTime)
            {
                float k = t / defeatSeconds;
                ApplyTint(Color.Lerp(phaseTwoTint, gold, k));
                foreach (SpriteRenderer r in Renderers)
                    if (r != null) r.color = new Color(r.color.r, r.color.g, r.color.b, 1f - k * k);
                if (Random.value < 0.45f)
                    SpriteFx.Burst((Vector2)transform.position + new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(0.4f, 4.5f)),
                                   gold, 4, 3f, 1f, -1.2f);
                yield return null;
            }
            AudioManager.PlaySfx(Sfx.Purify);
            AudioManager.PlayMusic(MusicTrack.Exploration, 2.5f);
            // La derrota cuenta para el guardado: se escribe ya, sin esperar a la próxima vela.
            SaveSystem.Save();
            Destroy(gameObject);
        }

        #endregion
    }
}

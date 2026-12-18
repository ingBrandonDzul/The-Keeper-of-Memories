using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Autómata del Juramento: armadura gigante con escudo de bronce y mandoble, jefe del Scriptorium.
    /// · El escudo cubre su frente: los golpes por delante hacen solo un 20 % (chispas y choque metálico).
    ///   Por la espalda el daño es completo. Tras <see cref="guardHitsToBreak"/> golpes bloqueados la guardia
    ///   se rompe (guard_break): queda aturdido y recibe daño aumentado.
    /// · Tajo Pesado (heavy_slash): carga larga y un tajo enorme por delante.
    /// · Salto Aplastante (leap_smash): salta hacia el Guardián y aterriza con una onda a ambos lados. Al caer
    ///   tarda en girarse: la ventana para golpear por la espalda.
    /// · Fase 2 (≤ 50 %): más rápido y encadena dos tajos.
    /// </summary>
    public class OathbreakerAutomaton : ZoneBoss
    {
        [Header("Guardia")]
        [SerializeField, Range(0f, 1f)] private float frontalDamageFactor = 0.2f;
        [SerializeField, Min(1)] private int guardHitsToBreak = 5;
        [SerializeField, Min(0.2f)] private float guardBreakSeconds = 2.6f;
        [SerializeField, Min(1f)] private float brokenDamageFactor = 1.25f;
        [Tooltip("Retraso al girarse cuando el Guardián pasa a su espalda.")]
        [SerializeField, Min(0f)] private float turnDelay = 0.7f;

        [Header("Tajo Pesado")]
        [SerializeField, Min(0)] private int slashDamage = 26;
        [SerializeField] private Vector2 slashOffset = new Vector2(2.8f, 1.9f);
        [SerializeField] private Vector2 slashSize = new Vector2(4.4f, 3.4f);
        [SerializeField, Min(0.1f)] private float slashWindup = 0.7f;

        [Header("Salto Aplastante")]
        [SerializeField, Min(0)] private int smashDamage = 22;
        [SerializeField, Min(0.3f)] private float leapAirTime = 0.85f;
        [SerializeField] private Vector2 smashSize = new Vector2(8f, 1.6f);

        [Header("Luz")]
        [SerializeField] private Light2D visorGlow;

        private int _blockedHits;
        private bool _guardBroken;
        private float _behindSince = -1f;

        public bool GuardBroken => _guardBroken;
        protected override string DeathState => "guard_break";

        protected override void Awake()
        {
            base.Awake();
            Health.DamageFilter = FilterDamage;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Health != null) Health.DamageFilter = null;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Health.DamageFilter = FilterDamage;
        }

        protected override void Update()
        {
            // Se gira con retraso: pasar a su espalda da una ventana corta incluso entre ataques.
            if (Started && !Dead && !Busy && Player != null)
            {
                int side = Player.position.x >= transform.position.x ? 1 : -1;
                if (side != Facing)
                {
                    if (_behindSince < 0f) _behindSince = Time.time;
                    if (Time.time - _behindSince < turnDelay / SpeedMultiplier) return;
                    AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 0.8f, 0.7f, 10f, 22f);
                    SetFacing(side);
                }
                _behindSince = -1f;
            }
            base.Update();
        }

        protected override void ChooseAttack(float dx)
        {
            float distance = Mathf.Abs(dx);
            if (distance > 6.5f || AttackCount % 3 == 0) StartCoroutine(LeapSmash());
            else StartCoroutine(HeavySlash(PhaseTwo ? 2 : 1));
        }

        #region Guardia

        private int FilterDamage(DamageInfo info, int amount)
        {
            if (Dead || amount <= 0) return amount;
            if (_guardBroken) return Mathf.RoundToInt(amount * brokenDamageFactor);

            float sourceX = info.Source != null ? info.Source.transform.position.x : info.HitPoint.x;
            bool fromFront = Mathf.Sign(sourceX - transform.position.x) == Facing;
            if (!fromFront)
            {
                SpriteFx.Burst(info.HitPoint, new Color(0.56f, 0.66f, 0.95f), 6, 3f, 0.4f, 0f);
                return amount;
            }

            // Golpe bloqueado por el escudo de bronce.
            _blockedHits++;
            AudioManager.PlaySfxAt(Random.value < 0.5f ? Sfx.SwordClang1 : Sfx.SwordClang2, info.HitPoint, 1f, 0.85f, 8f, 20f);
            SpriteFx.Burst(info.HitPoint, new Color(1f, 0.82f, 0.45f), 9, 5f, 0.25f, -2f, 0.6f);
            if (!Busy) Play("shield_block", true);
            if (_blockedHits >= guardHitsToBreak)
            {
                // Corta el ataque en curso antes de arrancar: la guardia rota manda.
                StopAttackRoutinesKeepingPhase();
                StartCoroutine(BreakGuard());
            }
            return Mathf.Max(1, Mathf.RoundToInt(amount * frontalDamageFactor));
        }

        private IEnumerator BreakGuard()
        {
            Busy = true;
            _guardBroken = true;
            _blockedHits = 0;
            Play("guard_break", true);
            AudioManager.PlaySfx(Sfx.SwordClang3, 1f, 0.6f);
            AudioManager.PlaySfx(Sfx.Shockwave, 0.8f, 1.3f);
            CameraShake.AddTrauma(0.45f);
            GameNotifications.Post("¡Guardia rota!", "Ataca ahora: el Autómata está expuesto");
            if (visorGlow != null) visorGlow.intensity *= 0.35f;
            SpriteFx.Burst((Vector2)transform.position + new Vector2(Facing * 1.2f, 2f), new Color(0.8f, 0.55f, 0.25f), 16, 5f, 0.6f, -4f);
            yield return new WaitForSeconds(guardBreakSeconds / Mathf.Max(0.5f, Difficulty.BossAggression));
            _guardBroken = false;
            if (visorGlow != null) visorGlow.intensity /= 0.35f;
            AudioManager.PlaySfx(Sfx.HeavyStep, 1f, 0.8f);
            EndAttack(-0.5f);
        }

        private void StopAttackRoutinesKeepingPhase()
        {
            StopAllCoroutines();
            Body.linearVelocity = new Vector2(0f, Body.linearVelocity.y);
            if (animator != null) animator.speed = 1f;
        }

        #endregion

        #region Ataques

        private IEnumerator HeavySlash(int combo)
        {
            Busy = true;
            for (int i = 0; i < combo && !Dead; i++)
            {
                FacePlayer();
                float speed = SpeedMultiplier * (i > 0 ? 1.25f : 1f);
                Play("heavy_slash", true);
                if (animator != null) animator.speed = speed;
                AudioManager.PlaySfx(Sfx.HeavyStep, 1f, 0.75f);
                if (visorGlow != null) visorGlow.color = new Color(0.69f, 0.15f, 0.23f);
                yield return new WaitForSeconds(slashWindup / speed);
                if (visorGlow != null) visorGlow.color = new Color(0.56f, 0.7f, 1f);
                AudioManager.PlaySfx(Sfx.BossSlash, 1f, 0.8f);
                Vector2 center = (Vector2)transform.position + new Vector2(slashOffset.x * Facing, slashOffset.y);
                HitBox(center, slashSize, slashDamage, new Vector2(Facing * 10f, 7f), 0.12f);
                CameraShake.AddTrauma(0.3f);
                SpriteFx.Burst(center, new Color(0.8f, 0.85f, 1f), 10, 4f, 0.35f, 0f);
                yield return new WaitForSeconds(0.5f / speed);
            }
            EndAttack(0.2f);
        }

        private IEnumerator LeapSmash()
        {
            Busy = true;
            FacePlayer();
            Play("leap_smash", true);
            AudioManager.PlaySfx(Sfx.VoxBossGrowl, 0.8f, 0.6f);
            // Se agacha (fotogramas 0–1).
            yield return new WaitForSeconds(0.38f / SpeedMultiplier);

            float targetX = Player != null ? Player.position.x : transform.position.x + Facing * 4f;
            float dx = targetX - transform.position.x;
            float gravity = Mathf.Abs(Physics2D.gravity.y * Body.gravityScale);
            float air = leapAirTime / Mathf.Sqrt(SpeedMultiplier);
            Body.linearVelocity = new Vector2(dx / air, gravity * air / 2f);
            AudioManager.PlaySfx(Sfx.Jump, 1f, 0.5f);

            yield return new WaitForSeconds(0.2f);
            float timeout = Time.time + air + 1f;
            while (!Grounded() && Time.time < timeout && !Dead) yield return new WaitForFixedUpdate();
            Body.linearVelocity = Vector2.zero;

            // Aterrizaje: onda a ambos lados pegada al suelo.
            Vector2 center = (Vector2)transform.position + Vector2.up * (smashSize.y / 2f);
            HitBox(center, smashSize, smashDamage, new Vector2(Mathf.Sign(dx) * 6f, 12f), 0.12f);
            AudioManager.PlaySfx(Sfx.Shockwave, 1f, 0.75f);
            AudioManager.PlaySfx(Sfx.HeavyStep, 1f, 0.5f);
            CameraShake.AddTrauma(0.55f);
            SpriteFx.Burst((Vector2)transform.position + Vector2.left * 2f, new Color(0.7f, 0.6f, 0.45f), 10, 5f, 0.5f, -6f);
            SpriteFx.Burst((Vector2)transform.position + Vector2.right * 2f, new Color(0.7f, 0.6f, 0.45f), 10, 5f, 0.5f, -6f);
            // Recuperación larga: la ventana para pasar a su espalda.
            yield return new WaitForSeconds(0.75f / SpeedMultiplier);
            EndAttack();
        }

        protected override IEnumerator PhaseTwoRoutine()
        {
            Play("shield_block", true);
            GameNotifications.Post("¡El Autómata rompe su juramento!", "Ataca más rápido y sin descanso");
            if (visorGlow != null)
            {
                visorGlow.color = new Color(0.69f, 0.15f, 0.23f);
                visorGlow.intensity *= 1.4f;
            }
            _guardBroken = false;
            _blockedHits = 0;
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                CameraShake.AddTrauma(Time.deltaTime);
                if (Random.value < 0.3f)
                    SpriteFx.Burst((Vector2)transform.position + new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(0.5f, 4f)),
                                   new Color(0.69f, 0.15f, 0.23f), 3, 2.5f, 0.6f, -1f);
                yield return null;
            }
        }

        #endregion

        protected override void OnDefeatedCleanup()
        {
            Health.DamageFilter = null;
            _guardBroken = false;
            if (visorGlow != null) visorGlow.intensity *= 0.2f;
        }

        protected override void FixedUpdate()
        {
            // Durante el salto la velocidad la pone la corrutina.
            if (Dead || (!Busy && Started)) Body.linearVelocity = new Vector2(0f, Body.linearVelocity.y);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.56f, 0.7f, 1f, 0.6f);
            Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(slashOffset.x * Facing, slashOffset.y), slashSize);
            Gizmos.DrawWireCube((Vector2)transform.position + Vector2.up * (smashSize.y / 2f), smashSize);
        }
    }
}

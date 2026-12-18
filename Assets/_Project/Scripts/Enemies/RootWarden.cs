using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Guardián de las Raíces: coloso de madera antigua y musgo con ojos ámbar, jefe del Bosque Susurrante.
    /// · Golpe de Raíces (slam_roots): golpea el suelo y una hilera de raíces brota hacia el Guardián.
    /// · Embestida (charge): carga a lo ancho de la arena; si choca contra un muro queda aturdido (hurt) y
    ///   expuesto. Saltar por encima es la respuesta.
    /// · Fase 2 (≤ 50 %): frenesí (todo un 30 % más rápido, raíces a ambos lados) y, cada pocos segundos,
    ///   una raíz avisada brota bajo los pies del Guardián.
    /// </summary>
    public class RootWarden : ZoneBoss
    {
        [Header("Raíces")]
        [SerializeField] private Sprite[] spikeFrames;
        [SerializeField] private Sprite telegraphSprite;
        [SerializeField, Min(0)] private int spikeDamage = 16;
        [SerializeField, Min(1)] private int spikesPerSlam = 6;
        [SerializeField, Min(0.5f)] private float spikeSpacing = 1.7f;
        [SerializeField, Min(0.5f)] private float hauntInterval = 3f;

        [Header("Golpe")]
        [SerializeField, Min(0)] private int slamDamage = 20;
        [SerializeField] private Vector2 slamOffset = new Vector2(2.4f, 1.2f);
        [SerializeField] private Vector2 slamSize = new Vector2(3.4f, 2.6f);

        [Header("Embestida")]
        [SerializeField, Min(0)] private int chargeDamage = 22;
        [SerializeField, Min(1f)] private float chargeSpeed = 11f;
        [SerializeField, Min(1f)] private float chargeMaxDistance = 22f;
        [SerializeField, Min(0.2f)] private float stunSeconds = 1.8f;
        [SerializeField] private Vector2 chargeBox = new Vector2(3.2f, 3.6f);

        [Header("Luz")]
        [SerializeField] private Light2D eyeGlow;

        private Coroutine _haunt;

        protected override void ChooseAttack(float dx)
        {
            FacePlayer();
            float distance = Mathf.Abs(dx);
            // Cada tercer ataque, o si el Guardián se aleja, embiste; de cerca, golpe de raíces.
            if (AttackCount % 3 == 0 || distance > 9f) StartCoroutine(Charge());
            else StartCoroutine(SlamRoots());
        }

        protected override void OnFightStarted()
        {
            if (eyeGlow != null) eyeGlow.intensity *= 1.5f;
        }

        private IEnumerator SlamRoots()
        {
            Busy = true;
            float speed = SpeedMultiplier;
            Play("slam_roots", true);
            if (animator != null) animator.speed = speed;
            AudioManager.PlaySfx(Sfx.VoxBossGrowl, 1f, 0.7f);
            // Aviso: los brazos se alzan (fotogramas 0–2, ojos rojos).
            yield return new WaitForSeconds(0.62f / speed);
            AudioManager.PlaySfx(Sfx.Shockwave, 1f, 0.8f);
            CameraShake.AddTrauma(0.35f);
            Vector2 slam = (Vector2)transform.position + new Vector2(slamOffset.x * Facing, slamOffset.y);
            HitBox(slam, slamSize, slamDamage, new Vector2(Facing * 8f, 8f), 0.1f);
            SpriteFx.Burst(slam + Vector2.down, new Color(0.36f, 0.27f, 0.18f), 12, 4f, 0.5f, -6f);

            // Hilera de raíces avanzando por el suelo; en frenesí, también hacia atrás.
            StartCoroutine(RootLine(Facing, slam.x));
            if (PhaseTwo) StartCoroutine(RootLine(-Facing, transform.position.x - Facing * 1.5f));
            yield return new WaitForSeconds(0.55f / speed);
            EndAttack();
        }

        private IEnumerator RootLine(int direction, float startX)
        {
            float y = GroundY();
            for (int i = 0; i < spikesPerSlam; i++)
            {
                float x = startX + direction * (1f + i * spikeSpacing);
                if (Physics2D.OverlapPoint(new Vector2(x, y + 0.5f), groundMask) != null) yield break; // muro
                RootSpikeHazard.Spawn(new Vector2(x, y), spikeFrames, telegraphSprite, spikeDamage, playerMask, gameObject,
                                      0.28f, 0.45f);
                yield return new WaitForSeconds(0.11f / SpeedMultiplier);
            }
        }

        private IEnumerator Charge()
        {
            Busy = true;
            float speed = SpeedMultiplier;
            Play("charge", true);
            AudioManager.PlaySfx(Sfx.BossRoar, 0.8f, 1.15f);
            // Pateo previo: escarba el suelo.
            for (int i = 0; i < 3; i++)
            {
                AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 1f, 0.7f, 10f, 22f);
                SpriteFx.Burst((Vector2)transform.position + new Vector2(-Facing * 1.2f, 0.1f), new Color(0.36f, 0.27f, 0.18f), 4, 2.5f, 0.4f, -5f);
                yield return new WaitForSeconds(0.2f / speed);
            }

            bool hitPlayer = false;
            bool hitWall = false;
            float travelled = 0f;
            float nextStep = 0f;
            while (travelled < chargeMaxDistance && !Dead)
            {
                if (WallAhead(chargeBox.x * 0.55f, 1.2f)) { hitWall = true; break; }
                float step = chargeSpeed * speed;
                Body.linearVelocity = new Vector2(Facing * step, Body.linearVelocity.y);
                travelled += step * Time.fixedDeltaTime;
                if (!hitPlayer)
                    hitPlayer = HitBox((Vector2)transform.position + new Vector2(Facing * 0.8f, chargeBox.y / 2f), chargeBox,
                                       chargeDamage, new Vector2(Facing * 12f, 7f), 0.12f);
                if (Time.time >= nextStep)
                {
                    nextStep = Time.time + 0.16f;
                    AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 1f, 0.8f, 10f, 22f);
                    CameraShake.AddTrauma(0.06f);
                }
                yield return new WaitForFixedUpdate();
            }
            Body.linearVelocity = new Vector2(0f, Body.linearVelocity.y);

            if (hitWall)
            {
                // Choca contra el muro: aturdido y expuesto.
                Play("hurt", true);
                AudioManager.PlaySfx(Sfx.Shockwave, 1f, 0.6f);
                AudioManager.PlaySfx(Sfx.VoxBossGrowl, 1f, 0.55f);
                CameraShake.AddTrauma(0.6f);
                SpriteFx.Burst((Vector2)transform.position + new Vector2(Facing * 1.6f, 2f), new Color(0.48f, 0.6f, 0.3f), 14, 4f, 0.7f, -3f);
                yield return new WaitForSeconds((PhaseTwo ? stunSeconds * 0.65f : stunSeconds) / Difficulty.BossAggression);
                EndAttack(-0.4f);
            }
            else
            {
                yield return new WaitForSeconds(0.3f);
                EndAttack();
            }
        }

        protected override IEnumerator PhaseTwoRoutine()
        {
            Play("slam_roots", true);
            GameNotifications.Post("¡El Guardián de las Raíces enloquece!", "Las raíces despiertan bajo tus pies");
            if (eyeGlow != null)
            {
                eyeGlow.color = new Color(1f, 0.45f, 0.15f);
                eyeGlow.intensity *= 1.6f;
            }
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                CameraShake.AddTrauma(Time.deltaTime * 1.4f);
                if (Random.value < 0.3f)
                    SpriteFx.Burst((Vector2)transform.position + new Vector2(Random.Range(-2f, 2f), Random.Range(0.5f, 4f)),
                                   new Color(1f, 0.6f, 0.2f), 3, 2.5f, 0.6f, -1f);
                yield return null;
            }
            // Raíz en círculo alrededor del jefe para alejar al Guardián.
            float y = GroundY();
            for (int i = 1; i <= 2; i++)
            {
                RootSpikeHazard.Spawn(new Vector2(transform.position.x + i * 2.2f, y), spikeFrames, telegraphSprite, spikeDamage, playerMask, gameObject, 0.3f);
                RootSpikeHazard.Spawn(new Vector2(transform.position.x - i * 2.2f, y), spikeFrames, telegraphSprite, spikeDamage, playerMask, gameObject, 0.3f);
            }
            _haunt = StartCoroutine(Haunt());
        }

        /// <summary>Fase 2: una raíz avisada brota bajo el Guardián cada <see cref="hauntInterval"/> segundos.</summary>
        private IEnumerator Haunt()
        {
            yield return new WaitForSeconds(1.5f);
            while (!Dead)
            {
                if (Player != null && !Busy)
                {
                    RaycastHit2D ground = Physics2D.Raycast((Vector2)Player.position + Vector2.up * 0.5f, Vector2.down, 12f, groundMask);
                    if (ground.collider != null)
                        RootSpikeHazard.Spawn(ground.point, spikeFrames, telegraphSprite, spikeDamage, playerMask, gameObject, 0.7f);
                }
                yield return new WaitForSeconds(hauntInterval / Difficulty.BossAggression);
            }
        }

        protected override void OnDefeatedCleanup()
        {
            if (_haunt != null) StopCoroutine(_haunt);
            if (eyeGlow != null) eyeGlow.intensity *= 0.3f;
        }

        private float GroundY()
        {
            RaycastHit2D hit = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 0.5f, Vector2.down, 4f, groundMask);
            return hit.collider != null ? hit.point.y : transform.position.y;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
            Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(slamOffset.x * Facing, slamOffset.y), slamSize);
        }
    }
}

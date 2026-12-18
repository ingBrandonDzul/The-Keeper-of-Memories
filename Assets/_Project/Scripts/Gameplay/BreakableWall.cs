using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Muro agrietado que esconde un pasaje. Recibe golpes de la espada del Guardián (un hijo trigger en la capa
    /// Default lo hace golpeable; el colisionador sólido va en Ground). Tras <see cref="hitsToBreak"/> golpes se
    /// derrumba, destapa la sala secreta (se desvanece la "tapa" que la oculta) y queda roto para siempre.
    /// </summary>
    public class BreakableWall : MonoBehaviour, IDamageable
    {
        [SerializeField] private string wallId;
        [SerializeField, Min(1)] private int hitsToBreak = 3;
        [Tooltip("Colisionador sólido que bloquea el paso.")]
        [SerializeField] private Collider2D solid;
        [Tooltip("Sprites del muro; se agrietan con cada golpe.")]
        [SerializeField] private SpriteRenderer[] visuals;
        [Tooltip("Tapa que oculta la sala secreta; se desvanece al romperlo.")]
        [SerializeField] private SpriteRenderer[] secretCover;
        [SerializeField] private Color debrisColor = new Color(0.5f, 0.46f, 0.42f, 1f);

        private int _hits;
        private bool _broken;

        public Team Team => Team.Neutral;
        public bool IsAlive => !_broken;
        public string SaveId => "wall:" + (string.IsNullOrEmpty(wallId) ? $"{gameObject.scene.name}_{name}" : wallId);

        private void Start()
        {
            if (PlayerProgress.IsCollected(SaveId)) Break(true);
        }

        public bool TryTakeDamage(in DamageInfo info)
        {
            // Solo el Guardián rompe muros (no los enemigos ni sus proyectiles).
            if (_broken || info.SourceTeam != Team.Player) return false;
            _hits++;
            AudioManager.PlaySfxAt(Sfx.HitImpact, info.HitPoint, 1f, 0.7f, 6f, 18f);
            CameraShake.AddTrauma(0.12f);
            SpriteFx.Burst(info.HitPoint, debrisColor, 7, 3.5f, 0.45f, -7f);
            float k = (float)_hits / hitsToBreak;
            foreach (SpriteRenderer r in visuals)
                if (r != null) r.color = Color.Lerp(Color.white, new Color(0.65f, 0.6f, 0.58f), k);
            StartCoroutine(Shake());
            if (_hits >= hitsToBreak) Break(false);
            return true;
        }

        private IEnumerator Shake()
        {
            Vector3 origin = transform.localPosition;
            for (float t = 0f; t < 0.15f; t += Time.deltaTime)
            {
                transform.localPosition = origin + (Vector3)(Random.insideUnitCircle * 0.06f);
                yield return null;
            }
            transform.localPosition = origin;
        }

        private void Break(bool instant)
        {
            _broken = true;
            if (solid != null) solid.enabled = false;
            foreach (Collider2D col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
            if (instant)
            {
                foreach (SpriteRenderer r in visuals) if (r != null) r.enabled = false;
                foreach (SpriteRenderer r in secretCover) if (r != null) r.enabled = false;
                return;
            }

            PlayerProgress.MarkCollected(SaveId);
            AudioManager.PlaySfx(Sfx.Shockwave, 1f, 0.9f);
            AudioManager.PlaySfx(Sfx.SealOpen, 0.7f, 1.3f);
            CameraShake.AddTrauma(0.4f);
            Bounds b = solid != null ? solid.bounds : new Bounds(transform.position, Vector3.one);
            for (int i = 0; i < 4; i++)
                SpriteFx.Burst(new Vector2(b.center.x, b.min.y + b.size.y * (i + 0.5f) / 4f), debrisColor, 10, 5f, 0.8f, -9f, 1.4f);
            GameNotifications.Post("¡Un pasaje oculto!", "El muro agrietado se derrumba");
            StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            foreach (SpriteRenderer r in visuals) if (r != null) r.enabled = false;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float a = 1f - t / 0.8f;
                foreach (SpriteRenderer r in secretCover)
                    if (r != null) r.color = new Color(r.color.r, r.color.g, r.color.b, a);
                yield return null;
            }
            foreach (SpriteRenderer r in secretCover) if (r != null) r.enabled = false;
        }
    }
}

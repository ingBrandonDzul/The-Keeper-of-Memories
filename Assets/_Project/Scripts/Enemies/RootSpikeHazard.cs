using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Raíz que brota del suelo (Guardián de las Raíces). Ciclo: aviso (tierra que tiembla y un brillo ámbar
    /// en el suelo) → brota y daña mientras está arriba → se retrae. Se crea en tiempo de ejecución con
    /// <see cref="Spawn"/>; los fotogramas del brote los pasa el jefe (fx_rootspike).
    /// </summary>
    public class RootSpikeHazard : MonoBehaviour
    {
        private static readonly Color Warning = new Color(1f, 0.69f, 0.31f, 0.85f);
        private static readonly Color Dirt = new Color(0.36f, 0.27f, 0.18f, 1f);

        private SpriteRenderer _renderer;
        private SpriteRenderer _telegraph;
        private Sprite[] _frames;
        private int _damage;
        private LayerMask _playerMask;
        private Vector2 _size;
        private GameObject _owner;

        /// <summary>Crea una raíz con los pies en <paramref name="groundPoint"/>.</summary>
        public static RootSpikeHazard Spawn(Vector2 groundPoint, Sprite[] frames, Sprite telegraphSprite, int damage,
                                           LayerMask playerMask, GameObject owner, float telegraph = 0.6f,
                                           float upTime = 0.55f, float height = 2.6f)
        {
            var go = new GameObject("RootSpike");
            go.transform.position = groundPoint;
            var spike = go.AddComponent<RootSpikeHazard>();
            spike.Init(frames, telegraphSprite, damage, playerMask, owner, height);
            spike.StartCoroutine(spike.Run(telegraph, upTime));
            return spike;
        }

        private void Init(Sprite[] frames, Sprite telegraphSprite, int damage, LayerMask playerMask, GameObject owner, float height)
        {
            _frames = frames;
            _damage = damage;
            _playerMask = playerMask;
            _owner = owner;
            _size = new Vector2(1.1f, height);

            var tele = new GameObject("Telegraph");
            tele.transform.SetParent(transform, false);
            tele.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            tele.transform.localScale = new Vector3(1.6f, 0.18f, 1f);
            _telegraph = tele.AddComponent<SpriteRenderer>();
            _telegraph.sprite = telegraphSprite;
            _telegraph.color = Warning;
            _telegraph.sortingLayerName = "FX";

            var body = new GameObject("Root");
            body.transform.SetParent(transform, false);
            _renderer = body.AddComponent<SpriteRenderer>();
            _renderer.sortingLayerName = "FX";
            _renderer.enabled = false;
            if (frames == null || frames.Length == 0)
            {
                // Sin arte: un tronco liso del color de la madera.
                _renderer.sprite = telegraphSprite;
                _renderer.color = Dirt;
                body.transform.localPosition = new Vector3(0f, height / 2f, 0f);
                body.transform.localScale = new Vector3(0.7f, height, 1f);
            }
        }

        private IEnumerator Run(float telegraph, float upTime)
        {
            AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 0.6f, 0.6f, 6f, 18f);
            for (float t = 0f; t < telegraph; t += Time.deltaTime)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(t * 28f);
                _telegraph.color = new Color(Warning.r, Warning.g, Warning.b, Warning.a * pulse);
                if (Random.value < 0.25f) SpriteFx.Burst((Vector2)transform.position + Vector2.up * 0.1f, Dirt, 2, 1.6f, 0.35f, -4f);
                yield return null;
            }
            _telegraph.enabled = false;
            _renderer.enabled = true;
            AudioManager.PlaySfxAt(Sfx.Shockwave, transform.position, 0.7f, 1.25f, 6f, 18f);
            SpriteFx.Burst((Vector2)transform.position + Vector2.up * 0.2f, Dirt, 8, 3.5f, 0.5f, -6f);

            bool hit = false;
            int frameCount = _frames != null ? _frames.Length : 0;
            float rise = 0.16f;
            for (float t = 0f; t < upTime + rise; t += Time.deltaTime)
            {
                if (frameCount > 0)
                {
                    // Los fotogramas del brote se reparten en la subida y se queda en el último.
                    int index = Mathf.Min(frameCount - 1, Mathf.FloorToInt(t / rise * frameCount));
                    _renderer.sprite = _frames[index];
                }
                if (!hit && t >= rise * 0.5f) hit = TryHit();
                yield return null;
            }
            // Retracción: se hunde y se apaga.
            Vector3 start = _renderer.transform.localPosition;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = t / 0.25f;
                _renderer.transform.localPosition = start + Vector3.down * (_size.y * k);
                _renderer.color = new Color(_renderer.color.r, _renderer.color.g, _renderer.color.b, 1f - k);
                yield return null;
            }
            Destroy(gameObject);
        }

        private bool TryHit()
        {
            Vector2 center = (Vector2)transform.position + Vector2.up * (_size.y / 2f);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, _size, 0f, _playerMask.value != 0 ? _playerMask.value : ~0);
            foreach (Collider2D col in hits)
            {
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || target.Team != Team.Player || !target.IsAlive) continue;
                Vector2 point = col.ClosestPoint(center);
                float side = Mathf.Sign(point.x - transform.position.x);
                var info = new DamageInfo(_damage, new Vector2(side * 4f, 11f), point, Team.Enemy, _owner != null ? _owner : gameObject, 0.06f);
                if (!target.TryTakeDamage(info)) return false;
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Enemy, point, _damage, 0.06f));
                return true;
            }
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.5f);
            Gizmos.DrawWireCube((Vector2)transform.position + Vector2.up * (_size.y / 2f), _size);
        }
    }
}

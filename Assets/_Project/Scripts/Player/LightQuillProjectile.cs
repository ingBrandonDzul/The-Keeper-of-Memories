using System.Collections.Generic;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Flecha de Luz: el proyectil del arco del Guardián. Se crea por código (sin prefab).
    /// Trayectoria: traslación lineal p(t) = p0 + d·v·t. El sprite (fx_lightarrow, de FxLibrary) se orienta
    /// con R(θ), θ = atan2(d), alterna sus dos frames de brillo y "vibra" con una escala senoidal leve
    /// S(1 + a·sin ωt, 1 − a·sin ωt). Para no atravesar enemigos a 20 u/s cada tick se barre el segmento
    /// recorrido con un CircleCast. (El nombre de la clase se conserva de cuando era la Pluma de Luz.)
    /// </summary>
    public class LightQuillProjectile : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.86f, 0.45f);
        private static Sprite _quillSprite;
        private static bool _searched;

        private readonly HashSet<IDamageable> _hit = new HashSet<IDamageable>();
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
        private ContactFilter2D _targets;
        private LayerMask _ground;
        private GameObject _owner;
        private Vector2 _direction;
        private float _speed;
        private float _lifetime;
        private float _age;
        private int _damage;
        private int _pierceLeft;
        private bool _dead;
        private SpriteRenderer _renderer;
        private Vector3 _baseScale;
        private float _trailTimer;
        private Sprite[] _frames;

        /// <summary>Crea y dispara una flecha.</summary>
        /// <param name="pierce">Cuántos enemigos atraviesa (0 = se deshace en el primero).</param>
        public static LightQuillProjectile Fire(GameObject owner, Vector2 origin, Vector2 direction, int damage, float speed,
                                                float lifetime, int pierce, LayerMask ground, float size = 1f)
        {
            var go = new GameObject("Light Arrow");
            go.transform.position = origin;
            var quill = go.AddComponent<LightQuillProjectile>();
            quill.Init(owner, direction, damage, speed, lifetime, pierce, ground, size);
            return quill;
        }

        private void Init(GameObject owner, Vector2 direction, int damage, float speed, float lifetime, int pierce,
                          LayerMask ground, float size)
        {
            _owner = owner;
            _direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            _damage = damage;
            _speed = speed;
            _lifetime = lifetime;
            _pierceLeft = pierce;
            _ground = ground;
            _targets = new ContactFilter2D { useTriggers = true };

            _renderer = gameObject.AddComponent<SpriteRenderer>();
            FxLibrary arrowLibrary = FxLibrary.Instance;
            _frames = arrowLibrary != null && arrowLibrary.lightArrow != null && arrowLibrary.lightArrow.Length > 0
                ? arrowLibrary.lightArrow : null;
            _renderer.sprite = _frames != null ? _frames[0] : QuillSprite();
            _renderer.color = Color.white;
            _renderer.sortingLayerName = "FX";
            _renderer.sortingOrder = 30;
            FxLibrary library = FxLibrary.Instance;
            if (library != null && library.unlitMaterial != null) _renderer.sharedMaterial = library.unlitMaterial;
            if (_renderer.sprite == null && library != null) _renderer.sprite = library.mote;

            _baseScale = Vector3.one * size;
            transform.localScale = _baseScale;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);

            var glow = gameObject.AddComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.color = Gold;
            glow.intensity = 0.9f;
            glow.pointLightOuterRadius = 1.6f * size;
            glow.pointLightInnerRadius = 0.2f;
        }

        private static Sprite QuillSprite()
        {
            if (_searched) return _quillSprite;
            _searched = true;
            _quillSprite = Resources.Load<Sprite>("KeeperFx/fx_light_quill");
            return _quillSprite;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _quillSprite = null;
            _searched = false;
        }

        private void FixedUpdate()
        {
            if (_dead) return;
            float dt = Time.fixedDeltaTime;
            _age += dt;
            if (_age >= _lifetime)
            {
                Vanish(transform.position);
                return;
            }

            Vector2 from = transform.position;
            float distance = _speed * dt;

            // Escenario: la flecha se deshace contra el suelo y las paredes.
            RaycastHit2D wall = Physics2D.CircleCast(from, 0.12f, _direction, distance, _ground);
            float travel = wall.collider != null && !wall.collider.isTrigger ? wall.distance : distance;

            int count = Physics2D.CircleCast(from, 0.28f, _direction, _targets, _hits, travel);
            for (int i = 0; i < count && !_dead; i++)
                TryHit(_hits[i].collider, _hits[i].point);

            if (_dead) return;
            transform.position = from + _direction * travel;
            if (travel < distance)
            {
                Vanish(transform.position);
                return;
            }

            // Vibración: escala anisótropa senoidal leve sobre el eje de la flecha, y brillo alterno.
            float flutter = (_frames != null ? 0.04f : 0.12f) * Mathf.Sin(_age * 40f);
            if (_frames != null && _frames.Length > 1) _renderer.sprite = _frames[(int)(_age * 16f) % _frames.Length];
            transform.localScale = new Vector3(_baseScale.x * (1f + flutter), _baseScale.y * (1f - flutter), 1f);

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.02f;
                FxLibrary library = FxLibrary.Instance;
                if (library != null && library.mote != null)
                    SpriteFx.Spawn(library.mote, (Vector2)transform.position - _direction * 0.3f,
                                   -_direction * 1.5f + Random.insideUnitCircle * 0.6f, 0f, 0f, 0.3f, 1.4f, 0.2f,
                                   new Color(Gold.r, Gold.g, Gold.b, 0.9f));
            }
        }

        private void TryHit(Collider2D col, Vector2 point)
        {
            if (col == null || (_owner != null && col.transform.IsChildOf(_owner.transform))) return;
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (DamageableUtility.IsMissing(target) || !target.IsAlive || target.Team == Team.Player || _hit.Contains(target)) return;
            _hit.Add(target);

            var info = new DamageInfo(_damage, new Vector2(Mathf.Sign(_direction.x) * 3f, 1.5f), point, Team.Player,
                                      _owner != null ? _owner : gameObject, 0.03f);
            if (!target.TryTakeDamage(info)) return;
            CombatEvents.RaiseHitConfirmed(new HitEvent(_owner != null ? _owner : gameObject, Team.Player, point, _damage, 0.03f));
            SpriteFx.Burst(point, Gold, 8, 3f, 0.35f, 0f);

            if (_pierceLeft-- <= 0) Vanish(point);
        }

        private void Vanish(Vector2 at)
        {
            if (_dead) return;
            _dead = true;
            SpriteFx.Burst(at, Gold, 6, 2f, 0.3f, 0f);
            Destroy(gameObject);
        }
    }
}

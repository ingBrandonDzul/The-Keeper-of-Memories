using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KeeperOfMemories.Gameplay
{
    public enum LootKind
    {
        Coin = 0,
        Potion = 1,
    }

    /// <summary>
    /// Botín que sueltan los enemigos: Monedas de Memoria y Pociones de Éter. Se crea por código (sin prefab).
    /// Física propia y barata: salta con una velocidad inicial, cae con gravedad y rebota en el suelo
    /// (raycast contra la capa Ground, con amortiguación). Tras un instante, si el jugador está cerca,
    /// lo atrae con una aceleración creciente (imán) y se recoge al tocarlo. Las monedas desaparecen a
    /// los 20 s parpadeando los últimos 4; las pociones se quedan hasta que se recogen.
    /// </summary>
    public class LootPickup : MonoBehaviour
    {
        private const float Gravity = 28f;
        private const float Radius = 0.22f;
        private const float MagnetDelay = 0.45f;
        private const float MagnetRadius = 2.6f;
        private const float CollectRadius = 0.55f;
        private const float CoinLifetime = 20f;
        private const float BlinkTime = 4f;

        private static readonly Color CoinGold = new Color(1f, 0.84f, 0.42f);
        private static readonly Color Ether = new Color(0.45f, 0.95f, 0.85f);

        private LootKind _kind;
        private int _value;
        private Vector2 _velocity;
        private float _age;
        private bool _resting;
        private bool _magnet;
        private float _magnetSpeed;
        private int _groundMask;
        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private float _frameTime;
        private float _fullNoticeAt;

        /// <summary>Suelta un objeto de botín con una velocidad inicial.</summary>
        public static LootPickup Spawn(LootKind kind, Vector2 position, Vector2 velocity, int value = 1)
        {
            var go = new GameObject(kind == LootKind.Coin ? "Loot Coin" : "Loot Potion");
            go.transform.position = position;
            var loot = go.AddComponent<LootPickup>();
            loot.Init(kind, velocity, value);
            return loot;
        }

        private void Init(LootKind kind, Vector2 velocity, int value)
        {
            _kind = kind;
            _value = Mathf.Max(1, value);
            _velocity = velocity;
            _groundMask = LayerMask.GetMask("Ground");
            if (_groundMask == 0) _groundMask = 1;

            FxLibrary library = FxLibrary.Instance;
            _frames = library == null ? null : (kind == LootKind.Coin ? library.coin : library.potion);
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sortingLayerName = "Gameplay";
            _renderer.sortingOrder = 9;
            if (library != null && library.unlitMaterial != null) _renderer.sharedMaterial = library.unlitMaterial;
            if (_frames != null && _frames.Length > 0) _renderer.sprite = _frames[0];
            else if (library != null) _renderer.sprite = library.mote;
            // Monedas de más valor, un poco más grandes.
            float size = kind == LootKind.Coin ? (value >= 5 ? 0.95f : 0.75f) : 0.8f;
            transform.localScale = Vector3.one * size;
            _frameTime = Random.value; // que no giren todas a la vez

            var glow = gameObject.AddComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.color = kind == LootKind.Coin ? CoinGold : Ether;
            glow.intensity = kind == LootKind.Coin ? 0.45f : 0.8f;
            glow.pointLightOuterRadius = kind == LootKind.Coin ? 0.9f : 1.6f;
            glow.pointLightInnerRadius = 0.05f;
        }

        private void Update()
        {
            if (_frames == null || _frames.Length < 2) return;
            _frameTime += Time.deltaTime * (_kind == LootKind.Coin ? 10f : 8f);
            _renderer.sprite = _frames[(int)_frameTime % _frames.Length];
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _age += dt;

            if (_kind == LootKind.Coin)
            {
                if (_age > CoinLifetime)
                {
                    Destroy(gameObject);
                    return;
                }
                if (_age > CoinLifetime - BlinkTime)
                    _renderer.enabled = Mathf.Repeat(_age, 0.2f) < 0.12f;
            }

            Transform player = PlayerEvents.PlayerTransform;
            Vector2 target = player != null ? (Vector2)player.position + Vector2.up * 1.1f : Vector2.zero;
            bool canTake = _kind == LootKind.Coin || !PlayerProgress.PotionsFull;

            if (player != null && _age > MagnetDelay && canTake)
            {
                float distance = Vector2.Distance(transform.position, target);
                if (!_magnet && distance < MagnetRadius) _magnet = true;
                if (_magnet)
                {
                    // Imán: velocidad que crece con el tiempo hacia el pecho del jugador.
                    _magnetSpeed = Mathf.Min(_magnetSpeed + 40f * dt, 22f);
                    Vector2 step = Vector2.MoveTowards(transform.position, target, Mathf.Max(4f, _magnetSpeed) * dt);
                    transform.position = step;
                    if (Vector2.Distance(step, target) < CollectRadius) Collect();
                    return;
                }
            }
            else if (player != null && !canTake && _age > MagnetDelay &&
                     Vector2.Distance(transform.position, target) < 1.2f && Time.time >= _fullNoticeAt)
            {
                _fullNoticeAt = Time.time + 4f;
                GameNotifications.Post("Bolsa de pociones llena", "Bebe una con R para hacer sitio");
            }

            if (_resting) return;
            _velocity.y -= Gravity * dt;
            Vector2 position = transform.position;
            Vector2 move = _velocity * dt;

            // Paredes: se frena en seco.
            if (move.x != 0f)
            {
                RaycastHit2D wall = Physics2D.Raycast(position, new Vector2(Mathf.Sign(move.x), 0f), Mathf.Abs(move.x) + Radius, _groundMask);
                if (wall.collider != null && !wall.collider.isTrigger)
                {
                    move.x = 0f;
                    _velocity.x = -_velocity.x * 0.3f;
                }
            }

            // Suelo: rebote amortiguado hasta quedarse quieto.
            if (move.y < 0f)
            {
                RaycastHit2D ground = Physics2D.Raycast(position, Vector2.down, -move.y + Radius, _groundMask);
                if (ground.collider != null && !ground.collider.isTrigger)
                {
                    position.y = ground.point.y + Radius;
                    move.y = 0f;
                    _velocity.y = -_velocity.y * 0.4f;
                    _velocity.x *= 0.55f;
                    if (_velocity.y < 1.5f)
                    {
                        _velocity = Vector2.zero;
                        _resting = true;
                    }
                }
            }

            transform.position = position + move;
            if (transform.position.y < -60f) Destroy(gameObject); // cayó al vacío
        }

        private void Collect()
        {
            Vector2 at = transform.position;
            if (_kind == LootKind.Coin)
            {
                // Amuletos (p. ej., Sello del Juramento) suben la ganancia; los puntos siguen siendo por moneda base.
                PlayerProgress.AddCoins(Mathf.Max(1, Mathf.RoundToInt(_value * PlayerProgress.CoinGainMultiplier)));
                ScoreManager.Add(_value * ScoreManager.CoinPoints);
                AudioManager.PlaySfx(Sfx.Coin, 1f, Random.Range(0.95f, 1.12f));
                SpriteFx.Burst(at, CoinGold, 5, 1.8f, 0.3f, 0f);
            }
            else
            {
                if (!PlayerProgress.AddPotion()) return;
                AudioManager.PlaySfx(Sfx.ItemPickup, 1f, 1.1f);
                SpriteFx.Burst(at, Ether, 12, 2.4f, 0.6f, -1f);
                GameNotifications.Post("Poción de Éter guardada",
                    $"{PlayerProgress.Potions}/{PlayerProgress.MaxPotions} en la bolsa · R para beber");
            }
            Destroy(gameObject);
        }
    }
}

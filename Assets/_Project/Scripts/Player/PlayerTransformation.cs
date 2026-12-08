using System.Collections;
using System.Collections.Generic;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using KeeperOfMemories.UI;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Ascensión del Guardián: la transformación del protagonista.
    ///
    /// La Resonancia (0..1) sube al golpear (+6 %), al derrotar enemigos (+12 %) y se llena entera al
    /// purificar un recuerdo. Llena, Q / O / LB despierta la forma dorada durante <see cref="duration"/> s:
    ///   - Daño ×1,5, ataques un 25 % más rápidos, movimiento ×1,2 y daño recibido a la mitad.
    ///   - La Pluma de Luz lanza tres plumas en abanico que atraviesan enemigos.
    ///   - Al despertar suelta una onda de luz que golpea y empuja a todo lo que esté cerca.
    ///
    /// Transformaciones geométricas visibles (temario de Graficación):
    ///   - Escalado: el cuerpo crece a ×1,15 con un rebote (pico ×1,35) usando S(s, s) sobre los pies.
    ///   - Rotación: tres runas orbitan en una elipse p = c + (rx·cos θ, ry·sin θ); el anillo de la onda
    ///     reparte 24 partículas con R(k·15°).
    ///   - Traslación + desvanecido: estelas (afterimages) que copian el sprite actual y se apagan.
    ///   - Aura: copia del sprite detrás, escalada ×1,12 alrededor de su centro: T(c)·S(1,12)·T(−c).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerTransformation : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.84f, 0.42f);
        private static readonly Color Tint = new Color(1f, 0.95f, 0.74f);

        [SerializeField, Min(1f)] private float duration = 15f;
        [SerializeField, Range(0f, 1f)] private float gainPerHit = 0.06f;
        [SerializeField, Range(0f, 1f)] private float gainPerKill = 0.12f;
        [SerializeField, Min(1f)] private float damageMultiplier = 1.5f;
        [SerializeField, Min(1f)] private float attackSpeedMultiplier = 1.25f;
        [SerializeField, Min(1f)] private float moveSpeedMultiplier = 1.2f;
        [SerializeField, Range(0.1f, 1f)] private float damageTaken = 0.5f;
        [SerializeField, Min(1f)] private float bodyScale = 1.15f;
        [Header("Onda de luz al despertar")]
        [SerializeField, Min(0f)] private float burstRadius = 4f;
        [SerializeField, Min(0)] private int burstDamage = 25;

        // La Resonancia se conserva entre niveles (el jugador se crea de nuevo en cada escena).
        private static float _savedResonance;

        private PlayerController _player;
        private float _resonance;
        private float _remaining;
        private bool _transformed;
        private bool _awakening;
        private Coroutine _routine;

        private SpriteRenderer[] _renderers = new SpriteRenderer[0];
        private Color[] _baseColors = new Color[0];
        private SpriteRenderer _body;
        private SpriteRenderer _aura;
        private readonly List<SpriteRenderer> _runes = new List<SpriteRenderer>();
        private Vector2 _baseVisualScale = Vector2.one;
        private float _scale = 1f;
        private float _tint;
        private float _ghostTimer;
        private float _orbit;
        private float _baseRunSpeed;
        private float _baseAirSpeed;

        public bool IsTransformed => _transformed;
        public float Resonance => _resonance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _savedResonance = 0f;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _resonance = _savedResonance;
        }

        private void Start()
        {
            Transform visual = _player.VisualRoot;
            if (visual != null)
            {
                _baseVisualScale = new Vector2(Mathf.Abs(visual.localScale.x), Mathf.Abs(visual.localScale.y));
                _renderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
                foreach (SpriteRenderer r in _renderers)
                    if (r.sprite != null && (_body == null || r.bounds.size.sqrMagnitude > _body.bounds.size.sqrMagnitude)) _body = r;
            }
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].color;
            ResonanceMeterUI.Ensure();
            Publish();
        }

        private void OnEnable()
        {
            CombatEvents.HitConfirmed += OnHit;
            CombatEvents.EnemyKilled += OnEnemyKilled;
            MemoryEvents.MemoryUnlocked += OnMemoryUnlocked;
            PlayerEvents.ActionPerformed += OnPlayerAction;
        }

        private void OnDisable()
        {
            CombatEvents.HitConfirmed -= OnHit;
            CombatEvents.EnemyKilled -= OnEnemyKilled;
            MemoryEvents.MemoryUnlocked -= OnMemoryUnlocked;
            PlayerEvents.ActionPerformed -= OnPlayerAction;
            if (_transformed || _awakening) EndTransformation(silent: true);
            _savedResonance = _resonance;
        }

        #region Resonancia

        private void OnHit(HitEvent hit)
        {
            if (hit.AttackerTeam != Team.Player || hit.Damage <= 0) return;
            AddResonance(gainPerHit);
        }

        private void OnEnemyKilled(GameObject enemy, Vector2 position) => AddResonance(gainPerKill);

        private void OnMemoryUnlocked(MemorySO memory) => AddResonance(1f);

        private void AddResonance(float amount)
        {
            if (_transformed || _awakening) return;
            bool wasFull = _resonance >= 1f;
            _resonance = Mathf.Clamp01(_resonance + amount);
            if (!wasFull && _resonance >= 1f)
                GameNotifications.Post("Resonancia completa", "Pulsa Q para la Ascensión del Guardián");
            Publish();
        }

        private void Publish() => PlayerEvents.RaiseResonanceChanged(_transformed ? _remaining / duration : _resonance, _transformed);

        private void OnPlayerAction(PlayerAction action, Vector2 position)
        {
            // Morir o reaparecer corta la transformación.
            if ((action == PlayerAction.Death || action == PlayerAction.Respawn) && (_transformed || _awakening))
                EndTransformation(silent: action == PlayerAction.Death);
        }

        #endregion

        #region Activación

        private void FixedUpdate()
        {
            if (_player.InputReader == null) return;
            if (!_player.InputReader.ConsumeTransformPressed()) return;
            if (_transformed || _awakening) return;
            if (_resonance < 1f)
            {
                GameNotifications.Post("Resonancia insuficiente", $"{Mathf.RoundToInt(_resonance * 100f)} % — golpea enemigos para llenarla");
                return;
            }
            PlayerStateId state = _player.CurrentStateId;
            if (!_player.Health.IsAlive || state == PlayerStateId.Dead || state == PlayerStateId.Hurt) return;
            _routine = StartCoroutine(Awaken());
        }

        private IEnumerator Awaken()
        {
            _awakening = true;
            _resonance = 0f;
            _remaining = duration;
            Vector2 center = BodyCenter;
            _player.Health.GrantInvulnerability(1.2f);
            PlayerEvents.RaiseAction(PlayerAction.TransformStart, center);
            CameraShake.AddTrauma(0.7f);

            // Cámara lenta breve mientras la luz se concentra (tiempo real, no escalado).
            TimeScaleController.SetHitStop(0.25f);
            CreateAuraAndRunes();
            for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.45f;
                _tint = k;
                _scale = 1f + (0.35f) * EaseOutBack(k);          // crece hasta pasarse...
                if (Random.value < 0.6f) SpriteFx.Burst(BodyCenter + Random.insideUnitCircle * 1.5f, Gold, 2, 1.5f, 0.4f, 1f);
                yield return null;
            }
            TimeScaleController.ClearHitStop();

            LightBurst(BodyCenter);
            ApplyBuffs(true);
            _transformed = true;
            _awakening = false;
            Publish();

            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                _scale = Mathf.Lerp(1.35f, bodyScale, t / 0.35f);    // ...y se asienta en ×1,15
                yield return null;
            }
            _scale = bodyScale;
            _tint = 1f;

            while (_remaining > 0f)
            {
                _remaining -= Time.deltaTime;
                Publish();
                yield return null;
            }
            _routine = null;
            EndTransformation(silent: false);
        }

        private void EndTransformation(bool silent)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (_awakening) TimeScaleController.ClearHitStop();
            bool wasActive = _transformed || _awakening;
            if (_transformed) ApplyBuffs(false);
            _transformed = false;
            _awakening = false;
            _remaining = 0f;
            _scale = 1f;
            _tint = 0f;
            ApplyVisuals();
            DestroyAuraAndRunes();
            Publish();
            if (wasActive && !silent)
            {
                SpriteFx.Burst(BodyCenter, Gold, 14, 2.5f, 0.6f, -0.5f);
                PlayerEvents.RaiseAction(PlayerAction.TransformEnd, BodyCenter);
            }
        }

        private void ApplyBuffs(bool on)
        {
            PlayerCombat combat = _player.Combat;
            combat.BuffDamageMultiplier = on ? damageMultiplier : 1f;
            combat.BuffSpeedMultiplier = on ? attackSpeedMultiplier : 1f;
            _player.Health.DamageTakenMultiplier = on ? damageTaken : 1f;
            if (on)
            {
                _baseRunSpeed = _player.Movement.runSpeed;
                _baseAirSpeed = _player.Movement.airSpeed;
                _player.Movement.runSpeed = _baseRunSpeed * moveSpeedMultiplier;
                _player.Movement.airSpeed = _baseAirSpeed * moveSpeedMultiplier;
            }
            else if (_baseRunSpeed > 0f)
            {
                _player.Movement.runSpeed = _baseRunSpeed;
                _player.Movement.airSpeed = _baseAirSpeed;
            }
        }

        /// <summary>Onda de luz: golpea y empuja a los enemigos cercanos; anillo de 24 partículas con R(k·15°).</summary>
        private void LightBurst(Vector2 center)
        {
            CameraShake.AddTrauma(0.8f);
            FxLibrary library = FxLibrary.Instance;
            if (library != null && library.mote != null)
            {
                for (int k = 0; k < 24; k++)
                {
                    Vector2 dir = Matrix3x3.Rotation(k * 15f).MultiplyVector(Vector2.right);
                    SpriteFx.Spawn(library.mote, center + dir * 0.4f, dir * 9f, 0f, 0f, 0.55f, 3f, 0.5f, Gold, drag: 3f);
                    SpriteFx.Spawn(library.mote, center + dir * 0.2f, dir * 5f, 0f, 0f, 0.7f, 2f, 0.3f, Color.white, drag: 2f);
                }
            }
            SpriteFx.Burst(center, Gold, 20, 5f, 0.8f, -1f);

            var done = new HashSet<IDamageable>();
            int damage = _player.Combat.ScaleDamage(burstDamage);
            foreach (Collider2D col in Physics2D.OverlapCircleAll(center, burstRadius))
            {
                if (col == null || col.transform.IsChildOf(transform)) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || !target.IsAlive || target.Team == Team.Player || !done.Add(target)) continue;
                Vector2 point = col.ClosestPoint(center);
                float side = Mathf.Sign(point.x - center.x);
                var info = new DamageInfo(damage, new Vector2(side * 8f, 6f), point, Team.Player, gameObject, 0.08f);
                if (target.TryTakeDamage(info))
                    CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Player, point, damage, 0.08f));
            }
        }

        #endregion

        #region Visuales

        private Vector2 BodyCenter => (Vector2)transform.position + Vector2.up * 1.1f * _scale;

        private void LateUpdate()
        {
            if (!_transformed && !_awakening) return;
            ApplyVisuals();
            UpdateAura();
            UpdateRunes();
            UpdateGhosts();
        }

        private void ApplyVisuals()
        {
            Transform visual = _player.VisualRoot;
            if (visual != null)
            {
                // Escala uniforme sobre los pies; el signo de x es la orientación (lo gestiona SetFacing).
                float sign = Mathf.Sign(visual.localScale.x);
                visual.localScale = new Vector3(_baseVisualScale.x * _scale * sign, _baseVisualScale.y * _scale, visual.localScale.z);
            }
            float pulse = _transformed ? 0.08f * Mathf.Sin(Time.time * 6f) : 0f;
            for (int i = 0; i < _renderers.Length; i++)
            {
                SpriteRenderer r = _renderers[i];
                if (r == null) continue;
                Color target = Color.Lerp(_baseColors[i], Tint * (1f + pulse), _tint);
                r.color = new Color(target.r, target.g, target.b, r.color.a);
            }
        }

        private void CreateAuraAndRunes()
        {
            FxLibrary library = FxLibrary.Instance;
            if (_body != null && _aura == null)
            {
                var go = new GameObject("Ascension Aura");
                go.transform.SetParent(_body.transform, false);
                _aura = go.AddComponent<SpriteRenderer>();
                _aura.sortingLayerID = _body.sortingLayerID;
                _aura.sortingOrder = _body.sortingOrder - 1;
                if (library != null && library.unlitMaterial != null) _aura.sharedMaterial = library.unlitMaterial;
            }
            if (_runes.Count == 0 && library != null && library.mote != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    var go = new GameObject($"Ascension Rune {i}");
                    go.transform.SetParent(transform, false);
                    var r = go.AddComponent<SpriteRenderer>();
                    r.sprite = library.mote;
                    r.color = Gold;
                    r.sortingLayerName = "FX";
                    if (library.unlitMaterial != null) r.sharedMaterial = library.unlitMaterial;
                    go.transform.localScale = Vector3.one * 3f;
                    _runes.Add(r);
                }
            }
        }

        private void DestroyAuraAndRunes()
        {
            if (_aura != null) Destroy(_aura.gameObject);
            _aura = null;
            foreach (SpriteRenderer r in _runes)
                if (r != null) Destroy(r.gameObject);
            _runes.Clear();
        }

        /// <summary>Copia del sprite actual, detrás y escalada alrededor de su centro: T(c)·S(s)·T(−c).</summary>
        private void UpdateAura()
        {
            if (_aura == null || _body == null) return;
            _aura.sprite = _body.sprite;
            _aura.enabled = _body.enabled;
            float s = 1.12f + 0.04f * Mathf.Sin(Time.time * 5f);
            Vector3 c = _body.sprite != null ? _body.sprite.bounds.center : Vector3.zero;
            _aura.transform.localScale = new Vector3(s, s, 1f);
            _aura.transform.localPosition = c - c * s;
            float a = (_awakening ? 0.85f : 0.58f) + 0.15f * Mathf.Sin(Time.time * 8f);
            _aura.color = new Color(Gold.r, Gold.g, Gold.b, a * _tint);
        }

        /// <summary>Tres runas en una elipse inclinada; las de "atrás" se dibujan detrás del cuerpo.</summary>
        private void UpdateRunes()
        {
            if (_runes.Count == 0) return;
            _orbit += Time.deltaTime * 220f;
            Vector2 c = Vector2.up * 1.1f * _scale;
            for (int i = 0; i < _runes.Count; i++)
            {
                float angle = (_orbit + i * 120f) * Mathf.Deg2Rad;
                var p = new Vector2(Mathf.Cos(angle) * 1.3f, Mathf.Sin(angle) * 0.45f + 0.25f * Mathf.Cos(angle));
                _runes[i].transform.localPosition = c + p * _scale;
                bool front = Mathf.Sin(angle) < 0f;
                _runes[i].sortingOrder = _body != null ? _body.sortingOrder + (front ? 2 : -2) : 0;
                if (_body != null) _runes[i].sortingLayerID = _body.sortingLayerID;
                float depth = front ? 1f : 0.55f;
                _runes[i].color = new Color(Gold.r, Gold.g, Gold.b, depth * _tint);
                _runes[i].transform.localScale = Vector3.one * (2.2f + 1.2f * depth);
            }
            if (Random.value < 0.15f)
                SpriteFx.Burst(BodyCenter + new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(-1f, 0.8f)), Gold, 1, 0.8f, 0.6f, 1.5f);
        }

        /// <summary>Estelas: copias del sprite que se quedan atrás y se desvanecen al moverse.</summary>
        private void UpdateGhosts()
        {
            if (_body == null || _body.sprite == null || !_body.enabled) return;
            bool moving = _player.Body.linearVelocity.sqrMagnitude > 4f || _player.CurrentStateId == PlayerStateId.Attack;
            _ghostTimer -= Time.deltaTime;
            if (!moving || _ghostTimer > 0f) return;
            _ghostTimer = 0.05f;
            AfterImage.Spawn(_body, new Color(Gold.r, Gold.g * 0.9f, Gold.b * 0.7f, 0.5f), 0.28f);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        #endregion
    }
}

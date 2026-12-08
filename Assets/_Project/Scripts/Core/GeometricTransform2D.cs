using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Matriz 3×3 en coordenadas homogéneas 2D (Graficación: transformaciones geométricas).
    /// Un punto (x, y) se representa como (x, y, 1); traslación, rotación y escala son matrices y se
    /// componen multiplicándolas. Se aplican de derecha a izquierda: en <c>T · R · S</c> primero se
    /// escala, luego se rota y por último se traslada.
    /// </summary>
    [Serializable]
    public struct Matrix3x3
    {
        public float m00, m01, m02;
        public float m10, m11, m12;
        public float m20, m21, m22;

        public static Matrix3x3 Identity => new Matrix3x3 { m00 = 1f, m11 = 1f, m22 = 1f };

        /// <summary>| 1 0 tx | 0 1 ty | 0 0 1 |</summary>
        public static Matrix3x3 Translation(float tx, float ty)
        {
            Matrix3x3 m = Identity;
            m.m02 = tx;
            m.m12 = ty;
            return m;
        }

        public static Matrix3x3 Translation(Vector2 t) => Translation(t.x, t.y);

        /// <summary>| cos -sin 0 | sin cos 0 | 0 0 1 | (ángulo en grados, antihorario).</summary>
        public static Matrix3x3 Rotation(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            Matrix3x3 m = Identity;
            m.m00 = c; m.m01 = -s;
            m.m10 = s; m.m11 = c;
            return m;
        }

        /// <summary>| sx 0 0 | 0 sy 0 | 0 0 1 |</summary>
        public static Matrix3x3 Scale(float sx, float sy)
        {
            Matrix3x3 m = Identity;
            m.m00 = sx;
            m.m11 = sy;
            return m;
        }

        public static Matrix3x3 Scale(Vector2 s) => Scale(s.x, s.y);

        /// <summary>Rotación alrededor de un pivote: T(p) · R(θ) · T(−p).</summary>
        public static Matrix3x3 RotationAround(Vector2 pivot, float degrees) =>
            Translation(pivot) * Rotation(degrees) * Translation(-pivot);

        /// <summary>Escala respecto a un punto fijo: T(p) · S · T(−p).</summary>
        public static Matrix3x3 ScaleAround(Vector2 pivot, Vector2 scale) =>
            Translation(pivot) * Scale(scale) * Translation(-pivot);

        /// <summary>Composición estándar de Unity y de la mayoría de motores: M = T · R · S.</summary>
        public static Matrix3x3 TRS(Vector2 translation, float degrees, Vector2 scale) =>
            Translation(translation) * Rotation(degrees) * Scale(scale);

        public static Matrix3x3 operator *(Matrix3x3 a, Matrix3x3 b)
        {
            return new Matrix3x3
            {
                m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20,
                m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21,
                m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22,
                m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20,
                m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21,
                m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22,
                m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20,
                m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21,
                m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22,
            };
        }

        /// <summary>M · (x, y, 1)</summary>
        public Vector2 MultiplyPoint(Vector2 p) => new Vector2(m00 * p.x + m01 * p.y + m02, m10 * p.x + m11 * p.y + m12);

        /// <summary>M · (x, y, 0): las direcciones no se trasladan.</summary>
        public Vector2 MultiplyVector(Vector2 v) => new Vector2(m00 * v.x + m01 * v.y, m10 * v.x + m11 * v.y);

        public Vector2 GetTranslation() => new Vector2(m02, m12);

        /// <summary>Ángulo de la primera columna (R·S tiene columnas sx·(cos, sin) y sy·(−sin, cos)).</summary>
        public float GetRotationDegrees() => Mathf.Atan2(m10, m00) * Mathf.Rad2Deg;

        public Vector2 GetScale()
        {
            float sx = Mathf.Sqrt(m00 * m00 + m10 * m10);
            float det = m00 * m11 - m01 * m10;
            float sy = sx > 1e-6f ? det / sx : Mathf.Sqrt(m01 * m01 + m11 * m11);
            return new Vector2(sx, sy);
        }

        public override string ToString() =>
            $"[{m00:0.00} {m01:0.00} {m02:0.00}]\n[{m10:0.00} {m11:0.00} {m12:0.00}]\n[{m20:0.00} {m21:0.00} {m22:0.00}]";
    }

    public enum TranslationMode
    {
        None = 0,
        /// <summary>Interpolación lineal (con suavizado opcional) de ida y vuelta entre el origen y un destino.</summary>
        PingPong = 1,
        /// <summary>Oscilación senoidal: desplazamiento = amplitud · sin(2π·f·t + fase).</summary>
        Sine = 2,
        /// <summary>Recorre una lista de puntos en bucle con interpolación lineal entre ellos.</summary>
        Path = 3,
        /// <summary>Velocidad constante (proyectiles, hojas que caen).</summary>
        Velocity = 4,
    }

    public enum RotationMode
    {
        None = 0,
        /// <summary>Velocidad angular constante (engranajes, runas).</summary>
        Constant = 1,
        /// <summary>Balanceo: ángulo = amplitud · sin(2π·f·t + fase) (hojas, péndulos).</summary>
        Oscillate = 2,
        /// <summary>Órbita alrededor de un centro: T(c) · R(θ) · T(r, 0) (páginas alrededor del Bibliotecario).</summary>
        Orbit = 3,
    }

    public enum ScalingMode
    {
        None = 0,
        /// <summary>Pulso senoidal entre un mínimo y un máximo.</summary>
        Pulse = 1,
        /// <summary>Interpola la escala hasta un objetivo con una curva (transformación del jefe).</summary>
        InterpolateTo = 2,
    }

    /// <summary>
    /// Aplica traslación, rotación y escala 2D a un objeto construyendo cada frame la matriz homogénea
    /// M = T(origen + desplazamiento) · R(ángulo) · S(escala) y descomponiéndola en el Transform.
    /// Se usa en todo el juego para que las transformaciones geométricas sean visibles y explícitas:
    /// - Traslación: plataformas oscuras móviles, libros flotantes, proyectiles espectrales.
    /// - Rotación: engranajes del Scriptorium, runas de los sellos, páginas en órbita, hojas del epílogo.
    /// - Escala: pulso de objetos y la transformación gigante del jefe (Fase 2).
    /// Con un Rigidbody2D cinemático se mueve en FixedUpdate y arrastra a quien esté encima (plataformas).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public class GeometricTransform2D : MonoBehaviour
    {
        [Serializable]
        public class TranslationSettings
        {
            public TranslationMode mode = TranslationMode.None;
            [Tooltip("PingPong: destino relativo al origen (unidades).")]
            public Vector2 offset = new Vector2(4f, 0f);
            [Tooltip("PingPong: segundos de un trayecto. Path: segundos por tramo.")]
            [Min(0.05f)] public float duration = 3f;
            [Tooltip("PingPong/Path: suaviza la llegada a cada extremo (smoothstep).")]
            public bool easeInOut = true;
            [Tooltip("PingPong/Path: pausa en cada extremo (s).")]
            [Min(0f)] public float holdTime = 0.4f;
            [Tooltip("Sine: amplitud por eje.")]
            public Vector2 amplitude = new Vector2(0f, 0.25f);
            [Min(0f)] public float frequency = 0.5f;
            [Tooltip("Path: puntos relativos al origen (el origen se añade al inicio).")]
            public Vector2[] points = Array.Empty<Vector2>();
            [Tooltip("Velocity: u/s.")]
            public Vector2 velocity = Vector2.zero;
        }

        [Serializable]
        public class RotationSettings
        {
            public RotationMode mode = RotationMode.None;
            [Tooltip("Constant: grados por segundo (positivo = antihorario).")]
            public float angularSpeed = 30f;
            [Tooltip("Oscillate: amplitud en grados.")]
            public float amplitude = 15f;
            [Min(0f)] public float frequency = 0.5f;
            [Tooltip("Orbit: centro relativo a la posición inicial del padre.")]
            public Vector2 orbitCenter = Vector2.zero;
            [Min(0f)] public float orbitRadius = 1.2f;
            [Tooltip("Orbit: grados por segundo.")]
            public float orbitSpeed = 90f;
            [Tooltip("Orbit: el objeto no gira sobre sí mismo al orbitar (compensa con R(−θ)).")]
            public bool keepUpright = true;
            [Tooltip("Orbit: aplasta la órbita en Y (perspectiva falsa). 1 = círculo.")]
            [Range(0.1f, 1f)] public float orbitFlatten = 1f;
        }

        [Serializable]
        public class ScaleSettings
        {
            public ScalingMode mode = ScalingMode.None;
            public Vector2 pulseMin = new Vector2(0.95f, 0.95f);
            public Vector2 pulseMax = new Vector2(1.05f, 1.05f);
            [Min(0f)] public float frequency = 1f;
            public Vector2 target = new Vector2(2.2f, 2.2f);
            [Min(0.01f)] public float duration = 1.5f;
            public AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        }

        [SerializeField] private TranslationSettings translation = new TranslationSettings();
        [SerializeField] private RotationSettings rotation = new RotationSettings();
        [SerializeField] private ScaleSettings scale = new ScaleSettings();

        [Header("Tiempo")]
        [Tooltip("Desfase de tiempo (s): objetos iguales que no se mueven al unísono.")]
        [SerializeField] private float timeOffset;
        [Tooltip("Desfase aleatorio extra al iniciar, en [0, valor].")]
        [SerializeField, Min(0f)] private float randomTimeOffset;
        [SerializeField] private bool useUnscaledTime;

        [Header("Física")]
        [Tooltip("Mueve el Rigidbody2D cinemático en FixedUpdate y transporta a lo que se apoye encima.")]
        [SerializeField] private bool carryRiders = true;

        private Vector2 _origin;
        private float _baseAngle;
        private Vector2 _baseScale;
        private float _time;
        private Rigidbody2D _body;
        private Collider2D _collider;
        private readonly HashSet<Rigidbody2D> _riders = new HashSet<Rigidbody2D>();
        private readonly List<Rigidbody2D> _riderBuffer = new List<Rigidbody2D>();

        // Escala interpolada (InterpolateTo).
        private Vector2 _scaleFrom = Vector2.one;
        private Vector2 _scaleTo = Vector2.one;
        private float _scaleStart = -1f;
        private float _scaleDuration = 1f;
        private Vector2 _velocityOffset;

        /// <summary>Última matriz compuesta (espacio local del padre).</summary>
        public Matrix3x3 CurrentMatrix { get; private set; } = Matrix3x3.Identity;
        public TranslationSettings Translation => translation;
        public RotationSettings Rotation => rotation;
        public ScaleSettings Scaling => scale;
        public bool IsScaling => _scaleStart >= 0f && _time - _scaleStart < _scaleDuration;
        public Vector2 CurrentScaleFactor { get; private set; } = Vector2.one;

        private bool UsesPhysics => _body != null && _body.bodyType == RigidbodyType2D.Kinematic;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            CaptureBasePose();
            _time = timeOffset + (randomTimeOffset > 0f ? UnityEngine.Random.Range(0f, randomTimeOffset) : 0f);
            if (scale.mode == ScalingMode.InterpolateTo) ScaleTo(scale.target, scale.duration);
        }

        /// <summary>Toma la pose actual como origen de las transformaciones.</summary>
        public void CaptureBasePose()
        {
            _origin = transform.localPosition;
            _baseAngle = transform.localEulerAngles.z;
            _baseScale = transform.localScale;
            _velocityOffset = Vector2.zero;
        }

        /// <summary>Interpola el factor de escala desde el actual hasta <paramref name="target"/> en segundos.</summary>
        public void ScaleTo(Vector2 target, float duration)
        {
            if (scale.mode != ScalingMode.InterpolateTo) scale.mode = ScalingMode.InterpolateTo;
            _scaleFrom = CurrentScaleFactor;
            _scaleTo = target;
            _scaleDuration = Mathf.Max(0.01f, duration);
            _scaleStart = _time;
        }

        public void SetVelocity(Vector2 velocity)
        {
            translation.mode = TranslationMode.Velocity;
            translation.velocity = velocity;
        }

        private void Update()
        {
            if (UsesPhysics) return;
            Advance(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
            ApplyMatrix(ComputeMatrix());
        }

        private void FixedUpdate()
        {
            if (!UsesPhysics) return;
            Advance(Time.fixedDeltaTime);
            Matrix3x3 m = ComputeMatrix();
            CurrentMatrix = m;

            Vector2 local = m.GetTranslation();
            Vector2 world = transform.parent != null ? (Vector2)transform.parent.TransformPoint(local) : local;
            Vector2 delta = world - _body.position;
            _body.MovePosition(world);
            float angle = m.GetRotationDegrees() + (transform.parent != null ? transform.parent.eulerAngles.z : 0f);
            if (rotation.mode != RotationMode.None) _body.MoveRotation(angle);

            if (!carryRiders || delta.sqrMagnitude < 1e-10f)
            {
                _riders.Clear();
                return;
            }
            _riderBuffer.Clear();
            _riderBuffer.AddRange(_riders);
            _riders.Clear();
            foreach (Rigidbody2D rider in _riderBuffer)
                if (rider != null) rider.position += delta;
        }

        private void Advance(float dt)
        {
            _time += dt;
            if (translation.mode == TranslationMode.Velocity) _velocityOffset += translation.velocity * dt;
        }

        /// <summary>Construye M = T · R · S con los modos activos (o la cadena de la órbita).</summary>
        private Matrix3x3 ComputeMatrix()
        {
            Vector2 offset = EvaluateTranslation();
            Vector2 s = Vector2.Scale(_baseScale, EvaluateScale());

            if (rotation.mode == RotationMode.Orbit)
            {
                // Órbita: T(origen + centro) · R(θ) · T(r, 0) · R(−θ si se mantiene derecho) · S
                float theta = rotation.orbitSpeed * _time;
                Matrix3x3 orbit = Matrix3x3.Translation(_origin + rotation.orbitCenter + offset)
                                  * Matrix3x3.Scale(1f, rotation.orbitFlatten)
                                  * Matrix3x3.Rotation(theta)
                                  * Matrix3x3.Translation(rotation.orbitRadius, 0f);
                // La posición sale de la cadena; la orientación propia, del ángulo base (+θ si gira con la órbita).
                Vector2 position = orbit.GetTranslation();
                float selfAngle = _baseAngle + (rotation.keepUpright ? 0f : theta);
                return Matrix3x3.TRS(position, selfAngle, s);
            }

            return Matrix3x3.TRS(_origin + offset, _baseAngle + EvaluateRotation(), s);
        }

        private Vector2 EvaluateTranslation()
        {
            switch (translation.mode)
            {
                case TranslationMode.PingPong:
                {
                    float leg = translation.duration + translation.holdTime;
                    float cycle = Mathf.Repeat(_time, leg * 2f);
                    float k = cycle < leg ? Mathf.Clamp01(cycle / translation.duration)
                                          : 1f - Mathf.Clamp01((cycle - leg) / translation.duration);
                    if (translation.easeInOut) k = k * k * (3f - 2f * k);
                    return Vector2.Lerp(Vector2.zero, translation.offset, k); // P(t) = (1 − t)·A + t·B
                }
                case TranslationMode.Sine:
                {
                    float w = 2f * Mathf.PI * translation.frequency * _time;
                    return translation.amplitude * Mathf.Sin(w);
                }
                case TranslationMode.Path:
                {
                    int count = (translation.points?.Length ?? 0) + 1;
                    if (count < 2) return Vector2.zero;
                    float leg = translation.duration + translation.holdTime;
                    float cycle = Mathf.Repeat(_time, leg * count);
                    int index = Mathf.FloorToInt(cycle / leg);
                    float k = Mathf.Clamp01((cycle - index * leg) / translation.duration);
                    if (translation.easeInOut) k = k * k * (3f - 2f * k);
                    Vector2 a = index == 0 ? Vector2.zero : translation.points[index - 1];
                    Vector2 b = index + 1 >= count ? Vector2.zero : translation.points[index];
                    return Vector2.Lerp(a, b, k);
                }
                case TranslationMode.Velocity:
                    return _velocityOffset;
                default:
                    return Vector2.zero;
            }
        }

        private float EvaluateRotation()
        {
            switch (rotation.mode)
            {
                case RotationMode.Constant: return rotation.angularSpeed * _time;
                case RotationMode.Oscillate: return rotation.amplitude * Mathf.Sin(2f * Mathf.PI * rotation.frequency * _time);
                default: return 0f;
            }
        }

        private Vector2 EvaluateScale()
        {
            switch (scale.mode)
            {
                case ScalingMode.Pulse:
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * scale.frequency * _time);
                    CurrentScaleFactor = Vector2.Lerp(scale.pulseMin, scale.pulseMax, k);
                    break;
                }
                case ScalingMode.InterpolateTo:
                {
                    if (_scaleStart < 0f) break;
                    float k = Mathf.Clamp01((_time - _scaleStart) / _scaleDuration);
                    float eased = scale.curve != null && scale.curve.length > 0 ? scale.curve.Evaluate(k) : k;
                    CurrentScaleFactor = Vector2.LerpUnclamped(_scaleFrom, _scaleTo, eased);
                    break;
                }
            }
            return CurrentScaleFactor;
        }

        /// <summary>Descompone M en posición, ángulo y escala del Transform local.</summary>
        private void ApplyMatrix(Matrix3x3 m)
        {
            CurrentMatrix = m;
            Vector2 position = m.GetTranslation();
            transform.localPosition = new Vector3(position.x, position.y, transform.localPosition.z);
            if (rotation.mode != RotationMode.None)
                transform.localRotation = Quaternion.Euler(0f, 0f, m.GetRotationDegrees());
            if (scale.mode != ScalingMode.None)
            {
                Vector2 s = m.GetScale();
                transform.localScale = new Vector3(s.x, s.y, transform.localScale.z);
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (!carryRiders || _collider == null) return;
            Rigidbody2D other = collision.rigidbody;
            if (other == null || other.bodyType != RigidbodyType2D.Dynamic) return;
            // Solo lo que está encima: la base del otro colisionador no baja de la cara superior.
            if (collision.collider.bounds.min.y >= _collider.bounds.max.y - 0.12f) _riders.Add(other);
        }

        private void OnDrawGizmosSelected()
        {
            Transform parent = transform.parent;
            Vector2 origin = Application.isPlaying ? _origin : (Vector2)transform.localPosition;
            Vector3 ToWorld(Vector2 local) => parent != null ? parent.TransformPoint(local) : (Vector3)local;

            Gizmos.color = new Color(0.91f, 0.77f, 0.41f, 0.8f);
            if (translation.mode == TranslationMode.PingPong)
                Gizmos.DrawLine(ToWorld(origin), ToWorld(origin + translation.offset));
            else if (translation.mode == TranslationMode.Path && translation.points != null)
            {
                Vector2 previous = origin;
                foreach (Vector2 p in translation.points)
                {
                    Gizmos.DrawLine(ToWorld(previous), ToWorld(origin + p));
                    previous = origin + p;
                }
                Gizmos.DrawLine(ToWorld(previous), ToWorld(origin));
            }
            if (rotation.mode == RotationMode.Orbit)
            {
                Vector2 c = origin + rotation.orbitCenter;
                const int segments = 32;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0) * rotation.orbitFlatten) * rotation.orbitRadius;
                    Vector2 p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1) * rotation.orbitFlatten) * rotation.orbitRadius;
                    Gizmos.DrawLine(ToWorld(p0), ToWorld(p1));
                }
            }
        }
    }
}

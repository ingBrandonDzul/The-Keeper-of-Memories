using KeeperOfMemories.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Lee la entrada en Update y la "engancha" para que FixedUpdate la consuma una sola vez.
    /// Leer "pulsado este frame" directamente en FixedUpdate pierde o duplica pulsaciones.
    ///
    /// Sin asset asignado crea acciones propias con bindings por defecto (teclado + gamepad), así que
    /// funciona sin configurar nada. Con un .inputactions, usa el mapa "Player" con las acciones
    /// Move, Jump, Attack, Dash (o Sprint) e Interact. Disparo (I / clic derecho), Transformación (Q / O),
    /// Usar poción (R / LT) y
    /// Cambiar arma (C / clic del stick derecho) siempre usan acciones propias.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInputReader : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        [Tooltip("Opcional. Si está vacío se crean acciones con bindings por defecto.")]
        [SerializeField] private InputActionAsset actionsAsset;
        [SerializeField] private string actionMapName = "Player";
#endif
        [Tooltip("Umbral del stick para considerar una dirección (el movimiento es digital, estilo Castlevania).")]
        [SerializeField, Range(0.1f, 0.9f)] private float stickThreshold = 0.35f;

        private bool _jumpPressed;
        private bool _jumpReleased;
        private bool _attackPressed;
        private bool _dashPressed;
        private bool _interactPressed;
        private bool _shootPressed;
        private bool _transformPressed;
        private bool _potionPressed;
        private bool _switchWeaponPressed;

        /// <summary>-1, 0 o 1.</summary>
        public float MoveX { get; private set; }
        /// <summary>-1, 0 o 1.</summary>
        public float MoveY { get; private set; }
        public bool JumpHeld { get; private set; }

#if ENABLE_INPUT_SYSTEM
        private InputAction _move;
        private InputAction _jump;
        private InputAction _attack;
        private InputAction _dash;
        private InputAction _interact;
        private InputAction _shoot;
        private InputAction _transform;
        private InputAction _potion;
        private InputAction _switchWeapon;
        private bool _ownsActions;

        private void Awake()
        {
            if (actionsAsset != null)
            {
                InputActionMap map = actionsAsset.FindActionMap(actionMapName, true);
                _move = map.FindAction("Move", true);
                _jump = map.FindAction("Jump", true);
                _attack = map.FindAction("Attack", true);
                _dash = map.FindAction("Dash") ?? map.FindAction("Sprint", true);
                _interact = map.FindAction("Interact", true);
            }
            else
            {
                CreateDefaultActions();
            }
            CreateExtraActions();
        }

        /// <summary>Disparo, transformación y poción: siempre propias (también con un .inputactions asignado).</summary>
        private void CreateExtraActions()
        {
            _shoot = new InputAction("Shoot", InputActionType.Button);
            _shoot.AddBinding("<Keyboard>/i");
            _shoot.AddBinding("<Mouse>/rightButton");
            _shoot.AddBinding("<Gamepad>/buttonEast");

            _transform = new InputAction("Transform", InputActionType.Button);
            _transform.AddBinding("<Keyboard>/q");
            _transform.AddBinding("<Keyboard>/o");
            _transform.AddBinding("<Gamepad>/leftShoulder");

            _potion = new InputAction("Potion", InputActionType.Button);
            _potion.AddBinding("<Keyboard>/r");
            _potion.AddBinding("<Gamepad>/leftTrigger");

            // Cambio de arma en tiempo real (WeaponSystem): C en el teclado, clic del stick derecho en el mando.
            _switchWeapon = new InputAction("SwitchWeapon", InputActionType.Button);
            _switchWeapon.AddBinding("<Keyboard>/c");
            _switchWeapon.AddBinding("<Gamepad>/rightStickPress");
        }

        private void CreateDefaultActions()
        {
            _ownsActions = true;

            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
            _move.AddBinding("<Gamepad>/dpad");

            _jump = new InputAction("Jump", InputActionType.Button);
            _jump.AddBinding("<Keyboard>/space");
            _jump.AddBinding("<Keyboard>/k");
            _jump.AddBinding("<Gamepad>/buttonSouth");

            _attack = new InputAction("Attack", InputActionType.Button);
            _attack.AddBinding("<Keyboard>/j");
            _attack.AddBinding("<Mouse>/leftButton");
            _attack.AddBinding("<Gamepad>/buttonWest");

            _dash = new InputAction("Dash", InputActionType.Button);
            _dash.AddBinding("<Keyboard>/leftShift");
            _dash.AddBinding("<Keyboard>/l");
            _dash.AddBinding("<Gamepad>/rightShoulder");
            _dash.AddBinding("<Gamepad>/rightTrigger");

            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/e");
            _interact.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable()
        {
            _move.Enable();
            _jump.Enable();
            _attack.Enable();
            _dash.Enable();
            _interact.Enable();
            _shoot.Enable();
            _transform.Enable();
            _potion.Enable();
            _switchWeapon.Enable();
        }

        private void OnDisable()
        {
            // Las acciones de un asset compartido no se desactivan: otros sistemas pueden usarlas.
            if (_ownsActions)
            {
                _move.Disable();
                _jump.Disable();
                _attack.Disable();
                _dash.Disable();
                _interact.Disable();
            }
            _shoot.Disable();
            _transform.Disable();
            _potion.Disable();
            _switchWeapon.Disable();
            ClearLatches();
        }

        private void OnDestroy()
        {
            _shoot?.Dispose();
            _transform?.Dispose();
            _potion?.Dispose();
            _switchWeapon?.Dispose();
            if (!_ownsActions) return;
            _move.Dispose();
            _jump.Dispose();
            _attack.Dispose();
            _dash.Dispose();
            _interact.Dispose();
        }

        private void Update()
        {
            if (TimeScaleController.IsPaused)
            {
                ClearLatches();
                return;
            }

            Vector2 move = _move.ReadValue<Vector2>();
            MoveX = Digital(move.x);
            MoveY = Digital(move.y);
            JumpHeld = _jump.IsPressed();

            if (_jump.WasPressedThisFrame()) _jumpPressed = true;
            if (_jump.WasReleasedThisFrame()) _jumpReleased = true;
            if (_attack.WasPressedThisFrame()) _attackPressed = true;
            if (_dash.WasPressedThisFrame()) _dashPressed = true;
            if (_interact.WasPressedThisFrame()) _interactPressed = true;
            if (_shoot.WasPressedThisFrame()) _shootPressed = true;
            if (_transform.WasPressedThisFrame()) _transformPressed = true;
            if (_potion.WasPressedThisFrame()) _potionPressed = true;
            if (_switchWeapon.WasPressedThisFrame()) _switchWeaponPressed = true;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        private void OnDisable() => ClearLatches();

        private void Update()
        {
            if (TimeScaleController.IsPaused)
            {
                ClearLatches();
                return;
            }

            MoveX = Digital(Input.GetAxisRaw("Horizontal"));
            MoveY = Digital(Input.GetAxisRaw("Vertical"));
            JumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.K);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.K)) _jumpPressed = true;
            if (Input.GetKeyUp(KeyCode.Space) || Input.GetKeyUp(KeyCode.K)) _jumpReleased = true;
            if (Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0)) _attackPressed = true;
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.L)) _dashPressed = true;
            if (Input.GetKeyDown(KeyCode.E)) _interactPressed = true;
            if (Input.GetKeyDown(KeyCode.I) || Input.GetMouseButtonDown(1)) _shootPressed = true;
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.O)) _transformPressed = true;
            if (Input.GetKeyDown(KeyCode.R)) _potionPressed = true;
            if (Input.GetKeyDown(KeyCode.C)) _switchWeaponPressed = true;
        }
#endif

        private float Digital(float axis) => Mathf.Abs(axis) >= stickThreshold ? Mathf.Sign(axis) : 0f;

        public bool ConsumeJumpPressed() => Consume(ref _jumpPressed);
        public bool ConsumeJumpReleased() => Consume(ref _jumpReleased);
        public bool ConsumeAttackPressed() => Consume(ref _attackPressed);
        public bool ConsumeDashPressed() => Consume(ref _dashPressed);
        public bool ConsumeInteractPressed() => Consume(ref _interactPressed);
        public bool ConsumeShootPressed() => Consume(ref _shootPressed);
        public bool ConsumeTransformPressed() => Consume(ref _transformPressed);
        public bool ConsumePotionPressed() => Consume(ref _potionPressed);
        public bool ConsumeSwitchWeaponPressed() => Consume(ref _switchWeaponPressed);

        public void ClearLatches()
        {
            _jumpPressed = _jumpReleased = _attackPressed = _dashPressed = _interactPressed = false;
            _shootPressed = _transformPressed = _potionPressed = _switchWeaponPressed = false;
            MoveX = MoveY = 0f;
            JumpHeld = false;
        }

        private static bool Consume(ref bool flag)
        {
            bool value = flag;
            flag = false;
            return value;
        }
    }
}

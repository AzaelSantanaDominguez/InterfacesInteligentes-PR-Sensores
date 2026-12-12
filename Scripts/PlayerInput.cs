using UnityEngine;
using UnityEngine.InputSystem;

namespace Retro.ThirdPersonCharacter
{
    /// <summary>
    /// Sustituye al PlayerInput original: en vez de teclado y ratón, las entradas
    /// salen de los sensores del móvil. Mantiene las mismas propiedades públicas,
    /// así que Movement y Combat funcionan sin cambios.
    ///   - Acelerómetro (inclinación) → MovementInput
    ///   - Golpe vertical             → JumpInput
    ///   - Toque en pantalla          → AttackInput
    ///   - Fuera de la zona GPS       → sin movimiento; si dura más de deathDelay, muere
    /// </summary>
    // Se ejecuta antes que Movement y Combat, para que lean las entradas de este mismo frame.
    [DefaultExecutionOrder(-100)]
    public class PlayerInput : MonoBehaviour
    {
        [Header("Inclinación (acelerómetro, en g)")]
        [SerializeField] private float deadZone = 0.1f;
        [SerializeField, Tooltip("Inclinación (g) que da la velocidad máxima")]
        private float fullTilt = 0.5f;
        [SerializeField, Tooltip("Filtro paso bajo: más alto = responde antes, pero tiembla más")]
        private float tiltFilter = 8f;

        [Header("Salto")]
        [SerializeField, Tooltip("Pico de aceleración vertical (g), sin contar la gravedad, que dispara el salto")]
        private float jumpThreshold = 0.8f;
        [SerializeField] private float jumpCooldown = 1f;

        [Header("Zona válida (GPS). Si mín >= máx, no se limita")]
        [SerializeField] private double minLatitude;
        [SerializeField] private double maxLatitude;
        [SerializeField] private double minLongitude;
        [SerializeField] private double maxLongitude;
        [SerializeField, Tooltip("Segundos fuera de la zona antes de morir")]
        private float deathDelay = 5f;
        [SerializeField, Tooltip("Parámetro bool del Animator que activa Death")]
        private string deadParameter = "IsDead";

        // ----- Interfaz original (la usan Movement y Combat) -----
        private bool _attackInput;
        private bool _specialAttackInput;
        private Vector2 _movementInput;
        private bool _jumpInput;
        private bool _changeCameraModeInput;

        public bool AttackInput => _attackInput;
        public bool SpecialAttackInput => _specialAttackInput;
        public Vector2 MovementInput => _movementInput;
        public bool JumpInput => _jumpInput;
        public bool ChangeCameraModeInput => _changeCameraModeInput;

        // ----- Nuevo -----
        public bool IsDead { get; private set; }

        private Animator _animator;
        private Vector3 _filteredAcc;
        private bool _filterReady;
        private float _lastJumpTime = -10f;
        private float _outsideTime;

        private void Start()
        {
            _animator = GetComponent<Animator>();
            if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
        }

        private void Update()
        {
            // Las acciones duran un solo frame
            _attackInput = _specialAttackInput = _jumpInput = _changeCameraModeInput = false;

            bool inside = UpdateArea();
            if (IsDead || !inside)
            {
                _movementInput = Vector2.zero; // se ignora el acelerómetro → Idle
                return;
            }

            _attackInput = TouchedThisFrame();

            if (Accelerometer.current != null) ReadAccelerometer();
            else ReadKeyboard(); // en el editor, sin móvil
        }

        // ---------- Acelerómetro ----------

        private void ReadAccelerometer()
        {
            Vector3 acc = Accelerometer.current.acceleration.ReadValue();
            if (!_filterReady) { _filteredAcc = acc; _filterReady = true; }

            // Filtro paso bajo: deja la parte lenta (gravedad + inclinación)
            // y quita las vibraciones y los golpes rápidos.
            _filteredAcc = Vector3.Lerp(_filteredAcc, acc, 1f - Mathf.Exp(-tiltFilter * Time.deltaTime));

            // Salto: lo que queda al restar la parte lenta, proyectado sobre la vertical.
            // La gravedad se lee como -1 g hacia abajo, así que un golpe hacia arriba
            // aumenta la lectura en ese mismo sentido.
            Vector3 shake = acc - _filteredAcc;
            float vertical = Vector3.Dot(shake, _filteredAcc.normalized);
            if (vertical > jumpThreshold && Time.time - _lastJumpTime > jumpCooldown)
            {
                _lastJumpTime = Time.time;
                _jumpInput = true;
            }

            // x = lateral; z invertida, porque el sensor mide desde el punto de vista del móvil.
            _movementInput = new Vector2(Tilt(_filteredAcc.x), Tilt(-_filteredAcc.z));
        }

        /// <summary>Zona muerta y escala proporcional: 0 dentro de la zona muerta, 1 al llegar a fullTilt.</summary>
        private float Tilt(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs < deadZone) return 0f;
            return Mathf.Sign(value) * Mathf.Clamp01((abs - deadZone) / (fullTilt - deadZone));
        }

        private void ReadKeyboard()
        {
            _movementInput.Set(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
            _jumpInput = Input.GetButtonDown("Jump");
        }

        // ---------- Toque ----------

        private static bool TouchedThisFrame()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                return true;
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }

        // ---------- Zona GPS ----------

        /// <returns>true si el móvil está dentro de la zona válida.</returns>
        private bool UpdateArea()
        {
            if (IsInsideArea())
            {
                _outsideTime = 0f;
                if (IsDead) SetDead(false); // al volver, se reinicia en Idle
                return true;
            }

            _outsideTime += Time.deltaTime;
            if (!IsDead && _outsideTime > deathDelay) SetDead(true);
            return false;
        }

        private bool IsInsideArea()
        {
            bool configured = minLatitude < maxLatitude && minLongitude < maxLongitude;
            if (!configured || Input.location.status != LocationServiceStatus.Running) return true;

            LocationInfo d = Input.location.lastData;
            return d.latitude  >= minLatitude  && d.latitude  <= maxLatitude
                && d.longitude >= minLongitude && d.longitude <= maxLongitude;
        }

        private void SetDead(bool dead)
        {
            IsDead = dead;
            _filterReady = false; // al revivir, el filtro vuelve a empezar desde la lectura actual
            if (_animator != null) _animator.SetBool(deadParameter, dead);
        }
    }
}
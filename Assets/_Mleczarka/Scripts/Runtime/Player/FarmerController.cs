using Mleczarka.Vehicles;
using Unity.Cinemachine;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mleczarka.Player
{
    /// <summary>
    /// Sterowanie postacią w trzeciej osobie: ruch względem kamery, bieg, skok,
    /// obrót kamery (Cinemachine Orbital Follow), wsiadanie do pojazdu (Interact).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public partial class FarmerController : MonoBehaviour
    {
        [Header("Wejście")]
        public InputActionAsset actions;

        [Header("Ruch")]
        public float walkSpeed = 1.9f;
        public float runSpeed = 4.4f;
        public float sprintSpeed = 6.8f;
        public float acceleration = 7f;
        public float turnSpeed = 600f;
        /// <summary>Po tylu sekundach ciągłego marszu postać sama przechodzi w trucht (Ctrl — zostaje przy chodzie).</summary>
        public float walkBeforeRun = 0.7f;
        public float jumpHeight = 1.0f;
        public float gravity = -20f;

        [Header("Kamera")]
        public CinemachineCamera cinemachineCamera;
        public CinemachineOrbitalFollow orbital;
        public Transform cameraTarget;
        public float lookSensitivityMouse = 0.12f;
        public float lookSensitivityStick = 140f;
        public float cameraRadiusOnFoot = 5.5f;
        public float cameraRadiusInVehicle = 9f;
        public float garageCameraRadius = 11f;

        [Header("Pojazdy")]
        public float enterDistance = 3.5f;

        CharacterController _cc;
        Animator _anim;
        Renderer[] _renderers;
        InputAction _move, _look, _sprint, _jump, _interact;
        Vector3 _velocity;
        float _speed, _airTime, _zoomFoot = 1f, _zoomVehicle = 1f;
        bool _jumping;
        WheeledVehicle _vehicle;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int JumpId = Animator.StringToHash("Jump");

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _anim = GetComponentInChildren<Animator>();
            if (_anim) _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; // pozy ustawiane po animacji (rower, noszenie) potrzebują świeżych kości
            _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers) if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true; // w pływaniu włosy znikały (granice liczone dla postaci stojącej)
            var map = actions.FindActionMap("Player", true);
            _move = map.FindAction("Move", true);
            _look = map.FindAction("Look", true);
            _sprint = map.FindAction("Sprint", true);
            _jump = map.FindAction("Jump", true);
            _interact = map.FindAction("Interact", true);
        }

        void OnEnable() => actions.FindActionMap("Player", true).Enable();
        void OnDisable() => actions.FindActionMap("Player", true).Disable();

        /// <summary>Blokada sterowania, gdy otwarty jest ekran (np. garaż). Kamera powoli krąży wokół celu.</summary>
        public bool InputBlocked { get; set; }
        [System.NonSerialized] public bool orbitWhenBlocked = true;
        public WheeledVehicle CurrentVehicle => _vehicle;
        public void FocusCamera(Transform t) => Follow(t);
        public void RestoreCamera() => Follow(_vehicle ? (_vehicle.cameraTarget ? _vehicle.cameraTarget : _vehicle.transform) : cameraTarget);

        void Update()
        {
            if (InputBlocked)
            {
                if (orbital && orbitWhenBlocked)
                {
                    orbital.HorizontalAxis.Value += 12f * Time.deltaTime;
                    orbital.Radius = Mathf.Lerp(orbital.Radius, garageCameraRadius, Time.deltaTime * 3f);
                    orbital.VerticalAxis.Value = Mathf.Lerp(orbital.VerticalAxis.Value, 18f, Time.deltaTime * 2f);
                }
                if (_vehicle) _vehicle.SetInput(0f, 0f, true);
                else { _speed = 0f; if (_anim) _anim.SetFloat(SpeedId, 0f, 0.1f, Time.deltaTime); }
                return;
            }
            UpdateCursor();
            UpdateCamera();
            if (_interact.WasPressedThisFrame()) ToggleVehicle();
            if (_vehicle && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) _vehicle.ResetUpright();
            if (_vehicle) DriveVehicle();
            else Walk();
        }

        void UpdateCursor()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        }

        void UpdateCamera()
        {
            if (!orbital) return;
            Vector2 look = _look.ReadValue<Vector2>();
            bool isMouse = _look.activeControl != null && _look.activeControl.device is Mouse;
            if (isMouse && Cursor.lockState != CursorLockMode.Locked) look = Vector2.zero;
            float k = isMouse ? lookSensitivityMouse : lookSensitivityStick * Time.deltaTime;
            orbital.HorizontalAxis.Value += look.x * k;
            orbital.VerticalAxis.Value = Mathf.Clamp(orbital.VerticalAxis.Value - look.y * k, -5f, 60f);
            // kółko myszy: przybliżanie / oddalanie (osobno pieszo i w pojeździe)
            var m = Mouse.current;
            if (m != null && !InputBlocked)
            {
                float wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    float step = Mathf.Sign(wheel) * 0.12f;
                    if (_vehicle) _zoomVehicle = Mathf.Clamp(_zoomVehicle * (1f - step), 0.45f, 2.6f);
                    else _zoomFoot = Mathf.Clamp(_zoomFoot * (1f - step), 0.3f, 2.6f);
                }
            }
            float want = _vehicle ? cameraRadiusInVehicle * _zoomVehicle : cameraRadiusOnFoot * _zoomFoot;
            orbital.Radius = Mathf.Lerp(orbital.Radius, want, Time.deltaTime * 6f);
        }

        void Walk()
        {
            UpdateWater(Time.deltaTime);
            if (OnBike && !BikeWater) { Ride(); return; }
            Vector2 input = MoveInput;
            Transform cam = Camera.main ? Camera.main.transform : transform;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 dir = Vector3.ClampMagnitude(fwd * input.y + right * input.x, 1f);

            // rusza krokiem, po chwili przechodzi w trucht; Shift — bieg, Ctrl albo lekkie wychylenie gałki — chód
            bool moving = dir.sqrMagnitude > 0.01f; float dt = Time.deltaTime;
            _moveHeld = moving ? _moveHeld + dt : Mathf.Max(0f, _moveHeld - dt * 3f);
            if (_moveHeld > walkBeforeRun + 0.3f) _moveHeld = walkBeforeRun + 0.3f;
            float target = 0f;
            if (moving)
            {
                bool walk = WalkInput || dir.magnitude < 0.6f;
                target = SprintInput ? sprintSpeed : walk ? walkSpeed * Mathf.Clamp(dir.magnitude / 0.5f, 0.5f, 1f) : _moveHeld < walkBeforeRun ? walkSpeed : runSpeed;
                if (Swimming) target = (SprintInput ? swimFast : swimSpeed) * dir.magnitude * (BikeWater ? 0.7f : 1f);
                else if (WaterDepth > 0.12f) target *= WadeFactor;
                if (BikeWater) target = Mathf.Min(target, 1.2f);
                if (Time.time < loadUntil) target = Mathf.Min(target, SprintInput ? loadRun : loadWalk);
                float ang = Vector3.Angle(transform.forward, dir);
                target *= Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(50f, 150f, ang)); // ostry zwrot wyhamowuje zamiast sunąć bokiem
                float rate = turnSpeed * Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(walkSpeed, sprintSpeed, _speed)) * Mathf.Clamp(ang / 40f, 0.15f, 1f) * (Swimming ? 0.3f : BikeWater ? 0.35f : 1f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), rate * dt);
            }
            _speed = Mathf.MoveTowards(_speed, target, (Swimming ? 2.2f : target > _speed ? acceleration : 13f) * dt);

            // isGrounded CharacterControllera migocze na nierównym terenie i przy schodzeniu ze zbocza —
            // krótki margines (0,15 s) zamiast surowej wartości, inaczej postać "pływa" w pozie skoku po ziemi.
            bool grounded = _cc.isGrounded;
            _airTime = grounded ? 0f : _airTime + Time.deltaTime;
            if (grounded && _velocity.y < 0f && !Swimming) { _velocity.y = -2f; _jumping = false; }
            bool nearGround = _airTime < 0.15f && !_jumping && !Swimming && !BikeWater && WaterDepth < 0.9f;
            if (nearGround && !OnBike && _jump.WasPressedThisFrame())
            {
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _jumping = true; _airTime = 0.15f;
                if (_anim) { _anim.ResetTrigger(JumpId); _anim.SetTrigger(JumpId); }
            }
            // przy zejściu ze zbocza docisk do ziemi, żeby nie odrywać się na każdym garbie
            if (!grounded && !_jumping && !Swimming && _airTime < 0.15f && _velocity.y < 0f) _velocity.y = Mathf.Min(_velocity.y, -6f);
            if (Swimming) SwimVertical(dt); else _velocity.y += gravity * dt;

            // idzie tam, gdzie patrzy (łukiem w zakręcie, z wyhamowaniem po puszczeniu klawisza) — stopy się nie ślizgają
            var from = transform.position;
            _cc.Move((transform.forward * _speed + Vector3.up * _velocity.y + _flow * (Swimming ? 1f : WaterDepth > 0.6f ? 0.3f : 0f)) * dt);
            float real = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).magnitude / Mathf.Max(dt, 0.0001f);
            if (!Swimming && real < _speed * 0.6f) _speed = Mathf.MoveTowards(_speed, real, 25f * dt); // ściana, płot
            if (_cc.isGrounded) _airTime = 0f;

            if (_anim)
            {
                _anim.SetFloat(SpeedId, _speed, 0.05f, dt);
                _anim.SetBool(GroundedId, Swimming || _cc.isGrounded || (_airTime < 0.15f && !_jumping));
            }
            if (BikeWater) { BikeBeside(dt); BikeVisuals(); }
        }

        /// <summary>Sterowanie postacią i rowerem z zewnątrz (testy animacji): x, y = ruch jak WASD, z > 0,5 = Shift.</summary>
        [System.NonSerialized] public System.Func<Vector3> autoWalk;
        Vector2 MoveInput => autoWalk != null ? new Vector2(autoWalk().x, autoWalk().y) : _move.ReadValue<Vector2>();
        bool SprintInput => autoWalk != null ? autoWalk().z > 0.5f : _sprint.IsPressed();
        bool WalkInput => autoWalk != null ? autoWalk().z < -0.5f : Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;
        float _moveHeld;
        /// <summary>Niesiony ładunek spowalnia: prędkość chodu i z Shiftem, ważne do podanej chwili (odświeżane co klatkę przez niosącego).</summary>
        [System.NonSerialized] public float loadUntil, loadWalk = 1.9f, loadRun = 3f;
        public void Load(float walk, float run) { loadUntil = Time.time + 0.1f; loadWalk = walk; loadRun = run; }

        /// <summary>Sterowanie z zewnątrz (testy jazdy, później AI): x = gaz, y = skręt, z = hamulec ręczny.</summary>
        [System.NonSerialized] public System.Func<Vector3> autopilot;

        void DriveVehicle()
        {
            if (autopilot != null) { var a = autopilot(); _vehicle.SetInput(a.x, a.y, a.z > 0.5f); transform.position = _vehicle.transform.position; return; }
            Vector2 input = _move.ReadValue<Vector2>();
            _vehicle.SetInput(input.y, input.x, _jump.IsPressed());
            transform.position = _vehicle.transform.position;
        }

        /// <summary>Kariera: zwraca komunikat, gdy pojazdu nie wolno jeszcze używać (null = można).</summary>
        public static System.Func<WheeledVehicle, string> CanEnter;
        public static event System.Action<string> Locked;
        /// <summary>Rower (dom gracza): odległość do zaparkowanego roweru i wsiadanie / zsiadanie — E działa jak B.</summary>
        public static System.Func<float> BikeDistance;
        public static System.Action BikeToggle;

        // ---------- rower (kariera) ----------
        public bool OnBike { get; private set; }
        public float CurrentSpeed => _speed;
        public float bikeSpeed = 8.5f, bikeSprint = 12.5f;
        Transform _bike, _model; Vector3 _modelPos; Quaternion _modelRot = Quaternion.identity;
        static readonly int BikeId = Animator.StringToHash("Bike");
        bool _animHasBike;

        /// <summary>Wsiada na rower (model roweru przypina się pod postacią) albo z niego zsiada.</summary>
        public void SetBike(bool on, Transform bikeModel = null)
        {
            if (_vehicle) return;
            if (bikeModel) _bike = bikeModel;
            OnBike = on && _bike;
            if (_bike) _bike.gameObject.SetActive(OnBike);
            if (!_model && _anim) { _model = _anim.transform; _modelPos = _model.localPosition; _modelRot = _model.localRotation; }
            if (_anim) _animHasBike = System.Array.Exists(_anim.parameters, p => p.nameHash == BikeId);
            if (_anim && _animHasBike) _anim.SetBool(BikeId, OnBike);
            if (!OnBike) ResetBikePose();
            if (_model) _model.localPosition = _modelPos;
            if (OnBike && _bike) { _bike.localRotation = Quaternion.identity; _steerParts = null; BikeStand = 1f; CacheSteer(); _bike.localRotation = Quaternion.Euler(0, BikeYawOffset, 0); }
            if (_anim)
            {
                var ik = _anim.GetComponent<BikeRiderIK>(); if (!ik) ik = _anim.gameObject.AddComponent<BikeRiderIK>();
                ik.Setup(this, OnBike ? _bike : null);
            }
        }

        // ---------- jazda rowerem: kierownica, przechył, rozpędzanie, hamowanie ----------
        [Header("Rower")]
        public float bikeAccel = 3.2f, bikeBrake = 6f, bikeWheelbase = 1.08f;
        const float bikeMaxSteer = 30f, bikeMaxLean = 20f;
        float _steer, _lean, _crankAngle, _wheelAngle, _brakeHold;
        Transform _bikeFront, _bikeRear, _bikeCrank; Quaternion _rearRot, _crankRot;
        Transform[] _steerParts; Vector3[] _steerPos; Quaternion[] _steerRot; Vector3 _axisA, _axisDir;
        public Transform BikeCrankTransform => _bikeCrank;
        public Transform BikeFrontTransform => _bikeFront;
        public float BikeSteer => _steer;
        public float BikeLean => _lean;
        /// <summary>Model roweru ma przód (przednie koło) po stronie -Z — wtedy obracamy go o 180°, żeby jechał przodem.</summary>
        public float BikeYawOffset { get; private set; }
        /// <summary>0–1: podparcie nogą na postoju; 0–1: siła pedałowania (kołysanie tułowia).</summary>
        public float BikeStand { get; private set; }
        public float BikeEffort { get; private set; }
        public float BikeCrank => _crankAngle;

        void Ride()
        {
            float dt = Time.deltaTime;
            Vector2 input = MoveInput;
            bool sprint = SprintInput;
            float max = (sprint ? bikeSprint : bikeSpeed) * Mathf.Lerp(1f, 0.18f, Mathf.InverseLerp(0.05f, 0.5f, WaterDepth)); // woda hamuje koła
            // W — pedałowanie (rozpędzanie), S — hamulec, a na postoju powolne cofanie (prowadzenie roweru)
            if (input.y > 0.1f) _speed = Mathf.MoveTowards(_speed, max * input.y, bikeAccel * (sprint ? 1.35f : 1f) * dt);
            else if (input.y < -0.1f)
            {
                // hamulec; po zatrzymaniu i dalszym trzymaniu S (0,4 s) — powolne cofanie, jak prowadzenie roweru
                if (_speed > 0.05f) { _speed = Mathf.MoveTowards(_speed, 0f, bikeBrake * dt); _brakeHold = 0f; }
                else { _brakeHold += dt; if (_brakeHold > 0.4f) _speed = Mathf.MoveTowards(_speed, -0.9f, 1.5f * dt); else _speed = 0f; }
            }
            else _speed = Mathf.MoveTowards(_speed, 0f, (0.35f + 0.04f * _speed * _speed) * dt); // toczenie się i opór
            if (_speed > max) _speed = Mathf.MoveTowards(_speed, max, bikeBrake * 0.5f * dt);

            // A/D — kierownica: przy większej prędkości mniejszy maksymalny skręt
            float maxSteer = Mathf.Lerp(bikeMaxSteer, 6f, Mathf.InverseLerp(1.5f, 7f, Mathf.Abs(_speed)));
            _steer = Mathf.MoveTowards(_steer, input.x * maxSteer, 120f * dt);
            float yawRate = _speed / bikeWheelbase * Mathf.Tan(_steer * Mathf.Deg2Rad); // rad/s
            transform.rotation *= Quaternion.Euler(0, yawRate * Mathf.Rad2Deg * dt, 0);

            // przechył w zakręcie: tan(kąt) = v·ω / g
            float wantLean = -Mathf.Atan(_speed * yawRate / 9.81f) * Mathf.Rad2Deg;
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(wantLean, -bikeMaxLean, bikeMaxLean), 1f - Mathf.Exp(-5f * dt));
            _wheelAngle += _speed / 0.34f * Mathf.Rad2Deg * dt;
            if (input.y > 0.1f) _crankAngle += Mathf.Max(_speed, 1.2f) / 0.34f * Mathf.Rad2Deg * 0.45f * dt; // pedałuje tylko przy gazie

            BikeStand = Mathf.MoveTowards(BikeStand, Mathf.Abs(_speed) < 0.3f && input.y < 0.1f ? 1f : 0f, dt * 2.8f);
            BikeEffort = Mathf.MoveTowards(BikeEffort, input.y > 0.1f ? (sprint ? 1f : 0.55f) : 0f, dt * 3f);
            bool grounded = _cc.isGrounded;
            _airTime = grounded ? 0f : _airTime + dt;
            if (grounded && _velocity.y < 0f) _velocity.y = -2f;
            if (!grounded && _airTime < 0.15f && _velocity.y < 0f) _velocity.y = Mathf.Min(_velocity.y, -6f);
            _velocity.y += gravity * dt;
            // zjazd ze skarpy: rower trzyma się stoku zamiast lecieć nad nim
            if (!grounded && _velocity.y < 0f && transform.position.y - GroundY(transform.position, transform.position.y - 0.5f) < 0.75f) _velocity.y = Mathf.Min(_velocity.y, -2f - Mathf.Abs(_speed) * 1.1f);
            var before = transform.position;
            _cc.Move((transform.forward * _speed + Vector3.up * _velocity.y) * dt);
            // uderzenie w przeszkodę wyhamowuje
            var moved = Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude;
            if (Mathf.Abs(_speed) > 0.5f && moved < Mathf.Abs(_speed) * dt * 0.3f) _speed *= 0.5f;
            BikeObstacles(); BikeGround(dt);

            if (_anim) { _anim.SetFloat(SpeedId, 0f, 0.1f, dt); _anim.SetBool(GroundedId, true); }
            BikeVisuals();
        }

        void BikeVisuals()
        {
            if (!_bike) return;
            // przechył całego zestawu (rower + rowerzysta) wokół styku kół z ziemią
            var lean = Quaternion.AngleAxis(_lean + 8f * Mathf.SmoothStep(0, 1, BikeStand), Vector3.forward);
            _bike.localPosition = _bikePos;
            _bike.localRotation = _bikeTilt * lean * Quaternion.Euler(0, BikeYawOffset, 0);
            // rowerzystę ustawia po animacji BikeRiderIK (miednica, tułów, stopy, dłonie)
            // kierownica z przednim kołem i koszykiem obraca się wokół pionu przez piastę przedniego koła
            if (_steerParts == null) CacheSteer();
            if (_steerParts == null || !_bikeFront) return;
            var axisPoint = _axisA;
            var rot = Quaternion.AngleAxis(_steer * 0.8f, _axisDir);
            var axle = Quaternion.Inverse(_bike.rotation) * Vector3.Cross(_bike.up, transform.forward).normalized; // oś kół i korby w układzie roweru: w prawo od jazdy
            for (int i = 0; i < _steerParts.Length; i++)
            {
                var t = _steerParts[i]; if (!t) continue;
                // pozycje w układzie roweru; części mogą mieć innego rodzica, więc liczymy przez świat
                var basePos = _steerPos[i];
                t.position = _bike.TransformPoint(axisPoint + rot * (basePos - axisPoint));
                t.rotation = _bike.rotation * rot * (t == _bikeFront ? Quaternion.AngleAxis(_wheelAngle, axle) : Quaternion.identity) * _steerRot[i];
            }
            if (_bikeRear) _bikeRear.rotation = _bike.rotation * Quaternion.AngleAxis(_wheelAngle, axle) * _rearRot;
            if (_bikeCrank) _bikeCrank.rotation = _bike.rotation * Quaternion.AngleAxis(_crankAngle, axle) * _crankRot;
        }

        /// <summary>
        /// Przód roweru wyznaczany z modelu: strona z koszykiem/kierownicą (a nie nazwa koła — w modelu koła mogą mieć zamienione nazwy).
        /// Zwraca kierunek w świecie od tyłu do przodu oraz przypisuje przednie i tylne koło.
        /// </summary>
        public static Vector3 BikeFront(Transform bike, out Transform front, out Transform rear)
        {
            front = rear = null; Transform w1 = null, w2 = null;
            Vector3? basket = null, rack = null;
            foreach (var t in bike.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Kolo")) { if (!w1) w1 = t; else if (!w2) w2 = t; }
                var r = t.GetComponent<Renderer>();
                if (t.name.Contains("Koszyk") && r) basket = r.bounds.center;
                if ((t.name.Contains("Bagaznik") || t.name.Contains("Siodlo")) && r && rack == null) rack = r.bounds.center;
            }
            if (!w1 || !w2) return bike.forward;
            Vector3 anchor = basket ?? (rack.HasValue ? 2 * ((w1.position + w2.position) / 2) - rack.Value : w1.position);
            if (Vector3.Distance(w1.position, anchor) <= Vector3.Distance(w2.position, anchor)) { front = w1; rear = w2; } else { front = w2; rear = w1; }
            return Vector3.ProjectOnPlane(front.position - rear.position, Vector3.up).normalized;
        }

        void CacheSteer()
        {
            var parts = new System.Collections.Generic.List<Transform>(); Transform stem = null;
            BikeFront(_bike, out _bikeFront, out _bikeRear);
            var inv = Quaternion.Inverse(_bike.rotation);
            if (_bikeRear) _rearRot = inv * _bikeRear.rotation;
            if (_bikeFront) parts.Add(_bikeFront);
            foreach (var t in _bike.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("Korba_ObrotX")) { _bikeCrank = t; _crankRot = inv * t.rotation; }
                // kierownica z widelcem, chwyty i koszyk skręcają razem z przednim kołem (dzieci koszyka jadą z nim)
                if ((t.name.Contains("Kierownica") || t.name.Contains("Chwyt") || t.name.Contains("Koszyk")) && !parts.Any(p => t.IsChildOf(p))) parts.Add(t);
                if (t.name.Contains("Kierownica")) stem = t;
            }
            if (!_bikeFront) return;
            _steerParts = parts.ToArray();
            BikeYawOffset = _bike.InverseTransformPoint(_bikeFront.position).z < _bike.InverseTransformPoint(_bikeRear.position).z ? 180f : 0f;
            // oś skrętu: od piasty przedniego koła przez główkę ramy (początek obiektu kierownicy)
            _axisA = _bike.InverseTransformPoint(_bikeFront.position); _axisDir = stem ? (_bike.InverseTransformPoint(stem.position) - _axisA).normalized : Vector3.up;
            _steerPos = parts.Select(t => _bike.InverseTransformPoint(t.position)).ToArray();
            _steerRot = parts.Select(t => Quaternion.Inverse(_bike.rotation) * t.rotation).ToArray();
        }

        void ResetBikePose()
        {
            if (_steerParts != null && _bike)
                for (int i = 0; i < _steerParts.Length; i++) if (_steerParts[i]) { _steerParts[i].position = _bike.TransformPoint(_steerPos[i]); _steerParts[i].rotation = _bike.rotation * _steerRot[i]; }
            if (_bikeRear && _bike) _bikeRear.rotation = _bike.rotation * _rearRot;
            if (_bikeCrank && _bike) _bikeCrank.rotation = _bike.rotation * _crankRot;
            if (_bike) _bike.localRotation = Quaternion.Euler(0, BikeYawOffset, 0);
            _bikePos = Vector3.zero; _bikeTilt = Quaternion.identity; _pitch = _lift = 0; BikeWater = false;
            if (_model) _model.localRotation = _modelRot;
            _steer = 0; _lean = 0; _speed = 0;
        }

        /// <summary>Wsiądź do najbliższego pojazdu albo wysiądź (klawisz E, przycisk dotykowy, testy).</summary>
        public void EnterOrExit() => ToggleVehicle();

        void ToggleVehicle()
        {
            if (_vehicle)
            {
                _vehicle.HasDriver = false;
                Vector3 p = _vehicle.exitPoint ? _vehicle.exitPoint.position : _vehicle.transform.position + _vehicle.transform.right * -2f;
                _vehicle = null;
                transform.position = p;
                SetVisible(true);
                _cc.enabled = true;
                Follow(cameraTarget);
                return;
            }

            if (Swimming && !OnBike) { Locked?.Invoke("Najpierw wyjdź na brzeg."); return; }
            if (OnBike) { BikeToggle?.Invoke(); return; }
            float bikeD = BikeDistance != null ? BikeDistance() : float.MaxValue;
            WheeledVehicle best = null;
            float bestD = enterDistance;
            foreach (var v in FindObjectsByType<WheeledVehicle>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(v.transform.position, transform.position);
                if (d < bestD) { best = v; bestD = d; }
            }
            if (bikeD < 2.5f && (!best || bikeD < bestD) && BikeToggle != null) { BikeToggle(); return; }
            if (!best) return;
            var lockMsg = CanEnter?.Invoke(best);
            if (!string.IsNullOrEmpty(lockMsg)) { Locked?.Invoke(lockMsg); return; }
            _vehicle = best;
            _vehicle.HasDriver = true;
            _cc.enabled = false;
            _speed = 0f;
            SetVisible(false);
            Follow(_vehicle.cameraTarget ? _vehicle.cameraTarget : _vehicle.transform);
        }

        void Follow(Transform t)
        {
            if (!cinemachineCamera) return;
            cinemachineCamera.Follow = t;
            cinemachineCamera.LookAt = t;
        }

        void SetVisible(bool v)
        {
            foreach (var r in _renderers) if (r) r.enabled = v;
        }
    }
}

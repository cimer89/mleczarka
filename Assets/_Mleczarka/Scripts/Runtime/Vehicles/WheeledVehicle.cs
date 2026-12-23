using UnityEngine;

namespace Mleczarka.Vehicles
{
    /// <summary>
    /// Pojazd na WheelColliderach: napęd, hamulec, skręt, zawieszenie z fizyki Unity.
    /// Wejście podaje kierowca (gracz albo w przyszłości AI / sieć) przez SetInput.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class WheeledVehicle : MonoBehaviour
    {
        [System.Serializable]
        public class Wheel
        {
            public WheelCollider collider;
            public Transform visual;
            public bool steer;
            public bool drive;
            [HideInInspector] public Quaternion visualOffset;
        }

        public Wheel[] wheels;
        public Transform cameraTarget;
        public Transform exitPoint;
        public Vector3 centerOfMass = new Vector3(0f, -0.4f, 0.1f);
        public float motorTorque = 1400f;
        public float brakeTorque = 3500f;
        public float maxSteerAngle = 32f;
        public float maxSpeedKmh = 38f;
        [Range(0f, 1f)] public float steerSpeedFalloff = 0.45f;

        public bool HasDriver { get; set; }
        public float SpeedKmh => _rb ? _rb.linearVelocity.magnitude * 3.6f : 0f;

        Rigidbody _rb;
        float _throttle, _steer;
        bool _handbrake;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.centerOfMass = centerOfMass;
            foreach (var w in wheels)
                if (w.visual) w.visualOffset = Quaternion.Inverse(transform.rotation) * w.visual.rotation;
        }

        /// <summary>Stawia pojazd na kołach w tym samym miejscu (po wywrotce albo utknięciu).</summary>
        public void ResetUpright()
        {
            var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            var pos = transform.position + Vector3.up * 1.5f;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.distance < best) { best = hit.distance; pos = hit.point + Vector3.up * 1.2f; }
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            _rb.position = pos; _rb.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            transform.SetPositionAndRotation(pos, _rb.rotation);
        }

        /// <summary>Przenosi pojazd w inne miejsce (szybki transport): bez prędkości, na kołach.</summary>
        public void PlaceAt(Vector3 pos, Quaternion rot)
        {
            if (!_rb) _rb = GetComponent<Rigidbody>();
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            _rb.position = pos; _rb.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
        }

        public void SetInput(float throttle, float steer, bool handbrake)
        {
            _throttle = Mathf.Clamp(throttle, -1f, 1f);
            _steer = Mathf.Clamp(steer, -1f, 1f);
            _handbrake = handbrake;
        }

        // ---------- woda: wyporność, opór, prąd, zalany silnik ----------
        public bool Flooded { get; private set; }
        public static event System.Action<WheeledVehicle> Rescued;
        float _wet, _nextSafe; Vector3 _safePos; Quaternion _safeRot; bool _hasSafe;

        void Water()
        {
            float dt = Time.fixedDeltaTime, lv = Mleczarka.World.River.Level(transform.position, out var flow), d = lv - (transform.position.y + 0.15f);
            if (d <= 0f)
            {
                _wet = 0f; Flooded = false;
                if (Time.time > _nextSafe && transform.up.y > 0.9f && _rb.linearVelocity.magnitude < 30f)
                {
                    _nextSafe = Time.time + 0.5f; bool all = true; foreach (var w in wheels) if (!w.collider.isGrounded) all = false;
                    if (all && !Mleczarka.World.River.Near(transform.position, 9f)) { _safePos = transform.position; _safeRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up)); _hasSafe = true; }
                }
                return;
            }
            float k = Mathf.Clamp01(d / 1.5f); var v = _rb.linearVelocity;
            if (_wet == 0f) Mleczarka.World.River.Splash(new Vector3(transform.position.x, lv, transform.position.z), Mathf.Clamp(v.magnitude * 0.35f, 0.6f, 3f));
            _rb.AddForce(Vector3.up * (9.81f * 0.55f * k), ForceMode.Acceleration);
            _rb.AddForce(-v * (2.4f * k) + flow * (1.2f * k), ForceMode.Acceleration);
            _rb.AddTorque(-_rb.angularVelocity * (2.5f * k), ForceMode.Acceleration);
            _wet += dt; if (d > 0.75f && _wet > 0.7f) Flooded = true;
            if (Flooded && _wet > 4f && _hasSafe) { _wet = 0f; Flooded = false; PlaceAt(_safePos + Vector3.up * 0.4f, _safeRot); Rescued?.Invoke(this); }
        }

        void FixedUpdate()
        {
            Water();
            if (!HasDriver) { _throttle = 0f; _steer = 0f; _handbrake = true; }
            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            float speed01 = Mathf.Clamp01(Mathf.Abs(forwardSpeed) * 3.6f / maxSpeedKmh);
            float steerAngle = _steer * maxSteerAngle * (1f - steerSpeedFalloff * speed01);

            // Gaz przeciwny do kierunku jazdy = hamowanie, potem bieg wsteczny.
            bool braking = Mathf.Abs(forwardSpeed) > 0.5f && Mathf.Sign(forwardSpeed) != Mathf.Sign(_throttle) && Mathf.Abs(_throttle) > 0.1f;
            float torque = (braking || Flooded || speed01 >= 1f) ? 0f : _throttle * motorTorque;

            foreach (var w in wheels)
            {
                if (w.steer) w.collider.steerAngle = steerAngle;
                w.collider.motorTorque = w.drive ? torque : 0f;
                float brake = braking ? brakeTorque : 0f;
                if (_handbrake) brake = brakeTorque * (w.drive ? 1f : 0.3f);
                else if (Mathf.Abs(_throttle) < 0.05f) brake = brakeTorque * 0.04f; // opór toczenia
                w.collider.brakeTorque = brake;
            }
        }

        void LateUpdate()
        {
            foreach (var w in wheels)
            {
                if (!w.visual) continue;
                w.collider.GetWorldPose(out var pos, out var rot);
                w.visual.position = pos;
                w.visual.rotation = rot * w.visualOffset;
            }
        }
    }
}

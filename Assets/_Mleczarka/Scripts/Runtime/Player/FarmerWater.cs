using Mleczarka.Gameplay;
using Mleczarka.World;
using UnityEngine;

namespace Mleczarka.Player
{
    /// <summary>
    /// Woda i teren pod rowerem. Pieszo: brodzenie (opór), od 1,3 m pływanie przy lustrze, prąd znosi. Z rowerem: płytko przejeżdża z oporem,
    /// głębiej zsiada, prowadzi rower obok, a na głębokim płynie, holując go przy boku; na płyciźnie sam wsiada.
    /// Rower stoi oboma kołami na ziemi (pochylenie wg terenu), a koła zatrzymują się na przeszkodach.
    /// </summary>
    public partial class FarmerController
    {
        [Header("Woda")]
        public float swimSpeed = 1.5f, swimFast = 2.3f;
        public bool Swimming { get; private set; }
        /// <summary>Rower prowadzony / holowany w wodzie (postać obok niego, nie na siodełku).</summary>
        public bool BikeWater { get; private set; }
        /// <summary>Głębokość dna pod postacią, 0 poza wodą.</summary>
        public float WaterDepth { get; private set; }
        public float WaterLevel { get; private set; } = float.NegativeInfinity;
        static readonly int SwimId = Animator.StringToHash("Swim");
        Vector3 _flow; Transform _hips, _head; float _hipsY = 0.95f, _headY = 1.6f, _rippleT; bool _animHasSwim, _swimInit, _wasIn;

        void UpdateWater(float dt)
        {
            if (!_swimInit && _anim)
            {
                _swimInit = true; _animHasSwim = System.Array.Exists(_anim.parameters, p => p.nameHash == SwimId);
                if (_anim.isHuman) { _hips = _anim.GetBoneTransform(HumanBodyBones.Hips); _head = _anim.GetBoneTransform(HumanBodyBones.Head); }
            }
            var pos = transform.position; float lv = River.Level(pos, out _flow), feet = pos.y;
            bool inWater = lv > float.NegativeInfinity && feet < lv + 0.02f;
            WaterLevel = inWater ? lv : float.NegativeInfinity; WaterDepth = inWater ? Mathf.Max(River.BottomDepth(pos, lv), Swimming ? 0f : lv - feet) : 0f;
            if (inWater && !_wasIn) River.Splash(new Vector3(pos.x, lv, pos.z), Mathf.Clamp(-_velocity.y * 0.28f + Mathf.Abs(_speed) * 0.09f, 0.25f, 3f));
            _wasIn = inWater;

            bool was = Swimming;
            if (!Swimming) Swimming = inWater && WaterDepth > 1.3f && lv - feet > 1.0f; else if (!inWater || WaterDepth < 1.12f) Swimming = false;
            if (Swimming && !was) { _speed = Mathf.Min(_speed, swimFast); if (-_velocity.y > 4f) River.Splash(new Vector3(pos.x, lv, pos.z), 2.4f); }

            // rower: od 0,6 m nie da się jechać
            if (!OnBike) BikeWater = false;
            else if (!BikeWater && WaterDepth > 0.6f) SetBikeWater(true);
            else if (BikeWater && WaterDepth < 0.38f && !Swimming) SetBikeWater(false);

            // kręgi i plusk od ruchu
            _rippleT -= dt * (0.6f + Mathf.Abs(_speed));
            if (inWater && WaterDepth > 0.08f && _rippleT <= 0f)
            {
                _rippleT = 1.1f; var at = new Vector3(pos.x, lv, pos.z);
                if (Mathf.Abs(_speed) > 0.4f) River.Splash(at + transform.forward * (OnBike && !BikeWater ? 0.5f : 0.25f), Swimming ? 0.45f : 0.2f + Mathf.Abs(_speed) * 0.09f); else River.Ripple(at, Swimming ? 1.4f : 0.8f);
            }
            SwimBody(dt);
            if (_anim && _animHasSwim) _anim.SetBool(SwimId, Swimming);
        }

        void SetBikeWater(bool on)
        {
            BikeWater = on; _steer = 0; _lean = 0; BikeEffort = 0; BikeStand = on ? 0f : BikeStand; _speed = Mathf.Min(_speed, 1f);
            if (_anim && _animHasBike) _anim.SetBool(BikeId, !on);
            var g = GameController.Instance;
            if (g) g.Say(on ? "Za głęboko na jazdę — prowadzisz rower obok siebie, a na głębokim płyniesz i go holujesz." : "Znów płytko — jedziesz dalej na rowerze.");
        }

        /// <summary>Opór wody przy brodzeniu: 1 na brzegu, 0,4 przy wodzie po pierś.</summary>
        float WadeFactor => Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(0.12f, 1.2f, WaterDepth));

        /// <summary>
        /// Wyporność: punkt postaci (stopy) trzyma się 1,1 m pod lustrem, żeby wyjście na płyciznę było płynne, a ciało z animacji
        /// jest podnoszone do lustra — w ruchu biodra tuż pod wodą, w miejscu głowa nad wodą.
        /// </summary>
        void SwimVertical(float dt)
        {
            float y = WaterLevel - 1.1f;
            _velocity.y = Mathf.MoveTowards(_velocity.y, Mathf.Clamp((y - transform.position.y) * 4f, -1.5f, 2f), 24f * dt);
            _jumping = false; _airTime = 0f;
        }
        float _swimLift;
        void SwimBody(float dt)
        {
            if (!_model && _anim) { _model = _anim.transform; _modelPos = _model.localPosition; _modelRot = _model.localRotation; }
            if (!_model || !_hips) return; float want = 0f;
            if (Swimming)
            {
                _hipsY = _hips.position.y - transform.position.y - _swimLift; _headY = _head.position.y - transform.position.y - _swimLift;
                float move = Mathf.InverseLerp(0.2f, 1.1f, _speed), surf = WaterLevel - transform.position.y;
                want = Mathf.Lerp(surf + 0.08f - _headY, surf - 0.12f - _hipsY, move) + Mathf.Sin(Time.time * 1.9f) * 0.025f;
            }
            if (want == 0f && Mathf.Abs(_swimLift) < 0.002f) { if (_swimLift != 0f) { _swimLift = 0f; _model.localPosition = _modelPos; } return; }
            _swimLift = Mathf.Lerp(_swimLift, want, 1f - Mathf.Exp(-7f * dt)); _model.localPosition = _modelPos + Vector3.up * _swimLift;
        }

        // ---------- rower prowadzony w wodzie ----------
        Vector3 _bikePos; Quaternion _bikeTilt = Quaternion.identity;
        void BikeBeside(float dt)
        {
            float y, roll; Vector3 want;
            if (Swimming) { y = WaterLevel - 0.86f - transform.position.y + Mathf.Sin(Time.time * 1.6f) * 0.03f; roll = -16f; want = new Vector3(0.50f, y, 0.26f); }
            else { var at = transform.TransformPoint(new Vector3(0.6f, 0, 0.15f)); y = GroundY(at, transform.position.y) - transform.position.y; roll = 5f; want = new Vector3(0.6f, y, 0.15f); }
            float k = 1f - Mathf.Exp(-6f * dt); _bikePos = Vector3.Lerp(_bikePos, want, k); _bikeTilt = Quaternion.Slerp(_bikeTilt, Quaternion.AngleAxis(roll, Vector3.forward), k);
            if (!Swimming) _wheelAngle += _speed / 0.34f * Mathf.Rad2Deg * dt; _lean = _steer = 0;
        }

        // ---------- rower na nierównym terenie i przeszkody pod kołami ----------
        const float WheelAt = 0.52f, WheelR = 0.34f, ProbeR = 0.2f;
        static readonly RaycastHit[] Hits = new RaycastHit[16];
        float _pitch, _lift; Vector3 _along = Vector3.forward;
        /// <summary>Wysokość dolnej krawędzi kół nad ziemią (testy): przód, tył.</summary>
        public Vector2 WheelGap { get; private set; }

        float GroundY(Vector3 p, float fallback)
        {
            float best = float.NegativeInfinity; int n = Physics.RaycastNonAlloc(new Vector3(p.x, fallback + 0.9f, p.z), Vector3.down, Hits, 2.4f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Hits[i].collider != _cc && Hits[i].normal.y > 0.45f && Hits[i].point.y > best) best = Hits[i].point.y;
            return best > float.NegativeInfinity ? best : fallback;
        }

        void BikeGround(float dt)
        {
            var p = transform.position; var f = transform.forward; float hf = GroundY(p + f * WheelAt, p.y), hr = GroundY(p - f * WheelAt, p.y), hm = GroundY(p, p.y);
            float pitch = -Mathf.Atan2(hf - hr, WheelAt * 2) * Mathf.Rad2Deg, lift = Mathf.Max((hf + hr) * 0.5f, hm - 0.16f) - p.y;
            float k = 1f - Mathf.Exp(-18f * dt); _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(pitch, -42f, 42f), k); _lift = Mathf.Lerp(_lift, Mathf.Clamp(lift, -0.6f, 0.6f), k);
            // koło nie może zejść pod ziemię nawet na chwilę wygładzania
            float t = Mathf.Tan(-_pitch * Mathf.Deg2Rad) * WheelAt; float under = Mathf.Max(hf - (p.y + _lift + t), hr - (p.y + _lift - t)); if (under > 0.03f) _lift += under - 0.03f;
            WheelGap = new Vector2(p.y + _lift + t - hf, p.y + _lift - t - hr);
            _along = (f + Vector3.up * Mathf.Tan(-_pitch * Mathf.Deg2Rad)).normalized;
            float q = 1f - Mathf.Exp(-7f * dt); _bikePos = new Vector3(Mathf.Lerp(_bikePos.x, 0, q), Mathf.Abs(_bikePos.x) > 0.05f ? Mathf.Lerp(_bikePos.y, _lift, q) : _lift, Mathf.Lerp(_bikePos.z, 0, q));
            _bikeTilt = Quaternion.Slerp(_bikeTilt, Quaternion.Euler(_pitch, 0, 0), Mathf.Abs(_bikePos.x) > 0.05f ? q : 1f);
        }

        /// <summary>Kapsuła postaci jest węższa niż rower — koła i kierownicę sprawdzamy osobno i odpychamy rower od przeszkody.</summary>
        void BikeObstacles() { Probe(1); Probe(-1); }
        void Probe(int s)
        {
            const float reach = WheelAt + WheelR - ProbeR; var basePos = transform.position + Vector3.up * _lift; var dir = _along * s;
            int n = Physics.CapsuleCastNonAlloc(basePos + Vector3.up * 0.42f, basePos + Vector3.up * 1.0f, ProbeR, dir, Hits, reach, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float bd = reach; Vector3 bn = Vector3.zero;
            for (int i = 0; i < n; i++) { var h = Hits[i]; if (h.collider == _cc || h.distance <= 0f || h.normal.y > 0.6f || h.distance >= bd) continue; bd = h.distance; bn = h.normal; }
            if (bn == Vector3.zero) return; bn.y = 0; bn.Normalize(); var flat = transform.forward * s; float into = -Vector3.Dot(flat, bn); if (into <= 0.02f) return;
            _cc.Move(bn * Mathf.Min((reach - bd) * into + 0.005f, 0.3f));
            if (_speed * s <= 0f) return; float dt = Time.deltaTime;
            if (into > 0.8f) { _speed *= Mathf.Clamp01(1f - into * into * 0.9f); return; }
            // skośnie: rower ociera się i skręca wzdłuż przeszkody zamiast stać z kołem w barierce
            _speed = Mathf.MoveTowards(_speed, _speed * (1f - into), 30f * dt);
            var along = Vector3.ProjectOnPlane(flat, bn); if (along.sqrMagnitude > 0.01f && s > 0) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(along), (40f + 140f * into) * dt);
        }
    }
}

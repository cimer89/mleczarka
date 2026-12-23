using UnityEngine;

namespace Mleczarka.Player
{
    /// <summary>
    /// Rowerzysta ustawiany po animacji: miednica na siodełku, pochylony tułów, stopy na pedałach (śródstopie nad osią pedału),
    /// dłonie na chwytach kierownicy (punkty Rower_Chwyt_L/P z modelu, skręcają z kierownicą). Na postoju jedna noga podpiera rower.
    /// </summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(150)]
    public class BikeRiderIK : MonoBehaviour
    {
        public const float PedalRadius = 0.15f, PedalHalf = 0.12f, HipOverSaddle = 0.10f;
        Animator _anim; FarmerController _rider; Transform _bike, _saddle, _gripL, _gripR; float _w;
        Transform[] _b;
        static readonly HumanBodyBones[] Bones = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
        /// <summary>Obroty kręgosłupa w pozie T względem postaci.</summary>
        static readonly Quaternion[] Rest = { Quaternion.Euler(16, 0, 0), Quaternion.Euler(6, 0, 0), Quaternion.Euler(1, 0, 0), Quaternion.Euler(347, 0, 0), Quaternion.Euler(17, 0, 0), Quaternion.Euler(2, 0, 0) };

        public string Names() { var sb = new System.Text.StringBuilder(); if (_bike) foreach (var t in _bike.GetComponentsInChildren<Transform>(true)) sb.Append(t.name).Append(", "); return sb.ToString(); }
        [System.NonSerialized] public int ikCalls; [System.NonSerialized] public string ikStatus = "";
        /// <summary>Odległość dłoni od chwytów i stóp od pedałów w metrach (testy).</summary>
        public float GripError { get; private set; } public float PedalError { get; private set; }

        public void Setup(FarmerController rider, Transform bike)
        {
            _anim = GetComponent<Animator>(); _rider = rider; if (!bike) { _bike = null; return; }
            _bike = bike; _saddle = _gripL = _gripR = null; _w = 0;
            foreach (var t in bike.GetComponentsInChildren<Transform>(true)) { if (t.name.Contains("Siodlo")) _saddle = t; if (t.name.Contains("Chwyt_L")) _gripL = t; if (t.name.Contains("Chwyt_P")) _gripR = t; }
            if (_anim.isHuman) { _b = new Transform[Bones.Length]; for (int i = 0; i < Bones.Length; i++) _b[i] = _anim.GetBoneTransform(Bones[i]); }
        }

        void Turn(int i, Quaternion body, float pitch, float yaw, float roll, float w) { if (_b[i]) _b[i].rotation = Quaternion.Slerp(_b[i].rotation, body * Quaternion.Euler(pitch, yaw, roll) * Rest[i], w); }

        void LateUpdate()
        {
            if (!_rider || !_rider.OnBike || !_bike || !_saddle || _b == null) return;
            if (_rider.BikeWater) { Beside(); return; }
            _side = 0;
            ikCalls++; _w = Mathf.MoveTowards(_w, 1, Time.deltaTime * 3.5f); float w = Mathf.SmoothStep(0, 1, _w);
            var root = _rider.transform; var up = _bike.up; var fwd = Vector3.ProjectOnPlane(root.forward, up).normalized; var right = Vector3.Cross(up, fwd); var body = Quaternion.LookRotation(fwd, up);
            float a = _rider.BikeCrank * Mathf.Deg2Rad, push = _rider.BikeEffort, st = _rider.BikeStand, sprint = Mathf.InverseLerp(8f, 12f, _rider.CurrentSpeed);
            float sin = Mathf.Sin(a);

            // miednica: na siodełku; na postoju zsuwa się przed siodełko, żeby stopa sięgnęła ziemi
            var hip = _saddle.position + up * (HipOverSaddle - 0.02f) + right * (sin * 0.012f * push) + (fwd * 0.17f - up * 0.10f) * st;
            _b[0].position = Vector3.Lerp(_b[0].position, hip, w);
            float bob = Mathf.Sin(2 * a) * 1.2f * push;
            Turn(0, body, 10 + 4 * sprint - 4 * st, sin * 2f * push, -sin * 2.5f * push, w);
            Turn(1, body, 21 + 7 * sprint - 6 * st + bob, sin * 1f * push, -sin * 1.5f * push, w);
            Turn(2, body, 29 + 9 * sprint - 8 * st + bob, 0, -sin * push, w);
            Turn(3, body, 35 + 11 * sprint - 10 * st + bob, -_rider.BikeSteer * -0.12f, sin * push, w);
            Turn(4, body, 20 + 6 * sprint - 6 * st, _rider.BikeSteer * 0.3f, -_rider.BikeLean * 0.3f, w);
            Turn(5, body, 5, _rider.BikeSteer * 0.6f, -_rider.BikeLean * 0.5f, w);

            // nogi
            var crank = _rider.BikeCrankTransform; float pe = 0;
            if (crank)
                for (int s = -1; s <= 1; s += 2)
                {
                    float ph = s > 0 ? a : a + Mathf.PI; var arm = up * Mathf.Cos(ph) + fwd * Mathf.Sin(ph); var pedal = crank.position + right * (s * PedalHalf) + arm * PedalRadius;
                    // palce lekko w dół na dole obrotu, pięta niżej na górze
                    float tilt = (8f - 12f * Mathf.Cos(ph)) * Mathf.Deg2Rad; var toe = fwd * Mathf.Cos(tilt) - up * Mathf.Sin(tilt); var su = Vector3.Cross(toe, right); if (Vector3.Dot(su, up) < 0) su = -su;
                    var ankle = pedal + su * 0.10f - toe * 0.125f; var rot = Limb.Foot(toe, su);
                    if (s < 0 && st > 0.001f)
                    {
                        var gp = root.position - root.right * 0.36f + root.forward * 0.12f; var gt = (root.forward * 0.9f - Vector3.up * 0.42f - root.right * 0.15f).normalized; var gu = Vector3.Cross(gt, root.right).normalized; if (gu.y < 0) gu = -gu;
                        var ga = gp + Vector3.up * 0.155f - root.forward * 0.11f; ankle = Vector3.Lerp(ankle, ga, st) + Vector3.up * (Mathf.Sin(st * Mathf.PI) * 0.06f) - root.right * (Mathf.Sin(st * Mathf.PI) * 0.08f); rot = Quaternion.Slerp(rot, Limb.Foot(gt, gu), st);
                    }
                    int k = s < 0 ? 6 : 9; Limb.Solve(_b[k], _b[k + 1], _b[k + 2], ankle, rot, _b[k].position + fwd * 1.0f + up * 0.1f + right * (s * 0.10f), w);
                    pe = Mathf.Max(pe, Vector3.Distance(_b[k + 2].position, ankle));
                }

            // dłonie: na chwytach, nadgarstek za i nad rurą, łokcie lekko na zewnątrz
            float ge = 0;
            for (int s = -1; s <= 1; s += 2)
            {
                var g = s < 0 ? _gripL : _gripR; if (!g) continue; var bar = Vector3.ProjectOnPlane(_gripR.position - _gripL.position, up).normalized; var bf = Vector3.Cross(bar, up).normalized;
                var fing = (bf * 0.86f - up * 0.45f + right * (-s * 0.10f)).normalized; var back = (up * 0.86f + bf * 0.45f).normalized;
                var wrist = g.position + back * 0.04f - fing * 0.085f; int k = s < 0 ? 12 : 15;
                Limb.Solve(_b[k], _b[k + 1], _b[k + 2], wrist, Limb.Hand(s > 0, fing, back), _b[k].position - up * 0.6f + right * (s * 0.55f) - fwd * 0.2f, w);
                ge = Mathf.Max(ge, Vector3.Distance(_b[k + 2].position, wrist));
            }
            GripError = ge; PedalError = pe; ikStatus = $"siodełko {(bool)_saddle}, korba {(bool)crank}, chwyty {_gripL && _gripR}, błąd dłoni {ge * 100:0.0} cm, błąd stóp {pe * 100:0.0} cm";
        }

        float _side;
        /// <summary>W wodzie: postać obok roweru, prawa dłoń na bliższym chwycie, reszta ciała z animacji (chód albo pływanie).</summary>
        void Beside()
        {
            _w = 0; if (!_gripL) return; _side = Mathf.MoveTowards(_side, 1, Time.deltaTime * 2.5f); var t = _rider.transform; var up = _bike.up;
            var fing = (t.forward * 0.85f - up * 0.45f + t.right * 0.15f).normalized; var back = (up * 0.85f + t.forward * 0.45f).normalized; var wrist = _gripL.position + back * 0.04f - fing * 0.085f;
            Limb.Solve(_b[15], _b[16], _b[17], wrist, Limb.Hand(true, fing, back), _b[15].position - Vector3.up * 0.5f + t.right * 0.3f, Mathf.SmoothStep(0, 1, _side)); GripError = Vector3.Distance(_b[17].position, wrist);
            ikStatus = $"rower obok, błąd dłoni {GripError * 100:0.0} cm";
        }

        void OnAnimatorIK(int layer)
        {
            // poza rowerem dłonie prowadzi ActionAnim (mieszanie, dojenie); gdy nic nie robi — wagi zerowe
            var act = GetComponent<ActionAnim>(); if (layer != 0 || !_anim || act && act.IKActive) return;
            foreach (AvatarIKGoal g in new[] { AvatarIKGoal.LeftHand, AvatarIKGoal.RightHand }) { _anim.SetIKPositionWeight(g, 0); _anim.SetIKRotationWeight(g, 0); }
        }
    }
}

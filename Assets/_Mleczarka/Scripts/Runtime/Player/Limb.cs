using UnityEngine;

namespace Mleczarka.Player
{
    /// <summary>
    /// Kończyny ustawiane po animacji: dwukostne IK (ramię–łokieć–dłoń, udo–kolano–stopa) i obroty dłoni / stóp liczone od pozy T
    /// wspólnego szkieletu postaci (Quaternius UBC). Używane przy noszeniu i jeździe na rowerze.
    /// </summary>
    public static class Limb
    {
        static readonly Quaternion RestHandR = Quaternion.Euler(0, 0, 270), RestHandL = Quaternion.Euler(0, 0, 90), RestFoot = Quaternion.Euler(63, 180, 180);
        static readonly Quaternion FromR = Quaternion.Inverse(Quaternion.LookRotation(Vector3.right, Vector3.up)), FromL = Quaternion.Inverse(Quaternion.LookRotation(Vector3.left, Vector3.up));

        /// <summary>Obrót kości dłoni: kierunek palców i kierunek grzbietu dłoni (świat).</summary>
        public static Quaternion Hand(bool right, Vector3 fingers, Vector3 back) => Quaternion.LookRotation(fingers, back) * (right ? FromR * RestHandR : FromL * RestHandL);
        /// <summary>Obrót kości stopy: kierunek palców i kierunek od podeszwy w górę (świat).</summary>
        public static Quaternion Foot(Vector3 toe, Vector3 up) => Quaternion.LookRotation(toe, up) * RestFoot;

        /// <summary>Zgina kończynę a–b–c tak, żeby c trafiło w cel; pole = punkt, w stronę którego patrzy kolano / łokieć.</summary>
        public static void Solve(Transform a, Transform b, Transform c, Vector3 target, Quaternion end, Vector3 pole, float w)
        {
            if (!a || !b || !c || w <= 0.001f) return;
            Quaternion ra = a.rotation, rb = b.rotation, rc = c.rotation;
            float ab = Vector3.Distance(a.position, b.position), bc = Vector3.Distance(b.position, c.position);
            var at = target - a.position; float d = Mathf.Clamp(at.magnitude, Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * 0.998f); var dir = at.normalized;
            float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2 * ab * d), -1, 1), sin = Mathf.Sqrt(1 - cos * cos);
            var n = Vector3.ProjectOnPlane(pole - a.position, dir).normalized;
            Vector3 nb = a.position + dir * (cos * ab) + n * (sin * ab), nc = a.position + dir * d;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, nb - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, nc - b.position) * b.rotation;
            c.rotation = end;
            if (w >= 0.999f) return;
            Quaternion ta = a.rotation, tb = b.rotation, tc = c.rotation;
            a.rotation = Quaternion.Slerp(ra, ta, w); b.rotation = Quaternion.Slerp(rb, tb, w); c.rotation = Quaternion.Slerp(rc, tc, w);
        }
    }
}

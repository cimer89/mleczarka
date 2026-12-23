using Mleczarka.Gameplay;
using UnityEngine;

namespace Mleczarka.World
{
    /// <summary>
    /// Rzeka jako woda, a nie sam obrazek: poziom lustra i prąd w dowolnym miejscu, rozbryzgi i kręgi na wodzie.
    /// Przekroje (lewy i prawy brzeg lustra) zapisuje narzędzie „Kariera/17. Kolizje i woda” z siatek rzeki.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class River : MonoBehaviour
    {
        public Vector3[] left, right;
        /// <summary>Początki odcinków w tablicach left/right (ostatni element = koniec).</summary>
        public int[] starts;
        public float flowSpeed = 0.45f;
        public Material dropMat, ringMat;

        public static River Instance { get; private set; }
        Bounds[] _b; ParticleSystem _drops, _rings;

        void Awake() { Instance = this; Prepare(); _drops = Drops(); _rings = Rings(); }

        void Prepare()
        {
            if (starts == null || starts.Length < 2) { _b = new Bounds[0]; return; }
            _b = new Bounds[starts.Length - 1];
            for (int s = 0; s < _b.Length; s++)
            {
                var b = new Bounds(left[starts[s]], Vector3.zero);
                for (int i = starts[s]; i < starts[s + 1]; i++) { b.Encapsulate(left[i]); b.Encapsulate(right[i]); }
                b.Expand(new Vector3(2, 200, 2)); _b[s] = b;
            }
        }

        /// <summary>Wysokość lustra wody nad punktem p albo −∞, gdy to nie rzeka. flow — prąd (m/s, w dół rzeki, najsilniejszy pośrodku).</summary>
        public static float Level(Vector3 p, out Vector3 flow, float margin = 0f)
        {
            flow = Vector3.zero; var r = Instance; if (!r || r._b == null) return float.NegativeInfinity;
            float bd = float.MaxValue; int bi = -1, be = 0, bs = 0;
            for (int s = 0; s < r._b.Length; s++)
            {
                var b = r._b[s]; if (margin > 0) b.Expand(margin * 2); if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                for (int i = r.starts[s]; i < r.starts[s + 1]; i++)
                {
                    float x = (r.left[i].x + r.right[i].x) * 0.5f - p.x, z = (r.left[i].z + r.right[i].z) * 0.5f - p.z, d = x * x + z * z;
                    if (d < bd) { bd = d; bi = i; bs = r.starts[s]; be = r.starts[s + 1]; }
                }
            }
            if (bi < 0) return float.NegativeInfinity;
            var across = r.right[bi] - r.left[bi]; across.y = 0; float w = across.magnitude; if (w < 0.1f) return float.NegativeInfinity; across /= w;
            var mid = (r.left[bi] + r.right[bi]) * 0.5f; float off = Vector3.Dot(p - mid, across); if (Mathf.Abs(off) > w * 0.5f + margin || bd > w * w) return float.NegativeInfinity;
            int a = Mathf.Max(bs, bi - 1), c = Mathf.Min(be - 1, bi + 1); var dir = r.left[c] + r.right[c] - r.left[a] - r.right[a]; dir.y = 0;
            flow = dir.normalized * (r.flowSpeed * Mathf.Clamp01(1.15f - Mathf.Abs(off) / (w * 0.5f)));
            return mid.y;
        }
        public static bool Near(Vector3 p, float margin) => Level(p, out _, margin) > float.NegativeInfinity;

        /// <summary>Głębokość dna pod punktem (od lustra w dół), 0 poza wodą. Mosty i brzegi nad lustrem nie liczą się jako woda.</summary>
        public static float BottomDepth(Vector3 p, float level)
        {
            if (level == float.NegativeInfinity) return 0f;
            return Physics.Raycast(new Vector3(p.x, level + 0.02f, p.z), Vector3.down, out var h, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.distance : 0f;
        }

        // ---------- rozbryzgi i kręgi ----------
        public static void Splash(Vector3 p, float power)
        {
            var r = Instance; if (!r || !r._drops) return; power = Mathf.Clamp(power, 0.15f, 3f);
            var e = new ParticleSystem.EmitParams { position = p }; int n = Mathf.RoundToInt(Mathf.Lerp(6, 60, power / 3f));
            for (int i = 0; i < n; i++)
            {
                var d = Random.insideUnitCircle; e.position = p + new Vector3(d.x, 0, d.y) * 0.25f * power;
                e.velocity = new Vector3(d.x * 1.3f, Random.Range(0.9f, 2.4f), d.y * 1.3f) * Mathf.Sqrt(power); e.startSize = Random.Range(0.03f, 0.09f) * Mathf.Lerp(1f, 1.6f, power / 3f); e.startLifetime = Random.Range(0.35f, 0.8f);
                r._drops.Emit(e, 1);
            }
            Ripple(p, 0.9f + power * 0.8f);
            if (power > 0.5f) GameAudio.Play("Plusk", p, Mathf.Clamp01(0.25f + power * 0.35f), 0.35f);
        }
        public static void Ripple(Vector3 p, float size)
        {
            var r = Instance; if (!r || !r._rings) return;
            r._rings.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up * 0.03f, startSize = size, startLifetime = 1.5f, velocity = Vector3.zero }, 1);
        }

        ParticleSystem New(string n, Material m, float life, float gravity)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); var ps = g.AddComponent<ParticleSystem>(); ps.Stop();
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = life; main.gravityModifier = gravity; main.maxParticles = 400; main.playOnAwake = false; main.startSpeed = 0;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false; var re = g.GetComponent<ParticleSystemRenderer>(); re.sharedMaterial = m; re.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0, 1) }); col.color = gr;
            ps.Play(); return ps;
        }
        ParticleSystem Drops() => New("Rozbryzgi", dropMat, 0.6f, 1f);
        ParticleSystem Rings()
        {
            var ps = New("Kręgi na wodzie", ringMat, 1.5f, 0f); ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard; ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 5f;
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.25f, 1, 1.6f)); return ps;
        }
    }
}

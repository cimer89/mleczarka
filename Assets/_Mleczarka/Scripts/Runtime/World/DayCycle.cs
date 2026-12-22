using System.Collections.Generic;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mleczarka.World
{
    /// <summary>
    /// Pora dnia i pogoda w grze z zegara symulacji: słońce wędruje ze wschodu na zachód (nocą świeci księżyc), niebo HDRI przechodzi
    /// płynnie między porankiem, dniem, zmierzchem i nocą, zmienia się mgła i światło otoczenia. Po zmroku zapalają się okna i latarnie
    /// (pula najbliższych świateł), lampka gracza / roweru / reflektory. Deszcz, zachmurzenie i poranna mgła z LifeSim.Weather.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle Instance { get; private set; }

        [Header("Niebo")]
        public Material sky;                       // Mleczarka/Niebo dzień i noc
        public Texture dayTex, afternoonTex, duskTex;
        public float dayU = 0.5950f, afternoonU = 0.6003f, duskU = 0.5969f;   // położenie słońca na panoramie
        [Header("Materiały świecące nocą")]
        public Material[] windows; public Material lampGlow;
        [Header("Pogoda")]
        public Material rainMat, fireflyMat;

        /// <summary>0 = dzień, 1 = noc.</summary>
        public float Night { get; private set; }
        public float Rain { get; private set; }
        public float Overcast { get; private set; }
        public WeatherKind Weather { get; private set; }
        /// <summary>Testy i zrzuty: wymuszona godzina / pogoda (NaN / null = z gry).</summary>
        [System.NonSerialized] public float forceHour = float.NaN; [System.NonSerialized] public WeatherKind? forceWeather;

        struct Key
        {
            public float h; public int tex; public float exp; public Color tint, sun; public float sunI; public Color aSky, aEq, aGr, fog; public float fogK, stars, refl;
        }
        static Color C(float r, float g, float b) => new Color(r, g, b);
        static readonly Key[] Keys =
        {
            new Key { h = 0f,    tex = 2, exp = 0.10f, tint = C(0.45f,0.58f,1f),   sun = C(0.55f,0.68f,1f), sunI = 0.42f, aSky = C(0.308f,0.42f,0.784f), aEq = C(0.238f,0.308f,0.532f), aGr = C(0.14f,0.154f,0.224f), fog = C(0.045f,0.065f,0.12f), fogK = 0.75f, stars = 1f, refl = 0.15f },
            new Key { h = 4.2f,  tex = 2, exp = 0.12f, tint = C(0.45f,0.58f,1f),   sun = C(0.55f,0.68f,1f), sunI = 0.38f, aSky = C(0.336f,0.448f,0.812f), aEq = C(0.252f,0.308f,0.532f), aGr = C(0.14f,0.154f,0.224f), fog = C(0.06f,0.08f,0.14f), fogK = 0.7f, stars = 0.8f, refl = 0.15f },
            new Key { h = 5.3f,  tex = 2, exp = 0.45f, tint = C(1f,0.84f,0.84f),    sun = C(1f,0.62f,0.42f), sunI = 0.6f,  aSky = C(0.496f,0.558f,0.775f), aEq = C(0.512f,0.465f,0.512f), aGr = C(0.232f,0.202f,0.186f), fog = C(0.55f,0.52f,0.58f), fogK = 0.55f, stars = 0.1f, refl = 0.5f },
            new Key { h = 6.5f,  tex = 1, exp = 0.66f, tint = C(1f,0.95f,0.88f),         sun = C(1f,0.80f,0.58f), sunI = 1.75f, aSky = C(0.625f,0.71f,0.88f), aEq = C(0.625f,0.596f,0.568f), aGr = C(0.284f,0.256f,0.199f), fog = C(0.80f,0.79f,0.76f), fogK = 0.75f, stars = 0f, refl = 0.85f },
            new Key { h = 9.0f,  tex = 0, exp = 1.0f,  tint = C(1f,1f,1f),         sun = C(1f,0.95f,0.86f), sunI = 2.0f,  aSky = C(0.738f,0.852f,1f), aEq = C(0.682f,0.71f,0.738f), aGr = C(0.327f,0.312f,0.241f), fog = C(0.70f,0.75f,0.84f), fogK = 1f, stars = 0f, refl = 1f },
            new Key { h = 16.0f, tex = 0, exp = 1.0f,  tint = C(1f,1f,1f),         sun = C(1f,0.94f,0.84f), sunI = 2.0f,  aSky = C(0.738f,0.852f,1f), aEq = C(0.682f,0.71f,0.738f), aGr = C(0.327f,0.312f,0.241f), fog = C(0.70f,0.75f,0.84f), fogK = 1f, stars = 0f, refl = 1f },
            new Key { h = 18.3f, tex = 1, exp = 0.62f, tint = C(1f,0.93f,0.84f),   sun = C(1f,0.80f,0.58f), sunI = 1.95f, aSky = C(0.653f,0.71f,0.852f), aEq = C(0.653f,0.596f,0.54f), aGr = C(0.298f,0.256f,0.199f), fog = C(0.84f,0.80f,0.72f), fogK = 0.9f, stars = 0f, refl = 0.9f },
            new Key { h = 20.2f, tex = 2, exp = 0.55f, tint = C(1f,0.82f,0.76f),    sun = C(1f,0.55f,0.34f), sunI = 0.95f, aSky = C(0.527f,0.558f,0.775f), aEq = C(0.558f,0.48f,0.512f), aGr = C(0.248f,0.202f,0.186f), fog = C(0.62f,0.55f,0.60f), fogK = 0.8f, stars = 0.05f, refl = 0.55f },
            new Key { h = 21.4f, tex = 2, exp = 0.35f, tint = C(0.65f,0.72f,1f),   sun = C(0.55f,0.65f,1f), sunI = 0.15f, aSky = C(0.417f,0.514f,0.882f), aEq = C(0.343f,0.392f,0.588f), aGr = C(0.172f,0.172f,0.221f), fog = C(0.16f,0.18f,0.27f), fogK = 0.75f, stars = 0.6f, refl = 0.25f },
            new Key { h = 22.6f, tex = 2, exp = 0.10f, tint = C(0.45f,0.58f,1f),   sun = C(0.55f,0.68f,1f), sunI = 0.42f, aSky = C(0.308f,0.42f,0.784f), aEq = C(0.238f,0.308f,0.532f), aGr = C(0.14f,0.154f,0.224f), fog = C(0.045f,0.065f,0.12f), fogK = 0.75f, stars = 1f, refl = 0.15f },
            new Key { h = 24f,   tex = 2, exp = 0.10f, tint = C(0.45f,0.58f,1f),   sun = C(0.55f,0.68f,1f), sunI = 0.42f, aSky = C(0.308f,0.42f,0.784f), aEq = C(0.238f,0.308f,0.532f), aGr = C(0.14f,0.154f,0.224f), fog = C(0.045f,0.065f,0.12f), fogK = 0.75f, stars = 1f, refl = 0.15f },
        };
        const float Sunrise = 4.9f, Sunset = 20.6f;

        static readonly int TexA = Shader.PropertyToID("_TexA"), TexB = Shader.PropertyToID("_TexB"), Blend = Shader.PropertyToID("_Blend"), RotA = Shader.PropertyToID("_RotA"), RotB = Shader.PropertyToID("_RotB"),
            Tint = Shader.PropertyToID("_Tint"), Exposure = Shader.PropertyToID("_Exposure"), OvercastId = Shader.PropertyToID("_Overcast"), Stars = Shader.PropertyToID("_Stars"), MoonDir = Shader.PropertyToID("_MoonDir"), Emission = Shader.PropertyToID("_EmissionColor"), Cloud = Shader.PropertyToID("_CloudColor");

        Light _sun; Material _sky; float _fogStart, _fogEnd; Color[] _winBase; Color _lampBase; ReflectionProbe _probe;
        readonly List<Light> _pool = new List<Light>(); float _nextPool; Light _torch;
        ParticleSystem _rain, _flies; float _overcast, _rainNow, _mist; bool _first = true;
        GameController G => GameController.Instance;

        void Awake() => Instance = this;

        void Start()
        {
            _sun = RenderSettings.sun; if (!_sun || !sky) { enabled = false; return; }
            _sky = new Material(sky); RenderSettings.skybox = _sky;     // kopia: materiał w projekcie zostaje bez zmian
            _fogStart = RenderSettings.fogStartDistance; _fogEnd = RenderSettings.fogEndDistance;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            _probe = FindFirstObjectByType<ReflectionProbe>();
            _winBase = new Color[windows != null ? windows.Length : 0];
            for (int i = 0; i < _winBase.Length; i++) if (windows[i]) _winBase[i] = windows[i].GetColor(Emission);
            if (lampGlow) _lampBase = lampGlow.GetColor(Emission);
            foreach (var w in windows ?? new Material[0]) if (w) w.EnableKeyword("_EMISSION"); if (lampGlow) lampGlow.EnableKeyword("_EMISSION");
            for (int i = 0; i < 7; i++)
            {
                var l = new GameObject("Światło latarni " + (i + 1)).AddComponent<Light>(); l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.range = 13f; l.color = new Color(1f, 0.78f, 0.48f); l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false; _pool.Add(l);
            }
            _torch = new GameObject("Lampa gracza").AddComponent<Light>(); _torch.transform.SetParent(transform, false); _torch.type = LightType.Spot; _torch.spotAngle = 75f; _torch.innerSpotAngle = 35f;
            _torch.color = new Color(1f, 0.9f, 0.72f); _torch.shadows = LightShadows.None; _torch.enabled = false;
            _rain = MakeRain(); _flies = MakeFlies();
        }

        void OnDestroy()
        {
            // materiały są wspólne z projektem — przywracamy wartości
            for (int i = 0; _winBase != null && i < _winBase.Length; i++) if (windows[i]) windows[i].SetColor(Emission, _winBase[i]);
            if (lampGlow && _winBase != null) lampGlow.SetColor(Emission, _lampBase);
            if (Instance == this) Instance = null;
        }

        public float Hour
        {
            get
            {
                if (!float.IsNaN(forceHour)) return forceHour;
                if (!G || G.Sim == null) return 12f;
                double h = GameConfig.StartHour + G.Sim.S.t / (GameConfig.DaySeconds / 24.0); return (float)(h % 24.0);
            }
        }

        static Vector3 Dir(float az, float el) { az *= Mathf.Deg2Rad; el *= Mathf.Deg2Rad; return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)); }
        Texture Tex(int i) => i == 0 ? dayTex : i == 1 ? afternoonTex : duskTex;
        float U(int i) => i == 0 ? dayU : i == 1 ? afternoonU : duskU;
        /// <summary>Obrót panoramy, żeby jej słońce stało po tej samej stronie co światło słoneczne.</summary>
        float Rot(int i, Vector3 toSun) => (0.5f - U(i)) * 2f * Mathf.PI - Mathf.Atan2(toSun.z, toSun.x);

        void Update()
        {
            float h = Hour, dt = _first ? 1000f : Time.deltaTime; _first = false;
            Weather = forceWeather ?? (G && G.Sim != null ? LifeSim.Weather(G.Sim.S) : WeatherKind.Pogodnie);
            _overcast = Mathf.MoveTowards(_overcast, Weather == WeatherKind.Deszcz ? 0.92f : Weather == WeatherKind.Pochmurno ? 0.7f : Weather == WeatherKind.Mgla ? 0.55f : 0f, dt / 14f);
            _rainNow = Mathf.MoveTowards(_rainNow, Weather == WeatherKind.Deszcz && _overcast > 0.6f ? 1f : 0f, dt / 10f);
            _mist = Mathf.MoveTowards(_mist, Weather == WeatherKind.Mgla ? 1f : 0f, dt / 18f);
            Rain = _rainNow; Overcast = _overcast;

            int k = 0; while (k < Keys.Length - 2 && h >= Keys[k + 1].h) k++;
            var a = Keys[k]; var b = Keys[k + 1]; float f = Mathf.Clamp01((h - a.h) / (b.h - a.h)); f = f * f * (3 - 2 * f);
            float L(float x, float y) => Mathf.Lerp(x, y, f);

            // słońce albo księżyc: jedno światło kierunkowe, przygasa do zera przy horyzoncie i dopiero wtedy zmienia stronę
            bool day = h > Sunrise && h < Sunset; float len = day ? Sunset - Sunrise : 24f - Sunset + Sunrise;
            float s = day ? (h - Sunrise) / len : ((h - Sunset + 24f) % 24f) / len;
            float el = Mathf.Sin(s * Mathf.PI) * (day ? 54f : 42f), az = Mathf.Lerp(75f, 285f, s);
            var to = Dir(az, Mathf.Max(el, 3f));
            _sun.transform.rotation = Quaternion.LookRotation(-to, Vector3.up);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 7f, el));
            _sun.color = Color.Lerp(a.sun, b.sun, f); _sun.intensity = L(a.sunI, b.sunI) * edge * (1f - 0.82f * _overcast);
            _sun.shadowStrength = Mathf.Lerp(0.92f, 0.55f, _overcast);

            _sky.SetTexture(TexA, Tex(a.tex)); _sky.SetTexture(TexB, Tex(b.tex)); _sky.SetFloat(Blend, f);
            // nocą panorama zmierzchu (bez słońca w kadrze) nie kręci się za księżycem
            var skySun = day ? to : Dir(285f, 5f);
            _sky.SetFloat(RotA, Rot(a.tex, skySun)); _sky.SetFloat(RotB, Rot(b.tex, skySun));
            _sky.SetColor(Tint, Color.Lerp(a.tint, b.tint, f)); _sky.SetFloat(Exposure, L(a.exp, b.exp) * (1f - 0.25f * _overcast));
            _sky.SetFloat(OvercastId, _overcast * 0.95f); _sky.SetFloat(Stars, L(a.stars, b.stars)); _sky.SetVector(MoonDir, day ? Dir(285f, 5f) : to);

            float dim = 1f - 0.08f * _overcast;
            Color Gray(Color c, float t) { float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; return Color.Lerp(c, new Color(g, g, g * 1.04f), t); }
            RenderSettings.ambientSkyColor = Gray(Color.Lerp(a.aSky, b.aSky, f), _overcast * 0.7f) * dim;
            RenderSettings.ambientEquatorColor = Gray(Color.Lerp(a.aEq, b.aEq, f), _overcast * 0.6f) * dim;
            RenderSettings.ambientGroundColor = Color.Lerp(a.aGr, b.aGr, f) * dim;
            RenderSettings.reflectionIntensity = L(a.refl, b.refl) * dim; if (_probe) _probe.intensity = L(a.refl, b.refl) * dim;
            RenderSettings.fogColor = Gray(Color.Lerp(a.fog, b.fog, f), _overcast * 0.75f) * dim;
            float fk = L(a.fogK, b.fogK) * (1f - 0.45f * _rainNow) * (1f - 0.86f * _mist);
            RenderSettings.fogStartDistance = _fogStart * fk * (1f - 0.8f * _mist); RenderSettings.fogEndDistance = _fogEnd * fk;

            Night = 1f - Mathf.Clamp01(day ? Mathf.InverseLerp(2f, 12f, el) : 0f);
            float dark = Mathf.Max(Night, _overcast * 0.45f), asleep = h > 23f || h < 4.5f ? 0.35f : 1f;
            for (int i = 0; i < _winBase.Length; i++) if (windows[i]) windows[i].SetColor(Emission, _winBase[i] + new Color(1f, 0.56f, 0.20f) * (dark * dark * 1.7f * asleep));
            if (lampGlow) lampGlow.SetColor(Emission, _lampBase + new Color(1f, 0.78f, 0.42f) * (Night * 3.2f));

            Lamps(); Torch(); Particles();
            GameAudio.Loop("Deszcz", _rainNow > 0.05f, null, 0.75f * _rainNow * (Indoors ? 0.45f : 1f));
            GameAudio.Loop("Swierszcze", Night > 0.5f && _rainNow < 0.3f, null, 0.28f * Mathf.InverseLerp(0.5f, 1f, Night));
            GameAudio.AmbientScale = Mathf.Lerp(1f, 0.12f, Mathf.Max(Night, _rainNow * 0.8f));
        }

        /// <summary>Czy gracz stoi pod dachem.</summary>
        public bool Indoors { get; private set; }

        readonly float[] _want = new float[7];
        void Lamps()
        {
            if (Time.time < _nextPool) { for (int i = 0; i < _pool.Count; i++) if (_pool[i].enabled) _pool[i].intensity = Mathf.MoveTowards(_pool[i].intensity, _want[i], Time.deltaTime * 8f); return; }
            _nextPool = Time.time + 0.6f;
            var cam = Camera.main; var pos = G ? G.PlayerPosition : (cam ? cam.transform.position : Vector3.zero);
            Indoors = Physics.Raycast(pos + Vector3.up * 1.7f, Vector3.up, 9f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            var near = NightLamp.All; near.Sort((x, y) => (x.transform.position - pos).sqrMagnitude.CompareTo((y.transform.position - pos).sqrMagnitude));
            for (int i = 0; i < _pool.Count; i++)
            {
                bool room = i < near.Count && near[i].indoor, here = i < near.Count && (near[i].transform.position - pos).sqrMagnitude < (room ? 30f * 30f : 90f * 90f), on = here && (Night > 0.05f || (room && Indoors)); var l = _pool[i];
                _want[i] = room ? (Indoors ? Mathf.Max(1.6f, 3f * Night) : 3f * Night) : 11f * Night;
                if (on && (l.transform.position - near[i].transform.position).sqrMagnitude > 0.01f) { l.transform.position = near[i].transform.position; l.range = near[i].range; if (!l.enabled) l.intensity = 0f; }
                l.enabled = on;
            }
        }

        void Torch()
        {
            var p = G ? G.player : null; bool on = p && Night > 0.35f && (!Indoors || p.CurrentVehicle || p.OnBike);
            _torch.enabled = on; if (!on) return;
            var t = p.CurrentVehicle ? p.CurrentVehicle.transform : p.transform; bool fast = p.CurrentVehicle || p.OnBike;
            _torch.transform.position = t.position + Vector3.up * (fast ? 1.0f : 1.5f) + t.forward * (p.CurrentVehicle ? 3.2f : p.OnBike ? 0.8f : 0.3f);
            _torch.transform.rotation = Quaternion.LookRotation(t.forward + Vector3.down * (fast ? 0.12f : 0.28f));
            _torch.range = p.CurrentVehicle ? 55f : p.OnBike ? 34f : 20f; _torch.intensity = (p.CurrentVehicle ? 60f : p.OnBike ? 26f : 11f) * Mathf.InverseLerp(0.35f, 0.9f, Night);
        }

        // ---------- cząsteczki ----------
        ParticleSystem NewPs(string n, Material m)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false); go.SetActive(false); var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return ps;
        }

        ParticleSystem MakeRain()
        {
            if (!rainMat) return null; var ps = NewPs("Deszcz", rainMat);
            var m = ps.main; m.loop = true; m.startLifetime = 1.1f; m.startSpeed = 0f; m.startSize = 0.018f; m.maxParticles = 2600; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startColor = new Color(0.80f, 0.86f, 0.95f, 0.42f);
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = 1.6f; v.y = -17f; v.z = 0.6f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34f, 0.5f, 34f);
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.quality = ParticleSystemCollisionQuality.High; c.lifetimeLoss = 1f; c.bounce = 0f; c.radiusScale = 0.2f; c.collidesWith = ~(1 << 2);
            var e = ps.emission; e.rateOverTime = 0f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.028f; r.lengthScale = 1f;
            ps.gameObject.SetActive(true); ps.Play(); return ps;
        }

        ParticleSystem MakeFlies()
        {
            if (!fireflyMat) return null; var ps = NewPs("Świetliki", fireflyMat);
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f); m.startSpeed = 0.15f; m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f); m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startColor = new Color(0.8f, 1f, 0.35f, 1f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 1.4f, 26f);
            var n = ps.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.15f, 0.45f), new GradientAlphaKey(1, 0.65f), new GradientAlphaKey(0, 1) }); col.color = g;
            var e = ps.emission; e.rateOverTime = 0f; ps.gameObject.SetActive(true); ps.Play(); return ps;
        }

        void Particles()
        {
            var cam = Camera.main; if (!cam) return; var c = cam.transform.position;
            if (_rain) { _rain.transform.position = c + Vector3.up * 11f + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) * 7f; var e = _rain.emission; e.rateOverTime = 2200f * _rainNow; }
            if (_flies) { var p = G ? G.PlayerPosition : c; _flies.transform.position = p + Vector3.up * 1.1f; var e = _flies.emission; e.rateOverTime = Night > 0.8f && _rainNow < 0.1f && !Indoors ? 5f : 0f; }
        }
    }
}

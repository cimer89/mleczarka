using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using Mleczarka.Vehicles;
using Mleczarka.World;
using UnityEditor;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>Test w grze: rower i samochód w barierkę mostu i w drzewo, koła na skarpie, pływanie pieszo i z rowerem, samochód w rzece. Screenshots/kolizje_test.txt i kolizje_film/.</summary>
    [InitializeOnLoad]
    public static class KolizjeTest
    {
        const string Key = "mleczarka_kolizje", Dir = "Screenshots/kolizje_film/"; static StringBuilder _log; static int _i, _shot; static float _t; static bool _begun; static string _pend; static Camera _cam; static RenderTexture _rt; static double _boot;
        class Sc { public string name; public float len = 3; public System.Func<GameController, bool> begin; public System.Func<float, Vector3> input = t => Vector3.zero; public System.Action<GameController> frame; public System.Func<GameController, string> end; public Vector3 cam = new Vector3(4.6f, 1.6f, 0); public int shots = 8; public bool car; }
        static WheeledVehicle _car; static Vector3 _p0, _dir, _c; static float _m1, _m2, _m3, _m4, _r; static int _ri = -1; static bool _f1;

        static CareerHome Home => Object.FindFirstObjectByType<CareerHome>();
        static Vector3 Ground(Vector3 p) => Physics.RaycastAll(p + Vector3.up * 25f, Vector3.down, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore).Where(h => !(h.collider is CharacterController) && !h.collider.GetComponentInParent<WheeledVehicle>()).OrderBy(h => h.distance).Select(h => h.point).DefaultIfEmpty(p).First();
        static void PlaceP(GameController g, Vector3 p, Vector3 dir, bool bike)
        {
            var pl = g.player; if (pl.OnBike) { pl.SetBike(false); Home.bike.SetParent(null, true); } dir.y = 0; dir.Normalize(); var cc = pl.GetComponent<CharacterController>(); cc.enabled = false; pl.transform.SetPositionAndRotation(Ground(p) + Vector3.up * 0.05f, Quaternion.LookRotation(dir)); cc.enabled = true; pl.orbital.HorizontalAxis.Value = pl.transform.eulerAngles.y; _dir = dir; _p0 = pl.transform.position;
            if (bike) { var b = Home.bike; b.gameObject.SetActive(true); b.position = pl.transform.position; b.rotation = Quaternion.LookRotation(dir); var f = FarmerController.BikeFront(b, out _, out _); b.rotation = Quaternion.FromToRotation(f, dir) * b.rotation; b.position = pl.transform.position; Home.ToggleBike(); }
        }
        static void PlaceCar(string name, Vector3 p, Vector3 dir) { dir.y = 0; _car = Object.FindObjectsByType<WheeledVehicle>(FindObjectsSortMode.None).First(v => v.name.StartsWith(name)); _car.PlaceAt(Ground(p) + Vector3.up * 0.5f, Quaternion.LookRotation(dir)); _car.HasDriver = true; _dir = dir.normalized; }
        static Transform Bridge() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Most").OrderBy(t => t.position.x).First();
        static bool Tree(float run, string kind)
        {
            foreach (var t in Terrain.activeTerrains) foreach (var ti in t.terrainData.treeInstances)
            {
                var pf = t.terrainData.treePrototypes[ti.prototypeIndex].prefab; if (!pf.name.StartsWith(kind)) continue; var cc = pf.GetComponent<CapsuleCollider>(); var p = Vector3.Scale(ti.position, t.terrainData.size) + t.transform.position; if (Mathf.Abs(p.x) > 2300 || Mathf.Abs(p.z) > 2300) continue;
                p += Quaternion.Euler(0, ti.rotation * Mathf.Rad2Deg, 0) * Vector3.zero;
                for (int a = 0; a < 360; a += 30) { var d = Quaternion.Euler(0, a, 0) * Vector3.forward; var s = Ground(p - d * run); if (Mathf.Abs(s.y - p.y) > 1f || River.Near(s, 30)) continue; if (Physics.CapsuleCast(s + Vector3.up * 1.7f, s + Vector3.up * 2.2f, 1.2f, d, out _, run - cc.radius * ti.widthScale - 1.8f, ~(1 << 2), QueryTriggerInteraction.Ignore) || Physics.CheckSphere(s + Vector3.up * 2.2f, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; _c = p; _r = cc.radius * ti.widthScale; _p0 = s; _dir = d; return true; }
            }
            return false;
        }
        static bool Bank(float back, out Vector3 start, out Vector3 across)
        {
            var r = River.Instance; start = across = Vector3.zero; for (int i = 200; i < r.left.Length - 50; i += 23)
            {
                var d = r.right[i] - r.left[i]; d.y = 0; d.Normalize(); var s = r.left[i] - d * back; if (River.BottomDepth((r.left[i] + r.right[i]) / 2, r.left[i].y) < 1.4f || Mathf.Abs(s.x) > 2300 || Mathf.Abs(s.z) > 2300) continue; var g = Ground(s); if (Physics.CapsuleCast(g + Vector3.up * 2.4f, g + Vector3.up * 3f, 1.6f, d, 24 + back * 2, ~(1 << 2), QueryTriggerInteraction.Ignore) || Physics.CheckSphere(g + Vector3.up * 2.6f, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; _ri = i; start = g; across = d; return true;
            }
            return false;
        }
        static Vector3 Front(GameController g) => g.player.transform.position + g.player.transform.forward * 0.86f;
        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        static readonly List<Sc> S = new List<Sc>
        {
            new Sc { name = "a_barierka_rower", len = 3.5f, begin = g => { var b = Bridge(); _c = b.position; PlaceP(g, b.TransformPoint(new Vector3(0, 0, -9)), b.rotation * Quaternion.Euler(0, 40, 0) * Vector3.forward, true); _m1 = 0; _r = b.GetComponentsInChildren<BoxCollider>().Where(x => x.name.StartsWith("Kolizja barierki")).Max(x => x.center.x - x.size.x / 2); return true; }, input = t => new Vector3(0, 1, 0), frame = g => _m1 = Mathf.Max(_m1, Bridge().InverseTransformPoint(Front(g)).x), end = g => $"przednie koło najdalej {_m1:0.00} m od osi mostu, barierka od {_r:0.00} m → {(_m1 < _r + 0.06f ? "OK" : "BŁĄD")}", cam = new Vector3(-3.5f, 2.2f, -3.5f) },
            new Sc { name = "b_barierka_auto", len = 5f, car = true, begin = g => { var b = Bridge(); PlaceCar("Dostawczak", b.TransformPoint(new Vector3(-0.8f, 0, -11)), b.rotation * Quaternion.Euler(0, 22, 0) * Vector3.forward); _m1 = 0; _m2 = 99; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { var l = Bridge().InverseTransformPoint(_car.transform.position); if (Mathf.Abs(l.z) < 13.5f) { _m1 = Mathf.Max(_m1, Mathf.Abs(l.x)); _m2 = Mathf.Min(_m2, l.y); } }, end = g => $"środek auta najdalej {_m1:0.00} m od osi, najniżej {_m2:0.00} m względem jezdni → {(_m1 < _r - 0.7f && _m2 > -0.6f ? "OK" : "BŁĄD")}", cam = new Vector3(-6, 4, -8) },
            new Sc { name = "c_drzewo_rower", len = 3f, begin = g => { if (!Tree(9, "TwistedTree")) return false; PlaceP(g, _p0, _dir, true); _m1 = 99; return true; }, input = t => new Vector3(0, 1, 0), frame = g => _m1 = Mathf.Min(_m1, Flat(Front(g) - _c) - _r), end = g => $"przód koła najbliżej {_m1 * 100:0} cm od pnia (promień {_r:0.00}) → {(_m1 > -0.06f ? "OK" : "BŁĄD")}" },
            new Sc { name = "d_sosna_rower", len = 3f, begin = g => { if (!Tree(9, "Pine")) return false; PlaceP(g, _p0, _dir, true); _m1 = 99; return true; }, input = t => new Vector3(0, 1, 0), frame = g => _m1 = Mathf.Min(_m1, Flat(Front(g) - _c) - _r), end = g => $"przód koła najbliżej {_m1 * 100:0} cm od pnia (promień {_r:0.00}) → {(_m1 > -0.06f ? "OK" : "BŁĄD")}" },
            new Sc { name = "e_drzewo_pieszo", len = 3f, begin = g => { if (!Tree(6, "CommonTree_2")) return false; PlaceP(g, _p0, _dir, false); _m1 = 99; return true; }, input = t => new Vector3(0, 1, 1), frame = g => _m1 = Mathf.Min(_m1, Flat(g.player.transform.position - _c) - _r - 0.3f), end = g => $"postać najbliżej {_m1 * 100:0} cm od pnia → {(_m1 > -0.08f ? "OK" : "BŁĄD")}" },
            new Sc { name = "f_drzewo_auto", len = 5f, car = true, begin = g => { if (!Tree(16, "CommonTree")) return false; PlaceCar("Dostawczak", _p0, _dir); _m1 = 99; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { foreach (var w in _car.wheels) { w.collider.GetWorldPose(out var p, out _); _m1 = Mathf.Min(_m1, Flat(p - _c) - _r); } }, end = g => $"środek koła najbliżej {_m1 * 100:0} cm od pnia → {(_m1 > 0.3f ? "OK" : "BŁĄD")}", cam = new Vector3(7, 3, 0) },
            new Sc { name = "g_skarpa_rower", len = 5f, begin = g => { if (!Bank(30, out var s, out var d)) return false; PlaceP(g, s, d, true); _m1 = _m2 = 0; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (_t < 0.3f) return; var w = g.player.WheelGap; _m1 = Mathf.Min(_m1, Mathf.Min(w.x, w.y)); _m2 = Mathf.Max(_m2, Mathf.Max(w.x, w.y)); }, end = g => $"koła względem ziemi: najgłębiej {_m1 * 100:0} cm, najwyżej {_m2 * 100:0} cm → {(_m1 > -0.05f ? "OK" : "BŁĄD")}" },
            new Sc { name = "h_brod_pieszo", len = 5f, begin = g => { if (!Bank(3, out var s, out var d)) return false; PlaceP(g, s, d, false); _m1 = _m2 = 0; _f1 = false; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { _m1 = Mathf.Max(_m1, g.player.WaterDepth); if (g.player.Swimming) _f1 = true; }, end = g => $"głębokość do {_m1:0.00} m, pływa: {_f1}, prędkość {g.player.CurrentSpeed:0.0} → {(_f1 ? "OK" : "BŁĄD")}", cam = new Vector3(4.2f, 1.8f, 1.2f) },
            new Sc { name = "i_plynie", len = 4f, begin = g => { _m1 = _m2 = 0; _m3 = 99; _m4 = -99; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (!g.player.Swimming || _t < 1) return; var a = g.player.GetComponentInChildren<Animator>(); float h = a.GetBoneTransform(HumanBodyBones.Head).position.y - g.player.WaterLevel, b = a.GetBoneTransform(HumanBodyBones.Hips).position.y - g.player.WaterLevel; _m3 = Mathf.Min(_m3, b); _m4 = Mathf.Max(_m4, h); }, end = g => $"biodra {_m3 * 100:0} cm, głowa do {_m4 * 100:0} cm względem lustra, klip {Clip(g)}", cam = new Vector3(4f, 1.3f, 0.5f) },
            new Sc { name = "j_stoi_w_wodzie", len = 4f, begin = g => { PlaceMid(g, false); return true; }, frame = g => { if (_t < 2) return; var a = g.player.GetComponentInChildren<Animator>(); _m4 = a.GetBoneTransform(HumanBodyBones.Head).position.y - g.player.WaterLevel; }, end = g => $"głowa {_m4 * 100:0} cm nad lustrem, zniosło {Flat(g.player.transform.position - _p0):0.0} m w 4 s, klip {Clip(g)} → {(g.player.Swimming && _m4 > -0.02f ? "OK" : "BŁĄD")}", cam = new Vector3(2.5f, 1.2f, 2.8f) },
            new Sc { name = "k_wychodzi", len = 14f, begin = g => { PlaceMid(g, false); _f1 = false; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (_t > 2 && !g.player.Swimming && g.player.WaterDepth <= 0) _f1 = true; }, end = g => $"wyszedł na brzeg: {_f1} → {(_f1 ? "OK" : "BŁĄD")}", cam = new Vector3(4.6f, 1.8f, 0) },
            new Sc { name = "l_rower_w_rzece", len = 7f, begin = g => { if (!Bank(5, out var s, out var d)) return false; PlaceP(g, s, d, true); _f1 = false; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (g.player.BikeWater) _f1 = true; }, end = g => $"prowadzi rower: {_f1}, pływa {g.player.Swimming}, {g.player.GetComponentInChildren<BikeRiderIK>().ikStatus} → {(_f1 ? "OK" : "BŁĄD")}", cam = new Vector3(4.6f, 1.8f, 1.2f) },
            new Sc { name = "m_holuje_rower", len = 5f, begin = g => { return true; }, input = t => new Vector3(0, 1, 0), end = g => $"pływa {g.player.Swimming}, rower przy boku {g.player.BikeWater}, {g.player.GetComponentInChildren<BikeRiderIK>().ikStatus}, klip {Clip(g)}", cam = new Vector3(3.2f, 1.7f, 2.6f) },
            new Sc { name = "n_rower_wyjscie", len = 16f, begin = g => { _f1 = false; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (_t > 1 && g.player.OnBike && !g.player.BikeWater && g.player.WaterDepth <= 0.05f) _f1 = true; }, end = g => $"znów jedzie na rowerze: {_f1} → {(_f1 ? "OK" : "BŁĄD")}", cam = new Vector3(4.6f, 1.8f, 0) },
            new Sc { name = "o_auto_w_rzece", len = 14f, car = true, begin = g => { if (!Bank(16, out var s, out var d)) return false; PlaceCar("Dostawczak", s, d); _f1 = false; _p0 = _car.transform.position; _m1 = 0; return true; }, input = t => new Vector3(0, 1, 0), frame = g => { if (_car.Flooded) _f1 = true; else if (_f1 && _m1 == 0) { _m1 = _t; _car.HasDriver = false; } }, end = g => $"silnik zalany: {_f1}, wyciągnięte po {_m1:0.0} s, {(River.Near(_car.transform.position, 3) ? "nadal w wodzie" : "na suchym")} → {(_f1 && _m1 > 0 ? "OK" : "BŁĄD")}", cam = new Vector3(8, 4, -2) },
        };
        static void PlaceMid(GameController g, bool bike) { var r = River.Instance; var d = r.right[_ri] - r.left[_ri]; PlaceP(g, (r.left[_ri] + r.right[_ri]) / 2, d, bike); }
        static string Clip(GameController g) { var c = g.player.GetComponentInChildren<Animator>().GetCurrentAnimatorClipInfo(0); return string.Join("+", c.OrderByDescending(x => x.weight).Select(x => $"{x.clip.name} {x.weight:0.0}")); }

        static KolizjeTest()
        {
            EditorApplication.playModeStateChanged += s => { if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return; SessionState.SetBool(Key, false); _i = 0; _begun = false; _boot = 0; _cam = null; _log = new StringBuilder(); if (Directory.Exists(Dir)) Directory.Delete(Dir, true); Directory.CreateDirectory(Dir); Application.runInBackground = true; EditorApplication.update += Boot; };
        }
        [MenuItem("Mleczarka/Testy/Kolizje i woda (Play)")]
        public static void Run() { if (Application.isPlaying) return; PlayerPrefs.SetInt("mleczarka_test_mode", (int)GameMode.Kariera); PlayerPrefs.Save(); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
        static void Boot()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Boot; return; } var g = GameController.Instance; if (!g || !g.player) return; if (_boot == 0) _boot = EditorApplication.timeSinceStartup + 3; if (EditorApplication.timeSinceStartup < _boot) return; EditorApplication.update -= Boot;
            var m = Object.FindFirstObjectByType<Mleczarka.UI.StartMenuUI>(); if (m) m.CloseMenu(); var dc = DayCycle.Instance; if (dc) dc.forceHour = 11f; Time.captureDeltaTime = 1f / 60f; var h = g.gameObject.AddComponent<AnimFilm.Hook>(); h.tick = () => { try { Tick(g); } catch (System.Exception e) { _log.AppendLine("WYJĄTEK " + e); Finish(); } };
        }
        static void Finish() { File.WriteAllText("Screenshots/kolizje_test.txt", _log.ToString()); Time.captureDeltaTime = 0; EditorApplication.isPlaying = false; _i = 999; }

        static void Tick(GameController g)
        {
            if (!_cam) { _cam = new GameObject("Film").AddComponent<Camera>(); _cam.CopyFrom(Camera.main); _cam.enabled = false; _cam.fieldOfView = 45; _rt = new RenderTexture(480, 360, 24); _cam.targetTexture = _rt; var ty = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime"); var d = _cam.gameObject.GetComponent(ty) ?? _cam.gameObject.AddComponent(ty); ty.GetProperty("renderPostProcessing").SetValue(d, true); }
            if (_pend != null) { var o = RenderTexture.active; RenderTexture.active = _rt; var x = new Texture2D(480, 360, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, 480, 360), 0, 0); x.Apply(); File.WriteAllBytes(_pend, x.EncodeToJPG(85)); _pend = null; _cam.enabled = false; RenderTexture.active = o; Object.Destroy(x); }
            if (_i >= S.Count) { if (_i < 999) Finish(); return; } var s = S[_i];
            if (!_begun) { _t = 0; _shot = 0; _begun = true; g.player.autoWalk = () => s.car ? Vector3.zero : s.input(_t); if (!s.begin(g)) { _log.AppendLine($"{s.name}: BŁĄD — nie znaleziono miejsca"); _i++; _begun = false; } return; }
            _t += Time.deltaTime; if (s.car && _car) { var v = s.input(_t); _car.SetInput(v.y, v.x, false); } s.frame?.Invoke(g);
            float k = _t / s.len; if (_shot < s.shots && k >= (_shot + 0.5f) / s.shots) { var t = s.car ? _car.transform : g.player.transform; var mid = t.position + Vector3.up * (s.car ? 1.2f : 0.9f); if (!s.car && g.player.Swimming) mid.y = g.player.WaterLevel; _cam.transform.position = mid + Quaternion.LookRotation(_dir) * s.cam; _cam.transform.LookAt(mid); _cam.enabled = true; _pend = $"{Dir}{s.name}_{_shot}.jpg"; _shot++; }
            if (k >= 1) { _log.AppendLine($"{s.name,-18} {s.end(g)}"); if (s.car && _car) _car.HasDriver = false; _i++; _begun = false; }
        }
    }
}

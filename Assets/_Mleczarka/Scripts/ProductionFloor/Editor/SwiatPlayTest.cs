using System.IO;
using System.Linq;
using System.Text;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using Mleczarka.World;
using UnityEditor;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Test żywego świata w grze (kariera, bez zapisu): start w domu, drzwi, pory dnia, pogoda, mieszkańcy, prośba, odkrycia, wieża, sen, pies.
    /// Zdjęcia robi osobna kamera do tekstury (działa też w trybie wsadowym). Wyniki: Screenshots/swiat_test.txt i Screenshots/swiat/.
    /// </summary>
    [InitializeOnLoad]
    public static class SwiatPlayTest
    {
        const string Key = "mleczarka_swiat_test", Dir = "Screenshots/swiat/";
        static double _next; static int _step; static StringBuilder _log; static bool _quit; static float _walk; static Vector3 _walkTo;

        static SwiatPlayTest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false); _quit = SessionState.GetBool(Key + "_quit", false); _step = 0; _log = new StringBuilder(); _next = EditorApplication.timeSinceStartup + 2; Directory.CreateDirectory(Dir); Application.runInBackground = true;
                Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) _log?.AppendLine("KONSOLA: " + m + " | " + (st ?? "").Split('\n').FirstOrDefault()); };
                EditorApplication.update += Tick;
            };
        }

        [MenuItem("Mleczarka/Kariera/13. Test żywego świata (Play)")]
        public static void Run() { if (Application.isPlaying) return; PlayerPrefs.SetInt("mleczarka_test_mode", (int)GameMode.Kariera); PlayerPrefs.Save(); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
        public static void BatchRun() { UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity"); SessionState.SetBool(Key + "_quit", true); Run(); }

        static void Tick()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Tick; if (_quit) EditorApplication.Exit(0); return; }
            var g = GameController.Instance; if (!g || !g.player) return;
            if (_walk > 0) WalkStep(g);
            if (EditorApplication.timeSinceStartup < _next) return;
            try { Step(g); }
            catch (System.Exception e) { _log.AppendLine($"WYJĄTEK krok {_step}: {e}"); }
            if (_step >= 60) { File.WriteAllText("Screenshots/swiat_test.txt", _log.ToString()); EditorApplication.isPlaying = false; }
        }

        static void WalkStep(GameController g)
        {
            _walk -= Time.deltaTime; var cc = g.player.GetComponent<CharacterController>(); var to = _walkTo - g.player.transform.position; to.y = 0; if (to.magnitude < 0.25f) { _walk = 0; return; }
            g.player.transform.rotation = Quaternion.LookRotation(to); cc.Move((to.normalized * 3f + Vector3.down * 4f) * Time.deltaTime);
        }

        static void Go(GameController g, Vector3 p, Quaternion r) { var cc = g.player.GetComponent<CharacterController>(); cc.enabled = false; g.player.transform.SetPositionAndRotation(p, r); cc.enabled = true; Physics.SyncTransforms(); }

        public static void Shot(string name, Vector3 pos, Vector3 look, float fov = 55)
        {
            var m = Camera.main; var c = new GameObject("Zdjęcie").AddComponent<Camera>(); c.CopyFrom(m); c.transform.position = pos; c.transform.LookAt(look); c.fieldOfView = fov; c.nearClipPlane = 0.08f;
            var ty = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime"); if (ty != null) { var d = c.gameObject.GetComponent(ty) ?? c.gameObject.AddComponent(ty); ty.GetProperty("renderPostProcessing").SetValue(d, true); }
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); c.targetTexture = rt; c.Render(); c.Render(); var prev = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
            File.WriteAllBytes(Dir + name + ".jpg", t.EncodeToJPG(88)); RenderTexture.active = prev; c.targetTexture = null; Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
        }
        static string AnimState(GameController g) { var a = g.player.GetComponentInChildren<Animator>(); var ci = a.GetCurrentAnimatorClipInfo(0); return ci.Length > 0 ? ci.OrderByDescending(x => x.weight).First().clip.name : "-"; }

        static void Step(GameController g)
        {
            var S = g.Sim.S; var p = S.players[0]; var c = p.career; var d = DayCycle.Instance; var home = Object.FindFirstObjectByType<CareerHome>(); var pl = g.player.transform; double now = EditorApplication.timeSinceStartup;
            var bed = Object.FindFirstObjectByType<PlayerBed>(); var market = WorldPlace.All.First(w => w && w.kind == PlaceKind.Rynek).transform.position; var house = GameObject.Find("Dom gracza");
            Vector3 Eye(float back, float up) => pl.position - pl.forward * back + Vector3.up * up;
            switch (_step++)
            {
                case 0:
                    { var m = Object.FindFirstObjectByType<Mleczarka.UI.StartMenuUI>(); if (m) m.CloseMenu(); _log.AppendLine($"Start: {pl.position:F1}, pod dachem {Physics.Raycast(pl.position + Vector3.up, Vector3.up, 8)}, godzina {d.Hour:0.0}, cel „{LifeSim.Current(S)?.Title}”, prędkości: bieg {g.player.runSpeed}, rower {g.player.bikeSpeed}"); _next = now + 1; break; }
                case 1: Shot("01_dom_wnetrze_b", house.transform.position + Vector3.up * 2.2f + (bed.bedside.position - house.transform.position) * 0.6f, house.transform.position - (bed.bedside.position - house.transform.position) * 1.2f + Vector3.up * 1.1f, 75); Shot("01_dom_wnetrze", house.transform.position + (bed.bedside.position - house.transform.position) * -0.9f + Vector3.up * 2.35f, bed.bedside.position + Vector3.up * 0.7f, 70); _next = now + 0.2; break;
                case 2:
                    { var ext = house.GetComponentsInChildren<Transform>().First(t => t.name == "Dom_Wejscie").position; _walkTo = ext - (ext - bed.bedside.position).normalized * 0f; var doorIn = ext + (house.transform.position - ext).normalized * 0f; _walk = 0.01f; Go(g, new Vector3(ext.x, bed.bedside.position.y + 0.1f, ext.z) - bed.bedside.forward * 2.4f, bed.bedside.rotation); _walkTo = ext + bed.bedside.forward * 1.5f; _walk = 3f; _next = now + 3.2; break; }
                case 3: { var ext = house.GetComponentsInChildren<Transform>().First(t => t.name == "Dom_Wejscie").position; var off = pl.position - _walkTo; off.y = 0; if (off.magnitude > 0.6f) { var o = pl.position + Vector3.up; foreach (var h in Physics.CapsuleCastAll(pl.position + Vector3.up * .35f, pl.position + Vector3.up * 1.7f, .28f, bed.bedside.forward, 1.2f, ~0, QueryTriggerInteraction.Ignore)) _log.AppendLine($"   przeszkoda: {h.collider.name} w {h.distance:0.00} m, punkt {h.point:F2}, gracz {pl.position:F2}"); }
                    _log.AppendLine($"Wyjście przez drzwi: {(off.magnitude < 0.6f ? "OK" : "BŁĄD, brakuje " + off.magnitude.ToString("0.0") + " m")}"); _walkTo = ext - bed.bedside.forward * 2.4f; _walk = 3f; _next = now + 3.2; break; }
                case 4: { var off = pl.position - _walkTo; off.y = 0; _log.AppendLine($"Wejście do domu: {(off.magnitude < 0.6f ? "OK" : "BŁĄD, brakuje " + off.magnitude.ToString("0.0") + " m")}, podłoga {pl.position.y - bed.bedside.position.y:0.00} m"); _next = now + 0.1; break; }
                case 5: case 6: case 7: case 8: case 9: case 10:
                    {
                        // pory dnia: widok na dom i kuchnię
                        float[] hs = { 6.4f, 12f, 18.6f, 20.4f, 21.3f, 0.5f }; int i = _step - 6; if (i == 0) Go(g, home.transform.position + home.transform.forward * 7f, home.transform.rotation * Quaternion.Euler(0, 160, 0));
                        if (float.IsNaN(d.forceHour) || Mathf.Abs(d.forceHour - hs[i]) > 0.01f) { d.forceHour = hs[i]; _step--; _next = now + 1.6; break; }
                        var mid = (home.transform.position + house.transform.position) / 2; Shot($"02_pora_{i}_{hs[i]:00.0}".Replace(",", "."), mid + home.transform.forward * 17f + home.transform.right * 5f + Vector3.up * 5f, mid + Vector3.up * 1.8f, 55); _log.AppendLine($"Godzina {hs[i]:0.0}: noc {d.Night:0.00}, słońce {RenderSettings.sun.intensity:0.00}"); _next = now + 0.1; break;
                    }
                case 11: Go(g, market + Vector3.right * 9f, Quaternion.identity); d.forceHour = 0.5f; _next = now + 2.5; break;
                case 12: Shot("03_rynek_noc", market + new Vector3(24, 7, 24), market + Vector3.up * 1.5f, 60); d.forceHour = 11f; _next = now + 3; break;
                case 13: { var v = Villagers.Instance; _log.AppendLine($"Mieszkańcy: {v.Count}, widoczni przy rynku {v.Visible}"); Shot("04_rynek_dzien", market + new Vector3(20, 5, 20), market + Vector3.up * 1f, 60); _next = now + 0.1; break; }
                case 14: { var q = Villagers.Instance.NearestVisible(pl.position); if (q == null) { _log.AppendLine("BŁĄD: nikogo na rynku"); _next = now; break; } var dir = (pl.position - q.Value); dir.y = 0; Go(g, q.Value + dir.normalized * 1.8f + Vector3.up * 0.1f, Quaternion.LookRotation(-dir)); _next = now + 0.4; break; }
                case 15: { string h = g.ContextHint(); g.DoContextAction(); _log.AppendLine($"Rozmowa: „{h}” → „{Villagers.Instance.Says}”, poznani {S.life.met.Count}"); _next = now + 1.2; break; }
                case 16: { var q = Villagers.Instance.NearestVisible(pl.position).Value; var side = Vector3.Cross(Vector3.up, (q - pl.position).normalized); Shot("05_rozmowa", (q + pl.position) / 2 + side * 3.2f + Vector3.up * 1.7f, (q + pl.position) / 2 + Vector3.up * 1.1f, 50); _next = now + 0.1; break; }
                case 17: { c.unitsSold = 5; _next = now + 27; break; }
                case 18: { foreach (var (who, pos, f) in Villagers.Instance.Requests()) _log.AppendLine($"Prośba: {who}, {f.qty} × {GameData.P((Product)f.product).Name}, {f.reward} zł, {Vector3.Distance(pos, market):0} m od rynku"); if (S.life.favors.Count == 0) _log.AppendLine("BŁĄD: brak próśb"); _next = now + 0.1; break; }
                case 19: { d.forceHour = 13f; d.forceWeather = WeatherKind.Deszcz; Go(g, home.transform.position + home.transform.forward * 9f, home.transform.rotation); _next = now + 22; break; }
                case 20: { _log.AppendLine($"Deszcz: siła {d.Rain:0.00}, chmury {d.Overcast:0.00}, cząstki {Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(x => x.name == "Deszcz").Sum(x => x.particleCount)}"); var cam = Camera.main.transform; Shot("06_deszcz", cam.position, cam.position + cam.forward * 5f, 60); d.forceWeather = WeatherKind.Mgla; d.forceHour = 6.5f; _next = now + 24; break; }
                case 21: { var mid = (home.transform.position + house.transform.position) / 2; Shot("07_mgla", mid + home.transform.forward * 13f + Vector3.up * 3f, mid + Vector3.up * 1.8f, 55); d.forceWeather = null; d.forceHour = 12f; _next = now + 20; break; }
                case 22: case 23: case 24: case 25: case 26: case 27: case 28: case 29: case 30: case 31:
                    {
                        int i = _step - 23; var zs = WorldPlace.All.Where(w => w && w.kind == PlaceKind.Ciekawe).OrderBy(w => w.farmId).ToArray(); if (i >= zs.Length) { _next = now; break; } var z = zs[i]; string id = LifeData.Places[z.farmId].Id;
                        if (!S.life.found.Contains(id) || Vector3.Distance(pl.position, z.transform.position) > 40) { if (_try != i) { _try = i; double m0 = p.money; Go(g, Up(z.transform.position + new Vector3(5.5f, 0, -5.5f)), Quaternion.LookRotation(new Vector3(-1, 0, 1))); _step--; _next = now + 1.8; break; } }
                        float far = id == "wiatrak" ? 19 : id == "wieza" ? 18 : id == "dab" ? 21 : id == "konie" ? 22 : id == "most" ? 18 : id == "gniazdo" ? 13 : 8; float tall = id == "wiatrak" || id == "wieza" ? 6 : id == "dab" ? 6 : id == "gniazdo" ? 6 : 1.2f;
                        _log.AppendLine($"Miejsce {z.displayName}: odkryte {S.life.found.Contains(id)}, pieniądze {p.money:0.00}"); Shot("08_miejsce_" + id, Up(z.transform.position + new Vector3(.72f, 0, -.7f) * far) + Vector3.up * (id == "konie" ? 5 : 2.2f), z.transform.position + Vector3.up * tall, 58); _next = now + 0.1; break;
                    }
                case 32: // wejście po schodach wieży
                    { var w = GameObject.Find("Wieza_Widokowa"); if (!w) { _step = 38; break; } _tower = w.transform; Go(g, Up(Local(2.9f, 2.4f, 0)), Quaternion.identity); _walkTo = Local(-2.4f, 2.4f, 0); _walk = 6; _next = now + 4; break; }
                case 33: _walkTo = Local(-2.4f, -2.4f, 0); _walk = 6; _next = now + 4; break;
                case 34: _walkTo = Local(2.4f, -2.2f, 0); _walk = 6; _next = now + 4; break;
                case 35: _log.AppendLine($"  schody: gracz {pl.position - _tower.position:F2}"); if (_try != 500) { _try = 500; _walkTo = Local(2.35f, -1.0f, 0); _walk = 3; _next = now + 1.5; _step--; break; } _walkTo = Local(0, -0.8f, 0); _walk = 5; _next = now + 3; break;
                case 36: _log.AppendLine($"Wieża: gracz {pl.position.y - _tower.position.y:0.0} m nad ziemią (taras 7,5 m)"); Shot("09_widok_z_wiezy", pl.position + Vector3.up * 1.7f, market + Vector3.up * 2, 60); _next = now + 0.1; break;
                case 37: _next = now; break;
                case 38: // pies
                    { Go(g, Up(home.transform.position + home.transform.forward * 9f), home.transform.rotation); _next = now + 5; break; }
                case 39: { var dog = Object.FindFirstObjectByType<Dog>(); if (dog) { _log.AppendLine($"Pies: {Vector3.Distance(dog.transform.position, pl.position):0.0} m od gracza, podpowiedź „{g.ContextHint()}”"); var q = dog.transform.position; Shot("10_pies", q + dog.transform.right * 1.9f + dog.transform.forward * 1.3f + Vector3.up * 0.9f, q + Vector3.up * 0.3f, 45); } _next = now + 0.1; break; }
                case 40: { var ow = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).Where(x => x.name == "Owca").FirstOrDefault(); if (ow) { Go(g, Up(ow.areaCenter + Vector3.right * 1f), Quaternion.identity); } _next = now + 2; break; }
                case 41: { var ow = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).Where(x => x.name == "Owca").FirstOrDefault(); if (ow) { var rb = ow.GetComponentInChildren<Renderer>(); _log.AppendLine($"Owca: {ow.transform.position:F1}, obraz {rb.bounds.center:F1} {rb.bounds.size:F2}, widoczna {rb.isVisible}"); Shot("11_owce", ow.transform.position + ow.transform.right * 2.6f + ow.transform.forward * 1.6f + Vector3.up * 1.2f, ow.transform.position + Vector3.up * .45f, 50); } var sw = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Świnia"); if (sw) Shot("12_swinie", sw.transform.position + new Vector3(4, 2, -4), sw.transform.position + Vector3.up * .5f, 50); _next = now + 0.1; break; }
                case 42: // animacje czynności: czy klip faktycznie gra
                    { Go(g, Up(home.transform.position + home.transform.forward * 9f), home.transform.rotation); c.fridge = 10; _next = now + 1; break; }
                case 43: case 44: case 45: case 46: case 47:
                    { var k = (ActionAnim.Kind)(_step - 43); if (_try != 100 + _step) { _try = 100 + _step; ActionAnim.For(g.player).Play(k, 1.5f); _step--; _next = now + 0.7; break; } _log.AppendLine($"Czynność {k}: klip {AnimState(g)}"); Shot("13_czynnosc_" + k, pl.position + pl.forward * 2.6f + pl.right * 1.2f + Vector3.up * 1.5f, pl.position + Vector3.up * 0.9f, 45); _next = now + 1.2; break; }
                case 48: { Go(g, bed.bedside.position + Vector3.up * 0.05f, bed.bedside.rotation); d.forceHour = float.NaN; S.t = 14.6 * 60; _next = now + 1; break; }
                case 49: { _log.AppendLine($"Łóżko: „{g.ContextHint()}”, {g.Sim.Clock().text}"); g.DoContextAction(); _next = now + 9; break; }
                case 50: { _log.AppendLine($"Po śnie: dzień {g.Sim.Clock().day}, {g.Sim.Clock().text}, sen trwa {bed.Sleeping}, ruch odblokowany {!g.player.InputBlocked}, noce {S.life.nights}, mleko krowy {c.cowMilk:0}"); _next = now + 0.1; break; }
                default: _step = 60; break;
            }
        }
        static int _try = -1; static Transform _tower;
        static Vector3 Local(float x, float z, float y) { var r = _tower.GetComponentsInChildren<Renderer>().First(q => q.name == "Wieza_Model").bounds; return new Vector3(_tower.position.x, 0, _tower.position.z) + _tower.rotation * Quaternion.Inverse(Quaternion.identity) * Vector3.zero + new Vector3(x, 0, z) + Vector3.up * y; }
        static Vector3 Up(Vector3 p) { float best = -1e9f; foreach (var h in Physics.RaycastAll(new Vector3(p.x, 150, p.z), Vector3.down, 300, ~0, QueryTriggerInteraction.Ignore)) if (h.collider is TerrainCollider) best = h.point.y; return new Vector3(p.x, best + 0.15f, p.z); }
    }
}

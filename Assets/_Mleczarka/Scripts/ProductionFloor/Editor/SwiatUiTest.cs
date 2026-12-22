using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.World;
using UnityEditor;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>Zdjęcia interfejsu z gry (kariera, bez zapisu): cel, mapa, rozmowa, prośba, klienci, noc i płynność (kl./s). Wymaga okna edytora. Screenshots/ui/</summary>
    [InitializeOnLoad]
    public static class SwiatUiTest
    {
        const string Key = "mleczarka_ui_test", Dir = "Screenshots/ui/"; static double _next; static int _step, _frames; static double _t; static StringBuilder _log;
        static SwiatUiTest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false); _step = 0; _log = new StringBuilder(); _next = EditorApplication.timeSinceStartup + 3; Directory.CreateDirectory(Dir); Application.runInBackground = true; EditorApplication.update += Tick;
                Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) _log?.AppendLine("KONSOLA: " + m + " | " + (st ?? "").Split('\n').FirstOrDefault()); };
            };
        }
        [MenuItem("Mleczarka/Kariera/14. Zdjęcia interfejsu (Play)")]
        public static void Run() { if (Application.isPlaying) return; PlayerPrefs.SetInt("mleczarka_test_mode", (int)GameMode.Kariera); PlayerPrefs.Save(); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
        public static void WindowRun()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity"); SessionState.SetBool(Key + "_quit", true);
            var gv = System.Type.GetType("UnityEditor.GameView,UnityEditor"); if (gv != null) { var w = EditorWindow.GetWindow(gv); w.Show(); w.maximized = true; } Run();
        }
        static object Ui(string n) => Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(m => m.GetType().Name == n);
        static void Call(object o, string n, params object[] a) => o.GetType().GetMethod(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(o, a);
        static void Shot(string n) => ScreenCapture.CaptureScreenshot(Dir + n + ".png");
        static void Go(GameController g, Vector3 p, Vector3 look)
        {
            var cc = g.player.GetComponent<CharacterController>(); cc.enabled = false; look.y = p.y; var r = Quaternion.LookRotation(look - p); g.player.transform.SetPositionAndRotation(p + Vector3.up * .15f, r); cc.enabled = true; if (g.player.orbital) { g.player.orbital.HorizontalAxis.Value = r.eulerAngles.y; g.player.orbital.VerticalAxis.Value = 14; }
        }
        static void Tick()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Tick; if (SessionState.GetBool(Key + "_quit", false)) EditorApplication.Exit(0); return; }
            var g = GameController.Instance; if (!g || !g.player) return; double now = EditorApplication.timeSinceStartup; if (now < _next) return;
            try { Step(g, now); } catch (System.Exception e) { _log.AppendLine($"WYJĄTEK krok {_step}: {e}"); }
            if (_step > 30) { File.WriteAllText("Screenshots/ui_test.txt", _log.ToString()); EditorApplication.isPlaying = false; }
        }
        static void Step(GameController g, double now)
        {
            var S = g.Sim.S; var p = S.players[0]; var d = DayCycle.Instance; var market = WorldPlace.All.First(w => w && w.kind == PlaceKind.Rynek).transform.position; var home = Object.FindFirstObjectByType<CareerHome>();
            switch (_step++)
            {
                case 0: Shot("00_menu"); _next = now + 1; break;
                case 1: { var m = Object.FindFirstObjectByType<Mleczarka.UI.StartMenuUI>(); if (m) m.CloseMenu(); _next = now + 2.5; break; }
                case 2: Shot("01_start_w_domu"); _next = now + 1; break;
                case 3: { var c = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).First(x => x.own && string.IsNullOrEmpty(x.needsOwned)); Go(g, c.transform.position + c.transform.right * 2.0f, c.transform.position); d.forceHour = 7.5f; _next = now + 2; break; }
                case 4: Shot("02_krowa"); _next = now + 1; break;
                case 5: Call(Ui("MapUI"), "SetBig", true); _next = now + 1; break;
                case 6: Shot("03_mapa"); _next = now + 1; break;
                case 7: Call(Ui("MapUI"), "SetBig", false); p.career.unitsSold = 2; p.career.basket[(int)Product.Twarog] = 4; p.career.basket[(int)Product.Smietana] = 2; Go(g, market + new Vector3(9, 0, 3), market); d.forceHour = 10; _next = now + 28; break;
                case 8: { var q = Villagers.Instance.NearestVisible(g.player.transform.position); if (q.HasValue) { var dir = g.player.transform.position - q.Value; dir.y = 0; Go(g, q.Value + dir.normalized * 1.9f, q.Value); } _next = now + 1; break; }
                case 9: g.DoContextAction(); _next = now + 1.2; break;
                case 10: Shot("04_rozmowa"); _next = now + 1; break;
                case 11: { var hs = Object.FindFirstObjectByType<HandSales>(); var sp = hs.marketSpots[0].position; home.bike.position = sp + new Vector3(2.5f, 0, -2.5f); Go(g, sp - hs.marketSpots[0].forward * -2.2f, sp); _next = now + 2; break; }
                case 12: Shot("05_klient"); _next = now + 1; break;
                case 13: _frames = Time.frameCount; _t = now; _next = now + 5; break;
                case 14: _log.AppendLine($"Płynność na rynku w dzień: {(Time.frameCount - _frames) / (now - _t):0} kl./s ({Screen.width}×{Screen.height})"); d.forceHour = 22.5f; d.forceWeather = WeatherKind.Deszcz; _next = now + 26; break;
                case 15: Shot("06_noc_deszcz"); _frames = Time.frameCount; _t = now; _next = now + 5; break;
                case 16: _log.AppendLine($"Płynność na rynku nocą w deszczu: {(Time.frameCount - _frames) / (now - _t):0} kl./s"); d.forceWeather = null; d.forceHour = 19.2f; Go(g, home.transform.position + home.transform.forward * 12f, home.transform.position); _next = now + 18; break;
                case 17: Shot("07_wieczor_dom"); _next = now + 1; break;
                case 18: home.ToggleShop(true); _next = now + 1; break;
                case 19: Shot("08_rozwoj"); _next = now + 1; break;
                default: _step = 31; break;
            }
        }
    }
}

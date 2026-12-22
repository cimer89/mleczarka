using System.Collections;
using System.IO;
using System.Linq;
using Mleczarka.Core;
using Mleczarka.World;
using UnityEngine;

namespace Mleczarka.Gameplay
{
    /// <summary>
    /// Kontrola gotowego wydania: „Mleczarka.exe -test-wydania folder” uruchamia świeżą karierę bez czytania i zapisywania zapisu gracza,
    /// robi zdjęcia (dzień, noc, deszcz, rynek), zapisuje liczbę klatek i błędy, po czym zamyka grę. Bez parametru nie robi nic.
    /// </summary>
    public class ReleaseCheck : MonoBehaviour
    {
        static string _dir; string _log = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-test-wydania"); if (i < 0 || i + 1 >= a.Length) return;
            _dir = a[i + 1]; Directory.CreateDirectory(_dir); GameController.PendingNewGame = GameMode.Kariera; GameController.SuspendAll = true;
            var go = new GameObject("Kontrola wydania"); DontDestroyOnLoad(go); go.AddComponent<ReleaseCheck>(); Application.runInBackground = true;
            // osobna kontrola starego zapisu gracza: tylko odczyt i migracja w pamięci
        }

        void OnEnable() => Application.logMessageReceived += Log; void OnDisable() => Application.logMessageReceived -= Log;
        void Log(string m, string st, LogType t) { if (t == LogType.Error || t == LogType.Exception) _log += "BŁĄD: " + m + " | " + (st ?? "").Split('\n').FirstOrDefault() + "\n"; }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, n + ".png")); yield return new WaitForSecondsRealtime(0.8f); }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4f); var g = GameController.Instance; if (!g) { File.WriteAllText(Path.Combine(_dir, "wynik.txt"), "BŁĄD: brak gry\n" + _log); Application.Quit(1); yield break; }
            yield return Shot("0_menu"); var menu = FindFirstObjectByType<Mleczarka.UI.StartMenuUI>(); if (menu) menu.CloseMenu(); yield return new WaitForSecondsRealtime(2f);
            var d = DayCycle.Instance; var home = WorldPlace.All.First(w => w && w.kind == PlaceKind.Dom).transform; var market = WorldPlace.All.First(w => w && w.kind == PlaceKind.Rynek).transform.position;
            void Go(Vector3 p, Vector3 look) { var pl = g.player; var cc = pl.GetComponent<CharacterController>(); cc.enabled = false; if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var h, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p = h.point; look.y = p.y; pl.transform.SetPositionAndRotation(p + Vector3.up * .1f, Quaternion.LookRotation(look - p)); cc.enabled = true; if (pl.orbital) { pl.orbital.HorizontalAxis.Value = pl.transform.eulerAngles.y; pl.orbital.VerticalAxis.Value = 14f; } }
            yield return Shot("1_dom"); Go(home.position + home.forward * 15f, home.position); d.forceHour = 10f; yield return new WaitForSecondsRealtime(3f); yield return Shot("2_dzien");
            d.forceHour = 22f; yield return new WaitForSecondsRealtime(3f); yield return Shot("3_noc"); d.forceHour = 13f; d.forceWeather = WeatherKind.Deszcz; Go(market + new Vector3(12, 0, 6), market); yield return new WaitForSecondsRealtime(26f); yield return Shot("4_deszcz_rynek");
            d.forceWeather = null; d.forceHour = 11f; yield return new WaitForSecondsRealtime(16f); int f = Time.frameCount; float t = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(5f); float fps = (Time.frameCount - f) / (Time.realtimeSinceStartup - t); yield return Shot("5_rynek");
            // zapis gracza: czy się wczytuje i przechodzi migrację (bez zapisywania czegokolwiek)
            string save = "brak zapisu gracza"; try { var s = Mleczarka.Save.SaveSystem.Load(g.saveSlot); if (s != null && s.game != null) { double m = s.game.players[0].money; Simulation.Migrate(s.game); save = $"zapis gracza wczytany: dzień {(int)((s.game.t / 60 + 6) / 24) + 1}, tryb {s.game.mode}, {Money.Zl(m)} zł, cele odhaczone {s.game.life.goals.Count}"; } } catch (System.Exception e) { save = "BŁĄD zapisu gracza: " + e.Message; }
            File.WriteAllText(Path.Combine(_dir, "wynik.txt"), $"{fps:0} kl./s przy {Screen.width}×{Screen.height}, mieszkańcy widoczni {Villagers.Instance.Visible}/{Villagers.Instance.Count}\n{save}\n{_log}"); Application.Quit(0);
        }
    }
}

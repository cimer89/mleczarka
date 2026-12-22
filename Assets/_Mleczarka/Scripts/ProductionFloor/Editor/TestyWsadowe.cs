using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Testy w grze uruchamiane w tle: Unity.exe -batchmode -projectPath … -executeMethod Mleczarka.ProductionFloor.EditorTools.TestyWsadowe.Run -testGry CowPlayTest
    /// Otwiera główną scenę, włącza wybrany test i zamyka edytor po jego zakończeniu (najpóźniej po 6 minutach).
    /// </summary>
    [InitializeOnLoad]
    public static class TestyWsadowe
    {
        const string Key = "mleczarka_testy_wsadowe"; static double _end; static bool _done;
        static TestyWsadowe()
        {
            if (!SessionState.GetBool(Key, false)) return;
            _end = EditorApplication.timeSinceStartup + 360; Application.runInBackground = true;
            string file = SessionState.GetString(Key + "_plik", ""); var start = System.DateTime.Parse(SessionState.GetString(Key + "_od", "2000-01-01"));
            EditorApplication.update += () => { if (_done) return; bool ready = System.IO.File.Exists(file) && System.IO.File.GetLastWriteTime(file) > start; if (ready || EditorApplication.timeSinceStartup > _end) { _done = true; SessionState.SetBool(Key, false); EditorApplication.Exit(ready ? 0 : 3); } };
        }

        public static void Run()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-testGry"); string name = a[i + 1], file = a[i + 2];
            EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity");
            SessionState.SetBool(Key, true); SessionState.SetString(Key + "_plik", file); SessionState.SetString(Key + "_od", System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            typeof(TestyWsadowe).Assembly.GetType("Mleczarka.ProductionFloor.EditorTools." + name).GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, null);
        }
    }
}

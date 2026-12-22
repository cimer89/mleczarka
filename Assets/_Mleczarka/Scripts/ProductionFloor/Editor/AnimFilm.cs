using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using UnityEditor;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Film z ruchu postaci: chód, bieg, sprint, skręt, noszenie, rower — klatki z bliska z boku i z przodu oraz pomiar ślizgania stóp
    /// (prędkość stopy względem ziemi, gdy stoi na ziemi; przy dobrej animacji blisko 0). Screenshots/film/ i film.txt
    /// </summary>
    [InitializeOnLoad]
    public static class AnimFilm
    {
        const string Key = "mleczarka_film", Dir = "Screenshots/film/"; static StringBuilder _log; static int _sc = -1, _shot; static float _t; static Camera _cam; static RenderTexture _rt; static bool _init;
        static Vector3 _l, _r; static float _slide, _contact, _dist, _minY; static Vector3 _last; static int _n;
        class Sc { public string name; public float warm, len; public System.Func<float, Vector3> input; public System.Action<GameController> setup; public float yaw = 90; public bool front; }
        static readonly List<Sc> S = new List<Sc>
        {
            new Sc { name = "a_stoi", warm = 2, len = 2.4f, input = t => Vector3.zero, yaw = 25 },
            new Sc { name = "b_chod", warm = 1.5f, len = 1.2f, input = t => new Vector3(0, 1, -1) },
            new Sc { name = "c_bieg", warm = 1.5f, len = 0.8f, input = t => new Vector3(0, 1, 0) },
            new Sc { name = "d_sprint", warm = 1.5f, len = 0.7f, input = t => new Vector3(0, 1, 1) },
            new Sc { name = "e_start_stop", warm = 0, len = 2.4f, input = t => new Vector3(0, t < 1.2f ? 1 : 0, 0), yaw = 60 },
            new Sc { name = "f_skret", warm = 1.2f, len = 1.2f, input = t => t < 1.2f + 0.3f ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0), yaw = 40 },
            new Sc { name = "g_niesie_towar", warm = 1.5f, len = 1.2f, input = t => new Vector3(0, 1, 0), yaw = 50, setup = g => { var c = g.Sim.S.players[0].career; c.hand = (int)Product.MlekoPast; c.handQty = 2; } },
            new Sc { name = "h_niesie_przod", warm = 1.5f, len = 1.2f, input = t => new Vector3(0, 1, -1), yaw = 15 },
            new Sc { name = "i_skrzynka", warm = 1.5f, len = 1.2f, input = t => new Vector3(0, 1, 0), yaw = 35, setup = g => { var p = g.Sim.S.players[0]; p.career.hand = -1; p.career.handQty = 0; p.carried[(int)Product.Uht] = 6; } },
            new Sc { name = "j_rower_bok", warm = 3f, len = 1.2f, input = t => new Vector3(0, 1, 0), setup = g => { var p = g.Sim.S.players[0]; System.Array.Clear(p.carried, 0, p.carried.Length); var h = Object.FindFirstObjectByType<CareerHome>(); h.bike.position = g.player.transform.position + g.player.transform.right; h.bike.rotation = g.player.transform.rotation; h.ToggleBike(); } },
            new Sc { name = "k_rower_przod", warm = 1f, len = 1.2f, input = t => new Vector3(0, 1, 0), yaw = 25 },
            new Sc { name = "l_rower_skret", warm = 1f, len = 1.5f, input = t => new Vector3(1, 1, 0), yaw = 150 },
            new Sc { name = "m_rower_postoj", warm = 3f, len = 1f, input = t => _t < 2.2f ? new Vector3(0, -0.5f, 0) : Vector3.zero, yaw = -50 },
            new Sc { name = "n_doi", warm = 1.5f, len = 1.2f, input = t => { ActionAnim.For(GameController.Instance.player).Hold(ActionAnim.Kind.Doi); return Vector3.zero; }, yaw = -60, setup = g => Object.FindFirstObjectByType<CareerHome>().ToggleBike() },
            new Sc { name = "o_stoi_skrzynka", warm = 1.5f, len = 1.2f, input = t => Vector3.zero, yaw = -15, setup = g => { ActionAnim.For(g.player).Stop(); g.Sim.S.players[0].carried[(int)Product.Uht] = 6; } },
            new Sc { name = "p_doi_krowe", warm = 2.5f, len = 1.4f, input = t => Vector3.zero, yaw = -100, setup = g => { System.Array.Clear(g.Sim.S.players[0].carried, 0, g.Sim.S.players[0].carried.Length); var c = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).First(x => x.own); var cc = g.player.GetComponent<CharacterController>(); cc.enabled = false; g.player.transform.position = c.transform.position + c.transform.right * 2f + Vector3.up * .3f; cc.enabled = true; Cow.testHeld = true; c.SendMessage("StartMilking"); } },
            new Sc { name = "r_doi_krowe_bok", warm = 0.1f, len = 1.4f, input = t => Vector3.zero, yaw = 150 },
        };

        static AnimFilm()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return; SessionState.SetBool(Key, false); _sc = -1; _init = false; _log = new StringBuilder(); if (Directory.Exists(Dir)) Directory.Delete(Dir, true); Directory.CreateDirectory(Dir); Application.runInBackground = true; EditorApplication.update += Boot;
            };
        }
        [MenuItem("Mleczarka/Kariera/15. Film z animacji i pomiar ślizgania (Play)")]
        public static void Run() { if (Application.isPlaying) return; PlayerPrefs.SetInt("mleczarka_test_mode", (int)GameMode.Kariera); PlayerPrefs.Save(); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }

        static double _boot;
        static void Boot()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Boot; return; }
            var g = GameController.Instance; if (!g || !g.player) return; if (_boot == 0) _boot = EditorApplication.timeSinceStartup + 3; if (EditorApplication.timeSinceStartup < _boot) return; EditorApplication.update -= Boot; _boot = 0;
            var m = Object.FindFirstObjectByType<Mleczarka.UI.StartMenuUI>(); if (m) m.CloseMenu(); var d = Mleczarka.World.DayCycle.Instance; if (d) d.forceHour = 11f;
            Time.captureDeltaTime = 1f / 60f;   // równe klatki niezależnie od szybkości renderowania
            var h = g.gameObject.AddComponent<Hook>(); h.tick = () => Tick(g);
        }
        [DefaultExecutionOrder(32000)] public class Hook : MonoBehaviour { public System.Action tick; void LateUpdate() => tick?.Invoke(); }

        static void Next(GameController g)
        {
            if (_sc >= 0) { var o = S[_sc]; _log.AppendLine($"{o.name,-16} prędkość {_dist / Mathf.Max(.01f, o.len):0.00} m/s, ślizganie stóp {(_contact > 0 ? (_slide / _contact).ToString("0.00") : "-")} m/s, najniżej stopa {_minY * 100:0} cm nad ziemią, klip {Clip(g)}{(g.player.OnBike ? ", " + g.player.GetComponentInChildren<BikeRiderIK>().ikStatus : "")}"); }
            _sc++; _t = 0; _shot = 0; _slide = _contact = _dist = 0; _minY = 9; if (_sc >= S.Count) { File.WriteAllText("Screenshots/film.txt", _log.ToString()); Time.captureDeltaTime = 0; EditorApplication.isPlaying = false; return; }
            var s = S[_sc]; if (_sc == 0 || _sc == 9) Place(g); s.setup?.Invoke(g); g.player.autoWalk = () => s.input(_t);
        }
        static void Place(GameController g)
        {
            // prosty odcinek drogi za rynkiem
            var road = Mleczarka.World.MapInfo.Instance.roads.First(r => r.name == "do powiatu"); var p = road.points[14]; var q = road.points[24]; var cc = g.player.GetComponent<CharacterController>(); cc.enabled = false; if (Physics.Raycast(p + Vector3.up * 20, Vector3.down, out var h, 60, ~(1 << 2), QueryTriggerInteraction.Ignore)) p = h.point; var dir = q - p; dir.y = 0; g.player.transform.SetPositionAndRotation(p + Vector3.up * .05f, Quaternion.LookRotation(dir)); cc.enabled = true;
            g.player.orbital.HorizontalAxis.Value = g.player.transform.eulerAngles.y;
        }
        static string Clip(GameController g) { var c = g.player.GetComponentInChildren<Animator>().GetCurrentAnimatorClipInfo(0); return string.Join("+", c.OrderByDescending(x => x.weight).Select(x => $"{x.clip.name} {x.weight:0.0}")); }

        static void Tick(GameController g)
        {
            if (!_init) { _init = true; foreach (var k in g.player.GetComponentsInChildren<SkinnedMeshRenderer>(true)) k.forceMatrixRecalculationPerRender = true; _cam = new GameObject("Film").AddComponent<Camera>(); _cam.CopyFrom(Camera.main); _cam.enabled = false; _cam.fieldOfView = 32; _rt = new RenderTexture(400, 480, 24); _cam.targetTexture = _rt; var ty = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime"); var d = _cam.gameObject.GetComponent(ty) ?? _cam.gameObject.AddComponent(ty); ty.GetProperty("renderPostProcessing").SetValue(d, true); Next(g); return; }
            Grab(); if (_sc >= S.Count) return; var s = S[_sc]; _t += Time.deltaTime; var a = g.player.GetComponentInChildren<Animator>(); var t = g.player.transform; float dt = Time.deltaTime;
            var l = Sole(a, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes); var r = Sole(a, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
            if (_t > s.warm)
            {
                if (!g.player.OnBike)
                {
                    float gy = t.position.y; if (Physics.Raycast(t.position + Vector3.up, Vector3.down, out var gh, 3, ~(1 << 2), QueryTriggerInteraction.Ignore)) gy = gh.point.y;
                    // stopa niżej położona i opadnięta = stopa podporowa
                    var low = l.y < r.y ? l : r; var prev = l.y < r.y ? _l : _r; _minY = Mathf.Min(_minY, low.y - gy); if (low.y - gy < 0.03f) { var v = (low - prev) / dt; v.y = 0; _slide += v.magnitude * dt; _contact += dt; }
                }
                var mv = t.position - _last; mv.y = 0; _dist += mv.magnitude;
                float k = (_t - s.warm) / s.len; if (_shot < 8 && k >= _shot / 8f) { Shot(g, s, _shot); _shot++; }
                if (k >= 1) { _l = l; _r = r; _last = t.position; Next(g); return; }
            }
            _l = l; _r = r; _last = t.position;
        }
        static Vector3 Sole(Animator a, HumanBodyBones f, HumanBodyBones toe) { var x = a.GetBoneTransform(f); var y = a.GetBoneTransform(toe); return y ? y.position : x.position; }

        static void Shot(GameController g, Sc s, int i)
        {
            var t = g.player.transform; var dir = Quaternion.Euler(0, s.yaw, 0) * t.forward; var mid = t.position + Vector3.up * 0.98f; _cam.transform.position = mid + dir * (g.player.OnBike ? 5.2f : 4.4f) + Vector3.up * 0.35f; _cam.transform.LookAt(mid); _cam.enabled = true; _pend = $"{Dir}{s.name}_{i}.jpg";
        }
        static string _pend;
        /// <summary>Klatka z poprzedniego obiegu: kamera rysuje normalnie, po wszystkich LateUpdate (Render() wprost nie widzi póz ustawianych po animacji).</summary>
        static void Grab()
        {
            if (_pend == null) return; var o = RenderTexture.active; RenderTexture.active = _rt; var x = new Texture2D(400, 480, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, 400, 480), 0, 0); x.Apply(); File.WriteAllBytes(_pend, x.EncodeToJPG(85)); _pend = null; _cam.enabled = false; RenderTexture.active = o; Object.Destroy(x);
        }
    }
}

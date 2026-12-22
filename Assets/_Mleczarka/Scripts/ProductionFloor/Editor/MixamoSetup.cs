using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Klipy ruchu z Mixamo (chód, trucht, bieg, sprint, stanie, noszenie skrzynki, dojenie). Pliki leżą lokalnie w Art/ThirdParty/Mixamo
    /// i nie trafiają do repozytorium (licencja Adobe: wolno używać w grze, nie wolno rozdawać surowych plików).
    /// Gdy ich nie ma, zostają klipy z biblioteki Quaternius (CC0).
    /// </summary>
    public static class MixamoSetup
    {
        public const string Dir = "Assets/_Mleczarka/Art/ThirdParty/Mixamo/";
        static readonly HashSet<string> Once = new HashSet<string> { "MX_Zrywa" };
        public static bool Present => File.Exists(Dir + "MX_Chod.fbx");

        public static AnimationClip Clip(string name) => AssetDatabase.LoadAllAssetsAtPath(Dir + name + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        public static void Import(StringBuilder log)
        {
            AssetDatabase.Refresh();
            var av = (ModelImporter)AssetImporter.GetAtPath(Dir + "MX_Awatar.fbx");
            if (av.animationType != ModelImporterAnimationType.Human || av.importAnimation) { av.animationType = ModelImporterAnimationType.Human; av.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; av.materialImportMode = ModelImporterMaterialImportMode.None; av.importAnimation = false; av.SaveAndReimport(); }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Dir + "MX_Awatar.fbx").OfType<Avatar>().First();
            log.AppendLine($"awatar: poprawny {avatar.isValid}, humanoid {avatar.isHuman}");
            foreach (var p in Directory.GetFiles(Dir, "MX_*.fbx").Select(x => x.Replace('\\', '/')).Where(x => !x.EndsWith("MX_Awatar.fbx")))
            {
                string n = Path.GetFileNameWithoutExtension(p); var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = true;
                if (mi.defaultClipAnimations.Length == 0) mi.SaveAndReimport();
                var cs = mi.defaultClipAnimations; var c = cs[0]; c.name = n; c.loopTime = !Once.Contains(n); c.loopPose = c.loopTime;
                c.lockRootRotation = true; c.keepOriginalOrientation = false; c.rotationOffset = 180f;   // w −Z, jak klipy i postacie Quaternius (model w grze jest obrócony o 180°)
                c.lockRootHeightY = true; c.keepOriginalPositionY = false; c.heightFromFeet = true; c.heightOffset = n == "MX_Bieg" ? -0.045f : n == "MX_Sprint" ? -0.02f : 0f;
                c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;
                mi.clipAnimations = new[] { c }; mi.SaveAndReimport();
                var k = Clip(n); log.AppendLine($"{n,-18} {k.length:0.00} s, naturalna prędkość {k.averageSpeed} ({k.averageSpeed.magnitude:0.00}), obrót {k.averageAngularSpeed:0.00}, pętla {k.isLooping}");
            }
        }

        // ---------- kontrolery ----------
        const string Q = "Assets/_Mleczarka/Art/ThirdParty/Quaternius/", Gen = "Assets/_Mleczarka/Art/Generated/Characters/";
        public static readonly string[] Controllers = { Gen + "Rolnik.controller", Gen + "Mieszkaniec.controller", "Assets/_Mleczarka/Art/FactoryInterior/Pracownik.controller" };
        /// <summary>Prędkość klipu na naszym szkielecie (m/s) przy normalnym tempie.</summary>
        const float WalkMs = 1.70f, RunMs = 5.6f, SprintMs = 5.5f;

        /// <summary>
        /// Stan „Ruch”: stanie, chód, bieg, sprint z tempem dobranym do prędkości, żeby stopy nie sunęły po ziemi. Chód ma kilka progów
        /// (ten sam klip, inne tempo), bo mieszanie z długim klipem stania zwalniałoby krok.
        /// </summary>
        public static void Locomotion(AnimatorController ctrl, StringBuilder log)
        {
            AnimationClip idle, walk, run, sprint; float wm = WalkMs, rm = RunMs, sm = SprintMs;
            if (Present) { idle = Clip("MX_Stoi"); walk = Clip("MX_Chod"); run = Clip("MX_Bieg"); sprint = Clip("MX_Sprint"); }
            else
            {
                var u = AssetDatabase.LoadAllAssetsAtPath(Q + "UniversalAnimationLibrary/UAL1_Standard.fbx").OfType<AnimationClip>().ToList(); AnimationClip C(string n) => u.FirstOrDefault(c => c.name == n);
                idle = C("Idle_Loop"); walk = C("Walk_Loop"); run = C("Jog_Fwd_Loop"); sprint = C("Sprint_Loop"); wm = 0.93f; rm = 6.28f; sm = 6.0f; log.AppendLine("Brak plików Mixamo — chód i bieg z biblioteki Quaternius.");
            }
            var st = ctrl.layers[0].stateMachine.states.Select(s => s.state).First(s => s.motion is BlendTree); var bt = (BlendTree)st.motion;
            ChildMotion M(AnimationClip c, float thr, float natural) => new ChildMotion { motion = c, threshold = thr, timeScale = natural > 0 ? thr / natural : 1f, directBlendParameter = "Speed" };
            bt.blendType = BlendTreeType.Simple1D; bt.useAutomaticThresholds = false; bt.blendParameter = "Speed";
            bt.children = new[] { M(idle, 0, 0), M(walk, 0.45f, wm), M(walk, 0.8f, wm), M(walk, 1.3f, wm), M(walk, 1.9f, wm), M(walk, 2.4f, wm), M(run, 4.4f, rm), M(sprint, 6.8f, sm) };
            st.iKOnFeet = true; EditorUtility.SetDirty(st); EditorUtility.SetDirty(bt); EditorUtility.SetDirty(ctrl);
            log.AppendLine($"{ctrl.name}: Ruch = " + string.Join(", ", bt.children.Select(c => $"{c.motion.name} {c.threshold:0.0} m/s ×{c.timeScale:0.00}")));
        }

        [MenuItem("Mleczarka/Kariera/16. Chód, bieg i noszenie (Mixamo)")]
        public static void Apply() { var log = new StringBuilder(); Apply(log); Directory.CreateDirectory("Screenshots"); File.WriteAllText("Screenshots/mixamo_ruch.txt", log.ToString()); }
        public static void Apply(StringBuilder log)
        {
            if (Present) Import(log);
            foreach (var p in Controllers)
            {
                var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(p); if (!c) { log.AppendLine("brak " + p); continue; }
                Locomotion(c, log); if (!Present) continue;
                var ls = c.layers; foreach (var l in ls) if (l.name == "Noszenie") l.stateMachine.defaultState.motion = Clip("MX_Skrzynka_Stoi"); c.layers = ls;
                foreach (var s in c.layers[0].stateMachine.states) if (s.state.name == "Czynność: doi") { s.state.motion = Clip("MX_Doi"); s.state.iKOnFeet = true; }
                EditorUtility.SetDirty(c);
            }
            AssetDatabase.SaveAssets();
        }
        /// <summary>Kontrolery i prędkości gracza w scenie (zapisuje scenę).</summary>
        public static void BatchApply()
        {
            Apply(); var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity");
            Speeds(Object.FindFirstObjectByType<Mleczarka.Player.FarmerController>()); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
        }
        public static void Speeds(Mleczarka.Player.FarmerController f) { f.walkSpeed = 1.9f; f.runSpeed = 4.4f; f.sprintSpeed = 6.8f; f.acceleration = 7f; f.turnSpeed = 600f; EditorUtility.SetDirty(f); }

        static float Phase(Vector3[,] P, int N) { int b = 0; for (int i = 0; i < N; i++) if (P[0, i].z - P[1, i].z > P[0, b].z - P[1, b].z) b = i; return b / (float)N; }

        public static void Probe()
        {
            var log = new StringBuilder(); Import(log);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity");
            var f = Object.FindFirstObjectByType<Mleczarka.Player.FarmerController>(); var a = f.GetComponentInChildren<Animator>(); var m = a.transform;
            log.AppendLine($"model {m.name} obrót {m.localEulerAngles}, poz {m.localPosition}, skala {m.lossyScale}, humanScale {a.humanScale}, rootMotion {a.applyRootMotion}, avatar {a.avatar.name}, wysokość CC {f.GetComponent<CharacterController>().height}");
            foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones))) { if (b == HumanBodyBones.LastBone) break; var t = a.GetBoneTransform(b); if (!t) continue; log.AppendLine($"{b,-24} {t.name,-16} {f.transform.InverseTransformPoint(t.position):F3} rot {(Quaternion.Inverse(f.transform.rotation) * t.rotation).eulerAngles:F0}"); }
            var clips = new[] { "UniversalAnimationLibrary/UAL1_Standard.fbx", "UniversalAnimationLibrary2/UAL2_Standard.fbx" }.SelectMany(p => AssetDatabase.LoadAllAssetsAtPath("Assets/_Mleczarka/Art/ThirdParty/Quaternius/" + p).OfType<AnimationClip>()).Where(c => !c.name.StartsWith("__preview")).ToList();
            var all = new[] { "Walk_Loop", "Walk_Formal_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Idle_Loop" }.Select(n => clips.FirstOrDefault(c => c.name == n)).Concat(Directory.GetFiles(Dir, "MX_*.fbx").Select(p => Clip(Path.GetFileNameWithoutExtension(p)))).Where(c => c).ToList();
            foreach (var c in all)
            {
                // próbkowanie klipu na naszej postaci: prędkość stopy podporowej względem postaci (= naturalna prędkość na tym szkielecie)
                var hips = a.GetBoneTransform(HumanBodyBones.Hips); var toes = new[] { a.GetBoneTransform(HumanBodyBones.LeftToes), a.GetBoneTransform(HumanBodyBones.RightToes) };
                int N = 60; float dt = c.length / N; var P = new Vector3[2, N + 1]; float hy = 0, fz = 0, hmin = 9, hmax = -9; var root0 = m.position;
                for (int i = 0; i <= N; i++) { c.SampleAnimation(a.gameObject, i * dt); for (int s = 0; s < 2; s++) P[s, i] = Quaternion.Inverse(f.transform.rotation) * (toes[s].position - m.position); var h = Quaternion.Inverse(f.transform.rotation) * (hips.position - m.position); hy += h.y; hmin = Mathf.Min(hmin, h.y); hmax = Mathf.Max(hmax, h.y); }
                fz = Vector3.Dot(Vector3.Cross(a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, Vector3.up), f.transform.forward);
                float v = 0, w = 0, low = 9; for (int i = 0; i < N; i++) for (int s = 0; s < 2; s++) low = Mathf.Min(low, P[s, i].y);
                for (int i = 0; i < N; i++) { int s = P[0, i].y < P[1, i].y ? 0 : 1; if (P[s, i].y < low + 0.025f) { v += (P[s, i + 1].z - P[s, i].z) / dt; w++; } }
                log.AppendLine($"{c.name,-20} {c.length:0.00} s, stopa podporowa z = {(w > 0 ? v / w : 0):0.00} m/s, biodra {hy / (N + 1):0.00} ({hmin:0.00}–{hmax:0.00}), palce najniżej {low:0.000}, przód {(fz > 0 ? "OK" : "TYŁ")}, root {m.position - root0}, lewa stopa najdalej z przodu w {Phase(P, N):0.00} cyklu");
            }
            Directory.CreateDirectory("Screenshots"); File.WriteAllText("Screenshots/mixamo.txt", log.ToString());
        }
    }
}

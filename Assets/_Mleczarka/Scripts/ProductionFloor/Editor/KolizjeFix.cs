using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mleczarka.Vehicles;
using Mleczarka.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Kolizje i woda (można uruchamiać wielokrotnie): ciągła kolizja barierek mostów, kolizja tablic i skrzyń, pnie drzew wg modelu i bez zwężenia przy ziemi,
    /// kule ochronne przy kołach pojazdów, przekroje rzeki, materiały rozbryzgów i kręgów, stan „Pływa” w animatorze. Raport: Screenshots/kolizje_poprawki.txt.
    /// </summary>
    public static class KolizjeFix
    {
        const string Scene = "Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity", Gen = "Assets/_Mleczarka/Art/Generated/", Trees = Gen + "Gmina/Drzewa/";
        static StringBuilder _log;

        [MenuItem("Mleczarka/Kariera/17. Kolizje i woda")]
        public static void Run()
        {
            if (Application.isPlaying) return; _log = new StringBuilder();
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != Scene) sc = EditorSceneManager.OpenScene(Scene);
            Directory.CreateDirectory("Backups"); File.Copy(Scene, "Backups/Przed_kolizjami_" + System.DateTime.Now.ToString("yyyy-MM-dd_HHmm") + ".unity", true);
            Bridges(); Props(); Trunks(); Wheels(); Rzeka(); SwimState(); AudioSetup.Run();
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Screenshots"); File.WriteAllText("Screenshots/kolizje_poprawki.txt", _log.ToString()); Debug.Log("[Mleczarka] Kolizje i woda: Screenshots/kolizje_poprawki.txt");
        }

        static void Bridges()
        {
            int n = 0; foreach (var b in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Most").ToArray())
            {
                foreach (var old in b.Cast<Transform>().Where(t => t.name.StartsWith("Kolizja barierki")).ToArray()) Object.DestroyImmediate(old.gameObject);
                var rails = b.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh && m.sharedMesh.name.StartsWith("Most_Balustrada")).ToList();
                foreach (var side in rails.GroupBy(r => b.InverseTransformPoint(r.GetComponent<Renderer>().bounds.center).x > 0))
                {
                    Bounds? q = null; foreach (var r in side) { var mb = r.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var c = b.InverseTransformPoint(r.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); if (q == null) q = new Bounds(c, Vector3.zero); else { var z = q.Value; z.Encapsulate(c); q = z; } } }
                    var bb = q.Value; var go = new GameObject("Kolizja barierki " + (side.Key ? "P" : "L")); go.transform.SetParent(b, false); var col = go.AddComponent<BoxCollider>();
                    col.center = new Vector3(bb.center.x, (bb.max.y - 0.3f) / 2f, bb.center.z); col.size = new Vector3(Mathf.Max(0.22f, bb.size.x), bb.max.y + 0.3f, bb.size.z); n++;
                    if (n <= 2) _log.AppendLine($"  barierka: {col.size:F2} w ({b.position:F0})");
                }
            }
            _log.AppendLine($"Barierki mostów z kolizją: {n}");
        }

        static void Props()
        {
            var by = new Dictionary<string, int>();
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>()) continue; string m = mf.sharedMesh.name; if (!(m.StartsWith("Tablica_") || m == "Prop_Crate")) continue;
                mf.gameObject.AddComponent<BoxCollider>(); string k = m.StartsWith("Tablica_") ? "tablice" : "skrzynie"; by.TryGetValue(k, out int c); by[k] = c + 1;
            }
            _log.AppendLine("Dodane kolizje: " + string.Join(", ", by.Select(x => $"{x.Key} {x.Value}")));
        }

        /// <summary>Promień pnia mierzony promieniami w siatkę kory z 24 stron na wysokości koła i pasa; kapsuła zaczyna się pod ziemią, żeby przy gruncie nie była węższa.</summary>
        static void Trunks()
        {
            Physics.SyncTransforms(); var far = new Vector3(0, 3000, 0);
            foreach (var path in Directory.GetFiles(Trees, "*.prefab").Select(p => p.Replace('\\', '/')))
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path); var mf = pf.GetComponent<MeshFilter>(); var mr = pf.GetComponent<MeshRenderer>(); if (!mf || !mr) continue; var src = mf.sharedMesh;
                var tri = new List<int>(); for (int s = 0; s < src.subMeshCount; s++) { var mat = mr.sharedMaterials[Mathf.Min(s, mr.sharedMaterials.Length - 1)]; if (mat && (mat.name.Contains("Bark") || mat.name.Contains("Trunk") || mat.name.Contains("Wood"))) tri.AddRange(src.GetTriangles(s)); }
                if (tri.Count == 0) { _log.AppendLine($"{pf.name}: brak kory — bez zmian"); continue; }
                var bark = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = src.vertices, triangles = tri.ToArray() }; var go = new GameObject("pień"); go.transform.position = far; var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = bark; Physics.SyncTransforms();
                // środek = średnia trafień z różnych stron (kilka kroków, bo pierwszy środek jest przybliżony)
                Vector3 c = Vector3.zero; var ds = new List<float>();
                for (int it = 0; it < 4; it++)
                {
                    ds.Clear(); var sum = Vector3.zero; int n = 0;
                    foreach (float y in new[] { 0.35f, 0.7f, 1.1f }) for (int a = 0; a < 24; a++)
                        { var d = Quaternion.Euler(0, a * 15, 0) * Vector3.forward; var o = far + c + Vector3.up * y; foreach (var h in Physics.RaycastAll(o + d * 4f, -d, 4f).Where(h => h.collider == mc).OrderBy(h => h.distance).Take(1)) { sum += h.point - far; ds.Add(Vector3.ProjectOnPlane(h.point - o, Vector3.up).magnitude); n++; } }
                    if (n < 12) break; break;   // teren Unity nie obraca kolizji drzew, więc kapsuła musi stać na osi drzewa
                }
                Object.DestroyImmediate(go); Object.DestroyImmediate(bark); if (ds.Count < 12) { _log.AppendLine($"{pf.name}: za mało trafień ({ds.Count})"); continue; }
                ds.Sort(); float r = Mathf.Clamp(ds[(int)(ds.Count * 0.75f)] + 0.03f, 0.2f, 2.5f), top = Mathf.Clamp(src.bounds.max.y * 0.6f, 3f, 8f);
                var col = pf.GetComponent<CapsuleCollider>(); if (!col) col = pf.AddComponent<CapsuleCollider>(); float old = col.radius;
                col.direction = 1; col.radius = r; col.height = top + r + 0.4f; col.center = new Vector3(c.x, (top - r - 0.4f) / 2f, c.z); EditorUtility.SetDirty(pf); PrefabUtility.SavePrefabAsset(pf);
                _log.AppendLine($"{pf.name}: pień {old:0.00} → {r:0.00} m (kora od {ds[0]:0.00} do {ds[ds.Count - 1]:0.00}), środek ({c.x:0.00}, {c.z:0.00})");
            }
            foreach (var t in Terrain.activeTerrains) { t.terrainData.RefreshPrototypes(); t.Flush(); var tc = t.GetComponent<TerrainCollider>(); tc.enabled = false; tc.enabled = true; }
        }

        static void Wheels()
        {
            string mp = Gen + "Settings/Slizgie_Kolo.physicMaterial"; var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(mp); if (!pm) { pm = new PhysicsMaterial("Slizgie_Kolo"); AssetDatabase.CreateAsset(pm, mp); }
            pm.dynamicFriction = pm.staticFriction = 0.05f; pm.frictionCombine = PhysicsMaterialCombine.Minimum; pm.bounciness = 0; EditorUtility.SetDirty(pm);
            foreach (var v in Object.FindObjectsByType<WheeledVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var o in v.transform.Cast<Transform>().Where(t => t.name.StartsWith("Kolizja koła")).ToArray()) Object.DestroyImmediate(o.gameObject);
                foreach (var w in v.wheels)
                {
                    var wc = w.collider; var p = v.transform.InverseTransformPoint(wc.transform.TransformPoint(wc.center)); float r = wc.radius * 0.88f;
                    var go = new GameObject("Kolizja koła"); go.transform.SetParent(v.transform, false); go.layer = v.gameObject.layer; go.transform.localPosition = new Vector3(p.x - Mathf.Sign(p.x) * r * 0.55f, p.y, p.z); var s = go.AddComponent<SphereCollider>(); s.radius = r; s.sharedMaterial = pm;
                }
                // nadwozie: śliskie (ociera się o barierkę zamiast stanąć) i wyżej nad ziemią (nie wbija się w skarpę); dół chronią osłony kół
                var box = v.GetComponent<BoxCollider>(); float top = box.center.y + box.size.y / 2, bot = 0.55f; box.center = new Vector3(box.center.x, (top + bot) / 2, box.center.z); box.size = new Vector3(box.size.x, top - bot, box.size.z); box.sharedMaterial = pm; EditorUtility.SetDirty(box);
                var rb = v.GetComponent<Rigidbody>(); rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; EditorUtility.SetDirty(rb); _log.AppendLine($"{v.name}: osłony kół {v.wheels.Length}");
            }
        }

        static Material Fx(string name, Texture2D tex, Color c)
        {
            string p = Gen + "Settings/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit"); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh;
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3050; m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", tex); EditorUtility.SetDirty(m); return m;
        }

        static Texture2D Ring()
        {
            string p = Gen + "Settings/Krag_Wody.png"; if (!File.Exists(p))
            {
                const int N = 128; var x = new Texture2D(N, N, TextureFormat.RGBA32, false); for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float d = Vector2.Distance(new Vector2(i, j), Vector2.one * (N - 1) / 2f) / (N / 2f); float a = Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.045f, 2)) + 0.5f * Mathf.Exp(-Mathf.Pow((d - 0.62f) / 0.04f, 2)); x.SetPixel(i, j, new Color(1, 1, 1, Mathf.Clamp01(a))); }
                File.WriteAllBytes(p, x.EncodeToPNG()); AssetDatabase.ImportAsset(p); var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static void Rzeka()
        {
            var g = GameObject.Find("Rzeka Olszówka"); var riv = g.GetComponent<River>(); if (!riv) riv = g.AddComponent<River>(); var L = new List<Vector3>(); var R = new List<Vector3>(); var st = new List<int>();
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>().Where(m => m.name.StartsWith("odcinek ")).OrderBy(m => int.Parse(m.name.Substring(8)))) { st.Add(L.Count); var v = mf.sharedMesh.vertices; for (int i = 0; i + 1 < v.Length; i += 2) { L.Add(mf.transform.TransformPoint(v[i])); R.Add(mf.transform.TransformPoint(v[i + 1])); } }
            st.Add(L.Count); riv.left = L.ToArray(); riv.right = R.ToArray(); riv.starts = st.ToArray(); riv.dropMat = Fx("Rozbryzg", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "Settings/Czasteczka.png"), new Color(0.86f, 0.94f, 0.97f, 0.9f)); riv.ringMat = Fx("Krag_Wody", Ring(), new Color(0.9f, 0.96f, 1f, 0.55f)); EditorUtility.SetDirty(riv);
            float a = L[0].y, z = L[L.Count - 1].y; _log.AppendLine($"Rzeka: {L.Count} przekrojów w {st.Count - 1} odcinkach, lustro od {a:0.0} do {z:0.0} m");
        }

        static void SwimState()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Gen + "Characters/Rolnik.controller"); var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/_Mleczarka/Art/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx").OfType<AnimationClip>().ToList(); AnimationClip C(string n) => clips.FirstOrDefault(c => c.name == n);
            var idle = C("Swim_Idle_Loop"); var fwd = C("Swim_Fwd_Loop"); if (!idle || !fwd) { _log.AppendLine("BRAK klipów pływania"); return; }
            if (!ctrl.parameters.Any(p => p.name == "Swim")) ctrl.AddParameter("Swim", AnimatorControllerParameterType.Bool); var sm = ctrl.layers[0].stateMachine;
            var old = sm.states.FirstOrDefault(s => s.state.name == "Pływa").state; if (old) sm.RemoveState(old); foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == null || t.destinationState.name == "Pływa").ToArray()) sm.RemoveAnyStateTransition(t);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(ctrl)).OfType<BlendTree>().Where(b => b.name == "Pływanie").ToArray()) Object.DestroyImmediate(o, true);
            var bt = new BlendTree { name = "Pływanie", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(bt, ctrl);
            bt.children = new[] { new ChildMotion { motion = idle, threshold = 0, timeScale = 1 }, new ChildMotion { motion = fwd, threshold = 1.0f, timeScale = 0.8f }, new ChildMotion { motion = fwd, threshold = 2.3f, timeScale = 1.35f } };
            var st = sm.AddState("Pływa"); st.motion = bt; var tin = sm.AddAnyStateTransition(st); tin.AddCondition(AnimatorConditionMode.If, 0, "Swim"); tin.hasExitTime = false; tin.duration = 0.35f; tin.canTransitionToSelf = false; var tout = st.AddTransition(sm.defaultState); tout.AddCondition(AnimatorConditionMode.IfNot, 0, "Swim"); tout.hasExitTime = false; tout.duration = 0.35f;
            // Swim ma pierwszeństwo przed skokiem, lotem i czynnościami
            var any = sm.anyStateTransitions.ToList(); var me = any.First(t => t.destinationState == st); any.Remove(me); any.Insert(0, me); sm.anyStateTransitions = any.ToArray();
            foreach (var t in any.Skip(1)) if (!t.conditions.Any(c => c.parameter == "Swim")) t.AddCondition(AnimatorConditionMode.IfNot, 0, "Swim");
            EditorUtility.SetDirty(ctrl); _log.AppendLine("Animator: stan „Pływa” (" + idle.name + ", " + fwd.name + ")");
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>Przegląd kolizji w scenie: które modele nie mają kolizji i czy promień puszczony przez środek modelu w ogóle w coś trafia. Raport: Screenshots/kolizje.txt.</summary>
    public static class KolizjeAudyt
    {
        [MenuItem("Mleczarka/Testy/Przegląd kolizji obiektów")]
        public static void Run()
        {
            if (EditorSceneManager.GetActiveScene().path != "Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity") EditorSceneManager.OpenScene("Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity");
            Physics.SyncTransforms(); var log = new StringBuilder();
            var g = new Dictionary<string, (int n, int hit, Vector3 size, string path, string own)>();
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var r = mf.GetComponent<MeshRenderer>(); if (!r || !r.enabled || !mf.sharedMesh) continue; var b = r.bounds; if (Mathf.Max(b.size.x, b.size.y, b.size.z) < 0.25f) continue;
                string key = mf.sharedMesh.name; if (key.StartsWith("Rzeka_") || mf.transform.root.GetComponentInChildren<Terrain>() && key.Contains("_") && mf.name.StartsWith("odcinek")) continue;
                bool hit = Solid(mf, r); var c = mf.GetComponent<Collider>(); string own = c ? c.GetType().Name + (c.enabled ? "" : "(wył.)") : mf.GetComponentInParent<Collider>() ? "rodzic:" + mf.GetComponentInParent<Collider>().GetType().Name : "BRAK";
                if (!g.TryGetValue(key, out var e)) e = (0, 0, b.size, Path(mf.transform), own); g[key] = (e.n + 1, e.hit + (hit ? 1 : 0), e.size, e.path, e.own);
            }
            foreach (var k in g.OrderBy(x => x.Value.hit / (float)x.Value.n).ThenByDescending(x => x.Value.n)) log.AppendLine($"{k.Value.hit}/{k.Value.n}\t{k.Key}\t{k.Value.size:F2}\t{k.Value.own}\t{k.Value.path}");
            log.AppendLine("--- drzewa"); foreach (var t in Terrain.activeTerrains.Take(1)) { log.AppendLine($"{t.name} kolizja drzew {t.GetComponent<TerrainCollider>()?.sharedMaterial}"); foreach (var p in t.terrainData.treePrototypes) { var c = p.prefab.GetComponent<CapsuleCollider>(); log.AppendLine($"{p.prefab.name}: r {(c ? c.radius : 0):0.00} h {(c ? c.height : 0):0.0} c {(c ? c.center : Vector3.zero)}"); } }
            log.AppendLine("--- pojazdy"); foreach (var v in Object.FindObjectsByType<Mleczarka.Vehicles.WheeledVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                log.AppendLine($"{v.name} masa {v.GetComponent<Rigidbody>().mass} aktywny {v.gameObject.activeInHierarchy} warstwa {v.gameObject.layer}"); foreach (var c in v.GetComponentsInChildren<Collider>(true)) log.AppendLine($"   {c.GetType().Name} {c.name} środek {v.transform.InverseTransformPoint(c.bounds.center):F2} rozmiar {c.bounds.size:F2}" + (c is WheelCollider w ? $" r {w.radius:0.00} skok {w.suspensionDistance:0.00} lokalnie {v.transform.InverseTransformPoint(w.transform.position):F2} środek {w.center:F2}" : ""));
            }
            log.AppendLine("--- woda"); var riv = GameObject.Find("Rzeka Olszówka"); if (riv) { var ds = new List<float>(); var mx = new List<float>(); foreach (var m in riv.GetComponentsInChildren<MeshFilter>()) { var vs = m.sharedMesh.vertices; for (int i = 0; i + 1 < vs.Length; i += 40) { var mid = m.transform.TransformPoint((vs[i] + vs[i + 1]) / 2); ds.Add(mid.y - H(mid)); } } ds.Sort(); log.AppendLine($"głębokość środka: min {ds[0]:0.00}, mediana {ds[ds.Count / 2]:0.00}, max {ds[ds.Count - 1]:0.00}, odcinków {riv.transform.childCount}, czytelna {riv.GetComponentInChildren<MeshFilter>().sharedMesh.isReadable}"); }
            log.AppendLine("--- klipy pływania: " + string.Join(", ", new[] { "UniversalAnimationLibrary/UAL1_Standard.fbx", "UniversalAnimationLibrary2/UAL2_Standard.fbx" }.SelectMany(p => AssetDatabase.LoadAllAssetsAtPath("Assets/_Mleczarka/Art/ThirdParty/Quaternius/" + p)).OfType<AnimationClip>().Where(c => c.name.Contains("Swim")).Select(c => c.name + " " + c.length)));
            log.AppendLine("--- inna woda: " + string.Join(", ", Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterial && r.sharedMaterial.name.Contains("Woda")).Select(r => r.name).Distinct().Take(30)));
            var pl = Object.FindFirstObjectByType<Mleczarka.Player.FarmerController>().GetComponent<CharacterController>(); log.AppendLine($"gracz: r {pl.radius} h {pl.height} c {pl.center} krok {pl.stepOffset} stok {pl.slopeLimit} skóra {pl.skinWidth}");
            Directory.CreateDirectory("Screenshots"); File.WriteAllText("Screenshots/kolizje.txt", log.ToString());
        }
        public static float H(Vector3 p) { foreach (var t in Terrain.activeTerrains) { var tp = t.transform.position; var s = t.terrainData.size; if (p.x >= tp.x && p.x <= tp.x + s.x && p.z >= tp.z && p.z <= tp.z + s.z) return t.SampleHeight(p) + tp.y; } return -999; }
        static string Path(Transform t) { var l = new List<string>(); while (t && l.Count < 4) { l.Add(t.name); t = t.parent; } l.Reverse(); return string.Join("/", l); }
        /// <summary>Czy w bryle modelu jest kolizja inna niż teren i drogi.</summary>
        static bool Solid(MeshFilter mf, Renderer r)
        {
            var b = mf.sharedMesh.bounds; var t = mf.transform; var he = Vector3.Scale(b.extents, t.lossyScale) * 0.98f; he = new Vector3(Mathf.Max(.02f, Mathf.Abs(he.x)), Mathf.Max(.02f, Mathf.Abs(he.y)), Mathf.Max(.02f, Mathf.Abs(he.z)));
            foreach (var c in Physics.OverlapBox(t.TransformPoint(b.center), he, t.rotation, ~0, QueryTriggerInteraction.Ignore)) if (!(c is TerrainCollider) && !c.name.StartsWith("odcinek") && !c.GetComponent<CharacterController>()) { if (c.transform == t || c.transform.IsChildOf(t) || t.IsChildOf(c.transform) || c.transform.parent == t.parent) return true; }
            return false;
        }
    }
}

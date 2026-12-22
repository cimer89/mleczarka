using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mleczarka.Core;
using Mleczarka.EditorTools;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using Mleczarka.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mleczarka.ProductionFloor.EditorTools
{
    /// <summary>
    /// Żywy świat (v0.5): dzień i noc z pogodą, latarnie, dom gracza z łóżkiem, mieszkańcy, pies, owce, świnie, konie, druga krowa
    /// i ciekawe miejsca do odkrycia. Stawia wszystko pod jednym obiektem w scenie i można go uruchamiać wielokrotnie.
    /// Raport: Screenshots/swiat.txt. Kopia sceny przed zmianą: Backups/Swiat_….
    /// </summary>
    public static class SwiatBuilder
    {
        const string RootName = "Żywy świat (v0.5)", MainScene = "Assets/_Mleczarka/Scenes/Gmina_Podlasie.unity";
        const string World = "Assets/_Mleczarka/Art/World/", Mats = "Assets/_Mleczarka/Art/Materials/Quaternius/", Animals = "Assets/_Mleczarka/Art/ThirdParty/Quaternius/FarmAnimals/", Gen = "Assets/_Mleczarka/Art/Generated/";
        static StringBuilder _log; static Transform _root; static List<Vector3> _trees; static List<Vector3> _roads;

        [MenuItem("Mleczarka/Kariera/12. Żywy świat: dzień i noc, dom, mieszkańcy, ciekawe miejsca")]
        public static void Build()
        {
            if (Application.isPlaying) return; _log = new StringBuilder();
            try { Run(); }
            catch (System.Exception e) { _log.AppendLine("WYJĄTEK " + e); Debug.LogException(e); }
            Directory.CreateDirectory("Screenshots"); File.WriteAllText("Screenshots/swiat.txt", _log.ToString()); Debug.Log("[Mleczarka] Żywy świat: Screenshots/swiat.txt");
        }

        /// <summary>Dla trybu wsadowego: otwiera scenę, buduje, kończy.</summary>
        public static void BatchBuild() { EditorSceneManager.OpenScene(MainScene); AudioSetup.Run(); Build(); }

        static void Run()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); if (scene.path != MainScene) scene = EditorSceneManager.OpenScene(MainScene);
            string backup = "Backups/Swiat_" + System.DateTime.Now.ToString("yyyy-MM-dd_HHmm"); Directory.CreateDirectory(backup); File.Copy(MainScene, backup + "/Gmina_Podlasie.unity", true);
            QuaterniusMaterials.SetupAll();
            var old = GameObject.Find(RootName); if (old) Object.DestroyImmediate(old);
            _root = new GameObject(RootName).transform; Physics.SyncTransforms();
            _trees = new List<Vector3>(); foreach (var t in Terrain.activeTerrains) foreach (var ti in t.terrainData.treeInstances) _trees.Add(Vector3.Scale(ti.position, t.terrainData.size) + t.transform.position);
            var map = Object.FindFirstObjectByType<MapInfo>(); _roads = map.roads.SelectMany(r => r.points).ToList();
            var home = Object.FindFirstObjectByType<CareerHome>(); var market = Object.FindObjectsByType<WorldPlace>(FindObjectsSortMode.None).First(w => w.kind == PlaceKind.Rynek);

            Player(); Sky();
            var house = House(home, market.transform.position);
            Lamps(map, home, market.transform.position);
            var animals = SetupAnimals();
            Farmyard(animals, home, house);
            var spots = Landmarks(map, home, market.transform.position, animals);
            var seats = Benches(market.transform.position);
            var (male, female) = DemoFarmBuilder.BuildVillagerPrefabs(_log);
            var v = new GameObject("Mieszkańcy").AddComponent<Villagers>(); v.transform.SetParent(_root, false); v.malePrefab = male; v.femalePrefab = female; v.seats = seats;
            _log.AppendLine($"Ciekawe miejsca: {spots}/{LifeData.Places.Length}");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); _log.AppendLine("Scena zapisana.");
        }

        // ---------- gracz: szybsze poruszanie i dopasowane animacje ----------
        static void Player()
        {
            var f = Object.FindFirstObjectByType<FarmerController>(); if (!f) return;
            f.runSpeed = 4.8f; f.sprintSpeed = 7.5f; f.bikeSpeed = 8.5f; f.bikeSprint = 12.5f; f.bikeAccel = 3.2f; EditorUtility.SetDirty(f);
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Gen + "Characters/Rolnik.controller");
            var loco = c.layers[0].stateMachine.states.Select(s => s.state).First(s => s.name == "Ruch");
            if (loco.motion is BlendTree bt)
            {
                var ch = bt.children; bt.useAutomaticThresholds = false;
                for (int i = 0; i < ch.Length; i++) { string n = ch[i].motion ? ch[i].motion.name : ""; if (n.StartsWith("Jog")) { ch[i].threshold = 4.8f; ch[i].timeScale = 1.12f; } if (n.StartsWith("Sprint")) { ch[i].threshold = 7.5f; ch[i].timeScale = 1.12f; } }
                bt.children = ch; EditorUtility.SetDirty(bt); EditorUtility.SetDirty(c);
            }
        }

        static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat");
        static void Glow(Material m) { if (!m) return; m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", new Color(0.02f, 0.018f, 0.014f)); EditorUtility.SetDirty(m); }

        static Material Particle(string name, Color c, bool additive)
        {
            string p = Gen + "Settings/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit"); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh;
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", additive ? 1 : 10); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", Dot()); EditorUtility.SetDirty(m); return m;
        }
        static Texture2D Dot()
        {
            string p = Gen + "Settings/Czasteczka.png"; var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (t) return t;
            var x = new Texture2D(64, 64, TextureFormat.RGBA32, false); for (int j = 0; j < 64; j++) for (int i = 0; i < 64; i++) { float d = Vector2.Distance(new Vector2(i, j), new Vector2(31.5f, 31.5f)) / 31.5f, a = Mathf.Clamp01(1 - d); x.SetPixel(i, j, new Color(1, 1, 1, a * a * (3 - 2 * a))); }
            File.WriteAllBytes(p, x.EncodeToPNG()); AssetDatabase.ImportAsset(p); var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        // ---------- niebo, okna, pogoda ----------
        static void Sky()
        {
            const string H = "Assets/_Mleczarka/Art/ThirdParty/PolyHaven/HDRI/"; string mp = Gen + "Settings/Niebo_Dzien_Noc.mat"; var sh = Shader.Find("Mleczarka/Niebo dzień i noc");
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, mp); } m.shader = sh;
            var d = new GameObject("Dzień i noc").AddComponent<DayCycle>(); d.transform.SetParent(_root, false); d.sky = m;
            d.dayTex = AssetDatabase.LoadAssetAtPath<Texture>(H + "kloofendal_48d_partly_cloudy_puresky_2k.hdr"); d.afternoonTex = AssetDatabase.LoadAssetAtPath<Texture>(H + "qwantani_late_afternoon_puresky_2k.hdr"); d.duskTex = AssetDatabase.LoadAssetAtPath<Texture>(H + "qwantani_dusk_1_puresky_2k.hdr");
            m.SetTexture("_TexA", d.dayTex); m.SetTexture("_TexB", d.dayTex); EditorUtility.SetDirty(m);
            var win = new[] { Mat("Szyba_Domu"), Mat("MI_WindowGlass") }.Where(x => x).ToArray(); foreach (var w in win) Glow(w); Glow(Mat("Swiatlo_Latarni")); d.windows = win; d.lampGlow = Mat("Swiatlo_Latarni");
            d.rainMat = Particle("Deszcz", Color.white, false); d.fireflyMat = Particle("Swietlik", new Color(1.6f, 1.6f, 1.2f, 1), true);
            // kopie materiałów szyb zagnieżdżone w modelach pakietu (MI_WindowGlass) też świecą nocą
            var extra = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).SelectMany(r => r.sharedMaterials).Where(x => x && x.name.Contains("WindowGlass") && !win.Contains(x)).Distinct().ToArray();
            foreach (var x in extra) Glow(x); d.windows = win.Concat(extra).ToArray(); _log.AppendLine($"Niebo: {(sh ? "shader jest" : "BRAK shadera")}, panoramy {(d.dayTex && d.afternoonTex && d.duskTex ? "3" : "BRAK")}, materiały okien: {string.Join(", ", d.windows.Select(x => x.name))}");
        }

        // ---------- pomocnicze ----------
        static float Flat(Vector3 v) => CowsBuilder.Flat(v);
        static float H(Vector3 p) { foreach (var t in Terrain.activeTerrains) { var tp = t.transform.position; var s = t.terrainData.size; if (p.x >= tp.x && p.x <= tp.x + s.x && p.z >= tp.z && p.z <= tp.z + s.z) return t.SampleHeight(p) + tp.y; } return p.y; }
        static Vector3 G(Vector3 p) => new Vector3(p.x, H(p), p.z);
        static GameObject Model(string file, Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(World + file + ".fbx"); if (!src) { _log.AppendLine("BRAK modelu " + file); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent); g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0) * src.transform.rotation); g.transform.localScale = src.transform.localScale * scale; return g;
        }
        static void Colliders(GameObject g, params string[] skip) { foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) { if (skip.Any(s => mf.name.Contains(s))) continue; mf.gameObject.AddComponent<MeshCollider>(); if (mf.name.StartsWith("Kolizja")) mf.GetComponent<Renderer>().enabled = false; } }
        static Transform Find(GameObject g, string n) => g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n || t.name.StartsWith(n + "."));
        static void Static(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic); }

        /// <summary>Wolny, w miarę płaski prostokąt: sam teren, bez dróg, budynków, płotów i drzew.</summary>
        static bool Free(Vector3 c, Quaternion q, float w, float d, float maxSlope, float roadClear, out float lo, out float hi)
        {
            lo = 1e9f; hi = -1e9f; float r = Mathf.Sqrt(w * w + d * d) / 2;
            foreach (var t in _trees) if (Mathf.Abs(t.x - c.x) < r + 1.5f && Mathf.Abs(t.z - c.z) < r + 1.5f) { var l = Quaternion.Inverse(q) * (t - c); if (Mathf.Abs(l.x) < w / 2 + 1.5f && Mathf.Abs(l.z) < d / 2 + 1.5f) return false; }
            if (roadClear > 0) foreach (var p in _roads) if (Flat(p - c) < roadClear) return false;
            for (float x = -w / 2; x <= w / 2 + 0.01f; x += Mathf.Max(0.8f, w / 8)) for (float z = -d / 2; z <= d / 2 + 0.01f; z += Mathf.Max(0.8f, d / 8))
                { var p = c + q * new Vector3(x, 0, z); if (!Physics.Raycast(new Vector3(p.x, 200, p.z), Vector3.down, out var h, 400, ~0, QueryTriggerInteraction.Ignore) || !(h.collider is TerrainCollider)) return false; lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y); }
            if (hi - lo > maxSlope) return false;
            return !Physics.OverlapBox(new Vector3(c.x, (lo + hi) / 2 + 2f, c.z), new Vector3(w / 2, 1.8f, d / 2), q, ~0, QueryTriggerInteraction.Ignore).Any(k => !(k is TerrainCollider));
        }

        static Vector3? Spot(Vector3 near, float rMin, float rMax, float w, float d, float slope, float roadClear, System.Func<Vector3, float> score)
        {
            Vector3? best = null; float bs = float.MaxValue;
            for (float r = rMin; r <= rMax; r += Mathf.Max(6f, (rMax - rMin) / 14f)) for (int a = 0; a < 360; a += 12)
                { var p = G(near + Quaternion.Euler(0, a, 0) * Vector3.forward * r); if (Mathf.Abs(p.x) > 2480 || Mathf.Abs(p.z) > 2480 || p.y < 13f) continue; float s = score(p); if (s >= bs) continue; if (!Free(p, Quaternion.identity, w, d, slope, roadClear, out var lo, out _)) continue; if (_used.Any(u => Flat(u - p) < 45f)) continue; bs = s; best = p; }
            return best;
        }
        static readonly List<Vector3> _used = new List<Vector3>();
        static float RoadDist(Vector3 p) => _roads.Min(q => Flat(q - p));

        // ---------- dom gracza ----------
        static Transform House(CareerHome home, Vector3 market)
        {
            var hr = home.transform; Vector3? at = null; Quaternion rot = hr.rotation; float best = 1e9f, y = 0;
            for (float x = -26; x <= 26; x += 1f) for (float z = -8; z <= 12; z += 1f) foreach (float yaw in new[] { 0f, 25f, -25f })
                {
                    if (Mathf.Abs(x) < 7.4f) continue; float s = Mathf.Abs(Mathf.Abs(x) - 9.5f) + Mathf.Abs(z) * 0.6f + Mathf.Abs(yaw) * 0.03f; if (s >= best) continue;
                    var c = hr.TransformPoint(new Vector3(x, 0, z)); var q = hr.rotation * Quaternion.Euler(0, x > 0 ? -Mathf.Abs(yaw) : Mathf.Abs(yaw), 0);
                    if (!Free(c + q * new Vector3(0, 0, 0.8f), q, 8.4f, 8.6f, 0.95f, 0, out var lo, out var hi)) continue; best = s; at = c; rot = q; y = hi - 0.06f;
                }
            if (at == null) { _log.AppendLine("BŁĄD: brak miejsca na dom przy letniej kuchni."); return null; }
            var pos = new Vector3(at.Value.x, y, at.Value.z); var g = Model("Dom_Gracza", _root, pos, rot.eulerAngles.y); g.name = "Dom gracza";
            // przód modelu (drzwi) ma patrzeć tak jak otwarta strona kuchni
            var door = Find(g, "Dom_Wejscie"); var dir = door.position - g.transform.position; dir.y = 0; var want = rot * Vector3.forward; if (Vector3.Dot(dir, want) < 0) g.transform.rotation = Quaternion.Euler(0, 180, 0) * g.transform.rotation;
            Colliders(g, "Dywan", "Lampa", "Obraz", "Drzwi");   // drzwi otwierają się same, więc nie popychają gracza
            var found = GameObject.CreatePrimitive(PrimitiveType.Cube); found.name = "Podmurówka domu"; found.transform.SetParent(g.transform, true); found.transform.SetPositionAndRotation(pos + Vector3.down * 0.62f, rot); found.transform.localScale = Vector3.Scale(new Vector3(7.0f, 1.2f, 5.8f), new Vector3(1 / g.transform.lossyScale.x, 1 / g.transform.lossyScale.y, 1 / g.transform.lossyScale.z)); found.GetComponent<Renderer>().sharedMaterial = Mat("Podmurowka");
            // gładki podjazd pod próg (stopnie są za wysokie dla kapsuły przy szybkim biegu)
            var ramp = new GameObject("Kolizja stopni").AddComponent<BoxCollider>(); ramp.transform.SetParent(g.transform, true); var dp = door.position; var fwd = rot * Vector3.forward; var top = new Vector3(dp.x, pos.y + 0.34f, dp.z) - fwd * 1.35f; var bot = G(dp + fwd * 0.5f); var mid = (top + bot) / 2; var along = top - bot;
            ramp.transform.SetPositionAndRotation(mid + Vector3.down * 0.05f, Quaternion.LookRotation(along.normalized)); ramp.transform.localScale = Vector3.one / g.transform.lossyScale.x; ramp.size = new Vector3(1.1f, 0.1f, along.magnitude + 0.25f);
            var leaf = Find(g, "Dom_Drzwi"); var gate = leaf.gameObject.AddComponent<PastureGate>(); gate.leaf = leaf; gate.openAngle = 105f; gate.openDistance = 2.3f; gate.sound = "";
            // skrzydło otwiera się do środka
            var lm = leaf.GetComponent<Renderer>().bounds.center - leaf.position; lm.y = 0; var plus = Quaternion.Euler(0, 90, 0) * lm; gate.openAngle = Vector3.Dot(plus, fwd) < 0 ? 105f : -105f;
            var shell = g.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("Dach") || r.name.Contains("Sciana") || r.name.Contains("Szczyt") || r.name.Contains("Dom_Piec")).ToArray();
            var vis = new GameObject("Widok wnętrza").AddComponent<FactoryShellVisibility>(); vis.transform.SetParent(g.transform, true); vis.transform.SetPositionAndRotation(pos, rot); vis.transform.localScale = Vector3.one / g.transform.lossyScale.x; vis.shell = shell; vis.localSize = new Vector3(7f, 6f, 6f);
            var side = Find(g, "Dom_PrzyLozku"); var bed = new GameObject("Łóżko (sen)").AddComponent<PlayerBed>(); bed.transform.SetParent(g.transform, true);
            var bs = new GameObject("Przy łóżku").transform; bs.SetParent(bed.transform, true); bs.SetPositionAndRotation(side.position, Quaternion.LookRotation(fwd)); bed.bedside = bs; bed.pillow = Find(g, "Dom_NaLozku");
            var lamp = Find(g, "Dom_Swiatlo").gameObject.AddComponent<NightLamp>(); lamp.range = 8f; lamp.indoor = true;
            Physics.SyncTransforms(); CowsBuilder.PaintGrass(pos, rot, 9.5f, 8.5f, G(hr.position + hr.forward * 6f)); ClearDetails(pos, rot, 8.8f, 8.0f);
            // nowa gra zaczyna się w domu, przy łóżku
            var spawn = hr.Find("Start gracza"); if (spawn) { Undo.RecordObject(spawn, "start"); spawn.SetPositionAndRotation(bs.position + Vector3.up * 0.08f, bs.rotation); EditorUtility.SetDirty(spawn); }
            // strefa „Dom” obejmuje kuchnię i nowy dom
            var wp = home.GetComponent<WorldPlace>(); wp.radius = Mathf.Max(8.5f, Flat(pos - hr.position) + 3f); wp.displayName = "Dom i letnia kuchnia"; EditorUtility.SetDirty(wp);
            _used.Clear(); _used.Add(pos); _log.AppendLine($"Dom gracza: {pos:F1}, {Flat(pos - hr.position):0.0} m od kuchni, podłoga {y + 0.34f - H(pos):0.00} m nad ziemią, strefa domu {wp.radius:0.0} m"); return g.transform;
        }

        static void ClearDetails(Vector3 c, Quaternion q, float w, float d)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var td = t.terrainData; var tp = t.transform.position; float r = Mathf.Sqrt(w * w + d * d) / 2 + 1; if (c.x + r < tp.x || c.x - r > tp.x + td.size.x || c.z + r < tp.z || c.z - r > tp.z + td.size.z) continue;
                int W = td.detailWidth, x0 = Mathf.Clamp((int)((c.x - r - tp.x) / td.size.x * W), 0, W - 1), x1 = Mathf.Clamp((int)((c.x + r - tp.x) / td.size.x * W), 0, W - 1), z0 = Mathf.Clamp((int)((c.z - r - tp.z) / td.size.z * W), 0, W - 1), z1 = Mathf.Clamp((int)((c.z + r - tp.z) / td.size.z * W), 0, W - 1);
                for (int k = 0; k < td.detailPrototypes.Length; k++)
                {
                    var m = td.GetDetailLayer(x0, z0, x1 - x0 + 1, z1 - z0 + 1, k); bool ch = false;
                    for (int z = 0; z <= z1 - z0; z++) for (int x = 0; x <= x1 - x0; x++) { var l = Quaternion.Inverse(q) * (new Vector3(tp.x + (x0 + x + .5f) / W * td.size.x, 0, tp.z + (z0 + z + .5f) / W * td.size.z) - new Vector3(c.x, 0, c.z)); if (Mathf.Abs(l.x) < w / 2 && Mathf.Abs(l.z) < d / 2 && m[z, x] != 0) { m[z, x] = 0; ch = true; } }
                    if (ch) td.SetDetailLayer(x0, z0, k, m);
                }
                EditorUtility.SetDirty(td);
            }
        }

        // ---------- latarnie ----------
        static void Lamps(MapInfo map, CareerHome home, Vector3 market)
        {
            var par = new GameObject("Latarnie").transform; par.SetParent(_root, false); var put = new List<Vector3>(); int n = 0;
            void Lamp(Vector3 p, Vector3 toward)
            {
                p = G(p); if (put.Any(q => Flat(q - p) < 14f)) return;
                if (Physics.OverlapSphere(p + Vector3.up * 1.6f, 0.9f, ~0, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider))) return; if (_trees.Any(t => Flat(t - p) < 2.2f)) return;
                toward.y = 0; var g = Model("Latarnia_Wiejska", par, p, 0); if (!g) return; var tip = Find(g, "Latarnia_Swiatlo"); var d = tip.position - g.transform.position; d.y = 0; g.transform.rotation = Quaternion.FromToRotation(d.normalized, toward.normalized) * g.transform.rotation;
                var cc = g.AddComponent<CapsuleCollider>(); float s = 1f / g.transform.lossyScale.x; var up = g.transform.InverseTransformDirection(Vector3.up); cc.direction = Mathf.Abs(up.x) > .7f ? 0 : Mathf.Abs(up.y) > .7f ? 1 : 2; cc.radius = 0.12f * s; cc.height = 3.6f * s; cc.center = g.transform.InverseTransformVector(Vector3.up * 1.8f);
                tip.gameObject.AddComponent<NightLamp>(); Static(g); put.Add(p); n++;
            }
            for (int i = 0; i < 8; i++) { var d = Quaternion.Euler(0, i * 45f + 22f, 0) * Vector3.forward; Lamp(market + d * 25f, -d); }
            var h = home.transform; Lamp(h.TransformPoint(new Vector3(4.6f, 0, 4.8f)), -h.right); Lamp(h.TransformPoint(new Vector3(-5.2f, 0, 5.5f)), h.right); Lamp(h.TransformPoint(new Vector3(0, 0, 16f)), -h.forward);
            foreach (var lab in map.labels)
            {
                if (lab.kind == 1) continue; var c = new Vector3(lab.pos.x, 0, lab.pos.y); float reach = lab.kind == 0 ? 330f : lab.kind == 4 ? 80f : 45f, every = lab.kind == 0 ? 62f : 44f;
                foreach (var r in map.roads)
                {
                    var pts = r.points; if (pts == null || pts.Length < 3) continue; if (lab.kind == 0 && r.name != "ulica " + lab.name) continue; float acc = every * 0.5f; int side = 1;
                    for (int i = 1; i < pts.Length - 1; i++) { if (Flat(pts[i] - c) > reach) continue; acc += Flat(pts[i] - pts[i - 1]); if (acc < every) continue; acc = 0; var t = pts[i + 1] - pts[i - 1]; t.y = 0; t.Normalize(); var nrm = new Vector3(t.z, 0, -t.x) * side; Lamp(pts[i] + nrm * (r.type == 0 ? 5.4f : 4.6f), -nrm); side = -side; }
                }
            }
            _log.AppendLine($"Latarnie: {n}");
        }

        // ---------- zwierzęta ----------
        class Animal { public GameObject prefab; public RuntimeAnimatorController ctrl; }

        static Dictionary<string, Animal> SetupAnimals()
        {
            var res = new Dictionary<string, Animal>();
            void Make(string key, string file, float length, bool dog, params (string mat, Color col)[] cols)
            {
                string path = Animals + file + ".fbx"; var imp = AssetImporter.GetAtPath(path) as ModelImporter; if (!imp) { _log.AppendLine("BRAK " + path); return; }
                imp.animationType = ModelImporterAnimationType.Generic; imp.importAnimation = true; imp.importCameras = false; imp.importLights = false; var clips = imp.defaultClipAnimations; foreach (var c in clips) c.loopTime = !c.name.Contains("Death") && !c.name.Contains("Jump"); imp.clipAnimations = clips;
                foreach (var (mat, col) in cols)
                {
                    string mp = Animals + key + "_" + mat.Replace(".", "_") + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp); } m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", 0.12f); EditorUtility.SetDirty(m); foreach (var nm in new[] { mat, mat + ".001", mat + ".002" }) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nm), m);   // Blender dopisuje .001 przy powtórzonej nazwie
                }
                imp.SaveAndReimport();
                var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList(); AnimationClip Clip(params string[] ns) => ns.Select(n => all.FirstOrDefault(c => c.name == n || c.name.EndsWith("|" + n))).FirstOrDefault(c => c);
                string cp = Animals + key + ".controller"; if (AssetDatabase.LoadAssetAtPath<AnimatorController>(cp)) AssetDatabase.DeleteAsset(cp); var ctrl = AnimatorController.CreateAnimatorControllerAtPath(cp); var sm = ctrl.layers[0].stateMachine;
                if (dog)
                {
                    ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float); ctrl.CreateBlendTreeInController("Ruch", out var bt, 0); bt.blendParameter = "Speed"; bt.useAutomaticThresholds = false; bt.AddChild(Clip("Idle"), 0f); bt.AddChild(Clip("Walk"), 1.5f); bt.AddChild(Clip("Run"), 5.2f);
                    var ch = bt.children; ch[1].timeScale = 2.2f; ch[2].timeScale = 1.5f; bt.children = ch;
                }
                else
                {
                    ctrl.AddParameter("Walk", AnimatorControllerParameterType.Bool); var a = sm.AddState("Stoi"); a.motion = Clip("Idle"); var b = sm.AddState("Idzie"); b.motion = Clip("WalkSlow", "Walk"); sm.defaultState = a;
                    var x = a.AddTransition(b); x.AddCondition(AnimatorConditionMode.If, 0, "Walk"); x.hasExitTime = false; x.duration = .3f; var y = b.AddTransition(a); y.AddCondition(AnimatorConditionMode.IfNot, 0, "Walk"); y.hasExitTime = false; y.duration = .3f;
                }
                EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
                var go = new GameObject(key); var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); inst.name = "Model"; inst.transform.SetParent(go.transform, false);
                var pose = Clip("Idle"); if (pose) pose.SampleAnimation(inst, 0f);   // mierzymy w pozie z animacji (szkielet mopsa ma w niej inną skalę niż w pozie spoczynkowej)
                Bounds B()
                {
                    bool any = false; var bb = new Bounds();
                    foreach (var sk in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) { var bm = new Mesh(); sk.BakeMesh(bm, true); foreach (var v in bm.vertices) { var w = sk.transform.TransformPoint(v); if (!any) { bb = new Bounds(w, Vector3.zero); any = true; } else bb.Encapsulate(w); } Object.DestroyImmediate(bm); }
                    return bb;
                }
                var b0 = B(); inst.transform.localScale *= length / Mathf.Max(0.01f, Mathf.Max(b0.size.x, b0.size.z)); var head = inst.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
                if (head) { var d = head.position - B().center; d.y = 0; if (d.sqrMagnitude > 1e-4f) { d = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z)); inst.transform.rotation = Quaternion.Euler(0, Vector3.SignedAngle(d, Vector3.forward, Vector3.up), 0) * inst.transform.rotation; } }
                b0 = B(); inst.transform.position += new Vector3(-b0.center.x, -b0.min.y, -b0.center.z); var an = inst.GetComponent<Animator>(); if (!an) an = inst.AddComponent<Animator>(); an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullCompletely; b0 = B(); go.layer = 2;
                if (!dog) { var box = go.AddComponent<BoxCollider>(); box.center = new Vector3(0, b0.size.y * .5f, 0); box.size = new Vector3(b0.size.x * .75f, b0.size.y * .8f, b0.size.z * .8f); var cow = go.AddComponent<Cow>(); cow.controller = ctrl; cow.voice = ""; }
                else { foreach (var sk in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) sk.updateWhenOffscreen = true; var dg = go.AddComponent<Dog>(); dg.controller = ctrl; }
                var inst2 = inst.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToArray(); string pp = "Assets/_Mleczarka/Prefabs/World/" + key + ".prefab"; var pf = PrefabUtility.SaveAsPrefabAsset(go, pp); Object.DestroyImmediate(go); res[key] = new Animal { prefab = pf, ctrl = ctrl };
                _log.AppendLine($"{key}: materiały {string.Join(", ", inst2.Select(r => r ? r.name : "BRAK"))}"); _log.AppendLine($"{key}: {b0.size.x:0.00} × {b0.size.y:0.00} × {b0.size.z:0.00} m, klipy: {string.Join(", ", all.Select(c => c.name))}");
            }
            Make("Kon", "Horse", 2.4f, false, ("Material.003", new Color(0.42f, 0.25f, 0.15f)), ("Material.006", new Color(0.10f, 0.08f, 0.07f)));
            Make("Owca", "Sheep_Chod", 1.25f, false, ("White", new Color(0.90f, 0.88f, 0.82f)), ("Black", new Color(0.16f, 0.14f, 0.13f)));
            Make("Swinia", "Pig_Chod", 1.45f, false, ("Material.003", new Color(0.88f, 0.62f, 0.60f)), ("Material", new Color(0.45f, 0.26f, 0.20f)));
            Make("Burek", "Pug_Chod", 0.72f, true, ("Beige", new Color(0.83f, 0.66f, 0.42f)), ("Brown", new Color(0.20f, 0.12f, 0.09f)));
            return res;
        }

        static Cow Put(Animal a, Transform parent, Vector3 p, string name, float speed)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(a.prefab, parent); g.name = name; g.transform.SetPositionAndRotation(G(p), Quaternion.Euler(0, Random.Range(0, 360), 0)); var c = g.GetComponent<Cow>(); if (c) c.walkSpeed = speed; return c;
        }

        static void Farmyard(Dictionary<string, Animal> an, CareerHome home, Transform house)
        {
            Random.InitState(9); var par = new GameObject("Zwierzęta").transform; par.SetParent(_root, false); int n = 0;
            var cows = Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).Where(c => c.hasArea).ToList();
            // owce i świnie w części ogrodzonych pastwisk gospodarstw
            int i = 0; foreach (var gr in cows.Where(c => !c.own).GroupBy(c => c.areaCenter).OrderBy(g => g.Key.x))
            {
                var c = gr.First(); string kind = i % 3 == 0 ? "Owca" : i % 3 == 1 ? "Swinia" : null; i++; if (kind == null || !an.ContainsKey(kind)) continue;
                for (int k = 0; k < 2; k++) { var p = c.areaCenter + Quaternion.Euler(0, c.areaYaw, 0) * new Vector3((k == 0 ? -.6f : .6f) * c.areaHalf.x, 0, .7f * c.areaHalf.y); var x = Put(an[kind], par, p, kind == "Owca" ? "Owca" : "Świnia", 0.5f); x.hasArea = true; x.areaCenter = c.areaCenter; x.areaHalf = c.areaHalf; x.areaYaw = c.areaYaw; n++; }
            }
            // druga własna krowa (po zakupie w rozwoju)
            var own = cows.FirstOrDefault(c => c.own); foreach (var e in Object.FindObjectsByType<Cow>(FindObjectsSortMode.None).Where(c => c.needsOwned == "krowa2")) Object.DestroyImmediate(e.gameObject);
            if (own)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Mleczarka/Prefabs/World/Krowa.prefab"); var g = (GameObject)PrefabUtility.InstantiatePrefab(src, par); g.name = "Druga krowa (Mućka)"; var c = g.GetComponent<Cow>();
                c.own = true; c.cowName = "Mućka"; c.cowNameAcc = "Mućkę"; c.needsOwned = "krowa2"; c.hasArea = true; c.areaCenter = own.areaCenter; c.areaHalf = own.areaHalf; c.areaYaw = own.areaYaw; g.transform.SetPositionAndRotation(G(own.areaCenter + Quaternion.Euler(0, own.areaYaw, 0) * new Vector3(own.areaHalf.x * .7f, 0, own.areaHalf.y * .6f)), Quaternion.Euler(0, 140, 0));
            }
            if (an.TryGetValue("Burek", out var dog)) { var p = home.transform.TransformPoint(new Vector3(-3f, 0, 5.5f)); Put(dog, par, p, "Burek (pies)", 1f); }
            // kury i kogut: przy domu gracza i na podwórkach gospodarstw
            int hens = 0; void Hens(Vector3 at, int count, bool cock, float r)
            {
                for (int k = 0; k < count + (cock ? 1 : 0); k++)
                {
                    var q = Random.insideUnitCircle * r; var pos = G(at + new Vector3(q.x, 0, q.y)); if (Physics.OverlapSphere(pos + Vector3.up * .5f, .3f, ~0, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider))) continue;
                    var m = Model(k == count ? "Kogut" : k % 3 == 2 ? "Kura_Biala_Model" : "Kura_Ruda_Model", par, pos, 0); if (!m) return; var w = new GameObject(k == count ? "Kogut" : "Kura").transform; w.SetParent(par, false); w.position = pos;
                    // głowa modelu w stronę +Z obiektu
                    var hd = Find(m, "Glowa"); var tl = Find(m, "Tulow"); var f = hd.position - tl.position; f.y = 0; m.transform.rotation = Quaternion.Euler(0, Vector3.SignedAngle(f, Vector3.forward, Vector3.up), 0) * m.transform.rotation; m.transform.SetParent(w, true);
                    w.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0); var hn = w.gameObject.AddComponent<Hen>(); hn.radius = r; hens++;
                }
            }
            Hens(home.transform.TransformPoint(new Vector3(-1f, 0, 9.5f)), 5, true, 4.5f);
            foreach (var z in Object.FindObjectsByType<WorldPlace>(FindObjectsSortMode.None).Where(z => z.kind == PlaceKind.Gospodarstwo).OrderBy(z => z.farmId)) if (z.farmId % 2 == 0) Hens(z.transform.position, 3, z.farmId % 4 == 0, 5f);
            _log.AppendLine($"Kury i koguty: {hens}. Zwierzęta w pastwiskach: {n}, pies przy domu, druga krowa {(own ? "gotowa (niewidoczna do zakupu)" : "BRAK")}");
        }

        // ---------- ciekawe miejsca ----------
        static int Landmarks(MapInfo map, CareerHome home, Vector3 market, Dictionary<string, Animal> an)
        {
            var par = new GameObject("Ciekawe miejsca").transform; par.SetParent(_root, false); int done = 0; var h = home.transform.position; Vector3 Lab(string n) { var l = map.labels.First(x => x.name == n); return new Vector3(l.pos.x, 0, l.pos.y); }
            void Zone(string id, Vector3 p, float r)
            {
                int k = System.Array.FindIndex(LifeData.Places, x => x.Id == id); var z = new GameObject("Ciekawe miejsce: " + LifeData.Places[k].Name).AddComponent<WorldPlace>(); z.transform.SetParent(par, false); z.transform.position = p; z.kind = PlaceKind.Ciekawe; z.farmId = k; z.radius = r; z.displayName = LifeData.Places[k].Name;
                _used.Add(p); done++; _log.AppendLine($"  {LifeData.Places[k].Name}: {p:F0}, {Flat(p - h):0} m od domu, {RoadDist(p):0} m od drogi");
            }
            GameObject Place(string id, string model, Vector3? p, float yaw, float r, float w)
            {
                if (p == null) { _log.AppendLine("BRAK miejsca: " + id); return null; } var g = Model(model, par, p.Value, yaw); if (!g) return null; Colliders(g, "Smigla", "Bocian", "Wieza_Model"); CowsBuilder.PaintGrass(p.Value, Quaternion.identity, w, w, G(home.transform.position + home.transform.forward * 6f)); ClearDetails(p.Value, Quaternion.identity, w * .75f, w * .75f); Zone(id, p.Value, r); return g;
            }
            float Rd(Vector3 p, float want) => Mathf.Abs(RoadDist(p) - want);
            var fire = Place("ognisko", "Ognisko", Spot(h, 70, 190, 7, 7, 1.0f, 14, p => Rd(p, 28) + Flat(p - h) * .1f), 20, 9, 9); if (fire) Fire(fire);
            var mill = Place("wiatrak", "Wiatrak_Kozlak", Spot(h, 170, 420, 9, 10, 1.6f, 18, p => -p.y * 6f + Rd(p, 40) * .4f + Flat(p - h) * .05f), 200, 17, 14);
            if (mill) { var s = Find(mill, "Wiatrak_Smigla"); var sp = s.gameObject.AddComponent<Spinner>(); var ax = s.InverseTransformDirection(s.position - mill.transform.position); sp.axis = Mathf.Abs(ax.z) > Mathf.Abs(ax.x) && Mathf.Abs(ax.z) > .3f * ax.magnitude ? Vector3.forward : Vector3.right; var fl = s.position - mill.transform.position; fl.y = 0; sp.axis = s.InverseTransformDirection(fl.normalized); foreach (var r in s.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0); }
            Place("gniazdo", "Gniazdo_Bocianie", Spot(Lab("Krzywa"), 20, 160, 3, 3, 1.2f, 7, p => Rd(p, 11) + Flat(p - Lab("Krzywa")) * .1f), 30, 14, 4);
            var tower = Place("wieza", "Wieza_Widokowa", Spot(market, 380, 760, 8, 8, 1.3f, 16, p => -p.y * 5f + Rd(p, 30) * .4f + Flat(p - market) * .03f), 0, 12, 10); if (tower) foreach (var c in tower.GetComponentsInChildren<Collider>()) if (!c.name.StartsWith("Kolizja")) Object.DestroyImmediate(c);
            Place("pasieka", "Pasieka", Spot(Lab("Pasieki"), 25, 170, 8, 6, 1.2f, 14, p => Rd(p, 24) + Flat(p - Lab("Pasieki")) * .1f), 160, 11, 10);
            // stary dąb: największe drzewo z pakietu natury, dwa razy większe, z ławką
            var oakAt = Spot(Vector3.Lerp(market, Lab("Zarzecze"), .35f), 0, 320, 12, 12, 2.2f, 13, p => Rd(p, 20)); var oak = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Mleczarka/Art/Generated/Gmina/Drzewa/TwistedTree_1.prefab");
            if (oakAt != null && oak)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(oak, par); g.name = "Stary dąb"; g.transform.position = oakAt.Value; g.transform.localScale = oak.transform.localScale; var b = g.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; }); g.transform.localScale *= 15f / Mathf.Max(1f, b.size.y); g.transform.position += Vector3.down * .15f; Physics.SyncTransforms();
                var be = Model("Lawka_Wiejska", par, G(oakAt.Value + new Vector3(3.2f, 0, 0)), 270); if (be) Colliders(be); Zone("dab", oakAt.Value, 13); _log.AppendLine($"    dąb: {b.size.y:0.0} m → 15 m, kolizja {(g.GetComponentInChildren<Collider>() ? "jest" : "BRAK")}"); if (!g.GetComponentInChildren<Collider>()) { var cc = g.AddComponent<CapsuleCollider>(); float s = 1 / g.transform.lossyScale.x; cc.radius = 1.0f * s; cc.height = 8 * s; cc.center = Vector3.up * 4 * s; }
            }
            else _log.AppendLine("BRAK miejsca: dab");
            // istniejące kapliczki i krzyże, które stały na jezdni — na pobocze
            int moved = 0; foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => (t.name.StartsWith("Kapliczka") || t.name.StartsWith("Krzyz_Przydrozny")) && !(t.parent && (t.parent.name.StartsWith("Kapliczka") || t.parent.name.StartsWith("Krzyz_Przydrozny")))).ToArray())
            {
                if (RoadDist(t.position) > 5f) continue; Vector3? to = null; float bd = 1e9f; for (int a = 0; a < 360; a += 15) for (float r = 4; r < 16; r += 1.5f) { var p = G(t.position + Quaternion.Euler(0, a, 0) * Vector3.forward * r); float rd = RoadDist(p); if (rd < 6f || rd > 9.5f || r > bd) continue; if (Physics.OverlapSphere(p + Vector3.up * 1.5f, 1.2f, ~0, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider) && !c.transform.IsChildOf(t))) continue; if (_trees.Any(q => Flat(q - p) < 2f)) continue; bd = r; to = p; }
                if (to != null) { t.position = to.Value; moved++; }
            }
            Physics.SyncTransforms(); _log.AppendLine($"  Kapliczki i krzyże przesunięte z jezdni na pobocze: {moved}");
            // istniejące obiekty świata
            Transform Near(string start, Vector3 to) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith(start) && !(t.parent && t.parent.name.StartsWith(start)) && !t.IsChildOf(_root)).OrderBy(t => Flat(t.position - to)).FirstOrDefault();
            var bridge = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Most").OrderBy(t => Flat(t.position - market)).FirstOrDefault(); if (bridge) Zone("most", bridge.position, 16);
            var ch = Near("Kapliczka", Lab("Zarzecze")); if (ch) Zone("kapliczka", ch.position, 9); var well = Near("Studnia_Zuraw", market); if (well) Zone("zuraw", well.position, 10);
            // łąka z końmi: ogrodzone pastwisko przy mleczarni
            var fence = AssetDatabase.LoadAssetAtPath<GameObject>(CowsBuilder.FenceFbx); var gate = CowsBuilder.SetupGatePrefab(fence, _log); var used = new List<(Vector3, Quaternion, float, float)>(); bool ok = false;
            var meadow = Spot(Lab("Mleczarnia"), 90, 420, 24, 20, 2.2f, 22, p => Rd(p, 34));
            if (meadow != null && an.ContainsKey("Kon"))
            {
                var c = meadow.Value; float pw = 10 * CowsBuilder._pitch, pd = 8 * CowsBuilder._pitch; var road = _roads.OrderBy(q => Flat(q - c)).First(); var aw = c - road; aw.y = 0; var q0 = Quaternion.LookRotation(aw.normalized);
                if (Free(c, q0, pw + 1, pd + 1, 2.6f, 0, out _, out _)) { var g = new GameObject("Łąka z końmi").transform; g.SetParent(par, false); CowsBuilder.BuildPasture(g, fence, gate, c, q0, pw, pd, road, _log); for (int k = 0; k < 3; k++) { var x = Put(an["Kon"], g, c + q0 * new Vector3((k - 1) * pw * .28f, 0, (k % 2 == 0 ? .2f : -.2f) * pd), "Koń " + (k + 1), .8f); CowsBuilder.SetArea(x, c, q0, pw, pd); } Zone("konie", c, 19); ok = true; }
            }
            if (!ok) _log.AppendLine("BRAK miejsca: konie"); return done;
        }

        static void Fire(GameObject g)
        {
            var at = g.transform.position + Vector3.up * .15f; var f = new GameObject("Ogień"); f.transform.SetParent(g.transform.parent, false); f.transform.position = at; f.transform.rotation = Quaternion.Euler(-90, 0, 0);
            ParticleSystem Ps(string n, Material m, float life0, float life1, float sp0, float sp1, float s0, float s1, float rate, float rad, Gradient col, AnimationCurve size)
            {
                var o = new GameObject(n); o.transform.SetParent(f.transform, false); var p = o.AddComponent<ParticleSystem>(); var mm = p.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1); mm.startSpeed = new ParticleSystem.MinMaxCurve(sp0, sp1); mm.startSize = new ParticleSystem.MinMaxCurve(s0, s1); mm.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); mm.maxParticles = 80; mm.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = p.emission; e.rateOverTime = rate; var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = rad; var c = p.colorOverLifetime; c.enabled = true; c.color = col; var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, size); var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return p;
            }
            Gradient Gr(Color a, Color b, Color c, float al) { var x = new Gradient(); x.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, .4f), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(al, .15f), new GradientAlphaKey(al * .7f, .6f), new GradientAlphaKey(0, 1) }); return x; }
            Ps("Płomień", Particle("Plomien", new Color(2.2f, 1.6f, 1.1f, 1), true), .5f, .95f, .8f, 1.5f, .28f, .5f, 34, .2f, Gr(new Color(1, .85f, .45f), new Color(1, .45f, .12f), new Color(.6f, .1f, .03f), .8f), AnimationCurve.EaseInOut(0, 1, 1, .15f));
            Ps("Iskry", Particle("Plomien", new Color(2.2f, 1.6f, 1.1f, 1), true), 1f, 2f, 1.2f, 2.4f, .015f, .035f, 6, .15f, Gr(new Color(1, .8f, .4f), new Color(1, .5f, .15f), new Color(.8f, .2f, .05f), 1), AnimationCurve.Linear(0, 1, 1, .4f));
            Ps("Dym", Particle("Dym", new Color(.55f, .55f, .57f, .30f), false), 2.5f, 4.2f, .7f, 1.2f, .4f, .7f, 5, .15f, Gr(Color.gray, Color.gray, new Color(.7f, .7f, .7f), .45f), AnimationCurve.Linear(0, .5f, 1, 2.4f));
            var l = new GameObject("Blask").AddComponent<Light>(); l.transform.SetParent(f.transform, false); l.transform.position = at + Vector3.up * .7f; l.type = LightType.Point; l.range = 9; l.intensity = 2.6f; l.color = new Color(1, .55f, .22f); l.shadows = LightShadows.None; var cf = f.AddComponent<Campfire>(); cf.glow = l;
        }

        // ---------- ławki na rynku ----------
        static Transform[] Benches(Vector3 market)
        {
            var par = new GameObject("Ławki").transform; par.SetParent(_root, false); var seats = new List<Transform>();
            for (int i = 0; i < 24 && seats.Count < 3; i++)
            {
                float a = i * 45f + 5f + (i / 8) * 15f; var d = Quaternion.Euler(0, a, 0) * Vector3.forward; var p = G(market + d * 18.5f);
                if (Physics.OverlapSphere(p + Vector3.up * 1f, 1.3f, ~0, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider) && !c.name.StartsWith("odcinek"))) continue; if (_roads.Any(r => Flat(r - p) < 5.5f)) continue; if (seats.Any(s => Flat(s.position - p) < 11f)) continue;
                var g = Model("Lawka_Wiejska", par, p, 0); if (!g) break; g.transform.rotation = Quaternion.LookRotation(-d) * g.transform.rotation; Colliders(g);
                var s2 = new GameObject("Miejsce na ławce").transform; s2.SetParent(par, false); s2.SetPositionAndRotation(p - d * 0.05f, Quaternion.LookRotation(-d)); seats.Add(s2); Physics.SyncTransforms();
            }
            _log.AppendLine($"Ławki na rynku: {seats.Count}"); return seats.ToArray();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using UnityEngine;

namespace Mleczarka.World
{
    /// <summary>
    /// Mieszkańcy gminy: spacerują poboczem przez wieś i po rynku, zatrzymują się, patrzą na gracza, rozmawiają (F) i w karierze
    /// proszą o domowe produkty (wykrzyknik nad głową i na mapie). Postać istnieje tylko, gdy gracz jest w pobliżu; nocą i w ulewie są w domach.
    /// </summary>
    public class Villagers : MonoBehaviour
    {
        public static Villagers Instance { get; private set; }
        public GameObject malePrefab, femalePrefab;
        /// <summary>Miejsca do siedzenia (ławki): siada tam jeden z mieszkańców.</summary>
        public Transform[] seats;
        public float spawnDistance = 130f, talkReach = 3.0f;

        class Person
        {
            public string id, name; public bool female, sits; public string[] lines; public int line;
            public Vector3[] path; public int at, dir = 1; public Vector3 home;
            public GameObject go; public Animator anim; public float idleUntil, talkUntil, y; public Vector3 pos; public Quaternion seatRot;
        }
        readonly List<Person> _all = new List<Person>();
        float _nextAsk = 8f; GUIStyle _name, _text, _mark; Person _talking; string _says; float _saysUntil;

        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded"), TalkId = Animator.StringToHash("Talk"), SitId = Animator.StringToHash("Sit");
        GameController G => GameController.Instance;

        static readonly string[] Women = { "Halina", "Zofia", "Danuta", "Krystyna", "Wanda", "Jadwiga", "Teresa", "Irena", "Barbara", "Lucyna", "Grażyna", "Bożena", "Marianna", "Stefania", "Helena", "Genowefa" };
        static readonly string[] Men = { "Stanisław", "Kazimierz", "Henryk", "Tadeusz", "Zygmunt", "Mieczysław", "Józef", "Czesław", "Bogdan", "Ryszard", "Wacław", "Edward", "Lucjan", "Roman", "Witold", "Eugeniusz" };
        static readonly string[] Common =
        {
            "Dzień dobry! Pogoda w sam raz na łąkę, krowy będą zadowolone.",
            "Twaróg najlepszy jest świeży. Mój dziadek jadł go z rzodkiewką i szczypiorkiem.",
            "Słyszałem, że na rynku pytają o masło. Kto ma maselnicę, ten zarobi.",
            "Mleko trzeba szybko schłodzić, wtedy dłużej postoi.",
            "Jak wszyscy sprzedają to samo, cena spada. Lepiej wozić po trochu wszystkiego.",
            "Wieczorem rynek pustoszeje. Kto rano wstaje, ten sprzedaje.",
            "Dawniej mleko woziło się furmanką, po dwie bańki z każdej strony.",
            "Serwatka z twarogu też się nie marnuje. Chleb na niej wychodzi miękki.",
            "Na mapie są jeszcze miejsca, o których mało kto pamięta. Warto się przejechać.",
            "Śmietanka sama wypływa na wierzch, trzeba tylko poczekać.",
            "Krowa pije dziennie nawet kilka wiader wody. Bez wody nie ma mleka.",
            "Kefir potrzebuje tylko grzybka i cierpliwości.",
        };
        static readonly Dictionary<string, string> Local = new Dictionary<string, string>
        {
            ["Olszanka"] = "W Olszance mamy asfalt i trzy gospodarstwa z mlekiem. Zajrzyj do Kowalskich.",
            ["Zarzecze"] = "Zarzecze leży za rzeką. Przy wjeździe stoi stara kapliczka, warto ją zobaczyć.",
            ["Sosnowo"] = "U nas w Sosnowie las zaczyna się zaraz za stodołami. Grzybów nie brakuje.",
            ["Dąbrówka"] = "Do Dąbrówki daleko, ale u Ostrowskich krowy dają najwięcej mleka.",
            ["Bagnówka"] = "Bagnówka? Mleczpol jest tuż obok. Ale wolimy mleko od swoich.",
            ["Pasieki"] = "W Pasiekach zawsze były ule. Stąd nazwa.",
            ["Zabielsk"] = "W Zabielsku na rynku kupisz i sprzedasz wszystko, byle przed wieczorem.",
        };

        void Awake() => Instance = this;
        void OnDestroy() { GameController.HintHook -= Hint; GameController.ActionHook -= Action; if (Instance == this) Instance = null; }

        void Start()
        {
            if (!G || !MapInfo.Instance) { enabled = false; return; }
            Define();
            GameController.HintHook += Hint; GameController.ActionHook += Action;
        }

        // ---------- kto gdzie mieszka ----------
        void Define()
        {
            var map = MapInfo.Instance; int w = 0, m = 0, n = 0; var rnd = new System.Random(11);
            Person Add(string place, bool female)
            {
                string nm = female ? Women[w++ % Women.Length] : Men[m++ % Men.Length];
                var p = new Person { id = nm + " (" + place + ")", name = nm, female = female };
                var l = new List<string>(); if (Local.TryGetValue(place, out var loc)) l.Add(loc);
                for (int i = 0; i < 4; i++) l.Add(Common[(n * 5 + i * 3) % Common.Length]);
                if (n % 2 == 1 && l.Count > 1) { var t = l[0]; l[0] = l[1]; l[1] = t; }
                p.lines = l.Distinct().ToArray(); n++; _all.Add(p); return p;
            }
            foreach (var lab in map.labels)
            {
                if (lab.kind == 0 || lab.kind == 4)
                {
                    // spacer poboczem drogi przechodzącej przez miejscowość
                    var c = new Vector3(lab.pos.x, 0, lab.pos.y);
                    var road = map.roads.Where(r => r.points != null && r.points.Length > 3).OrderBy(r => r.points.Min(q => Flat(q - c)) + (r.name == "ulica " + lab.name ? -500f : 0f)).FirstOrDefault(); if (road == null) continue;
                    float reach = lab.kind == 0 ? 190f : 75f; var pts = road.points.Where(q => Flat(q - c) < reach).ToArray(); if (pts.Length < 4) continue;
                    int count = lab.kind == 0 ? 4 : 2;
                    for (int i = 0; i < count; i++)
                    {
                        var p = Add(lab.name, i % 2 == 0); float side = i % 2 == 0 ? 1f : -1f, off = (road.type == 0 ? 4.4f : 3.6f) + (i / 2) * 0.7f;
                        var path = new Vector3[pts.Length];
                        for (int k = 0; k < pts.Length; k++) { var d = pts[Mathf.Min(k + 1, pts.Length - 1)] - pts[Mathf.Max(k - 1, 0)]; d.y = 0; d.Normalize(); path[k] = pts[k] + new Vector3(d.z, 0, -d.x) * side * off; }
                        p.path = path; p.at = (int)(pts.Length * (i + 0.5f) / count); p.dir = i % 2 == 0 ? 1 : -1; p.home = p.pos = path[p.at];
                    }
                }
                else if (lab.kind == 1)
                {
                    // miasteczko: spacer wokół rynku, za straganami
                    for (int i = 0; i < 5; i++)
                    {
                        var p = Add(lab.name, i % 2 == 1); float r = 21f + (i % 3) * 2.2f; var path = new Vector3[25];
                        for (int k = 0; k < 25; k++) { float a = (k / 24f * 360f + i * 72f) * Mathf.Deg2Rad; path[k] = new Vector3(lab.pos.x + Mathf.Sin(a) * r, 0, lab.pos.y + Mathf.Cos(a) * r); }
                        p.path = path; p.at = 0; p.dir = i % 2 == 0 ? 1 : -1; p.home = p.pos = path[0];
                    }
                }
            }
            if (seats != null)
                for (int i = 0; i < seats.Length; i++)
                    if (seats[i]) { var p = Add("Zabielsk", i % 2 == 1); p.sits = true; p.home = p.pos = seats[i].position; p.seatRot = seats[i].rotation; }
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        // ---------- ruch ----------
        bool Awake_(Person p)
        {
            var d = DayCycle.Instance; if (!d) return true;
            float h = d.Hour; if (h < 5.5f || h > 21.5f) return false;
            return d.Rain < 0.5f || p.id == (_talking != null ? _talking.id : null);
        }

        void Update()
        {
            if (!G || !G.player) return;
            var me = G.PlayerPosition; AskSometimes();
            foreach (var p in _all)
            {
                float dist = Flat(p.pos - me); bool want = dist < spawnDistance && Awake_(p);
                if (want && !p.go) Spawn(p);
                else if (p.go && (dist > spawnDistance + 25f || (!want && dist > 25f))) { Destroy(p.go); p.go = null; }
                if (!p.go) { if (!p.sits) Drift(p, Time.deltaTime); continue; }
                Move(p, me);
            }
        }

        void Drift(Person p, float dt) { if (Time.time > p.idleUntil) Step(p, 1.2f * dt); }   // poza widokiem idzie „w pamięci”

        /// <summary>Przesunięcie po ścieżce; zwraca kierunek marszu.</summary>
        Vector3 Step(Person p, float dist)
        {
            var to = p.path[p.at] - p.pos; to.y = 0;
            if (to.magnitude < 0.6f)
            {
                p.at += p.dir;
                if (p.at < 0 || p.at >= p.path.Length) { p.dir = -p.dir; p.at = Mathf.Clamp(p.at, 0, p.path.Length - 1); }
                if (Random.value < 0.10f) p.idleUntil = Time.time + Random.Range(3f, 9f);
                to = p.path[p.at] - p.pos; to.y = 0;
            }
            var d = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward; p.pos += d * Mathf.Min(dist, to.magnitude); return d;
        }

        void Spawn(Person p)
        {
            var pf = p.female && femalePrefab ? femalePrefab : malePrefab; if (!pf) return;
            p.y = GroundY(p.pos, p.pos.y != 0 ? p.pos.y : 20f);
            p.go = Instantiate(pf, new Vector3(p.pos.x, p.y, p.pos.z), p.sits ? p.seatRot : Quaternion.identity, transform); p.go.name = "Mieszkaniec: " + p.name;
            foreach (var c in p.go.GetComponentsInChildren<Collider>()) Destroy(c);
            int seed = p.id.GetHashCode(); var rnd = new System.Random(seed); p.go.transform.localScale *= (p.female ? 0.93f : 0.97f) + (float)rnd.NextDouble() * 0.07f;
            var block = new MaterialPropertyBlock();
            var cloth = Color.HSVToRGB((float)rnd.NextDouble(), 0.22f + (float)rnd.NextDouble() * 0.3f, 0.72f + (float)rnd.NextDouble() * 0.28f);
            var hairs = new[] { new Color(0.30f, 0.20f, 0.12f), new Color(0.55f, 0.38f, 0.20f), new Color(0.72f, 0.71f, 0.69f), new Color(0.16f, 0.13f, 0.11f), new Color(0.62f, 0.33f, 0.16f) }; var hair = hairs[rnd.Next(hairs.Length)];
            foreach (var r in p.go.GetComponentsInChildren<Renderer>())
            {
                string mn = r.sharedMaterial ? r.sharedMaterial.name : ""; bool cl = mn.Contains("Peasant"), hr = mn.Contains("Hair"); if (!cl && !hr) continue;
                r.GetPropertyBlock(block); block.SetColor("_BaseColor", cl ? cloth : hair); r.SetPropertyBlock(block);
            }
            p.anim = p.go.GetComponentInChildren<Animator>();
            if (p.anim) { p.anim.applyRootMotion = false; p.anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; p.anim.SetBool(GroundedId, true); if (p.sits) p.anim.SetBool(SitId, true); p.anim.Update(0f); }
            if (!p.sits)
            {
                p.go.layer = 2; var cap = p.go.AddComponent<CapsuleCollider>(); cap.radius = 0.28f; cap.height = 1.7f; cap.center = Vector3.up * 0.88f;
                var rb = p.go.AddComponent<Rigidbody>(); rb.isKinematic = true;
            }
        }

        static float GroundY(Vector3 p, float near)
        {
            float best = float.NaN;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, near + 4f, p.z), Vector3.down, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                if (h.normal.y > 0.5f && (float.IsNaN(best) || Mathf.Abs(h.point.y - near) < Mathf.Abs(best - near))) best = h.point.y;
            return float.IsNaN(best) ? near : best;
        }

        void Move(Person p, Vector3 me)
        {
            var t = p.go.transform; float sp = 0f; var toMe = me - t.position; toMe.y = 0; float d = toMe.magnitude;
            bool talk = Time.time < p.talkUntil && d < 7f;
            if (!p.sits)
            {
                Vector3 face = Vector3.zero;
                if (talk || d < 1.5f) face = toMe;
                else if (Time.time > p.idleUntil)
                {
                    bool blocked = Vector3.Dot(t.forward, toMe.normalized) > 0.6f && d < 2.2f;   // nie wchodzi na gracza
                    if (!blocked) { sp = p.female ? 1.25f : 1.35f; face = Step(p, sp * Time.deltaTime); } else face = toMe;
                }
                else if (d < 5f) face = toMe;
                if (face.sqrMagnitude > 0.01f) t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(face), 200f * Time.deltaTime);
                if (d < 60f || Time.frameCount % 8 == 0) p.y = Mathf.MoveTowards(p.y, GroundY(p.pos, p.y), 4f * Time.deltaTime);
                t.position = new Vector3(p.pos.x, p.y, p.pos.z);
            }
            if (p.anim) { p.anim.SetFloat(SpeedId, sp, 0.18f, Time.deltaTime); p.anim.SetBool(TalkId, talk); }
        }

        // ---------- prośby ----------
        void AskSometimes()
        {
            if (Time.time < _nextAsk) return; _nextAsk = Time.time + 25f;
            var S = G.Sim.S; var p = S.players[GameController.Me]; if (!CareerSim.Active(p) || p.career.unitsSold < 2) return;
            // prośby osób, których już nie ma w danych (zmiana wersji), znikają
            S.life.favors.RemoveAll(f => _all.All(x => x.id != f.npc));
            if (S.life.favors.Count >= 2 || _all.Count == 0) return;
            bool town = S.life.favors.Any(f => f.npc.Contains("Zabielsk"));
            var pool = _all.Where(x => x.id.Contains("Zabielsk") != town && LifeSim.FavorOf(S, x.id) == null).ToList(); if (pool.Count == 0) return;
            var who = town ? pool.OrderBy(x => Flat(x.pos - G.PlayerPosition) + Random.value * 900f).First() : pool[Random.Range(0, pool.Count)];
            G.Run(new AskFavor(GameController.Me, who.id));
        }

        /// <summary>Kto teraz o coś prosi — do znaczników na mapie.</summary>
        public IEnumerable<(string who, Vector3 pos, FavorState favor)> Requests()
        {
            if (!G || G.Sim == null) yield break;
            foreach (var f in G.Sim.S.life.favors) { var p = _all.FirstOrDefault(x => x.id == f.npc); if (p != null) yield return (p.name, p.pos, f); }
        }

        // ---------- rozmowa ----------
        Person Near()
        {
            if (!G || !G.player || G.player.CurrentVehicle || G.player.OnBike) return null; var me = G.player.transform.position; Person best = null; float bd = talkReach;
            foreach (var p in _all) if (p.go) { float d = Flat(p.go.transform.position - me); if (d < bd) { bd = d; best = p; } }
            return best;
        }

        static string Want(FavorState f) => $"{f.qty} × {GameData.P((Product)f.product).Name}";

        string Hint()
        {
            var p = Near(); if (p == null) return null; var S = G.Sim.S; var f = LifeSim.FavorOf(S, p.id);
            if (f != null) return LifeSim.CanGive(S.players[GameController.Me], f) && BikeOk() ? $"F — daj: {p.name} ({Want(f)}, zapłata {Money.Zl(f.reward)} zł)" : $"{p.name} prosi o: {Want(f)} (zapłata {Money.Zl(f.reward)} zł)   ·   F — porozmawiaj";
            return $"F — porozmawiaj: {p.name}";
        }

        /// <summary>Towar jest w koszyku roweru, więc rower musi stać w pobliżu (albo towar jest w rękach).</summary>
        bool BikeOk()
        {
            var c = G.Sim.S.players[GameController.Me].career; if (c.hand >= 0) return true;
            return FarmerController.BikeDistance != null && FarmerController.BikeDistance() < 14f;
        }

        Result? Action()
        {
            var p = Near(); if (p == null) return null; var S = G.Sim.S; var me = S.players[GameController.Me]; var f = LifeSim.FavorOf(S, p.id);
            p.talkUntil = Time.time + 6f; _talking = p; _saysUntil = Time.time + 6.5f;
            bool first = !S.life.met.Contains(p.id); G.Run(new TalkTo(GameController.Me, p.id));
            if (f != null)
            {
                if (LifeSim.CanGive(me, f) && BikeOk())
                {
                    var r = G.Run(new GiveFavor(GameController.Me, p.id)); G.Act(ActionAnim.Kind.Podaje, 1.2f);
                    _says = p.female ? "Dziękuję! O to właśnie prosiłam. Proszę, należy się." : "Dziękuję! O to właśnie prosiłem. Proszę, należy się."; return r;
                }
                _says = LifeSim.CanGive(me, f) ? "Widzę, że masz towar w koszyku. Podjedź bliżej rowerem." : $"Dzień dobry! {(p.female ? "Szukam" : "Szukam")}: {Want(f)}. Dam {Money.Zl(f.reward)} zł, więcej niż na rynku.";
                return Result.Success("");
            }
            _says = (first ? $"Jestem {p.name}. " : "") + p.lines[p.line % p.lines.Length]; p.line++;
            return Result.Success("");
        }

        // ---------- dymki ----------
        void OnGUI()
        {
            var cam = Camera.main; if (!G || !G.player || !cam || G.player.InputBlocked) return;
            float k = Mathf.Clamp(Screen.width / 1500f, 0.7f, 1.8f);
            if (_name == null)
            {
                _name = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft }; _name.normal.textColor = new Color(0.16f, 0.42f, 0.80f);
                _text = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft }; _text.normal.textColor = new Color(0.2f, 0.16f, 0.12f);
                _mark = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            _name.fontSize = Mathf.RoundToInt(18 * k); _text.fontSize = Mathf.RoundToInt(18 * k); _mark.fontSize = Mathf.RoundToInt(34 * k);
            foreach (var p in _all)
            {
                if (!p.go || LifeSim.FavorOf(G.Sim.S, p.id) == null || Flat(p.go.transform.position - G.PlayerPosition) > 45f) continue;
                var s = cam.WorldToScreenPoint(p.go.transform.position + Vector3.up * 2.15f); if (s.z < 0.5f) continue;
                var r = new Rect(s.x - 20 * k, Screen.height - s.y - 40 * k, 40 * k, 44 * k); _mark.normal.textColor = new Color(0.25f, 0.15f, 0f); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), "!", _mark); _mark.normal.textColor = new Color(1f, 0.82f, 0.2f); GUI.Label(r, "!", _mark);
            }
            if (_talking == null || Time.time > _saysUntil || !_talking.go || Flat(_talking.go.transform.position - G.PlayerPosition) > 8f) { _talking = null; return; }
            float w = Mathf.Min(620 * k, Screen.width * 0.8f), hText = _text.CalcHeight(new GUIContent(_says), w - 40 * k), h = hText + 48 * k; var box = new Rect((Screen.width - w) / 2, Screen.height * 0.80f - h, w, h);
            var old = GUI.color; GUI.color = new Color(1f, 0.97f, 0.90f, 0.96f); GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, GUI.color, 0, 14 * k); GUI.color = old;
            GUI.Label(new Rect(box.x + 20 * k, box.y + 10 * k, w - 40 * k, 28 * k), _talking.name, _name); GUI.Label(new Rect(box.x + 20 * k, box.y + 36 * k, w - 40 * k, hText + 4), _says, _text);
        }

        // ---------- testy ----------
        public int Count => _all.Count; public int Visible => _all.Count(p => p.go);
        public Vector3? NearestVisible(Vector3 from) { var p = _all.Where(x => x.go).OrderBy(x => Flat(x.go.transform.position - from)).FirstOrDefault(); return p != null ? p.go.transform.position : (Vector3?)null; }
        public string Says => _says;
    }
}

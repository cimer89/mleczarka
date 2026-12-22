using System;
using System.Collections.Generic;
using System.Linq;

namespace Mleczarka.Core
{
    // =====================================================================
    //  Życie gminy: cele kariery, miejsca do odkrycia, znajomości i drobne przysługi mieszkańców, sen, pogoda.
    //  Wszystko w stanie gry (zapis), scena tylko pokazuje.
    // =====================================================================

    [Serializable]
    public class LifeState
    {
        public bool init;
        public List<string> found = new List<string>();     // odkryte miejsca
        public List<string> goals = new List<string>();     // ukończone cele kariery
        public List<string> met = new List<string>();       // poznani mieszkańcy
        public List<FavorState> favors = new List<FavorState>();
        public int favorsDone, nights;
        public double milked;                               // litry wydojone od własnych krów
        public int weatherSeed;
    }

    [Serializable]
    public class FavorState { public string npc; public int product, qty; public double reward; }

    public sealed class PlaceDef { public string Id, Name, Fact; public double Reward = 15; }
    public sealed class GoalDef { public string Id, Title, Hint; public double Reward; public Func<GameState, PlayerState, (double have, double need)> Progress; }
    public enum WeatherKind { Pogodnie, Pochmurno, Deszcz, Mgla }

    public static class LifeData
    {
        public static readonly PlaceDef[] Places =
        {
            new PlaceDef { Id = "wiatrak", Name = "Wiatrak koźlak", Reward = 25, Fact = "W koźlaku cały budynek stoi na jednym słupie. Młynarz obracał go dyszlem do wiatru." },
            new PlaceDef { Id = "gniazdo", Name = "Bocianie gniazdo", Reward = 15, Fact = "Bociany wracają co roku do tego samego gniazda i je dobudowują. Stare gniazdo może ważyć kilkaset kilogramów." },
            new PlaceDef { Id = "pasieka", Name = "Pasieka", Reward = 15, Fact = "Pszczoły oblatują łąki w promieniu kilku kilometrów. Łąka pełna kwiatów to dobry miód i dobre mleko." },
            new PlaceDef { Id = "wieza", Name = "Wieża widokowa", Reward = 25, Fact = "Z góry widać rynek w Zabielsku i pola wokół. Wieże widokowe pomagają wypatrzyć pożar lasu." },
            new PlaceDef { Id = "ognisko", Name = "Polana z ogniskiem", Reward = 15, Fact = "Ser z owczego albo krowiego mleka podgrzany nad ogniskiem robi się miękki i ciągnie się." },
            new PlaceDef { Id = "dab", Name = "Stary dąb", Reward = 20, Fact = "Dęby żyją kilkaset lat. Najstarsze w Polsce mają ponad 700." },
            new PlaceDef { Id = "most", Name = "Most na Olszówce", Reward = 15, Fact = "Dawniej mleko chłodzono w zimnej wodzie: bańki wstawiało się do studni albo do strumienia." },
            new PlaceDef { Id = "kapliczka", Name = "Kapliczka w Zarzeczu", Reward = 15, Fact = "Kapliczki stawiano na rozstajach i końcach wsi. Były też drogowskazem dla podróżnych." },
            new PlaceDef { Id = "zuraw", Name = "Studnia z żurawiem", Reward = 15, Fact = "Żuraw to dźwignia: ciężar na końcu belki pomaga podnieść pełne wiadro." },
            new PlaceDef { Id = "konie", Name = "Łąka z końmi", Reward = 15, Fact = "Zanim pojawiły się cysterny, mleko do mleczarni woził wóz zaprzężony w konia." },
        };
        public static PlaceDef Place(string id) => Places.FirstOrDefault(p => p.Id == id);

        static (double, double) Own(PlayerState p, string id) => (p.career.owned.Contains(id) ? 1 : 0, 1);
        /// <summary>Kolejne cele kariery: prowadzą od pierwszego udoju do hali i dają nagrody na następny zakup.</summary>
        public static readonly GoalDef[] Goals =
        {
            new GoalDef { Id = "udoj", Title = "Wydój Krasulę", Hint = "Krowa pasie się za kuchnią. Podejdź i przytrzymaj F.", Reward = 10, Progress = (s, p) => (s.life.milked, 6) },
            new GoalDef { Id = "twarog", Title = "Zrób pierwszy twaróg", Hint = "Letnia kuchnia, garnek: wybierz twaróg i naciśnij Q.", Reward = 15, Progress = (s, p) => (p.made[(int)Product.Twarog], 1) },
            new GoalDef { Id = "sprzedaz", Title = "Sprzedaj 2 produkty na rynku", Hint = "F w domu pakuje koszyk. Na rynku weź towar z roweru (F) i podaj klientowi (F).", Reward = 20, Progress = (s, p) => (p.career.unitsSold, 2) },
            new GoalDef { Id = "sasiad", Title = "Porozmawiaj z mieszkańcem", Hint = "Podejdź do kogoś na rynku albo we wsi i naciśnij F.", Reward = 15, Progress = (s, p) => (s.life.met.Count, 1) },
            new GoalDef { Id = "maselnica", Title = "Kup maselnicę", Hint = "K — rozwój. Masło robi się ze śmietanki.", Reward = 20, Progress = (s, p) => Own(p, "maselnica") },
            new GoalDef { Id = "odkryj1", Title = "Znajdź ciekawe miejsce", Hint = "Na mapie (M) są znaki zapytania. Najbliższe jest niedaleko rynku.", Reward = 20, Progress = (s, p) => (s.life.found.Count, 1) },
            new GoalDef { Id = "maslo", Title = "Zrób 2 kostki masła", Hint = "Lodówka: zbierz śmietankę. Potem maselnica.", Reward = 25, Progress = (s, p) => (p.made[(int)Product.Maslo], 2) },
            new GoalDef { Id = "garnek", Title = "Kup duży garnek", Hint = "K — rozwój. Partie po 6 sztuk zamiast 2.", Reward = 40, Progress = (s, p) => Own(p, "garnek_duzy") },
            new GoalDef { Id = "przysluga", Title = "Spełnij prośbę mieszkańca", Hint = "Mieszkańcy z wykrzyknikiem nad głową proszą o produkt i płacą więcej niż rynek.", Reward = 40, Progress = (s, p) => (s.life.favorsDone, 1) },
            new GoalDef { Id = "sprzedaz20", Title = "Sprzedaj 20 produktów", Hint = "Różne produkty trzymają lepszą cenę niż jeden.", Reward = 60, Progress = (s, p) => (p.career.unitsSold, 20) },
            new GoalDef { Id = "przyczepka", Title = "Kup przyczepkę rowerową", Hint = "K — rozwój. Więcej mleka i towaru w jednej trasie.", Reward = 60, Progress = (s, p) => Own(p, "przyczepka") },
            new GoalDef { Id = "odkryj4", Title = "Odkryj 4 ciekawe miejsca", Hint = "Szukaj znaków zapytania na mapie (M).", Reward = 80, Progress = (s, p) => (s.life.found.Count, 4) },
            new GoalDef { Id = "ser", Title = "Zrób pierwszy ser żółty", Hint = "Potrzebna prasa do sera (K — rozwój).", Reward = 100, Progress = (s, p) => (p.made[(int)Product.Ser], 1) },
            new GoalDef { Id = "sprzedaz60", Title = "Sprzedaj 60 produktów", Hint = "Własny stragan podnosi ceny o 15%.", Reward = 150, Progress = (s, p) => (p.career.unitsSold, 60) },
            new GoalDef { Id = "przysluga5", Title = "Spełnij 5 próśb mieszkańców", Hint = "Zaglądaj do wsi. Prośby zmieniają się co jakiś czas.", Reward = 150, Progress = (s, p) => (s.life.favorsDone, 5) },
            new GoalDef { Id = "dostawczak", Title = "Kup dostawczaka", Hint = "K — rozwój. Otwiera duże zamówienia ze szkoły, sklepu i hotelu.", Reward = 200, Progress = (s, p) => Own(p, "dostawczak") },
            new GoalDef { Id = "zamowienie", Title = "Dowieź 3 zamówienia", Hint = "O — zamówienia. Towar ładujesz przy domu (F).", Reward = 250, Progress = (s, p) => (p.delivered, 3) },
            new GoalDef { Id = "cysterna", Title = "Kup cysternę", Hint = "K — rozwój. Umowy z gospodarzami i mleko w hurcie.", Reward = 300, Progress = (s, p) => Own(p, "cysterna") },
            new GoalDef { Id = "odkryj_all", Title = "Odkryj wszystkie ciekawe miejsca", Hint = "Szukaj znaków zapytania na mapie (M).", Reward = 300, Progress = (s, p) => (s.life.found.Count, Places.Length) },
            new GoalDef { Id = "hala", Title = "Kup halę mleczarni", Hint = "K — rozwój. Od letniej kuchni do prawdziwej mleczarni.", Reward = 500, Progress = (s, p) => Own(p, "hala") },
        };
    }

    public static class LifeSim
    {
        public const int MaxFavors = 3;

        public static void Ensure(GameState S)
        {
            if (S.life == null) S.life = new LifeState();
            var l = S.life;
            if (l.found == null) l.found = new List<string>();
            if (l.goals == null) l.goals = new List<string>();
            if (l.met == null) l.met = new List<string>();
            if (l.favors == null) l.favors = new List<FavorState>();
            if (l.init) return;
            l.init = true; if (l.weatherSeed == 0) l.weatherSeed = (int)(S.rng % 100000) + 1;
            // stary zapis kariery: to, co gracz już osiągnął, odhaczamy bez wypłaty nagród naraz
            if (S.t > 0 && S.players.Count > 0 && CareerSim.Active(S.players[0]))
            {
                var p = S.players[0];
                if (p.career.unitsSold > 0) l.milked = Math.Max(l.milked, 6);
                foreach (var g in LifeData.Goals) if (Met(S, p, g) && !l.goals.Contains(g.Id)) l.goals.Add(g.Id);
            }
        }

        static bool Met(GameState S, PlayerState p, GoalDef g) { var (h, n) = g.Progress(S, p); return h + 1e-6 >= n; }
        public static GoalDef Current(GameState S) => S.players.Count == 0 || !CareerSim.Active(S.players[0]) ? null : LifeData.Goals.FirstOrDefault(g => !S.life.goals.Contains(g.Id));

        /// <summary>Cele zaliczają się po kolei; nagroda od razu na konto.</summary>
        public static void Tick(Simulation sim)
        {
            var S = sim.S; var g = Current(S); if (g == null) return;
            var p = S.players[0]; if (!Met(S, p, g)) return;
            S.life.goals.Add(g.Id); p.money = Money.M2(p.money + g.Reward); p.earned += g.Reward;
            sim.EmitEvent("goalDone", p.id, -1, g.Reward, g.Title);
        }

        public static Result Discover(Simulation sim, int pid, string id)
        {
            var S = sim.S; var d = LifeData.Place(id); if (d == null) return Result.Fail("Nie ma takiego miejsca.");
            if (S.life.found.Contains(id)) return Result.Fail("Już znasz to miejsce.");
            var p = S.players[pid]; S.life.found.Add(id);
            p.money = Money.M2(p.money + d.Reward); p.earned += d.Reward;
            sim.EmitEvent("discovered", pid, -1, d.Reward, id);
            return Result.Success($"Odkryto: {d.Name} (+{Money.Zl(d.Reward)} zł)");
        }

        public static FavorState FavorOf(GameState S, string npc) => S.life.favors.FirstOrDefault(f => f.npc == npc);

        /// <summary>Rozmowa: zapamiętuje znajomość.</summary>
        public static Result Talk(Simulation sim, int pid, string npc)
        {
            if (!sim.S.life.met.Contains(npc)) sim.S.life.met.Add(npc);
            return Result.Success();
        }

        /// <summary>Mieszkaniec prosi o produkt, który gracz umie już zrobić (kariera; najwyżej MaxFavors próśb naraz).</summary>
        public static Result Ask(Simulation sim, int pid, string npc)
        {
            var S = sim.S; var p = S.players[pid];
            if (!CareerSim.Active(p) || FavorOf(S, npc) != null || S.life.favors.Count >= MaxFavors) return Result.Fail("");
            var can = CareerData.Recipes.Where(r => r.Product >= 0 && (r.Needs == null || p.career.owned.Contains(r.Needs))).ToArray();
            var rec = Rng.Pick(S, can);
            int qty = rec.Product == (int)Product.Ser ? 1 : Rng.Range(S, 1, CareerSim.MaxBatch(p) > 2 ? 4 : 2);
            S.life.favors.Add(new FavorState { npc = npc, product = rec.Product, qty = qty, reward = Math.Round(CareerData.Price((Product)rec.Product) * qty * 1.5 + 6) });
            return Result.Success();
        }

        static int Available(CareerState c, int pr) => c.basket[pr] + (c.hand == pr ? Math.Max(1, c.handQty) : 0);
        public static bool CanGive(PlayerState p, FavorState f) => f != null && Available(p.career, f.product) >= f.qty;

        public static Result Give(Simulation sim, int pid, string npc)
        {
            var S = sim.S; var p = S.players[pid]; var c = p.career; var f = FavorOf(S, npc);
            if (f == null) return Result.Fail("Ta osoba o nic teraz nie prosi.");
            string name = GameData.P((Product)f.product).Name;
            if (!CanGive(p, f)) return Result.Fail($"Prośba: {f.qty} × {name}. Masz przy sobie {Available(c, f.product)}.");
            int left = f.qty;
            if (c.hand == f.product) { int n = Math.Min(left, Math.Max(1, c.handQty)); left -= n; c.handQty = Math.Max(1, c.handQty) - n; if (c.handQty <= 0) { c.hand = -1; c.handQty = 0; } }
            c.basket[f.product] -= left;
            S.life.favors.Remove(f); S.life.favorsDone++; p.rep++;
            p.money = Money.M2(p.money + f.reward); p.earned += f.reward;
            sim.EmitEvent("favorDone", pid, f.product, f.reward, npc);
            return Result.Success($"Oddano {f.qty} × {name}: +{Money.Zl(f.reward)} zł, +1 reputacji.");
        }

        // ---------- sen ----------
        static double Hour(double t) => (GameConfig.StartHour + t / (GameConfig.DaySeconds / 24)) % 24;
        /// <summary>Ile sekund symulacji potrwa sen: wieczorem i w nocy do 6:00, w dzień dwugodzinna drzemka.</summary>
        public static double SleepSeconds(GameState S)
        {
            double h = Hour(S.t), hs = GameConfig.DaySeconds / 24;
            if (h >= 19 || h < 5) return ((6 - h + 24) % 24) * hs;
            return 2 * hs;
        }
        public static bool NightSleep(GameState S) { double h = Hour(S.t); return h >= 19 || h < 5; }

        // ---------- pogoda: ta sama w zapisie, bez stanu do pilnowania ----------
        public static WeatherKind Weather(GameState S)
        {
            double hours = GameConfig.StartHour + S.t / (GameConfig.DaySeconds / 24);
            int slot = (int)Math.Floor(hours / 4), slotOfDay = slot % 6;
            if (slot < 5) return WeatherKind.Pogodnie;                  // pierwszy dzień zawsze pogodny
            uint x = (uint)(slot * 2654435761u) ^ (uint)(S.life.weatherSeed * 40503);
            x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16;
            double r = x / 4294967296.0;
            if (slotOfDay == 1 && r > 0.82) return WeatherKind.Mgla;    // mgła tylko nad ranem (4–8)
            return r < 0.58 ? WeatherKind.Pogodnie : r < 0.80 ? WeatherKind.Pochmurno : WeatherKind.Deszcz;
        }
    }

    public sealed class DiscoverPlace : Cmd { public readonly string Id; public DiscoverPlace(int pid, string id) : base(pid) { Id = id; } public override Result Execute(Simulation s) => LifeSim.Discover(s, PlayerId, Id); }
    public sealed class TalkTo : Cmd { public readonly string Npc; public TalkTo(int pid, string npc) : base(pid) { Npc = npc; } public override Result Execute(Simulation s) => LifeSim.Talk(s, PlayerId, Npc); }
    public sealed class AskFavor : Cmd { public readonly string Npc; public AskFavor(int pid, string npc) : base(pid) { Npc = npc; } public override Result Execute(Simulation s) => LifeSim.Ask(s, PlayerId, Npc); }
    public sealed class GiveFavor : Cmd { public readonly string Npc; public GiveFavor(int pid, string npc) : base(pid) { Npc = npc; } public override Result Execute(Simulation s) => LifeSim.Give(s, PlayerId, Npc); }
}

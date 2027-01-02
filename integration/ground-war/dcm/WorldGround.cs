using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// Ground missions (core/GroundSim.cs) in Dynamic Campaign Mod's campaign, in
// Global Command Operations only.
//
// Who holds the ground is DCM's to say: its land war where it has one, and the
// sides of the nations everywhere else. An airfield or a port that is taken
// becomes a base of the campaign like any other, so aircraft and ships can use
// it; a base of GCO that is taken by road goes through DCM's own capture, with
// its squadrons, ships in port and messages. Nothing of GCO's own is changed.
internal static partial class WorldGround
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.missions", Feature = "the GCO ground missions";
    private static bool on, stopped;
    internal static bool Running => on && !stopped;
    internal static string Folder = Path.Combine(Path.GetDirectoryName(typeof(WorldGround).Assembly.Location) ?? ".", "ground"); // the data files; a test may say otherwise

    private static FieldInfo sidesOf, sideId, sideNations, simInvasions, simFronts, map, cellNeighbours, owners, squadrons, squadronSide, squadronBase, airframes, taskForces, moverSide, moverPosition, capturedAt, points, mode, bounds, westOf,
        bId, bName, bSide, bNation, bKind, bLat, bLon, bIncome, bCapacity, bNotObjective, bWeight, bField, fUnit, fHeading, fLat, fLon;
    private static PropertyInfo session;
    private static MethodInfo cellAt, cellOwner, capture, garrisonUnits, lostAt, setOwner, read, stopsAs, rankIndex, isPlayerSide, commands, hisBase, careerOn;
    private static object airBase, port, minor;
    // How the campaign takes each kind of news: what it stops a fast-forward as, and whether it pauses the running clock too.
    private static Dictionary<GroundNews, (object As, bool Alert)> newsAs;
    private static Type groundUnits, fieldType;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO ground missions stopped; the campaign goes on without them", ex);
    }

    internal static void Bind(Assembly a)
    {
        Dcm.Bind(a); WorldPace.Bind(a);
        Type T(string n) => Dcm.T(a, n);
        FieldInfo F(Type t, string n, Type e = null) => Dcm.F(t, n, e);
        MethodInfo M(Type t, string n, Type r, params Type[] p) => Dcm.M(t, n, r, p);
        Type text = typeof(string), number = typeof(double), none = typeof(void), whole = typeof(int);
        Type side = T("Data.SideDefinition"), invasions = T("Sim.Invasions"), land = T("Sim.LandFronts"), landMap = T("Sim.LandMap"), cell = T("Sim.LandCell"), squadron = T("State.Squadron"), kind = T("Data.BaseKind"), weight = T("Data.BaseWeight"),
            save = T("State.CampaignSave"), message = T("State.SideMessage"), stop = T("State.FastForwardStop");
        fieldType = T("Data.FieldDefinition"); groundUnits = Dcm.List(T("State.GroundUnit"));
        bounds = F(Dcm.Definition, "bounds"); westOf = F(bounds.FieldType, "lonMin", number);
        sidesOf = F(Dcm.Definition, "sides", Dcm.List(side)); sideId = F(side, "id", text); sideNations = F(side, "nations", typeof(List<string>));
        simInvasions = F(Dcm.Sim, "Invasions", invasions); simFronts = F(Dcm.Sim, "Fronts", land); map = F(land, "Map", landMap);
        owners = F(Dcm.State, "BaseOwner", typeof(Dictionary<string, string>)); squadrons = F(Dcm.State, "Squadrons", Dcm.List(squadron)); squadronSide = F(squadron, "SideId", text); squadronBase = F(squadron, "BaseId", text); airframes = F(squadron, "Airframes");
        capturedAt = F(Dcm.State, "CapturedAt", typeof(Dictionary<string, DateTime>)); points = F(Dcm.State, "Points", typeof(Dictionary<string, int>)); mode = F(Dcm.State, "Mode");
        Type b = Dcm.Base;
        bId = Dcm.BaseId; bName = Dcm.BaseName; bKind = Dcm.BaseKind; bSide = F(b, "side", text); bNation = F(b, "nation", text); bLat = F(b, "lat", number); bLon = F(b, "lon", number); bIncome = F(b, "income", whole); bCapacity = F(b, "aircraftCapacity", whole);
        bNotObjective = F(b, "notObjectiveFor", typeof(List<string>)); bWeight = F(b, "weight", Dcm.Maybe(weight)); bField = F(b, "field", fieldType); fUnit = F(fieldType, "unit", text); fHeading = F(fieldType, "heading", typeof(double?)); fLat = F(fieldType, "lat", typeof(double?)); fLon = F(fieldType, "lon", typeof(double?));
        airBase = Enum.Parse(kind, "AirBase"); port = Enum.Parse(kind, "Port"); minor = Enum.Parse(weight, "Minor");
        newsAs = new[] { (GroundNews.Repelled, "BaseAttacked", false), (GroundNews.Ours, "LandingAshore", false), (GroundNews.Failed, "LandingBeaten", false), (GroundNews.Battle, "ImportantBattle", false), (GroundNews.Ask, "Decision", true), (GroundNews.Seen, "IntelWarning", true), (GroundNews.Lost, "BaseLost", true) }
            .ToDictionary(x => x.Item1, x => (Enum.Parse(stop, x.Item2), x.Item3));
        cellNeighbours = F(cell, "Neighbours", cell.MakeArrayType()); cellAt = M(landMap, "CellAt", cell, number, number); cellOwner = M(land, "OwnerOf", text, cell);
        capture = M(invasions, "Capture", none, b, text, groundUnits, invasions.GetNestedType("FrontFall", Api.All) ?? throw new MissingMemberException(invasions.FullName, "FrontFall"), T("State.TaskForce")); garrisonUnits = M(invasions, "GarrisonUnits", typeof(List<string>), b); lostAt = M(invasions, "LostAt", typeof(Dictionary<string, int>), b);
        setOwner = M(Dcm.State, "SetOwner", none, text, text); isPlayerSide = M(Dcm.State, "IsPlayerSide", typeof(bool), text); stopsAs = M(message, "Stops", message, stop, typeof(bool)); rankIndex = M(T("Sim.PlayerCommander"), "RankIndex", whole, Dcm.State);
        Type mover = T("State.Mover"); taskForces = F(Dcm.State, "TaskForces", Dcm.List(T("State.TaskForce"))); moverSide = F(mover, "SideId", text); moverPosition = F(mover, "Position", Dcm.Point);
        commands = M(T("Sim.Career"), "Commands", typeof(bool), Dcm.State, mover); careerOn = M(T("Sim.Career"), "On", typeof(bool), Dcm.State); hisBase = M(T("Sim.CommandMarkers"), "HisBase", typeof(bool), Dcm.State, text);
        var header = save.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(save.FullName, "Header");
        session = Api.Type(a, "DynamicCampaignMod.Game.Session.CampaignSession").GetProperty("Sim", Api.All) ?? throw new MissingMemberException("CampaignSession", "Sim");
        BindGates(a);
        read = M(save, "Read", Dcm.State, text, Dcm.Definition, header.MakeByRefType(), text.MakeByRefType());
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused) { Api.Log("GCO ground missions not installed: " + refused); return; }
        Bind(a);
        foreach (string f in new[] { "roads.bin", "rail.bin", "places.tsv", "gates.tsv" }) if (!File.Exists(Path.Combine(Folder, f))) throw new FileNotFoundException("the ground war's data", Path.Combine(Folder, f));
        Api.Hooks(read, typeof(WorldGround), nameof(BeforeRead), null, HarmonyId);
        Api.Postfix(Dcm.Advance, typeof(WorldGround), nameof(AfterAdvance), HarmonyId);
        on = true;
        BridgeSite.Open(a);
        if (WantGates) OpenGates(a);
        System.Threading.Tasks.Task.Run(() => { try { _ = Roads; _ = Rails; } catch (Exception) { } }); // read again, and reported, where they are needed
        Api.Log("GCO ground missions installed: troops by road, rail and air to " + Places.Count(p => p.Kind != "base").ToString("#,0") + " real places (F11, Orders)");
    }

    // ---- The data, read once ------------------------------------------------------------------

    private static readonly Lazy<GroundRoads> roads = new Lazy<GroundRoads>(() => GroundRoads.Read(File.ReadAllBytes(Path.Combine(Folder, "roads.bin")))), rails = new Lazy<GroundRoads>(() => GroundRoads.Read(File.ReadAllBytes(Path.Combine(Folder, "rail.bin"))));
    private static readonly Lazy<List<Place>> places = new Lazy<List<Place>>(() => Place.Read(File.ReadAllText(Path.Combine(Folder, "places.tsv"))));
    internal static GroundRoads Roads => roads.Value;
    internal static GroundRoads Rails => rails.Value;
    internal static List<Place> Places => places.Value;
    private static readonly Lazy<List<Gate>> gates = new Lazy<List<Gate>>(() => Gate.Read(File.ReadAllText(Path.Combine(Folder, "gates.tsv"))));

    // ---- One campaign -----------------------------------------------------------------------------

    internal sealed partial class Theatre : IWorld
    {
        internal object Game, State, Definition;
        internal GroundSim Sim;
        internal GroundWar War;
        internal Pace Pace;
        private readonly List<Place> bases = new List<Place>();
        private readonly Dictionary<string, object> defined = new Dictionary<string, object>(StringComparer.Ordinal); // DCM's own records, by id
        private readonly Dictionary<string, string> sideOf = new Dictionary<string, string>(StringComparer.Ordinal);
        private Dictionary<string, string> owner;
        private object fronts, landMap;
        private readonly Dictionary<string, double> garrison = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<(double Lat, double Lon, string Side)> fields = new List<(double, double, string)>();
        private DateTime day, lined;

        public string Seed { get; private set; }
        public IReadOnlyList<Place> Bases => bases;
        internal string Player => Dcm.Player.GetValue(State) as string;

        internal Theatre(object game, object state)
        {
            Game = game; State = state; Definition = Dcm.DefinitionOf.GetValue(state);
            var record = Dcm.Record(state); War = record.War; Pace = record.Pace;
            Seed = CampaignScore.Text(WorldScore.ScoreOf(state).Since);
            fronts = simFronts.GetValue(game); landMap = fronts == null ? null : map.GetValue(fronts);
            owner = (Dictionary<string, string>)owners.GetValue(state);
            var known = new HashSet<string>(WorldGround.Places.Where(p => p.Kind != "base").Select(p => p.Id));
            foreach (object b in Dcm.Each(Dcm.Bases.GetValue(Definition)))
            {
                string id = (string)bId.GetValue(b); defined[id] = b;
                if (known.Contains(id)) continue;
                double lo = (double)bLon.GetValue(b);
                bases.Add(new Place { Base = true, Id = id, Name = (string)bName.GetValue(b), Nation = (string)bNation.GetValue(b), Kind = bKind.GetValue(b).ToString(), Lat = (double)bLat.GetValue(b), Lon = lo > 180 ? lo - 360 : lo, Runway = bKind.GetValue(b).Equals(airBase) ? 2500 : 0, Worth = 7 });
            }
            Refresh(); Lines();
            Sim = new GroundSim(WorldGround.Roads, Rails, WorldGround.Places, this, War);
            if (!Trains) Sim.Trains = side => false;
            if (Commanders != "1") Sim.Helps = side => Commanders == "2" && side == Player;
            if (WantGates) { Sim.Gates = gates.Value; Sim.Station = p => StationAt(p) != null; }
        }

        // Once a day: who is in the war, how strong the garrisons are and where aircraft stand.
        private void Refresh()
        {
            sideOf.Clear(); garrison.Clear(); fields.Clear(); day = Dcm.Time(State).Date;
            foreach (object s in Dcm.Each(sidesOf.GetValue(Definition))) foreach (string n in (List<string>)sideNations.GetValue(s)) sideOf[n] = (string)sideId.GetValue(s);
            var flying = new HashSet<string>(Dcm.Each(squadrons.GetValue(State)).Where(s => ((ICollection)airframes.GetValue(s)).Count > 0).Select(s => squadronSide.GetValue(s) + "|" + squadronBase.GetValue(s)));
            foreach (var b in bases) if (b.Kind == "AirBase" && owner.TryGetValue(b.Id, out string held) && flying.Contains(held + "|" + b.Id)) fields.Add((b.Lat, b.Lon, held));
        }

        // A country that is in nobody's camp takes the other side's as soon as troops have gone in.
        public string SideOf(string nation) => nation == null ? null : sideOf.TryGetValue(nation, out string s) ? s : War.Entered.TryGetValue(nation, out string by) ? GroundSim.Other(by) : null;
        // The nation that runs a place as a base of the campaign: its own, and in a country that is no nation of GCO's war the one whose troops came.
        private string Runs(Place p, string side, string nation) => sideOf.ContainsKey(p.Nation) ? p.Nation : Sim.Host(p.Nation, p.Lat, p.Lon) is Place h && SideOf(h.Nation) == side ? h.Nation : nation != null && SideOf(nation) == side && sideOf.ContainsKey(nation) ? nation : new[] { "US", "Russia", "China" }.Concat(sideOf.Keys).First(n => sideOf.TryGetValue(n, out string s) && s == side);
        public string HolderOf(Place p) => owner.TryGetValue(p.Id, out string s) ? s : p.Base ? null : War.At(p.Id)?.Side ?? Ground(p.Lat, p.Lon, p.Nation);
        public string Ground(double lat, double lon, string nation)
        {
            if (landMap != null && cellAt.Invoke(landMap, new object[] { lat, lon }) is object cell && cellOwner.Invoke(fronts, new[] { cell }) is string side) return side;
            return SideOf(nation);
        }
        // The divisions of the land war hold the cell they stand in and, as DCM counts it, screen those beside it.
        public bool Army(double lat, double lon, string side) => landMap != null && side != null && cellAt.Invoke(landMap, new object[] { lat, lon }) is object cell && lines.Contains(side + WorldPace.CellId(cell));
        private readonly HashSet<string> lines = new HashSet<string>(StringComparer.Ordinal);
        private void Lines()
        {
            lines.Clear(); if (landMap == null) return;
            foreach (var (side, cell) in WorldPace.Standing(State, landMap))
            {
                lines.Add(side + WorldPace.CellId(cell));
                foreach (object n in (Array)cellNeighbours.GetValue(cell)) if (cellOwner.Invoke(fronts, new[] { n }) as string == side) lines.Add(side + WorldPace.CellId(n));
            }
        }
        public double Garrison(Place p)
        {
            if (garrison.TryGetValue(p.Id, out double n)) return n;
            int units = 4;
            if (defined.TryGetValue(p.Id, out object b))
            {
                object invasions = simInvasions.GetValue(Game); var there = WorldAttack.Plain(() => (List<string>)garrisonUnits.Invoke(invasions, new[] { b })); var gone = Gone(b);
                units = there.GroupBy(u => u).Sum(g => Math.Max(0, g.Count() - (gone.TryGetValue(g.Key, out int fell) ? fell : 0)));
            }
            return garrison[p.Id] = Math.Max(0.5, units / 4.0); // four or five vehicles stand for a battalion in DCM
        }
        public int Guns(double lat, double lon, string side)
        {
            int theirs = 0, ours = 0;
            foreach (var f in fields) if (Math.Abs(f.Lat - lat) < 4.6 && GroundRoads.Km(lat, lon, f.Lat, f.Lon) < 500) { if (f.Side == side) ours++; else theirs++; }
            return theirs == 0 ? 0 : Math.Max(1, Math.Min(6, 1 + theirs - ours / 2)); // ours keep some of them busy, never all
        }
        public bool Handles(GroundWar.Mission m, Place at) => WorldAttack.Raise(this, m, at);
        internal HashSet<string> Known;                               // the divisions there were an hour ago (WorldDivisions.cs)
        internal readonly HashSet<int> Raised = new HashSet<int>();   // the missions whose battle was put to the player
        // DCM's record of a place, as a base of whoever holds it now.
        internal object Real(Place p, GroundWar.Mission m)
        {
            if (!defined.ContainsKey(p.Id)) { string side = Sim.Holder(p) ?? GroundSim.Other(m.Side); Found(this, p, side, Runs(p, side, null)); }
            return defined.TryGetValue(p.Id, out object b) ? b : null;
        }
        internal Dictionary<string, int> Gone(object b) => (Dictionary<string, int>)lostAt.Invoke(simInvasions.GetValue(Game), new[] { b });
        internal void Counted(Place p) => garrison.Remove(p.Id);
        // Under the player's command: every place of a theatre commander's side; in a career his own bases, and what lies nearest to one of them.
        internal bool His(Place p)
        {
            if (!(bool)careerOn.Invoke(null, new[] { State })) return true;
            string id = p.Base || defined.ContainsKey(p.Id) && (bool)hisBase.Invoke(null, new object[] { State, p.Id }) ? p.Id : bases.Where(b => owner.TryGetValue(b.Id, out string s) && s == Player).OrderBy(b => b.Km(p)).FirstOrDefault()?.Id;
            return id != null && (bool)hisBase.Invoke(null, new object[] { State, id });
        }

        public void Captured(Place p, string side, GroundWar.Mission m)
        {
            garrison.Remove(p.Id);
            if (p.Kind != "fuel" && !defined.ContainsKey(p.Id)) Found(this, p, side, Runs(p, side, m?.Nation));
            else if (defined.TryGetValue(p.Id, out object b)) { if (HolderOf(p) != side) capture.Invoke(simInvasions.GetValue(Game), new[] { b, side, Activator.CreateInstance(groundUnits), null, null }); }
        }

        public void Lost(Place p, string side, string why)
        {
            string home = SideOf(p.Nation) ?? GroundSim.Other(side);
            if (defined.TryGetValue(p.Id, out object b) && home != side) capture.Invoke(simInvasions.GetValue(Game), new[] { b, home, Activator.CreateInstance(groundUnits), null, null });
        }

        public void Entered(Place p, string side) => WorldScore.Change(State, s => s.Invade(side, p.Nation, GroundSim.Country(p), Dcm.Time(State)));

        public void Tell(string side, string what, Place at, double lat, double lon, GroundNews news)
        {
            if (!(bool)isPlayerSide.Invoke(State, new object[] { side })) return;
            bool stops = news != GroundNews.Plain && (Sim.About?.Own == true || at == null || His(at));
            object said = Dcm.Tell(State, side, what, "Landing", stops && newsAs[news].Alert ? Dcm.Alert : Dcm.Notice, Dcm.Spot(lat, AsDrawn(lon)));
            if (stops) stopsAs.Invoke(said, new[] { newsAs[news].As, false });
        }

        // GCO counts its longitudes as its map is drawn: some lie beyond 180.
        private Func<double, double> drawn;
        internal double AsDrawn(double lon) => (drawn ??= Drawn(Definition))(lon);

        // For the page: bases of a side near the player's own forces, the nearest first.
        internal List<Place> Within(string side, double nm)
        {
            string player = Player; var near = new List<(double Lat, double Lon)>(); var all = Dcm.Each(taskForces.GetValue(State)).Where(f => (string)moverSide.GetValue(f) == player).ToList();
            foreach (object f in all) if ((bool)commands.Invoke(null, new[] { State, f })) near.Add(Dcm.At(moverPosition.GetValue(f)));
            foreach (var b in bases) if ((bool)hisBase.Invoke(null, new object[] { State, b.Id })) near.Add((b.Lat, b.Lon));
            if (near.Count == 0) foreach (object f in all) near.Add(Dcm.At(moverPosition.GetValue(f)));
            double Off(Place b) => near.Count == 0 ? 0 : near.Min(n => WorldScore.Miles(n.Lat, n.Lon, b.Lat, b.Lon));
            return bases.Concat(War.Places.Where(h => h.Side == side).Select(h => Sim.At(h.Place)).Where(p => p != null && !p.Base)).Where(b => HolderOf(b) == side).Select(b => (b, nm: Off(b))).Where(x => x.nm <= nm).OrderBy(x => x.nm).Select(x => x.b).ToList();
        }
        // How far the nearest place of the enemy's is from a base, as the crow flies; worked out once a day.
        private readonly Dictionary<string, double> enemyKm = new Dictionary<string, double>(StringComparer.Ordinal); private DateTime enemyDay; private List<Place> enemyPlaces;
        internal double EnemyKm(Place from, string side)
        {
            if (enemyDay != day || enemyPlaces == null) { enemyDay = day; enemyKm.Clear(); enemyPlaces = WorldGround.Places.Where(p => p.Kind != "base").Concat(bases).Where(p => Sim.Holder(p) == GroundSim.Other(side)).ToList(); }
            if (enemyKm.TryGetValue(from.Id, out double km)) return km;
            km = 9999; foreach (var p in enemyPlaces) if (Math.Abs(p.Lat - from.Lat) * 110 < km) km = Math.Min(km, from.Km(p));
            return enemyKm[from.Id] = km;
        }
        internal IEnumerable<(string Front, string Name, string Side, Pace.Stock Stock)> Armies() => fronts == null ? Enumerable.Empty<(string, string, string, Pace.Stock)>() : WorldPace.Armies(fronts);
        internal void Change(Action what) => WorldScore.Change(State, s => what());

        // An enemy place the player wants on the campaign's own map, to strike it or to land there.
        internal int Marked(string side) => War.Founded.Count(id => owner.TryGetValue(id, out string s) && s == side);
        internal void Mark(Place p, string side) { if (!defined.ContainsKey(p.Id) && p.Kind != "fuel") Found(this, p, side, Runs(p, side, null)); }

        internal void Add(object b) { defined[(string)bId.GetValue(b)] = b; }

        internal void Hour(DateTime at)
        {
            if (day != at.Date) { Refresh(); Pay(at); }
            if (at >= lined.AddHours(6) || at < lined) { Lines(); lined = at; }
            Front();
            Roads(at);
            Sim.Step(at);
            WorldDivisions.Hour(this);
            if (WantGates) { Listen(at); Silence(at); }
        }

        // One army's roads an hour, each once a day, and again soon after one of its bridges was hit.
        private void Roads(DateTime at)
        {
            if (fronts == null) return;
            foreach (var (front, name, side, stock, line) in WorldPace.Lines(fronts))
            {
                if (Sim.Arteries.TryGetValue(front + "|" + side, out var a) && a.At <= at && a.At > at.AddHours(-24)) continue;
                stock.Wait = Sim.Supply(front, name, side, line, at).Wait;
                return;
            }
        }

        // The land war's line goes over places too: whoever holds the ground holds what stands on it.
        private void Front()
        {
            if (landMap == null || War.Places.Count == 0) return;
            foreach (var h in War.Places.ToList())
            {
                var p = Sim.At(h.Place); if (p == null) continue;
                if (!(cellAt.Invoke(landMap, new object[] { p.Lat, p.Lon }) is object cell) || !(cellOwner.Invoke(fronts, new[] { cell }) is string now) || now == h.Side) continue;
                if (!Pace.Taken.TryGetValue(WorldPace.CellId(cell), out DateTime at) || at <= h.Since) continue;
                Sim.Overrun(p); Lost(p, h.Side, "the front");
                Tell(h.Side, "The front has gone over " + p.Name + ": our troops there are lost.", p, p.Lat, p.Lon, GroundNews.Lost);
            }
        }

        // Fuel that is taken pays whoever holds it, and no longer its owner's war.
        private void Pay(DateTime at)
        {
            var purse = (Dictionary<string, int>)points.GetValue(State);
            foreach (string side in new[] { GroundSim.Blue, GroundSim.Red })
            {
                int n = War.Places.Count(h => h.Side == side && h.Supply > GroundWar.Short && Sim.At(h.Place)?.Kind == "fuel") * FuelPoints;
                if (n > 0 && purse.ContainsKey(side)) purse[side] += n;
            }
        }
    }
    internal const int FuelPoints = 3;
    // News that stops a fast-forward as a landing of ours does.
    internal static void Ours(object message) => stopsAs.Invoke(message, new[] { newsAs[GroundNews.Ours].As, false });

    private static readonly ConditionalWeakTable<object, Theatre> theatres = new ConditionalWeakTable<object, Theatre>();

    internal static Theatre Of(object game)
    {
        if (!Running || game == null) return null;
        object state = Dcm.SimState.GetValue(game);
        if (state == null || Dcm.Record(state) == null) return null;
        lock (theatres)
        {
            if (!theatres.TryGetValue(state, out var t) || !ReferenceEquals(t.Game, game)) { theatres.Remove(state); theatres.Add(state, t = new Theatre(game, state)); Begin(t); }
            return t;
        }
    }

    // The one that has been set up for this campaign already; null: none yet.
    internal static object Current; // the state of the campaign that runs
    internal static Theatre With(object state)
    {
        lock (theatres) if (state != null && theatres.TryGetValue(state, out var t)) return t;
        object game = state == null ? null : session.GetValue(null); // a saved game that is just loaded: no hour has passed yet
        return game != null && ReferenceEquals(Dcm.SimState.GetValue(game), state) ? Of(game) : null;
    }

    // A campaign that has just begun has commanders of both sides who send troops now and then; one that was
    // already under way goes on as it was until the player turns them on (F11, Orders).
    private static void Begin(Theatre t)
    {
        if (t.War.Ticked != default) return;
        DateTime now = Dcm.Time(t.State);
        if ((now - WorldScore.ScoreOf(t.State).Since).TotalDays < 1) t.War.Enemy = t.War.Allies = 1;
    }

    internal static void AfterAdvance(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = Dcm.SimState.GetValue(__instance);
            Current = state;
            if (Dcm.Pending.GetValue(state) != null || !(Of(__instance) is Theatre t)) return;
            DateTime now = Dcm.Time(state);
            if (t.War.Ticked != default && now < t.War.Ticked.AddHours(1) && now >= t.War.Ticked) return;
            WorldScore.Change(state, s => t.Hour(now));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Places that became bases ------------------------------------------------------------------------

    private static object Define(Place p, string nation, string nationSide, Func<double, double> lon)
    {
        object b = Activator.CreateInstance(Dcm.Base);
        bId.SetValue(b, p.Id); bName.SetValue(b, p.Name); bSide.SetValue(b, nationSide); bNation.SetValue(b, nation); bKind.SetValue(b, p.Kind == "airfield" ? airBase : port);
        bLat.SetValue(b, p.Lat); bLon.SetValue(b, lon(p.Lon)); bIncome.SetValue(b, 1); bWeight.SetValue(b, minor); bNotObjective.SetValue(b, new List<string> { GroundSim.Blue, GroundSim.Red });
        if (p.Kind != "airfield") return b;
        bCapacity.SetValue(b, Capacity(p.Runway));
        object field = Activator.CreateInstance(fieldType);
        fUnit.SetValue(field, p.Runway >= 2200 && p.Paved ? "is_airbase_reykjavik" : p.Runway >= 1500 && p.Paved ? "nato_small_airbase" : "airfield_small_1");
        fHeading.SetValue(field, (double?)p.Heading); fLat.SetValue(field, (double?)p.Lat); fLon.SetValue(field, (double?)lon(p.Lon)); bField.SetValue(b, field);
        return b;
    }
    internal static int Capacity(int runway) => runway >= 2400 ? 24 : runway >= 1800 ? 16 : runway >= 1400 ? 8 : 4;

    // GCO's map does not begin at 180 degrees: what lies west of its edge is drawn at the other end.
    private static Func<double, double> Drawn(object definition)
    {
        object edge = bounds.GetValue(definition); double west = edge == null ? -180 : (double)westOf.GetValue(edge);
        return lon => lon < west ? lon + 360 : lon;
    }

    private static void Found(Theatre t, Place p, string side, string nation)
    {
        object b = Define(p, nation, t.SideOf(nation), Drawn(t.Definition));
        if (nation != p.Nation) t.War.Lent[p.Id] = nation;
        ((IList)Dcm.Bases.GetValue(t.Definition)).Add(b); t.Add(b); t.War.Founded.Add(p.Id);
        setOwner.Invoke(t.State, new object[] { p.Id, side });
        ((Dictionary<string, DateTime>)capturedAt.GetValue(t.State))[p.Id] = Dcm.Time(t.State);
        Changed?.Invoke(t.Game);
    }
    internal static Action<object> Changed; // the map draws its bases anew

    // DCM refuses a save that names a base its campaign does not have: the places that became bases are put in before it
    // looks. What another saved game of this session put in goes out again.
    internal static void BeforeRead(string __0, object __1)
    {
        if (!Running || __0 == null || __1 == null) return;
        try
        {
            var bases = (IList)Dcm.Bases.GetValue(__1); var ours = new HashSet<string>(Places.Where(p => p.Kind != "base").Select(p => p.Id));
            foreach (object b in bases.Cast<object>().Where(b => ours.Contains((string)bId.GetValue(b))).ToList()) bases.Remove(b);
            int at = __0.LastIndexOf("\"founded\":[", StringComparison.Ordinal); if (at < 0) return;
            int from = at + 11, to = __0.IndexOf(']', from); if (to <= from) return;
            List<string> Names(int a, int b) => __0.Substring(a, b - a).Split(',').Select(s => s.Trim().Trim('"')).Where(s => s.Length > 0).ToList();
            var wanted = new HashSet<string>(Names(from, to)); var lent = new Dictionary<string, string>(StringComparer.Ordinal);
            at = __0.LastIndexOf("\"lent\":[", StringComparison.Ordinal);
            if (at >= 0) foreach (string l in Names(at + 8, __0.IndexOf(']', at))) lent[l.Split('=')[0]] = l.Split('=')[1];
            var sides = new Dictionary<string, string>(StringComparer.Ordinal); foreach (object s in Dcm.Each(sidesOf.GetValue(__1))) foreach (string n in (List<string>)sideNations.GetValue(s)) sides[n] = (string)sideId.GetValue(s);
            var drawn = Drawn(__1);
            foreach (var p in Places.Where(p => wanted.Contains(p.Id)))
            {
                string nation = lent.TryGetValue(p.Id, out string n) ? n : p.Nation;
                bases.Add(Define(p, nation, sides.TryGetValue(nation, out string side) ? side : GroundSim.Red, drawn));
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- For the page ------------------------------------------------------------------------------------------

    // The ranks of the rules, 0 a task force to 4 a theatre; whoever plays as theatre commander has the last.
    internal static int Rank(object state) => mode.GetValue(state).ToString() == "TheatreCommander" ? 4 : Math.Max(0, Math.Min(4, (int)rankIndex.Invoke(null, new[] { state })));
}

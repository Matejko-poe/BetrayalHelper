using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace BetrayalHelper
{
    /// <summary>One detected difference between two consecutive board snapshots.</summary>
    public sealed class BoardDiff
    {
        public string Field { get; set; } = "";
        public string Who { get; set; } = "";
        public string? From { get; set; }
        public string? To { get; set; }
    }

    /// <summary>What the plugin knew when it showed a recommendation (stored with the pending outcome).</summary>
    public sealed class DecisionContext
    {
        public long EventId;
        public string Action = "";
        public string Text = "";
        public string Member = "";
        public int MemberRank;
        /// <summary>Prison is full (limit 3 prisoners): Interrogate is not available.</summary>
        public bool PrisonQueueFull;
        public string Recommended = "";
        public int RecommendedTotal;
        public Dictionary<string, int> GroupTotals = new();
        /// <summary>Division named by "moves to X" in the event text, if any.</summary>
        public string? MoveTarget;
        /// <summary>Who moves ("Janus moves to Fortification"); can differ from the event's member. Null = the event member.</summary>
        public string? MoveMember;
        /// <summary>Configured member -> division (the placement plan) at decision time.</summary>
        public Dictionary<string, string> Targets = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Build id and settings in force when the decision was made, so old data stays interpretable.</summary>
        public Dictionary<string, object?> Meta = new();
    }

    public sealed class ActionStat
    {
        public int Resolved { get; set; }
        public int RecommendedMatch { get; set; }
        public double PlanDeltaSum { get; set; }
        public double RankDeltaSum { get; set; }
    }

    public sealed class MemberStat
    {
        public int Events { get; set; }
        public int JobChanges { get; set; }
        public int DisplacedFromTarget { get; set; }
        public int MoveToTargetOffered { get; set; }
        public int MoveToTargetTaken { get; set; }
        public int MoveToTargetRecommended { get; set; }
    }

    public sealed class SeriesPoint
    {
        public string T { get; set; } = "";
        public long EventId { get; set; }
        public string Action { get; set; } = "";
        public string Recommended { get; set; } = "";
        public string Inferred { get; set; } = "";
        public bool Followed { get; set; }
        public int Placed { get; set; }
        public int Target { get; set; }
        public int RankSum { get; set; }
        public int RankMax { get; set; }
        /// <summary>1 = first event resolved after a safehouse run, 2 = second, ...; 0 = no run seen before.</summary>
        public int AfterRun { get; set; }
        /// <summary>The member the event is about, with division and rank before and after the choice.</summary>
        public string Member { get; set; } = "";
        public string JobBefore { get; set; } = "";
        public string JobAfter { get; set; } = "";
        public int RankBefore { get; set; }
        public int RankAfter { get; set; }
        /// <summary>Division named by "moves to X" in the event text, if any.</summary>
        public string MoveTarget { get; set; } = "";
    }

    /// <summary>Events and move offers grouped by the rank the event member had when the event appeared.</summary>
    public sealed class RankBucket
    {
        public int Events { get; set; }
        public int MoveOffered { get; set; }
        public int MoveToTargetOffered { get; set; }
        public int MoveTaken { get; set; }
    }

    public sealed class RunStat
    {
        public int Runs { get; set; }
        public int RanReady { get; set; }
        public int RanNotReady { get; set; }
        public int ChosenDisplaced { get; set; }
        public int ChosenRankDown { get; set; }
        public int JobMoves { get; set; }
        public int RankUp { get; set; }
        public int RankDown { get; set; }
        public int LeaderChanges { get; set; }
        public int MembersDisappeared { get; set; }
        public int PlacedDeltaSum { get; set; }
    }

    public sealed class RunPoint
    {
        public string T { get; set; } = "";
        public string Division { get; set; } = "";
        public bool ReadyBefore { get; set; }
        public string Missing { get; set; } = "";
        public int IntelBefore { get; set; }
        public int IntelAfter { get; set; }
        public int PlacedBefore { get; set; }
        public int PlacedAfter { get; set; }
        public int Target { get; set; }
        public int RankSumBefore { get; set; }
        public int RankSumAfter { get; set; }
        public int JobMoves { get; set; }
        public int RankUp { get; set; }
        public int RankDown { get; set; }
        public int LeaderChanges { get; set; }
        public int Disappeared { get; set; }
    }

    /// <summary>Persisted aggregate statistics (analysis.json).</summary>
    public sealed class AnalysisStats
    {
        /// <summary>Schema/semantics version. A different version in analysis.json archives the old data and starts fresh.</summary>
        public int Version { get; set; }
        public int Resolved { get; set; }
        public int Followed { get; set; }
        public int NoBoardChange { get; set; }
        public int EventsPrisonFull { get; set; }
        public int PrisonOverLimit { get; set; }
        public int MoveOffered { get; set; }
        public int MoveRecommended { get; set; }
        public int MoveTaken { get; set; }
        public int MoveRecommendedTaken { get; set; }
        public int MoveRecommendedIgnored { get; set; }
        public int MoveNotRecommendedTaken { get; set; }
        public int MoveCollateralDisplaced { get; set; }
        public int RunsDetected { get; set; }
        public int ShuffleJobChanges { get; set; }
        public int UnlistedIntoTargetDivision { get; set; }
        public Dictionary<string, int> DisplacedByCause { get; set; } = new();
        public Dictionary<string, ActionStat> Actions { get; set; } = new();
        public Dictionary<string, MemberStat> Members { get; set; } = new();
        public List<SeriesPoint> Series { get; set; } = new();
        public Dictionary<string, RankBucket> ByMemberRank { get; set; } = new();
        public RunStat Run { get; set; } = new();
        public Dictionary<string, int> RunsByDivision { get; set; } = new();
        public List<RunPoint> RunSeries { get; set; } = new();
        /// <summary>Events resolved since the last safehouse run (-1 = no run seen yet).</summary>
        public int EventsSinceRun { get; set; } = -1;
        /// <summary>Key "1".."3" = n-th event after a run.</summary>
        public Dictionary<string, ActionStat> PostRun { get; set; } = new();
    }

    /// <summary>
    /// Before/after analysis of every encounter decision and of board changes that happen outside events.
    /// For each event it keeps the board as it was when the recommendation appeared, collects every change
    /// that follows, and when the board has settled writes one record to outcomes.jsonl:
    ///   - which action was probably taken (heuristic from the diffs: prison up = Interrogate, any other change
    ///     = Special, no change = Release) and whether it matched the recommendation,
    ///   - the placement progress of the configured plan (members in their division, rank sum) before/after,
    ///   - for "moves to X" events: did the member really end up in X, who was displaced or swapped,
    ///   - changes outside events, classified as safehouse run (big intel drop) or background shuffle.
    /// Aggregates go to analysis.json and the plugin's Analysis tab.
    /// </summary>
    public sealed class OutcomeAnalyzer
    {
        /// <summary>Game limit: at most 3 prisoners at a time.</summary>
        public const int PrisonLimit = 3;

        /// <summary>
        /// Bump when the meaning of the collected data changes. 2 = correct state vector offset (0x400), prisoner
        /// turns up to 4, safehouse run tracking. Data from version 1 mixed wrong prisoner reads and is archived.
        /// </summary>
        public const int SchemaVersion = 2;

        private sealed class Pending
        {
            public DecisionContext Ctx = new();
            public BoardSnapshot? Before;
            public List<BoardDiff> Diffs = new();
            public bool Closed;
            public long ClosedTick;
            public long LastDiffTick;
            public int CallsAfterClose;
        }

        private sealed class RunWindow
        {
            public BoardSnapshot? Before;
            public Dictionary<string, string> Targets = new(StringComparer.OrdinalIgnoreCase);
            public string Area = "";
            public string? Division;
            public List<BoardDiff> Diffs = new();
            public List<string> IntelDrops = new();
            public bool Left;
            public long StartTick, LeftTick, LastDiffTick;
            public int Calls;
            public int Entries = 1;
        }

        private static readonly string[] Divisions = { "Transportation", "Fortification", "Research", "Intervention" };
        private RunWindow? _run;

        private readonly string _dir;
        private readonly string _statsPath;
        private readonly object _lock = new();
        private Pending? _pending;
        private BoardSnapshot? _latest;
        private Dictionary<string, string> _latestTargets = new(StringComparer.OrdinalIgnoreCase);
        private long _lastSave;
        private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        public AnalysisStats Stats { get; private set; } = new();
        public string Directory => _dir;
        public int PendingEventId => (int)(_pending?.Ctx.EventId ?? 0);
        public BoardSnapshot? Latest => _latest;

        public OutcomeAnalyzer(string dir)
        {
            _dir = dir;
            _statsPath = Path.Combine(dir, "analysis.json");
            try
            {
                if (File.Exists(_statsPath))
                {
                    var loaded = JsonSerializer.Deserialize<AnalysisStats>(File.ReadAllText(_statsPath));
                    if (loaded != null && loaded.Version == SchemaVersion) Stats = loaded;
                    else ArchiveOldData();
                }
            }
            catch { Stats = new AnalysisStats(); }
            Stats.Version = SchemaVersion;
        }

        /// <summary>Moves analysis.json and outcomes.jsonl into history/archive-yyyyMMdd-HHmmss (nothing is deleted).</summary>
        private void ArchiveOldData()
        {
            try
            {
                string dest = Path.Combine(_dir, "archive-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                System.IO.Directory.CreateDirectory(dest);
                foreach (var f in new[] { "analysis.json", "outcomes.jsonl" })
                {
                    string src = Path.Combine(_dir, f);
                    if (File.Exists(src)) File.Move(src, Path.Combine(dest, f));
                }
            }
            catch { }
        }

        private static string Now() => DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss.fff");

        private void Write(object record)
        {
            try
            {
                lock (_lock) File.AppendAllText(Path.Combine(_dir, "outcomes.jsonl"), JsonSerializer.Serialize(record) + Environment.NewLine);
            }
            catch { }
        }

        public void Save(bool force = false)
        {
            long now = Environment.TickCount64;
            if (!force && now - _lastSave < 60_000) return;
            _lastSave = now;
            try { lock (_lock) File.WriteAllText(_statsPath, JsonSerializer.Serialize(Stats, Indented)); }
            catch { }
        }

        public void Reset()
        {
            lock (_lock) { Stats = new AnalysisStats { Version = SchemaVersion }; _pending = null; _run = null; }
            Save(true);
        }

        /// <summary>A recommendation was shown. Opens (or refreshes) the pending outcome for its event.</summary>
        public void BeginDecision(DecisionContext ctx, BoardSnapshot? before)
        {
            if (_pending != null && _pending.Ctx.EventId != ctx.EventId && _latest != null)
                Finalize(_latest);

            if (_pending == null)
            {
                _pending = new Pending { Ctx = ctx, Before = before ?? _latest, LastDiffTick = Environment.TickCount64 };
                if (!string.IsNullOrEmpty(ctx.Member))
                    Member(ctx.Member).Events++;
            }
            else
            {
                // Same event shown again (relationship preview changed the scores): keep the first "before" board,
                // use the latest recommendation (the one on screen when the button was clicked).
                _pending.Ctx = ctx;
                _pending.Closed = false;
            }
            _latestTargets = ctx.Targets;
        }

        public void EventClosed()
        {
            if (_pending == null || _pending.Closed) return;
            _pending.Closed = true;
            _pending.ClosedTick = Environment.TickCount64;
            _pending.CallsAfterClose = 0;
        }

        /// <summary>Called by HistoryLogger on every board read with the diffs against the previous snapshot.</summary>
        public void OnBoard(BoardSnapshot? prev, BoardSnapshot cur, List<BoardDiff> diffs, string area, Dictionary<string, string> targets)
        {
            long now = Environment.TickCount64;
            _latest = cur;
            _latestTargets = targets;

            var drops = diffs.Where(d => d.Field == "intel" && IntOf(d.From) - IntOf(d.To) >= 40).ToList();
            Stats.RunsDetected += drops.Count;

            // A safehouse run: the window is opened by entering a safehouse area (OnAreaChange) or, as a fallback,
            // by a big intel drop seen on the board. Everything that changes until it settles belongs to the run.
            if (drops.Count > 0)
            {
                if (_run == null && _pending != null && _pending.Closed && prev != null)
                    Finalize(prev);
                _run ??= new RunWindow
                {
                    Before = prev ?? cur,
                    Targets = new Dictionary<string, string>(targets, StringComparer.OrdinalIgnoreCase),
                    Area = area,
                    StartTick = now,
                    Left = true,
                    LeftTick = now
                };
                _run.Division ??= drops[0].Who;
                _run.IntelDrops.AddRange(drops.Select(d => $"{d.Who}:{d.From}->{d.To}"));
            }
            bool inRun = _run != null;

            var jobDiffs = diffs.Where(d => d.Field == "job").ToList();
            foreach (var d in jobDiffs)
            {
                var ms = Member(d.Who);
                ms.JobChanges++;
                string cause = inRun ? "run" : _pending != null ? "event" : "background";
                bool wasCorrect = targets.TryGetValue(d.Who, out var t) && string.Equals(t, d.From, StringComparison.OrdinalIgnoreCase);
                if (wasCorrect)
                {
                    ms.DisplacedFromTarget++;
                    Stats.DisplacedByCause[cause] = (Stats.DisplacedByCause.TryGetValue(cause, out var c) ? c : 0) + 1;
                }
                if (cause != "event") Stats.ShuffleJobChanges++;
                if (!targets.ContainsKey(d.Who) && d.To != null && targets.Values.Any(v => string.Equals(v, d.To, StringComparison.OrdinalIgnoreCase)))
                    Stats.UnlistedIntoTargetDivision++;
            }

            if (!inRun && _pending == null && jobDiffs.Count > 0)
            {
                Write(new
                {
                    t = Now(),
                    type = "background_shuffle",
                    area,
                    moves = jobDiffs.Select(d => new { who = d.Who, from = d.From, to = d.To }),
                    plan = PlanProgress(prev, targets),
                    planAfter = PlanProgress(cur, targets)
                });
            }

            if (_run != null)
            {
                if (diffs.Count > 0) { _run.Diffs.AddRange(diffs); _run.LastDiffTick = now; }
                if (_run.Left)
                {
                    _run.Calls++;
                    if (_run.Calls >= 2 && now - Math.Max(_run.LeftTick, _run.LastDiffTick) >= 4000)
                        FinalizeRun(cur);
                }
            }
            else if (_pending != null)
            {
                if (diffs.Count > 0) { _pending.Diffs.AddRange(diffs); _pending.LastDiffTick = now; }
                if (_pending.Closed)
                {
                    _pending.CallsAfterClose++;
                    if (_pending.CallsAfterClose >= 2 && now - Math.Max(_pending.ClosedTick, _pending.LastDiffTick) >= 4000)
                        Finalize(cur);
                }
            }
            Save();
        }

        /// <summary>
        /// Area changed. Entering a safehouse ("Safehouse" in the area name) opens a run window holding the board as
        /// it was just before; leaving it starts the wait for the first board read, which carries the effects of the run.
        /// </summary>
        public void OnAreaChange(string area)
        {
            long now = Environment.TickCount64;
            // Real name seen in the logs: "Syndicate Hideout" (the safehouse map); older name guess kept as well.
            bool safehouse = area.IndexOf("Safehouse", StringComparison.OrdinalIgnoreCase) >= 0
                || area.Equals("Syndicate Hideout", StringComparison.OrdinalIgnoreCase);
            // Every area name is logged: the safehouse detection above is a name match and this shows the real names.
            Write(new { t = Now(), type = "area", area, treatedAsSafehouse = safehouse });
            if (safehouse)
            {
                if (_pending != null && _pending.Closed && _latest != null) Finalize(_latest);
                if (_run == null)
                    _run = new RunWindow { Before = _latest, Targets = new Dictionary<string, string>(_latestTargets, StringComparer.OrdinalIgnoreCase), StartTick = now };
                else _run.Entries++;
                _run.Area = area;
                _run.Left = false;
                _run.Division ??= Divisions.FirstOrDefault(d => area.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0);
                var runBefore = _run.Before;
                var runTargets = _run.Targets;
                Write(new
                {
                    t = Now(),
                    type = "safehouse_enter",
                    area,
                    division = _run.Division,
                    readinessBefore = Divisions.ToDictionary(d => d, d => { var x = Readiness(runBefore, runTargets, d); return new { ready = x.ready, missing = x.missing }; }),
                    intelBefore = runBefore?.Intel,
                    boardBefore = FullBoard(runBefore)
                });
            }
            else if (_run != null && !_run.Left)
            {
                _run.Left = true;
                _run.LeftTick = now;
                _run.Calls = 0;
                Write(new { t = Now(), type = "safehouse_leave", toArea = area });
            }
        }

        private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>Leader and every chosen member of the division are in it at rank 3 (intel not considered).</summary>
        private static (bool ready, List<string> missing) Readiness(BoardSnapshot? snap, Dictionary<string, string> targets, string division)
        {
            var missing = new List<string>();
            if (snap == null) { missing.Add("no board read"); return (false, missing); }
            string? leaderName = snap.Members.Where(m => m.Value.Leader && Same(m.Value.Job, division)).Select(m => m.Key).FirstOrDefault();
            if (leaderName == null) missing.Add("leader not found");
            else if (snap.Members[leaderName].Rank < 3) missing.Add($"{leaderName} (leader) R{snap.Members[leaderName].Rank}");
            foreach (var kv in targets.Where(t => Same(t.Value, division)))
            {
                if (leaderName != null && Same(leaderName, kv.Key)) continue;
                if (!snap.Members.TryGetValue(kv.Key, out var m)) missing.Add($"{kv.Key} not on board");
                else if (!Same(m.Job, division)) missing.Add($"{kv.Key} in {m.Job}");
                else if (m.Rank < 3) missing.Add($"{kv.Key} R{m.Rank}");
            }
            return (missing.Count == 0, missing);
        }

        /// <summary>Resolves the run window: what the board looked like before, what the run changed, how the plan fared.</summary>
        private void FinalizeRun(BoardSnapshot after)
        {
            var r = _run;
            _run = null;
            if (r == null) return;
            try
            {
                var before = r.Before;
                var targets = r.Targets;
                var diffs = r.Diffs;
                string division = r.Division ?? "unknown";
                bool ready;
                List<string> missing;
                if (division == "unknown") { ready = false; missing = new List<string> { "division unknown" }; }
                else (ready, missing) = Readiness(before, targets, division);
                int intelB = before != null && before.Intel.TryGetValue(division, out var ib) ? ib : -1;
                int intelA = after.Intel.TryGetValue(division, out var ia) ? ia : -1;
                var pb = PlanProgress(before, targets);
                var pa = PlanProgress(after, targets);

                var jobMoves = diffs.Where(d => d.Field == "job").ToList();
                var rankChanges = diffs.Where(d => d.Field == "rank").ToList();
                int rankUp = rankChanges.Count(d => IntOf(d.To) > IntOf(d.From));
                int rankDown = rankChanges.Count(d => IntOf(d.To) < IntOf(d.From));
                int chosenRankDown = rankChanges.Count(d => targets.ContainsKey(d.Who) && IntOf(d.To) < IntOf(d.From));
                int leaderChanges = diffs.Count(d => d.Field == "leader" && d.To == "True");
                int disappeared = diffs.Count(d => d.Field == "member_disappeared");

                var displaced = new List<string>();
                foreach (var kv in targets)
                {
                    string? jb = null, ja = null;
                    if (before != null && before.Members.TryGetValue(kv.Key, out var b)) jb = b.Job;
                    if (after.Members.TryGetValue(kv.Key, out var a)) ja = a.Job;
                    if (Same(jb, kv.Value) && !Same(ja, kv.Value)) displaced.Add($"{kv.Key}: {kv.Value} -> {ja ?? "off board"}");
                }

                var rs = Stats.Run;
                rs.Runs++;
                if (ready) rs.RanReady++; else rs.RanNotReady++;
                rs.ChosenDisplaced += displaced.Count;
                rs.ChosenRankDown += chosenRankDown;
                rs.JobMoves += jobMoves.Count;
                rs.RankUp += rankUp;
                rs.RankDown += rankDown;
                rs.LeaderChanges += leaderChanges;
                rs.MembersDisappeared += disappeared;
                rs.PlacedDeltaSum += pa.placed - pb.placed;
                Stats.RunsByDivision[division] = (Stats.RunsByDivision.TryGetValue(division, out var rc) ? rc : 0) + 1;
                Stats.EventsSinceRun = 0;

                Stats.RunSeries.Add(new RunPoint
                {
                    T = DateTime.Now.ToString("HH:mm:ss"),
                    Division = division,
                    ReadyBefore = ready,
                    Missing = string.Join(", ", missing),
                    IntelBefore = intelB,
                    IntelAfter = intelA,
                    PlacedBefore = pb.placed,
                    PlacedAfter = pa.placed,
                    Target = pa.target,
                    RankSumBefore = pb.rankSum,
                    RankSumAfter = pa.rankSum,
                    JobMoves = jobMoves.Count,
                    RankUp = rankUp,
                    RankDown = rankDown,
                    LeaderChanges = leaderChanges,
                    Disappeared = disappeared
                });
                if (Stats.RunSeries.Count > 30) Stats.RunSeries.RemoveRange(0, Stats.RunSeries.Count - 30);

                Write(new
                {
                    t = Now(),
                    type = "run_outcome",
                    area = r.Area,
                    division,
                    safehouseEntries = r.Entries,
                    openedByIntelDrop = r.IntelDrops.Count > 0,
                    intelDrops = r.IntelDrops,
                    ranWhileReady = ready,
                    notReadyBecause = missing,
                    readinessBefore = Divisions.ToDictionary(d => d, d => { var x = Readiness(before, targets, d); return new { ready = x.ready, missing = x.missing }; }),
                    intel = new { before = intelB, after = intelA },
                    planBefore = new { placed = pb.placed, target = pb.target, rankSum = pb.rankSum },
                    planAfter = new { placed = pa.placed, target = pa.target, rankSum = pa.rankSum },
                    chosenDisplaced = displaced,
                    chosenRankDown,
                    jobMoves = jobMoves.Select(d => new { who = d.Who, from = d.From, to = d.To }),
                    rankChanges = rankChanges.Select(d => new { who = d.Who, from = d.From, to = d.To }),
                    leaderChanges,
                    membersDisappeared = disappeared,
                    prisoners = new { before = PrisonCount(before), after = PrisonCount(after), limit = PrisonLimit },
                    diffs = diffs.Select(d => new { d.Field, d.Who, d.From, d.To }),
                    boardBefore = FullBoard(before),
                    boardAfter = FullBoard(after),
                    targets
                });
                Save(true);
            }
            catch { }
        }

        private static int IntOf(string? s) => int.TryParse(s, out var v) ? v : 0;

        private MemberStat Member(string name)
        {
            if (!Stats.Members.TryGetValue(name, out var m)) Stats.Members[name] = m = new MemberStat();
            return m;
        }

        private static (int placed, int target, int rankSum, int rankMax) PlanProgress(BoardSnapshot? snap, Dictionary<string, string> targets)
        {
            int placed = 0, rank = 0;
            if (snap != null)
                foreach (var kv in targets)
                    if (snap.Members.TryGetValue(kv.Key, out var m) && string.Equals(m.Job, kv.Value, StringComparison.OrdinalIgnoreCase))
                    { placed++; rank += m.Rank; }
            return (placed, targets.Count, rank, targets.Count * 3);
        }

        private static int PrisonCount(BoardSnapshot? snap) => snap?.Members.Values.Count(m => m.PrisonTurns > 0) ?? 0;

        /// <summary>Whole board in one record: every member (division, rank, leader, prison turns), division intel, relations.</summary>
        private static object? FullBoard(BoardSnapshot? snap)
        {
            if (snap == null) return null;
            return new
            {
                members = snap.Members.OrderBy(m => m.Value.Job).ThenBy(m => m.Key)
                    .Select(m => new { name = m.Key, job = m.Value.Job, rank = m.Value.Rank, leader = m.Value.Leader, prison = m.Value.PrisonTurns }),
                intel = snap.Intel,
                relations = snap.Relations.OrderBy(r => r).ToList(),
                prisoners = PrisonCount(snap)
            };
        }

        private static string Infer(DecisionContext ctx, List<BoardDiff> diffs)
        {
            // With 3/3 prisoners Interrogate cannot be chosen, so a prison change is never read as Interrogate.
            // The safehouse dialog only offers Execute (the leader must die to end the run): always Execute (= Special).
            if (ctx.Action == "ExecuteSafehouse") return "Special";
            if (!ctx.PrisonQueueFull && !string.IsNullOrEmpty(ctx.Member) &&
                diffs.Any(d => d.Field == "prison" && d.Who.Equals(ctx.Member, StringComparison.OrdinalIgnoreCase) && IntOf(d.To) > IntOf(d.From)))
                return "Interrogate";
            return diffs.Count > 0 ? "Special" : "Release";
        }

        /// <summary>Resolves the pending event against the given "after" board and writes the outcome.</summary>
        private void Finalize(BoardSnapshot after)
        {
            var p = _pending;
            _pending = null;
            if (p == null) return;
            try
            {
                var ctx = p.Ctx;
                var before = p.Before;
                var targets = ctx.Targets;

                var pb = PlanProgress(before, targets);
                var pa = PlanProgress(after, targets);
                string inferred = Infer(ctx, p.Diffs);
                bool followed = inferred == ctx.Recommended;

                string? jobBefore = null, jobAfter = null; int rankBefore = 0, rankAfter = 0;
                if (!string.IsNullOrEmpty(ctx.Member))
                {
                    if (before != null && before.Members.TryGetValue(ctx.Member, out var mb)) { jobBefore = mb.Job; rankBefore = mb.Rank; }
                    if (after.Members.TryGetValue(ctx.Member, out var ma)) { jobAfter = ma.Job; rankAfter = ma.Rank; }
                }

                var displaced = new List<string>();
                var gained = new List<string>();
                foreach (var kv in targets)
                {
                    string? jb = null, ja = null;
                    if (before != null && before.Members.TryGetValue(kv.Key, out var b)) jb = b.Job;
                    if (after.Members.TryGetValue(kv.Key, out var a)) ja = a.Job;
                    bool okB = string.Equals(jb, kv.Value, StringComparison.OrdinalIgnoreCase);
                    bool okA = string.Equals(ja, kv.Value, StringComparison.OrdinalIgnoreCase);
                    if (okB && !okA) displaced.Add($"{kv.Key}: {kv.Value} -> {ja ?? "off board"}");
                    if (!okB && okA) gained.Add($"{kv.Key}: {jb ?? "off board"} -> {kv.Value}");
                }
                var partners = p.Diffs.Where(d => d.Field == "job" && !d.Who.Equals(ctx.Member, StringComparison.OrdinalIgnoreCase))
                    .Select(d => $"{d.Who}: {d.From} -> {d.To}").ToList();

                // Move bookkeeping ("X moves to <division>")
                bool hasMove = !string.IsNullOrEmpty(ctx.MoveTarget);
                string mover = string.IsNullOrEmpty(ctx.MoveMember) ? ctx.Member : ctx.MoveMember!;
                string? moverJobBefore = null, moverJobAfter = null;
                if (before != null && before.Members.TryGetValue(mover, out var mvb)) moverJobBefore = mvb.Job;
                if (after.Members.TryGetValue(mover, out var mva)) moverJobAfter = mva.Job;
                bool taken = hasMove && string.Equals(moverJobAfter, ctx.MoveTarget, StringComparison.OrdinalIgnoreCase)
                                     && !string.Equals(moverJobBefore, ctx.MoveTarget, StringComparison.OrdinalIgnoreCase);
                targets.TryGetValue(mover, out var memberTarget);
                bool moveIsToTarget = hasMove && memberTarget != null && string.Equals(memberTarget, ctx.MoveTarget, StringComparison.OrdinalIgnoreCase);
                if (hasMove)
                {
                    Stats.MoveOffered++;
                    bool rec = ctx.Recommended == "Special";
                    if (rec) Stats.MoveRecommended++;
                    if (taken)
                    {
                        Stats.MoveTaken++;
                        Stats.MoveCollateralDisplaced += displaced.Count;
                        if (rec) Stats.MoveRecommendedTaken++; else Stats.MoveNotRecommendedTaken++;
                    }
                    else if (rec) Stats.MoveRecommendedIgnored++;
                    if (moveIsToTarget)
                    {
                        var ms = Member(mover);
                        ms.MoveToTargetOffered++;
                        if (rec) ms.MoveToTargetRecommended++;
                        if (taken) ms.MoveToTargetTaken++;
                    }
                }

                int prisonersBefore = PrisonCount(before), prisonersAfter = PrisonCount(after);
                if (ctx.PrisonQueueFull) Stats.EventsPrisonFull++;
                if (prisonersAfter > PrisonLimit) Stats.PrisonOverLimit++;

                string rankKey = "R" + ctx.MemberRank;
                if (!Stats.ByMemberRank.TryGetValue(rankKey, out var rb)) Stats.ByMemberRank[rankKey] = rb = new RankBucket();
                rb.Events++;
                if (hasMove)
                {
                    rb.MoveOffered++;
                    if (moveIsToTarget) rb.MoveToTargetOffered++;
                    if (taken) rb.MoveTaken++;
                }

                Stats.Resolved++;
                if (followed) Stats.Followed++;
                if (p.Diffs.Count == 0) Stats.NoBoardChange++;
                string key = $"{ctx.Action} -> {inferred}";
                if (!Stats.Actions.TryGetValue(key, out var st)) Stats.Actions[key] = st = new ActionStat();
                st.Resolved++;
                if (followed) st.RecommendedMatch++;
                st.PlanDeltaSum += pa.placed - pb.placed;
                st.RankDeltaSum += pa.rankSum - pb.rankSum;

                int afterRun = 0;
                if (Stats.EventsSinceRun >= 0)
                {
                    afterRun = ++Stats.EventsSinceRun;
                    if (afterRun <= 3)
                    {
                        string k = afterRun.ToString();
                        if (!Stats.PostRun.TryGetValue(k, out var pr)) Stats.PostRun[k] = pr = new ActionStat();
                        pr.Resolved++;
                        if (followed) pr.RecommendedMatch++;
                        pr.PlanDeltaSum += pa.placed - pb.placed;
                        pr.RankDeltaSum += pa.rankSum - pb.rankSum;
                    }
                }

                Stats.Series.Add(new SeriesPoint
                {
                    AfterRun = afterRun,
                    Member = ctx.Member,
                    JobBefore = jobBefore ?? "",
                    JobAfter = jobAfter ?? "",
                    RankBefore = rankBefore,
                    RankAfter = rankAfter,
                    MoveTarget = ctx.MoveTarget ?? "",
                    T = DateTime.Now.ToString("HH:mm:ss"),
                    EventId = ctx.EventId,
                    Action = ctx.Action,
                    Recommended = ctx.Recommended,
                    Inferred = inferred,
                    Followed = followed,
                    Placed = pa.placed,
                    Target = pa.target,
                    RankSum = pa.rankSum,
                    RankMax = pa.rankMax
                });
                if (Stats.Series.Count > 60) Stats.Series.RemoveRange(0, Stats.Series.Count - 60);

                Write(new
                {
                    t = Now(),
                    type = "outcome",
                    eventId = ctx.EventId,
                    action = ctx.Action,
                    text = ctx.Text,
                    member = ctx.Member,
                    memberTarget,
                    recommended = ctx.Recommended,
                    recommendedTotal = ctx.RecommendedTotal,
                    groupTotals = ctx.GroupTotals,
                    inferredAction = inferred,
                    followed,
                    inferredIsHeuristic = true,
                    prison = new { limit = PrisonLimit, queueFull = ctx.PrisonQueueFull, before = prisonersBefore, after = prisonersAfter, overLimit = prisonersAfter > PrisonLimit },
                    memberBefore = new { job = jobBefore, rank = rankBefore },
                    memberAfter = new { job = jobAfter, rank = rankAfter },
                    move = hasMove ? new { mover, target = ctx.MoveTarget, toMemberTarget = moveIsToTarget, taken, onTargetBefore = before?.Members.Count(m => string.Equals(m.Value.Job, ctx.MoveTarget, StringComparison.OrdinalIgnoreCase)) } : null,
                    planBefore = new { placed = pb.placed, target = pb.target, rankSum = pb.rankSum },
                    planAfter = new { placed = pa.placed, target = pa.target, rankSum = pa.rankSum },
                    displacedCorrectMembers = displaced,
                    newlyCorrectMembers = gained,
                    otherJobChanges = partners,
                    diffs = p.Diffs.Select(d => new { d.Field, d.Who, d.From, d.To }),
                    boardBefore = FullBoard(before),
                    boardAfter = FullBoard(after),
                    targets = ctx.Targets,
                    meta = ctx.Meta
                });
                Save(true);
            }
            catch { }
        }

        /// <summary>Plain-English findings derived from the collected data.</summary>
        public List<string> BuildInsights(Dictionary<string, string> targets, BoardSnapshot? now)
        {
            var s = Stats;
            var lines = new List<string>();
            if (s.Resolved == 0)
            {
                lines.Add("No resolved events yet. Make some Betrayal choices with the board open; each choice is compared with the board after it.");
            }
            else
            {
                lines.Add($"Resolved events: {s.Resolved}. Recommendation followed (inferred from board changes): {s.Followed} ({100 * s.Followed / s.Resolved}%). Events with no board change: {s.NoBoardChange}.");
                var followedKeys = s.Actions.Where(a => a.Value.Resolved > 0).OrderByDescending(a => a.Value.Resolved).Take(3);
                foreach (var a in followedKeys)
                    lines.Add($"{a.Key}: {a.Value.Resolved}x, avg members-placed change {a.Value.PlanDeltaSum / a.Value.Resolved:+0.00;-0.00;0.00}, avg rank-sum change {a.Value.RankDeltaSum / a.Value.Resolved:+0.00;-0.00;0.00}.");
            }

            var rn = s.Run;
            if (rn.Runs > 0)
            {
                double n = rn.Runs;
                lines.Add($"Safehouse runs analysed: {rn.Runs} (division: {string.Join(", ", s.RunsByDivision.Select(k => k.Key + " " + k.Value))}). Run while ready (placed + rank 3): {rn.RanReady}, NOT ready: {rn.RanNotReady}.");
                lines.Add($"Per run: chosen members displaced {rn.ChosenDisplaced / n:0.0}, chosen rank losses {rn.ChosenRankDown / n:0.0}, all rank-ups {rn.RankUp / n:0.0}, rank-downs {rn.RankDown / n:0.0}, job moves {rn.JobMoves / n:0.0}, new leaders {rn.LeaderChanges / n:0.0}, members lost {rn.MembersDisappeared / n:0.0}, placed-members change {rn.PlacedDeltaSum / n:+0.0;-0.0;0.0}.");
                if (rn.RanNotReady > 0)
                    lines.Add($"WARNING: {rn.RanNotReady} safehouse run(s) were done before the chosen members were ready (see the run table for who was missing).");
                if (rn.ChosenDisplaced > 0)
                    lines.Add($"A safehouse run moved chosen members out of their division {rn.ChosenDisplaced} time(s): after each run re-check placement before gaining more intel.");
                foreach (var k in new[] { "1", "2", "3" })
                    if (s.PostRun.TryGetValue(k, out var pr) && pr.Resolved > 0)
                        lines.Add($"Event #{k} after a run: {pr.Resolved}x, avg placed change {pr.PlanDeltaSum / pr.Resolved:+0.00;-0.00;0.00}, avg rank-sum change {pr.RankDeltaSum / pr.Resolved:+0.00;-0.00;0.00}, matched recommendation {100 * pr.RecommendedMatch / pr.Resolved}%.");
            }
            else
                lines.Add("No safehouse run analysed yet: enter a safehouse, finish it, return and open the Syndicate board once.");

            int prisonNow = PrisonCount(now);
            lines.Add($"Prison: {prisonNow}/{PrisonLimit} now; {s.EventsPrisonFull} of {s.Resolved} events happened with the prison full (Interrogate unavailable).{(s.PrisonOverLimit > 0 ? $" WARNING: {s.PrisonOverLimit} reading(s) showed more than {PrisonLimit} prisoners - prisoner read is wrong." : "")}");

            if (s.MoveOffered > 0)
            {
                lines.Add($"'Moves to <division>' events: {s.MoveOffered} offered; plugin recommended Special in {s.MoveRecommended}; move actually happened {s.MoveTaken}x (recommended and taken {s.MoveRecommendedTaken}, recommended but not taken {s.MoveRecommendedIgnored}, taken against advice {s.MoveNotRecommendedTaken}).");
                if (s.MoveTaken > 0)
                    lines.Add($"Taken moves displaced {s.MoveCollateralDisplaced} correctly placed member(s) in total ({(double)s.MoveCollateralDisplaced / s.MoveTaken:0.0} per move). A high number means moves swap good members out.");
            }
            else
                lines.Add("No 'moves to' events seen yet: if members stay misplaced, the game may simply not be offering the move.");

            if (s.ByMemberRank.Values.Any(b => b.MoveOffered > 0))
                lines.Add("Move offers by member rank (offered / events, of which to the member's own target, taken): "
                    + string.Join("; ", s.ByMemberRank.OrderBy(k => k.Key).Where(k => k.Value.Events > 0)
                        .Select(k => $"{k.Key}: {k.Value.MoveOffered}/{k.Value.Events} ({100 * k.Value.MoveOffered / k.Value.Events}%), to target {k.Value.MoveToTargetOffered}, taken {k.Value.MoveTaken}")));

            int byEvent = s.DisplacedByCause.GetValueOrDefault("event"), byRun = s.DisplacedByCause.GetValueOrDefault("run"), byBg = s.DisplacedByCause.GetValueOrDefault("background");
            if (byEvent + byRun + byBg > 0)
            {
                lines.Add($"Correctly placed members that lost their division: by an event {byEvent}, by a safehouse run {byRun}, background/unknown {byBg}.");
                if (byRun + byBg > byEvent)
                    lines.Add("Most displacement happens outside your choices (safehouse runs / reshuffles), so placement cannot be held for long; weigh intel and rank above exact placement.");
            }
            if (s.RunsDetected > 0)
                lines.Add($"Safehouse runs detected (intel drop of 40+): {s.RunsDetected}, job changes outside events: {s.ShuffleJobChanges} ({(double)s.ShuffleJobChanges / s.RunsDetected:0.0} per run incl. background).");

            if (now != null)
                foreach (var kv in targets)
                {
                    bool ok = now.Members.TryGetValue(kv.Key, out var m) && string.Equals(m.Job, kv.Value, StringComparison.OrdinalIgnoreCase);
                    if (ok) continue;
                    var ms = s.Members.GetValueOrDefault(kv.Key) ?? new MemberStat();
                    string where = now.Members.TryGetValue(kv.Key, out var cur)
                        ? (cur.PrisonTurns > 0 ? $"prison ({cur.PrisonTurns} turns left, cannot be placed)" : cur.Job)
                        : "off board";
                    string reason = ms.MoveToTargetOffered == 0
                        ? $"never offered a move to {kv.Value} (in {ms.Events} event(s) as the event member)"
                        : $"move to {kv.Value} offered {ms.MoveToTargetOffered}x, recommended {ms.MoveToTargetRecommended}x, taken {ms.MoveToTargetTaken}x";
                    lines.Add($"Not placed: {kv.Key} is in {where}, target {kv.Value} - {reason}.");
                }
            return lines;
        }

        /// <summary>Text report for the clipboard (to paste into a bug report or chat).</summary>
        public string BuildReport(Dictionary<string, string> targets, BoardSnapshot? now)
        {
            var sb = new StringBuilder();
            sb.AppendLine("BetrayalHelper analysis report " + Now());
            foreach (var l in BuildInsights(targets, now)) sb.AppendLine("- " + l);
            sb.AppendLine();
            sb.AppendLine("Event type -> inferred result: n | followed | avg placed delta | avg rank delta");
            foreach (var a in Stats.Actions.OrderByDescending(a => a.Value.Resolved))
                sb.AppendLine($"  {a.Key}: {a.Value.Resolved} | {a.Value.RecommendedMatch} | {a.Value.PlanDeltaSum / Math.Max(1, a.Value.Resolved):0.00} | {a.Value.RankDeltaSum / Math.Max(1, a.Value.Resolved):0.00}");
            sb.AppendLine();
            sb.AppendLine("Safehouse runs (time, division, ready before, missing, intel before->after, placed before->after, rank sum before->after, job moves, rank up/down):");
            foreach (var rp in Stats.RunSeries.TakeLast(15))
                sb.AppendLine($"  {rp.T} {rp.Division} ready={rp.ReadyBefore}{(rp.Missing.Length > 0 ? " missing=[" + rp.Missing + "]" : "")} intel {rp.IntelBefore}->{rp.IntelAfter} placed {rp.PlacedBefore}->{rp.PlacedAfter}/{rp.Target} rank {rp.RankSumBefore}->{rp.RankSumAfter} moves {rp.JobMoves} rank +{rp.RankUp}/-{rp.RankDown}");
            sb.AppendLine();
            sb.AppendLine("Recent events (time, event, recommended, inferred, placed/target, rank sum):");
            foreach (var p in Stats.Series.TakeLast(20))
                sb.AppendLine($"  {p.T} #{p.EventId} {p.Action} {p.Member} {p.JobBefore}->{p.JobAfter} R{p.RankBefore}->R{p.RankAfter}{(p.MoveTarget.Length > 0 ? " moveTo=" + p.MoveTarget : "")} rec={p.Recommended} did={p.Inferred}{(p.Followed ? "" : " (differs)")} {p.Placed}/{p.Target} R{p.RankSum}/{p.RankMax}");
            sb.AppendLine();
            sb.AppendLine("Raw data: " + _dir);
            return sb.ToString();
        }
    }
}

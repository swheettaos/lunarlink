using MoonCleaners;

namespace LunarLink
{
    // Progress (Moon Sweepers 1.1.2): research (the project running, the queue, the goods banked for it), milestones, the
    // second phase of the game and where each player is in it, and recovery boxes (what a player dropped, waiting to be
    // picked up).
    static class ProgressArea
    {
        internal static void Start()
        {
            Api.Get("/research", "Research: whether it's open, the project running and seconds left, the queue, goods banked for it, grants", r => Research(Api.World));
            Api.Get("/phases", "The game's second phase: whether it has started, and each player's step in it", r => Phases(Api.World));
            Api.Get("/milestones", "Milestones: each goal's metric, target and your progress, done or not, team or yours, and the team milestones", r => Milestones(Api.World));
            Api.Get("/recovery", "Recovery boxes waiting to be picked up: where, and the kg in each", r => Recovery(Api.World));
        }

        static string Research(MoonWorld w)
        {
            var o = new JsonOut().Obj().Bool("open", w.ResearchOpen).Bool("started", w.ResearchStarted);
            try { o.Bool("anyDone", w.AnyResearchDone()); } catch (System.Exception caught) { Quiet.Note(caught); }
            var s = w.ResearchSnapshot();
            if (s == null) return o.Null("active").ToString();
            o.Str("active", s.active).Num("secondsLeft", s.secondsLeft).Arr("queue");
            if (s.queue != null) foreach (var q in s.queue) o.Str(q);
            o.End().Arr("bank");
            if (s.bank != null) foreach (var b in s.bank) o.Obj().Str("cargo", StorageArea.Cargo(b.cargo)).Num("kg", b.kg).End();
            o.End().Arr("grants");
            if (s.grants != null) foreach (var g in s.grants) o.Str(g);
            return o.End().ToString();
        }

        static string Phases(MoonWorld w)
        {
            var o = new JsonOut().Obj().Bool("phaseTwo", w.PhaseTwo).Arr("players");
            foreach (var kv in w.phaseRecords)
            {
                var r = kv.Value; if (r == null) continue;
                o.Obj().Str("player", r.player).Str("name", PlayerName(r.player)).Str("step", ((MoonWorld.PhaseStep)r.step).ToString()).Bool("declined", r.declined).End();
            }
            return o.End().ToString();
        }

        static string PlayerName(string player)
        {
            try { return ulong.TryParse(player, out var id) ? MoonSteamLobby.PlayerName(id) : null; }
            catch { return null; }
        }

        // the milestone catalogue this world uses (MoonMilestones.For), each goal's progress from the game's statistics for
        // the local player, and the team milestones (id, name, the dollars they pay, the count) with whether each is active
        static string Milestones(MoonWorld w)
        {
            var stats = w.Statistics; string me = MoonCrew.LocalPlayerId;
            var o = new JsonOut().Obj().Bool("team", w.HasTeamMilestones).Arr("goals");
            var cat = MoonMilestones.For(w);
            if (cat?.goals != null)
                foreach (var g in cat.goals)
                {
                    if (g == null) continue;
                    double target = Il2CppSystem.Decimal.ToDouble(g.target), have = double.NaN;
                    try { if (stats != null && !string.IsNullOrEmpty(g.metric)) have = Il2CppSystem.Decimal.ToDouble(stats.Total(g.metric, me)); }
                    catch (System.Exception caught) { Quiet.Note(caught); }
                    o.Obj().Str("id", g.id).Str("metric", g.metric).Num("target", target).Bool("team", g.IsTeam).Num("dollars", g.dollars);
                    if (double.IsNaN(have)) o.Null("progress").Null("done"); else o.Num("progress", have).Bool("done", have >= target);
                    o.End();
                }
            o.End().Arr("teamMilestones");
            var team = MoonWorld.TeamMilestones;
            for (int i = 0; team != null && i < team.Length; i++)
            {
                var t = team[i]; bool active = false;
                try { active = w.TeamMilestoneActive(i); } catch (System.Exception caught) { Quiet.Note(caught); }
                o.Obj().Str("id", t.Item1).Str("name", t.Item2).Num("dollars", Il2CppSystem.Decimal.ToDouble(t.Item3)).Num("count", t.Item4).Bool("active", active).End();
            }
            o.End().Arr("pinned");
            try { foreach (var p in w.milestonePins) o.Str(p); } catch (System.Exception caught) { Quiet.Note(caught); }
            return o.End().ToString();
        }

        static string Recovery(MoonWorld w)
        {
            var o = new JsonOut().Arr();
            foreach (var kv in w.recoveryBoxes)
            {
                var b = kv.Value; if (b == null) continue;
                o.Obj().Num("id", kv.Key).Vec("pos", b.position).Num("kg", b.Total).End();
            }
            return o.ToString();
        }
    }
}

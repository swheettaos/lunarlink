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
            Api.Get("/research/projects", "Every research project (Moon Sweepers 1.1: 47): its tab, the projects it needs, the goods and kg it takes, seconds, what it unlocks, and whether it's done", r => Projects(Api.World));
            Api.Get("/phases", "The game's second phase: whether it has started, and each player's step in it", r => Phases(Api.World));
            Api.Get("/milestones", "Milestones: each goal's metric, target and your progress, done or not, team or yours, and the team milestones", r => Milestones(Api.World));
            Api.Get("/recovery", "Recovery boxes waiting to be picked up: where, and the kg in each", r => Recovery(Api.World));
            Api.Post("/recovery/remove", "?ids=1,2,3 or ?all=1 : recovery boxes gone, their goods with them (nobody is paid for them)", r => RemoveRecovery(Api.World, r));
        }

        // What the game does when a box has been emptied (TakeRecoveryBox: its contents taken, then dropped from
        // recoveryBoxes and BoxChanged told to the crew, so crew-mates' games drop it too), without the goods going into
        // anyone's pack: a pack holds far less than the boxes a teardown leaves. The boxes are drawn again next frame.
        static string RemoveRecovery(MoonWorld w, Req req)
        {
            var ids = new System.Collections.Generic.List<int>();
            if (req.Query["all"] == "1") foreach (var kv in w.recoveryBoxes) ids.Add(kv.Key);
            else ids.AddRange(Api.Ids(req, "ids"));
            if (ids.Count == 0) return Api.Result(false, "ids= (from GET /recovery) or all=1");
            int removed = 0, missing = 0; double kg = 0;
            foreach (var id in ids)
            {
                if (!w.recoveryBoxes.TryGetValue(id, out var b) || b == null) { missing++; continue; }
                kg += b.Total;
                var held = b.kg; if (held != null) for (int i = 0; i < held.Length; i++) held[i] = 0;
                w.recoveryBoxes.Remove(id);
                try { MoonCrewSession.BoxChanged(w, b); } catch (System.Exception caught) { Quiet.Note(caught); }
                removed++;
            }
            w.renderingRecoveryPending = true;
            Plugin.L.LogInfo($"recovery boxes: {removed} removed ({kg:0.#} kg), {missing} not there");
            return new JsonOut().Obj().Bool("ok", missing == 0).Num("removed", removed).Num("missing", missing).Num("kg", kg)
                .Num("left", w.recoveryBoxes.Count).End();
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

        static string Projects(MoonWorld w)
        {
            var done = new System.Collections.Generic.HashSet<string>();
            try { foreach (var id in w.ResearchDoneIds()) done.Add(id); } catch (System.Exception caught) { Quiet.Note(caught); }
            var all = MoonResearch.All;
            var o = new JsonOut().Obj().Num("done", done.Count).Arr("projects");
            for (int i = 0; all != null && i < all.Length; i++)
            {
                var p = all[i]; if (p == null) continue;
                o.Obj().Str("id", p.id).Str("name", p.name).Str("tab", p.tab.ToString()).Bool("done", done.Contains(p.id)).Num("seconds", p.seconds)
                 .Str("unlocks", p.unlocks).Str("change", p.change).Arr("needs");
                if (p.needIndex != null) foreach (var n in p.needIndex) if (n >= 0 && n < all.Length && all[n] != null) o.Str(all[n].id);
                o.End().Arr("goods");
                for (int g = 0; p.goods != null && g < p.goods.Length; g++)
                    o.Obj().Str("cargo", StorageArea.Cargo((int)p.goods[g])).Num("kg", p.normalKg != null && g < p.normalKg.Length ? p.normalKg[g] : 0).End();
                o.End().End();
            }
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

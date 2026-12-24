using MoonCleaners;

namespace LunarLink
{
    // Progress (Moon Sweepers 1.1.2): research (the project running, the queue, the goods banked for it), the second
    // phase of the game and where each player is in it, and recovery boxes (what a player dropped, waiting to be picked up).
    static class ProgressArea
    {
        internal static void Start()
        {
            Api.Get("/research", "Research: whether it's open, the project running and seconds left, the queue, goods banked for it, grants", r => Research(Api.World));
            Api.Get("/phases", "The game's second phase: whether it has started, and each player's step in it", r => Phases(Api.World));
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

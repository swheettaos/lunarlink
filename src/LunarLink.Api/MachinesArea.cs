using MoonCleaners;
using UnityEngine;

namespace LunarLink
{
    // Machines (Moon Sweepers 1.1.2): each production machine's recipe and on/off setting, what it's doing, its belt speed
    // and the minute it last finished; the recipes each kind can run; and changing a machine's setting through the game's
    // own call (SetMachine) as the host.
    static class MachinesArea
    {
        internal static void Start()
        {
            Api.Get("/machines", "?id= : every production machine (or one): its recipe and on/off setting, progress, belt speed and its last minute's output", r => Machines(Api.World, r));
            Api.Get("/machines/recipes", "The recipes each kind of machine can run: name and seconds, by kind", r => Recipes(Api.World));
            Api.Post("/machines/set", "?id=&off=0|1&recipe= : switch a machine off or on, or change its recipe (its number in /machines/recipes)", r => SetMachine(Api.World, r));
        }

        static string Machines(MoonWorld w, Req req)
        {
            int only = Api.Qi(req, "id", -1);
            var o = new JsonOut().Arr();
            foreach (var kv in w.production)
            {
                var p = kv.Value; if (p == null || (only >= 0 && p.Id != only)) continue;
                o.Obj().Num("id", p.Id).Num("kind", p.Kind).Str("name", p.processor?.name).Bool("off", p.Off).Num("recipe", p.Recipe);
                try { o.Str("recipeName", w.RecipeOf(p)?.name); } catch (System.Exception caught) { Quiet.Note(caught); o.Null("recipeName"); }
                o.Bool("running", p.Running).Num("progress", p.progress).Num("cycleSeconds", p.cycleDuration).Bool("disconnected", p.disconnected)
                 .Str("status", p.Status).Str("flow", p.flowStatus).Str("power", p.powerStatus);
                try { o.Num("beltSpeed", w.MachineBeltSpeed(p.Id)); } catch (System.Exception caught) { Quiet.Note(caught); }
                try
                {
                    var m = w.ProductionLastMinute(p);
                    o.Obj("lastMinute").Num("cycles", m.Cycles).Num("outputKg", m.OutputKg).Num("effectiveSeconds", m.EffectiveSeconds)
                     .Num("observedSeconds", m.ObservedSeconds).End();
                }
                catch (System.Exception caught) { Quiet.Note(caught); o.Null("lastMinute"); }
                if (w.depots.TryGetValue(p.Id, out var d)) o.Vec("pos", new Vector3(d.x, d.y, d.z));
                o.End();
            }
            return o.ToString();
        }

        // every kind's recipes, from the first machine of that kind
        static string Recipes(MoonWorld w)
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            var o = new JsonOut().Arr();
            foreach (var kv in w.production)
            {
                var p = kv.Value; if (p?.processor == null || !seen.Add(p.Kind)) continue;
                o.Obj().Num("kind", p.Kind).Str("name", p.processor.name).Arr("recipes");
                var recipes = p.processor.Recipes;
                for (int i = 0; recipes != null && i < recipes.Length; i++)
                {
                    var r = recipes[i]; if (r == null) { o.Null(null); continue; }
                    o.Obj().Num("recipe", i).Str("name", r.name).Num("seconds", r.seconds).End();
                }
                o.End().End();
            }
            return o.ToString();
        }

        static string SetMachine(MoonWorld w, Req req)
        {
            int id = Api.Qi(req, "id", -1);
            MoonProductionState p = null;
            foreach (var kv in w.production) if (kv.Value != null && kv.Value.Id == id) { p = kv.Value; break; }
            if (p == null) return Api.Result(false, "id= must be a production machine (GET /machines)");
            bool off = req.Query["off"] != null ? req.Query["off"] == "1" : p.Off;
            int recipe = Api.Qi(req, "recipe", p.Recipe);
            int count = p.processor?.Recipes?.Length ?? 0;
            if (req.Query["recipe"] != null && (recipe < 0 || recipe >= count)) return Api.Result(false, "recipe= is 0 to " + (count - 1) + " for this machine (GET /machines/recipes)");
            bool ok = w.SetMachine(MoonCrew.LocalPlayerId, id, off, recipe);
            return new JsonOut().Obj().Bool("ok", ok).Num("id", id).Bool("off", off).Num("recipe", recipe).End();
        }
    }
}

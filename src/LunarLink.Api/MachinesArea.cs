using System;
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
            Api.Get("/machines/recipes", "Every machine kind's recipes from the game's catalogue: what each takes and makes, and seconds per cycle", r => Recipes(Api.World));
            Api.Get("/machines/history", "?id=&buckets=60 : a machine's meter: its condition and rate, and its recent buckets (kg made against what it could have, seconds producing, starved, blocked, unpowered, off)", r => History(Api.World, r));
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
                try { o.Str("condition", p.measurement?.State.ToString()); } catch (Exception caught) { Quiet.Note(caught); }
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
        // every machine kind the game defines, found once from the defined kinds (WorldArea.DefinedKinds)
        static System.Collections.Generic.List<int> kinds;
        internal static System.Collections.Generic.List<int> Kinds(MoonWorld w)
        {
            if (kinds != null) return kinds;
            var list = new System.Collections.Generic.List<int>();
            foreach (var k in WorldArea.DefinedKinds(w)) try { if (MoonWorld.IsProcessor(k)) list.Add(k); } catch (Exception caught) { Quiet.Note(caught); }
            return kinds = list;
        }

        // A recipe's goods are boxed (MoonCargo, double) tuples, whose fields the interop wrapper reads from the wrong place
        // ("#16, 0 kg"): read the unboxed struct itself, the cargo byte first and the kg 8 bytes in.
        static void Goods(JsonOut o, string name, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppSystem.ValueTuple<MoonCargo, double>> list)
        {
            o.Arr(name);
            for (int i = 0; list != null && i < list.Length; i++)
            {
                var g = list[i]; if (g == null) continue;
                var raw = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_unbox(g.Pointer);
                byte cargo = System.Runtime.InteropServices.Marshal.ReadByte(raw);
                double kg = BitConverter.Int64BitsToDouble(System.Runtime.InteropServices.Marshal.ReadInt64(raw + 8));
                o.Obj().Str("cargo", StorageArea.Cargo(cargo)).Num("kg", kg).End();
            }
            o.End();
        }

        // every machine kind's recipes from the game's catalogue (built or not): what each takes and makes, and how long
        static string Recipes(MoonWorld w)
        {
            var o = new JsonOut().Arr();
            foreach (var kind in Kinds(w))
            {
                var spec = MoonWorld.Processor(kind); if (spec == null) continue;
                o.Obj().Num("kind", kind).Str("name", spec.name).Num("runningKw", spec.runningKw).Arr("recipes");
                var recipes = spec.Recipes;
                for (int i = 0; recipes != null && i < recipes.Length; i++)
                {
                    var r = recipes[i]; if (r == null) { o.Null(null); continue; }
                    o.Obj().Num("recipe", i).Str("name", r.name).Num("seconds", r.seconds);
                    Goods(o, "takes", r.takes); Goods(o, "makes", r.makes);
                    o.End();
                }
                o.End().End();
            }
            return o.ToString();
        }

        // A sample as the game's machine view shows it: seconds, kg made and what it could have made, and the seconds it
        // spent producing, short of input, blocked at its output, short of power or switched off
        static void Sample(JsonOut o, string name, MoonMachineSample m) =>
            o.Obj(name).Num("seconds", m.Seconds).Num("actualKg", m.ActualKg).Num("potentialKg", m.PotentialKg).Num("uptime", m.Uptime)
             .Num("efficiency", m.Efficiency).Num("kgPerMinute", m.ActualKgPerMinute).Num("potentialKgPerMinute", m.PotentialKgPerMinute)
             .Obj("secondsBy").Num("producing", m.Producing).Num("input", m.Input).Num("output", m.Output).Num("electricity", m.Electricity)
             .Num("disabled", m.Disabled).Num("other", m.Other).End().End();

        // the machine's meter (MoonProductionState.measurement), which every machine keeps: its condition and rate now, the
        // bucket filling now, and its last ?buckets= closed buckets (Width seconds each), oldest first
        static string History(MoonWorld w, Req req)
        {
            int id = Api.Qi(req, "id", -1), want = Math.Clamp(Api.Qi(req, "buckets", 60), 1, 10000);
            MoonProductionState p = null;
            foreach (var kv in w.production) if (kv.Value != null && kv.Value.Id == id) { p = kv.Value; break; }
            if (p == null) return Api.Result(false, "id= must be a production machine (GET /machines)");
            var m = p.measurement;
            if (m == null) return Api.Result(false, "this machine has no meter yet");
            int n = Math.Min(want, m.filled);
            var o = new JsonOut().Obj().Num("id", id).Str("name", p.processor?.name).Str("condition", m.State.ToString()).Num("rate", m.rate)
                .Num("fullRate", m.FullRate).Num("bucketSeconds", MachineMeter.Width).Num("kept", m.filled);
            Sample(o, "now", m.open);
            o.Arr("buckets");
            for (int i = n - 1; i >= 0; i--)
                try { Sample(o, null, m.Back(i).Expand(MachineMeter.Width)); } catch (Exception caught) { Quiet.Note(caught); break; }
            return o.End().ToString();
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

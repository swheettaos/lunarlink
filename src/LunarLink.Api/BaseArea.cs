using System;
using MoonCleaners;
using UnityEngine;

namespace LunarLink
{
    // Is a base working: production machines, capsule catchers, the solar grids and the robots.
    static class BaseArea
    {
        internal static void Start()
        {
            Api.Get("/production", "Every production machine: cycles, progress, power, status, stored dust/sand/stone per slot", r => Production(Api.World));
            Api.Get("/catchers", "Every capsule catcher: kg stored, full, and whether its outlet works", r => Catchers(Api.World));
            Api.Get("/power", "The power grids: panels, machines, poles, stations, supply, demand, use, satisfaction, battery charge; and the panel types", r => Power(Api.World));
            Api.Get("/power/nodes", "?grid= : every power node (pole, panel, station or powered machine) by grid, with the nodes each is cabled to, and each grid's meter", r => PowerNodes(Api.World, r));
            Api.Get("/power/history", "?grid=&points=60 : a grid's recent power readings, oldest first: generation, consumption, demand, deficit, battery", r => PowerHistory(Api.World, r));
            Api.Get("/base/health",
                "?x=&y=&z=&r=100 : is a base working - machines the game says are stuck (and why), catchers with a dead " +
                    "outlet, robots docked here not cleaning, and power grids short anywhere; idle machines are only counted",
                    r => Health(Api.World, r));
            Api.Get("/robots", "Every J.O.O.N.A.S.: the game's robot map (dock, state, kg carried) with the region under it", r => RobotMap.Robots(Api.World));
        }


        // Everything within r metres of a point that isn't working, in one answer. A machine counts as a problem only when the
        // game gives a reason (status, flow or power text); one simply between cycles or waiting says nothing and is only
        // counted (idle). A full catcher is normal while its outlet drains it, so only a dead outlet is a problem. Grids
        // have no position, so every short grid is listed.
        static string Health(MoonWorld w, Req req)
        {
            var at = new Vector3(Api.Qf(req, "x", 0), Api.Qf(req, "y", 0), Api.Qf(req, "z", 0)); float r = Api.Qf(req, "r", 100f);
            bool Near(int id) => w.depots.TryGetValue(id, out var d) && (new Vector3(d.x, d.y, d.z) - at).sqrMagnitude <= r * r;
            int problems = 0, machinesHere = 0, catchersHere = 0, robotsHere = 0, idle = 0;
            var o = new JsonOut().Obj().Arr("machines");
            foreach (var kv in w.production)
            {
                var p = kv.Value; if (!Near(p.Id)) continue; machinesHere++;
                if (p.Running) continue;
                if (string.IsNullOrEmpty(p.Status) && string.IsNullOrEmpty(p.flowStatus) && string.IsNullOrEmpty(p.powerStatus)) { idle++; continue; }
                problems++;
                o.Obj().Num("id", p.Id).Num("kind", p.Kind).Str("status", p.Status).Str("flow", p.flowStatus).Str("power", p.powerStatus).End();
            }
            o.End().Arr("catchers");
            foreach (var kv in w.depots)
            {
                var d = kv.Value; if (d.kind != MoonWorld.CapsuleCatcherKind || !Near(d.id)) continue; catchersHere++;
                bool outlet = w.CatcherHasOutfeed(d.id);
                if (outlet) continue;
                problems++;
                o.Obj().Num("id", d.id).Num("kg", w.CatcherKilograms(d.id)).Bool("full", w.CatcherStoreFull(d.id, w.CatcherKilograms(d.id))).Bool("outlet", outlet).End();
            }
            o.End().Arr("robots");
            try
            {
                var list = new Il2CppSystem.Collections.Generic.List<MoonWorld.MapRobot>(); w.MapRobots(list);
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list.get_Item(i); if (!Near(m.dock)) continue; robotsHere++;
                    if ((m.status ?? "").StartsWith("Cleaning", StringComparison.OrdinalIgnoreCase)) continue;
                    problems++;
                    o.Obj().Num("dock", m.dock).Num("number", m.number).Str("status", m.status).Num("kg", m.kilograms).End();
                }
            }
            catch (Exception e) { o.Str("robot map failed: " + e.Message); }
            o.End().Arr("shortGrids");
            foreach (var kv in w.powerGrids)
            {
                var g = kv.Value; if (g.machines == 0 || g.satisfaction >= 0.99f) continue;
                problems++;
                o.Obj().Num("id", g.id).Num("machines", g.machines).Num("satisfaction", g.satisfaction)
                 .Num("supplyKw", g.supplyKw).Num("demandKw", g.demandKw).Num("storedKwh", g.storedKwh).End();
            }
            o.End().Obj("here").Num("machines", machinesHere).Num("idleMachines", idle).Num("catchers", catchersHere).Num("robots", robotsHere).End();
            return o.Num("problems", problems).Bool("ok", problems == 0).ToString();
        }

        static string Production(MoonWorld w)
        {
            var o = new JsonOut().Obj().Num("clock", w.productionClock).Arr("machines");
            foreach (var kv in w.production)
            {
                var p = kv.Value;
                o.Obj().Num("id", p.Id).Num("kind", p.Kind).Num("cycles", p.Cycles).Num("progress", p.Progress).Bool("running", p.Running)
                 .Num("power", p.Power).Num("demandKw", p.DemandKw).Num("usedKw", p.UsedKw).Num("lastCycle", p.lastCycle).Num("lastInput", p.lastInput)
                 .Str("status", p.Status).Str("flow", p.flowStatus).Str("powerStatus", p.powerStatus);
                var spec = MoonWorld.Processor(p.Kind);
                if (spec != null && spec.slotNames != null)
                {
                    o.Arr("slots");
                    for (int s = 0; s < spec.slotNames.Length; s++)
                        o.Obj().Str("name", spec.slotNames[s]).Num("stored", p.Stored(s)).Num("capacity", p.Capacity(s)).End();
                    o.End();
                }
                o.End();
            }
            return o.ToString();
        }

        static string Catchers(MoonWorld w)
        {
            var o = new JsonOut().Obj().Num("storeKg", MoonWorld.CatcherStoreKg).Arr("catchers");
            foreach (var kv in w.depots)
            {
                var d = kv.Value;
                if (d.kind != MoonWorld.CapsuleCatcherKind) continue;
                o.Obj().Num("id", d.id).Num("kg", w.CatcherKilograms(d.id)).Bool("full", w.CatcherStoreFull(d.id, w.CatcherKilograms(d.id))).Bool("outfeed", w.CatcherHasOutfeed(d.id)).End();
            }
            return o.ToString();
        }

        static void Electricity(JsonOut o, string name, MoonElectricity e) =>
            o.Obj(name).Num("seconds", e.Seconds).Num("generationKw", e.GenerationKw).Num("consumptionKw", e.ConsumptionKw).Num("demandKw", e.DemandKw)
             .Num("deficitKw", e.DeficitKw).Num("peakKw", e.PeakKw).Num("chargingKw", e.ChargingKw).Num("dischargingKw", e.DischargingKw)
             .Num("storedKwh", e.StoredKwh).Num("capacityKwh", e.CapacityKwh).Num("outageSeconds", e.OutageSeconds).End();

        // the game's power network since 1.1.2: nodes in components (a grid each, its index), cabled to each other (links)
        static System.Collections.Generic.List<MoonWorld.PowerComponent> Grids(MoonWorld w)
        {
            var grids = new System.Collections.Generic.List<MoonWorld.PowerComponent>();
            foreach (var n in w.PowerNodesInOrder()) if (n?.group != null && !grids.Contains(n.group)) grids.Add(n.group);
            return grids;
        }

        static string PowerNodes(MoonWorld w, Req req)
        {
            int only = Api.Qi(req, "grid", -1);
            var o = new JsonOut().Arr();
            foreach (var g in Grids(w))
            {
                if (only >= 0 && g.index != only) continue;
                o.Obj().Num("grid", g.index).Num("anchor", g.anchorId).Num("nodes", g.members?.Count ?? 0);
                if (g.meter != null) { Electricity(o, "now", g.meter.current); Electricity(o, "total", g.meter.sum); }
                o.Arr("members");
                if (g.members != null) foreach (var n in g.members)
                {
                    if (n == null) continue;
                    o.Obj().Num("id", n.record?.id ?? -1).Num("kind", n.record?.kind ?? -1).Vec("pos", n.position)
                     .Str("role", n.pole ? "pole" : n.panel ? "panel" : n.station ? "station" : "machine").Num("radius", n.radius).Arr("links");
                    if (n.links != null) foreach (var l in n.links) if (l?.record != null) o.Num(l.record.id);
                    o.End().End();
                }
                o.End().End();
            }
            return o.ToString();
        }

        static string PowerHistory(MoonWorld w, Req req)
        {
            int grid = Api.Qi(req, "grid", -1), points = System.Math.Clamp(Api.Qi(req, "points", 60), 1, 1000);
            var g = Grids(w).Find(x => x.index == grid);
            if (g == null) return Api.Result(false, "grid= must be a grid (GET /power/nodes lists them)");
            var m = g.meter; if (m == null) return Api.Result(false, "this grid has no meter yet");
            var o = new JsonOut().Obj().Num("grid", grid).Num("stepSeconds", m.width).Num("count", m.count);
            Electricity(o, "now", m.current);
            o.Arr("points");
            int n = System.Math.Min(points, m.count);
            for (int i = n - 1; i >= 0; i--)
                try { var e = m.At(i); Electricity(o, null, e); } catch (System.Exception caught) { Quiet.Note(caught); break; }
            return o.End().ToString();
        }

        static string Power(MoonWorld w)
        {
            var o = new JsonOut().Obj().Obj("panels");
            foreach (var (name, p) in new[] { ("post", MoonWorld.PostPanel), ("twin", MoonWorld.TwinPanel), ("tracker", MoonWorld.TrackerPanel) })
                if (p == null) o.Null(name);
                else o.Obj(name).Str("name", p.name).Num("peakKw", p.peakKw).Num("batteryKwh", p.batteryKwh).Num("range", p.range).End();
            o.End().Arr("grids");
            foreach (var kv in w.powerGrids)
            {
                var g = kv.Value;
                o.Obj().Num("id", g.id).Num("panels", g.panels).Num("machines", g.machines).Num("poles", g.poles).Num("stations", g.stations)
                 .Bool("hasSource", g.HasSource).Num("supplyKw", g.supplyKw).Num("demandKw", g.demandKw)
                 .Num("usedKw", g.usedKw).Num("peakKw", g.peakKw).Num("satisfaction", g.satisfaction).Num("storedKwh",
                     g.storedKwh).Num("capacityKwh", g.capacityKwh).End();
            }
            return o.ToString();
        }
    }
}

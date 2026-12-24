using System;
using MoonCleaners;

namespace LunarLink
{
    // Storage (Moon Sweepers 1.1.2): silos, which hold goods and send one kind out onto a belt, sorters, which send each
    // kind of goods out of the port its filter names, and the ground freight a vehicle carries. Changes go through the game's own calls (SetSilo, SetSorter) as
    // the host, so a crew game hears of them as of any change the host makes.
    static class StorageArea
    {
        internal static void Start()
        {
            Api.Get("/silos", "Every silo: kg held, each slot's goods, what it sends out, whether it holds, and why it's waiting", r => Silos(Api.World));
            Api.Post("/silos/set", "?id=&hold=0|1&output= : a silo's hold switch and the goods it sends out (a cargo name or number)", r => SetSilo(Api.World, r));
            Api.Get("/sorters", "Every sorter: its outputs, each one's port and filter, the last output used, and goods it's stuck on", r => Sorters(Api.World));
            Api.Get("/freight", "The ground freight being carried: capacity, bays, and each box (id, position, kg, compressed)", r => Freight(Api.World));
            Api.Post("/sorters/set", "?id=&output=&filter= : the goods one output of a sorter takes (a cargo name or number)", r => SetSorter(Api.World, r));
        }

        // a cargo byte as its name when the game has one (Dust, Sand...), else its number
        internal static string Cargo(int b) => b >= 0 && b <= 255 && Enum.IsDefined(typeof(MoonCargo), (byte)b) ? ((MoonCargo)b).ToString() : "#" + b;   // MoonCargo is a byte enum

        // ?output= / ?filter= : a cargo name (case ignored) or number
        static bool CargoArg(Req req, string k, out byte b)
        {
            b = 0; var s = req.Query[k];
            if (string.IsNullOrEmpty(s)) return false;
            if (byte.TryParse(s, out b)) return true;
            if (Enum.TryParse<MoonCargo>(s.TrimStart('#'), true, out var c)) { b = (byte)c; return true; }
            return false;
        }

        static string Silos(MoonWorld w)
        {
            var o = new JsonOut().Arr();
            foreach (var kv in w.silos)
            {
                int id = kv.Key; var s = kv.Value; if (s == null) continue;
                o.Obj().Num("id", id).Num("kg", w.SiloKilograms(id)).Num("shownKg", w.SiloDisplayKg(id)).Bool("hold", s.hold)
                 .Str("output", Cargo(s.output)).Num("outputCode", s.output).Str("waiting", s.wait.ToString()).Num("sends", w.SiloSends(id))
                 .Str("activity", w.SiloActivity(id));
                if (w.depots.TryGetValue(id, out var d)) o.Vec("pos", new UnityEngine.Vector3(d.x, d.y, d.z));
                o.Arr("slots");
                int slots = s.slots?.Length ?? 0;
                for (int i = 0; i < slots; i++)
                {
                    var st = w.SiloSlot(id, i);
                    if (st.Empty) { o.Null(null); continue; }
                    o.Obj().Str("cargo", Cargo((int)st.cargo)).Num("count", st.count).Num("kg", st.kilograms).End();
                }
                o.End().End();
            }
            return o.ToString();
        }

        static string SetSilo(MoonWorld w, Req req)
        {
            int id = Api.Qi(req, "id", -1);
            if (!w.IsSiloId(id) || !w.silos.TryGetValue(id, out var s)) return Api.Result(false, "id= must be a silo (GET /silos)");
            bool hold = req.Query["hold"] != null ? req.Query["hold"] == "1" : s.hold;
            byte output = s.output;
            if (req.Query["output"] != null && !CargoArg(req, "output", out output)) return Api.Result(false, "output= is a cargo name (Dust, Sand, Stone...) or number");
            string message = null;
            bool ok = w.SetSilo(MoonCrew.LocalPlayerId, id, hold, output, out message);
            return new JsonOut().Obj().Bool("ok", ok).Str("message", message).Num("id", id).Bool("hold", hold).Str("output", Cargo(output)).End();
        }

        static string Sorters(MoonWorld w)
        {
            var o = new JsonOut().Arr();
            foreach (var kv in w.depots)
            {
                int id = kv.Key; if (!w.IsSorter(id)) continue;
                var d = kv.Value; int outputs = w.SorterOutputCount(id);
                o.Obj().Num("id", id).Num("kind", d.kind).Vec("pos", new UnityEngine.Vector3(d.x, d.y, d.z)).Num("lastOutput", w.SorterLastOutput(id));
                if (w.SorterStuck(id, out var stuck)) o.Str("stuckOn", Cargo((int)stuck)); else o.Null("stuckOn");
                o.Arr("outputs");
                for (int i = 0; i < outputs; i++)
                {
                    byte f = w.SorterFilter(id, i);
                    o.Obj().Num("output", i).Num("port", w.SorterOutputPort(id, i)).Str("filter", Cargo(f)).Num("filterCode", f).End();
                }
                o.End().End();
            }
            return o.ToString();
        }

        static string Freight(MoonWorld w)
        {
            var f = w.groundFreight;
            var o = new JsonOut().Obj().Num("sequence", w.FreightSequence);
            if (f == null) return o.Null("freight").ToString();
            o.Num("capacityKg", MoonGroundFreight.Capacity).Num("bays", MoonGroundFreight.Bays).Arr("boxes");
            var boxes = f.boxes; double kg = 0;
            for (int i = 0; boxes != null && i < boxes.Length; i++)
            {
                var b = boxes[i]; if (b.kg <= 0 && b.id == 0) continue;
                kg += b.kg;
                o.Obj().Num("id", b.id).Vec("pos", b.position).Num("kg", b.kg).Bool("compressed", b.compressed).End();
            }
            return o.End().Num("kg", kg).ToString();
        }

        static string SetSorter(MoonWorld w, Req req)
        {
            int id = Api.Qi(req, "id", -1), output = Api.Qi(req, "output", -1);
            if (!w.IsSorter(id)) return Api.Result(false, "id= must be a sorter (GET /sorters)");
            if (output < 0 || output >= w.SorterOutputCount(id)) return Api.Result(false, "output= is 0 to " + (w.SorterOutputCount(id) - 1));
            if (!CargoArg(req, "filter", out var filter)) return Api.Result(false, "filter= is a cargo name (Dust, Sand, Stone...) or number");
            string message = null;
            bool ok = w.SetSorter(MoonCrew.LocalPlayerId, id, output, filter, out message);
            return new JsonOut().Obj().Bool("ok", ok).Str("message", message).Num("id", id).Num("output", output).Str("filter", Cargo(filter)).End();
        }
    }
}

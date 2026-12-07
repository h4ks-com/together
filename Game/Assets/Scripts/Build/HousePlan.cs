using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The house's rooms as the plan has them (Resources/house.json): which room a point is in, its box in the world,
    /// its floor and ceiling. The plan's x and y run across and its z up; the game's world is (-x, z, -y).
    /// </summary>
    public static class HousePlan
    {
        public class Room
        {
            public string id, name, storey, storeyName, kind;
            public Bounds box;                 // in the world
            public float Floor => box.min.y;
            public float Ceiling => box.max.y;
            /// <summary>"Her bedroom (upstairs)", or a name of its own for rooms that run through every storey.</summary>
            public string FullName => storey == "*" ? name : $"{name} ({storeyName.ToLowerInvariant()})";
        }

        static List<Room> _rooms;

        public static List<Room> Rooms
        {
            get
            {
                if (_rooms != null) return _rooms;
                _rooms = new List<Room>();
                var house = Resources.Load<TextAsset>("house");
                if (house == null) return _rooms;
                var j = JObject.Parse(house.text);
                var storeys = new Dictionary<string, string>();
                foreach (var s in (JArray)j["storeys"]) storeys[(string)s["id"]] = (string)s["name"];
                foreach (var r in (JArray)j["rooms"])
                {
                    var rect = (JArray)r["rect"];
                    float x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3], z = (float)r["z"], h = (float)r["h"];
                    var min = new Vector3(-x1, z, -y1);
                    var max = new Vector3(-x0, z + h, -y0);
                    string st = (string)r["storey"];
                    var b = new Bounds((min + max) * 0.5f, max - min);
                    _rooms.Add(new Room
                    {
                        id = (string)r["id"], name = (string)r["name"], storey = st, kind = (string)r["kind"],
                        storeyName = storeys.TryGetValue(st ?? "", out var sn) ? sn : st, box = b,
                    });
                }
                return _rooms;
            }
        }

        /// <summary>The room a point is in (rooms of a single storey first), or null outside.</summary>
        public static Room At(Vector3 world)
        {
            Room any = null;
            foreach (var r in Rooms)
            {
                var b = r.box;
                if (world.x < b.min.x || world.x > b.max.x || world.z < b.min.z || world.z > b.max.z) continue;
                if (world.y < b.min.y - 0.4f || world.y >= b.max.y - 0.02f) continue;
                if (r.storey != "*") return r;
                any = any ?? r;
            }
            return any;
        }

        public static string NameAt(Vector3 world) => At(world)?.FullName ?? "Outside";
    }
}

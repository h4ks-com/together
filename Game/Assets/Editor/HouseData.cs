// Together: the house's layout as written by Blender (house.json): rooms, windows, roof windows, stairs and where
// players start. Lights, light probes, reflection probes and the spawn point are all placed from this, so the house
// can grow (more rooms, more storeys) without touching the Unity side.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class HouseData
{
    const string Path_ = "Assets/Art/Apartment/house.json";

    public class Room
    {
        public string id, name, storey, kind;
        public float x0, y0, x1, y1, z, h;
        public float W => x1 - x0;
        public float D => y1 - y0;
        public bool Outdoor => kind == "outdoor";
        /// <summary>A point in the room, in Unity space: fx, fy are 0..1 across the room, up is metres above its floor.</summary>
        public Vector3 At(float fx, float fy, float up) => TogetherBuild.B(x0 + W * fx, y0 + D * fy, z + up);
        public Vector3 Centre(float up) => At(0.5f, 0.5f, up);
        /// <summary>Unity-space bounds of the room's air.</summary>
        public Bounds Bounds
        {
            get
            {
                var a = TogetherBuild.B(x0, y0, z);
                var b = TogetherBuild.B(x1, y1, z + h);
                var bounds = new Bounds(a, Vector3.zero);
                bounds.Encapsulate(b);
                return bounds;
            }
        }
    }

    public class Window
    {
        public string room, side, name;
        public float at, w, zb, zt;
        public int mullions;
        /// <summary>Unity-space point just inside the glass, at mid height, and how big the opening is.</summary>
        public Vector3 Inside(Room r, float inward)
        {
            float z = (zb + zt) / 2;
            switch (side)
            {
                case "N": return TogetherBuild.B(at, r.y1 - inward, z);
                case "S": return TogetherBuild.B(at, r.y0 + inward, z);
                case "E": return TogetherBuild.B(r.x1 - inward, at, z);
                default: return TogetherBuild.B(r.x0 + inward, at, z);
            }
        }
        public float Area => w * (zt - zb);
    }

    static JObject _json;

    public static JObject Json
    {
        get
        {
            if (_json == null && File.Exists(Path_)) _json = JObject.Parse(File.ReadAllText(Path_));
            return _json;
        }
    }

    public static void Reload() => _json = null;

    public static List<Room> Rooms()
    {
        var list = new List<Room>();
        if (Json == null) return list;
        foreach (var r in (JArray)Json["rooms"])
        {
            var rect = (JArray)r["rect"];
            list.Add(new Room
            {
                id = (string)r["id"], name = (string)r["name"], storey = (string)r["storey"], kind = (string)r["kind"],
                x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3], z = (float)r["z"], h = (float)r["h"],
            });
        }
        return list;
    }

    public static List<Window> Windows()
    {
        var list = new List<Window>();
        if (Json == null) return list;
        foreach (var w in (JArray)Json["windows"])
            list.Add(new Window
            {
                room = (string)w["room"], side = (string)w["side"], name = (string)w["name"], at = (float)w["at"], w = (float)w["w"],
                zb = (float)w["zb"], zt = (float)w["zt"], mullions = (int)w["mullions"],
            });
        return list;
    }

    /// <summary>Roof windows: Unity-space centre and the direction pointing down into the room.</summary>
    public static List<(Vector3 centre, Vector3 inward, float area)> RoofWindows()
    {
        var list = new List<(Vector3, Vector3, float)>();
        if (Json == null || Json["roofWindows"] == null) return list;
        foreach (var w in (JArray)Json["roofWindows"])
        {
            var c = (JArray)w["centre"];
            var n = (JArray)w["normal"];
            var normal = TogetherBuild.B((float)n[0], (float)n[1], (float)n[2]);
            list.Add((TogetherBuild.B((float)c[0], (float)c[1], (float)c[2]), -normal.normalized, (float)w["w"] * (float)w["l"]));
        }
        return list;
    }

    /// <summary>Where players start, in Unity space, and which way they face.</summary>
    public static (Vector3 pos, Quaternion rot) Spawn()
    {
        if (Json == null) return (TogetherBuild.B(7.0f, 1.2f, 0.05f), Quaternion.identity);
        var s = (JArray)Json["spawn"];
        float x = (float)s[0], y = (float)s[1], z = (float)s[2], yaw = (float)s[3];
        var pos = TogetherBuild.B(x, y, z + 0.05f);
        var ahead = TogetherBuild.B(x + Mathf.Sin(yaw * Mathf.Deg2Rad), y + Mathf.Cos(yaw * Mathf.Deg2Rad), z) - TogetherBuild.B(x, y, z);
        return (pos, Quaternion.LookRotation(ahead.normalized));
    }

    public static Room Find(string id) => Rooms().FirstOrDefault(r => r.id == id);
}

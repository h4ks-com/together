using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// What a thing is made of, for how it falls and what it sounds like: a cushion lands with a soft whump and stays
    /// put, a pan clangs, a plate clinks, a book flaps, a wooden stool knocks. Read from the thing's own materials
    /// (each is named for what it is: fabric, wood, metal, ceramic, glass, plastic, paper, plant, food, stone), and
    /// for scanned models, whose one material says nothing, from the words in its name.
    /// </summary>
    public static class Stuff
    {
        public enum Kind { Soft, Wood, Metal, China, Glass, Plastic, Paper, Plant, Food, Stone }

        static readonly Dictionary<int, Kind> _known = new Dictionary<int, Kind>();
        static readonly PhysicsMaterial[] _physics = new PhysicsMaterial[10];

        static readonly string[] SoftWords = { "cushion", "pillow", "pillows", "plush", "beanbag", "pouf", "blanket", "towel", "mat", "rug", "teddy", "duvet", "throw", "sock", "socks", "jacket", "coat", "curtains" };

        static Kind? FromPrefix(string material)
        {
            int cut = material.IndexOf('_');
            switch ((cut > 0 ? material.Substring(0, cut) : material).ToLowerInvariant())
            {
                case "fabric": case "cloth": case "shoe": return Kind.Soft;
                case "wood": case "cab": return Kind.Wood;
                case "metal": case "enamel": return Kind.Metal;
                case "ceramic": case "tea": return Kind.China;
                case "glass": case "mirror": return Kind.Glass;
                case "plastic": case "rubber": case "tv": case "pc": case "rgb": return Kind.Plastic;
                case "paper": case "book": case "photo": return Kind.Paper;
                case "plant": return Kind.Plant;
                case "food": case "fruit": return Kind.Food;
                case "stone": return Kind.Stone;
            }
            return null;
        }

        static Kind? FromWords(string[] words)
        {
            foreach (var w in words)
                switch (w)
                {
                    case "wooden": case "wood": case "wicker": case "rattan": case "barrel": case "crate": case "bamboo": return Kind.Wood;
                    case "brass": case "metal": case "steel": case "iron": case "bronze": case "kettle": case "pan": case "pot": case "toaster": case "dumbbell": case "kettlebell": case "barbell": case "weight": case "can": return Kind.Metal;
                    case "ceramic": case "vase": case "plate": case "bowl": case "mug": case "cup": case "teapot": case "china": return Kind.China;
                    case "glass": case "bottle": case "bottles": case "jar": case "fishbowl": return Kind.Glass;
                    case "plastic": return Kind.Plastic;
                    case "cardboard": case "book": case "books": case "paper": case "box": case "boxes": return Kind.Paper;
                    case "stone": case "marble": case "concrete": case "clay": return Kind.Stone;
                    case "plant": case "flowers": case "bush": case "tree": return Kind.Plant;
                }
            return null;
        }

        public static Kind Of(Placed p)
        {
            if (p == null) return Kind.Wood;
            int id = p.GetInstanceID();
            if (_known.TryGetValue(id, out var known)) return known;
            var words = ((p.catalogueId ?? "") + " " + (p.label ?? "") + " " + p.name).ToLowerInvariant().Split(' ', '_', ':', '-', '.', '~', '@');
            Kind kind;
            bool soft = false;
            foreach (var w in words) if (System.Array.IndexOf(SoftWords, w) >= 0) soft = true;
            if ((p.catalogueId ?? "").StartsWith("food_")) kind = Kind.Food;
            else if (soft) kind = Kind.Soft;
            else
            {
                // most of it, by how much of the thing each material covers
                var weight = new float[10];
                float unknown = 0;
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    if (mats.Length == 0) continue;
                    var s = r.bounds.size;
                    float share = (s.x * s.y + s.y * s.z + s.z * s.x + 0.0001f) / mats.Length;
                    foreach (var m in mats)
                    {
                        var k = m != null ? FromPrefix(m.name) : null;
                        if (k.HasValue) weight[(int)k.Value] += share; else unknown += share;
                    }
                }
                int best = -1; float total = 0;
                for (int i = 0; i < weight.Length; i++) { total += weight[i]; if (weight[i] > 0 && (best < 0 || weight[i] > weight[best])) best = i; }
                if (best >= 0 && total >= unknown * 0.5f) kind = (Kind)best;
                else kind = FromWords(words) ?? (best >= 0 ? (Kind)best : Hands.IsHeavy(p.Bounds) ? Kind.Wood : Kind.Plastic);
            }
            _known[id] = kind;
            return kind;
        }

        /// <summary>Kilograms for each cubic metre of its box (things are mostly air inside their box).</summary>
        public static float Density(Kind k)
        {
            switch (k)
            {
                case Kind.Soft: return 28f;
                case Kind.Paper: return 160f;
                case Kind.Plant: return 110f;
                case Kind.Plastic: return 140f;
                case Kind.Wood: return 240f;
                case Kind.Food: return 450f;
                case Kind.China: case Kind.Glass: return 480f;
                case Kind.Metal: return 700f;
                default: return 1400f;
            }
        }

        public static float Mass(Placed p, Bounds b) => Mathf.Clamp(b.size.x * b.size.y * b.size.z * Density(Of(p)), 0.05f, 40f);

        /// <summary>How it bounces and slides: a cushion doesn't bounce at all and doesn't slide far.</summary>
        public static PhysicsMaterial Physics(Kind k)
        {
            if (_physics[(int)k] != null) return _physics[(int)k];
            float bounce, grip;
            switch (k)
            {
                case Kind.Soft: bounce = 0f; grip = 0.95f; break;
                case Kind.Food: case Kind.Paper: case Kind.Plant: bounce = 0.04f; grip = 0.7f; break;
                case Kind.Plastic: bounce = 0.32f; grip = 0.45f; break;
                case Kind.Wood: bounce = 0.22f; grip = 0.5f; break;
                case Kind.Stone: bounce = 0.08f; grip = 0.6f; break;
                default: bounce = 0.18f; grip = 0.4f; break;
            }
            return _physics[(int)k] = new PhysicsMaterial("stuff " + k)
            {
                bounciness = bounce, dynamicFriction = grip, staticFriction = grip,
                bounceCombine = k == Kind.Soft ? PhysicsMaterialCombine.Minimum : PhysicsMaterialCombine.Average,
                frictionCombine = k == Kind.Soft ? PhysicsMaterialCombine.Maximum : PhysicsMaterialCombine.Average,
            };
        }

        /// <summary>A thing in the air or tumbling: its weight, how it bounces, and how the air and its own floppiness slow it.</summary>
        public static void Give(Placed p, Rigidbody rb, Collider box, Bounds b)
        {
            var k = Of(p);
            rb.mass = Mass(p, b);
            box.sharedMaterial = Physics(k);
            if (k == Kind.Soft) { rb.linearDamping = 0.5f; rb.angularDamping = 3.5f; }
            else if (k == Kind.Paper || k == Kind.Plant) { rb.linearDamping = 0.3f; rb.angularDamping = 1.2f; }
        }

        /// <summary>The sound of it landing on, or hitting, something: what it is made of, how big it is, how hard it hit.
        /// Landing on something soft (a sofa, a bed, a rug) is quiet whatever it is.</summary>
        public static void Thud(Placed p, Placed onto, Vector3 at, float speed)
        {
            var k = Of(p);
            bool ontoSoft = onto != null && Of(onto) == Kind.Soft;
            var b = p != null ? p.Bounds : new Bounds(at, Vector3.one * 0.2f);
            float big = Mathf.Clamp01(Mathf.Max(b.size.x, b.size.y, b.size.z) / 0.8f);
            string clip; float loud;
            switch (k)
            {
                case Kind.Soft: clip = "soft"; loud = 0.3f; break;
                case Kind.Wood: clip = "knock"; loud = 0.75f; break;
                case Kind.Metal: clip = "clang"; loud = 0.8f; break;
                case Kind.China: clip = "plate"; loud = 0.6f; break;
                case Kind.Glass: clip = "clink"; loud = 0.55f; break;
                case Kind.Paper: clip = "flap"; loud = 0.45f; break;
                case Kind.Plant: clip = "rustle"; loud = 0.4f; break;
                case Kind.Food: clip = "plop"; loud = 0.4f; break;
                case Kind.Stone: clip = "thud"; loud = 0.85f; break;
                default: clip = "tock"; loud = 0.55f; break;
            }
            if (ontoSoft && k != Kind.Soft) { clip = "soft"; loud = 0.35f; }
            Together.Games.Sounds.Play(clip, at, Mathf.Clamp01(speed / 6f) * loud * Mathf.Lerp(0.7f, 1f, big), Mathf.Lerp(1.45f, 0.75f, big));
        }
    }
}

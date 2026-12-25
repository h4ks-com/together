using System.Collections.Generic;
using System.Linq;
using Together.Animals;
using UnityEngine;

namespace Together.AI
{
    /// <summary>What a companion knows of the animals about: people's pets by name, and the wild ones near.</summary>
    public partial class AiAgent
    {
        string AnimalsLine() => AnimalsAbout(_me.transform.position);
        public static string AnimalsAbout(Vector3 at)
        {
            var pets = new List<string>(); var wild = new Dictionary<string, int>(); var plural = new Dictionary<string, string>();
            foreach (var c in Creature.All)
            {
                if (c == null || !c.gameObject.activeInHierarchy || c.species == null) continue;
                float d = Vector3.Distance(c.transform.position, at);
                if (c.petName != null) { if (d < 25f && pets.Count < 8) pets.Add($"{c.petName()} ({c.owner?.Invoke() ?? "someone"}'s pet {c.species.name}, {d:0} m)"); }
                else if (d < 18f) { wild[c.species.name] = wild.TryGetValue(c.species.name, out int n) ? n + 1 : 1; plural[c.species.name] = c.species.plural; }
            }
            var fish = FishKeep.Kept().Where(k => Vector3.Distance(k.at, at) < 12f).Select(k => $"{k.fish} in the {k.what}").ToList();
            if (pets.Count == 0 && wild.Count == 0 && fish.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            if (fish.Count > 0) sb.Append("Fish kept near you: ").Append(string.Join("; ", fish)).Append(". They were caught with a fishing rod and are kept as pets.\n");
            if (pets.Count > 0) sb.Append("Pets near you: ").Append(string.Join(", ", pets)).Append(". They follow their own person everywhere.\n");
            if (wild.Count > 0) sb.Append("Wild animals near you: ").Append(string.Join(", ", wild.Select(k => k.Value == 1 ? "a " + k.Key : k.Value + " " + plural[k.Key]))).Append(". They are shy and harmless; people win them over by leaving food they like on the ground outdoors, and a wild animal fed often enough becomes that person's pet.\n");
            return sb.ToString();
        }
    }
}

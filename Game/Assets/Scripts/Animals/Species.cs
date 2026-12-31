using System.Linq;

namespace Together.Animals
{
    /// <summary>One kind of animal that lives wild on the street and the island: how it moves, how shy it is, what it
    /// eats, and how long it takes to make friends with. None of them ever hurts anybody.</summary>
    public class Species
    {
        public string id, name, plural, model; public byte code;
        public bool bird, hog, dog, hops;
        /// <summary>Does it fly by itself, on its own wings? (Then it wears no flying gear of its person's.)</summary>
        public bool FliesItself => bird && fly > 0f;
        /// <summary>How much of its level flight is gliding on spread wings between runs of beats (0: it beats all the way).</summary>
        public float Glides => id == "buzzard" ? 0.72f : id == "gull" ? 0.6f : id == "raven" ? 0.45f : id == "owl" ? 0.5f : id == "swallow" ? 0.5f : id == "heron" ? 0.2f : id == "crow" ? 0.22f : id == "pigeon" ? 0.15f : 0f;
        /// <summary>Where it lives: "ground" (any open ground), "water" (ponds and canals), "bank" (beside them), "shore"
        /// (the beach), "garden" (our street and the grass round it), "town" (the built streets), "woods" (the wild country).</summary>
        public string home = "ground";
        /// <summary>Does this kind live in that kind of country? (The island, "city", has all of them, each in its own place.)</summary>
        public bool AtHome(Together.World.BigLand.Kind k)
        {
            if (k == Together.World.BigLand.Kind.city) return true; if (!_lives.TryGetValue(id, out var where)) return false; return System.Array.IndexOf(where.Split(' '), k.ToString()) >= 0;
        }
        static readonly System.Collections.Generic.Dictionary<string, string> _lives = new System.Collections.Generic.Dictionary<string, string>
        {
            ["pigeon"] = "farm canyon isle", ["crow"] = "farm moor wood marsh isle", ["raven"] = "moor frost canyon fire wood", ["hedgehog"] = "farm wood", ["fox"] = "farm moor wood isle",
            ["duck"] = "farm marsh wood moor isle", ["swan"] = "farm marsh", ["goose"] = "farm marsh moor isle", ["heron"] = "farm marsh wood jungle", ["frog"] = "farm marsh wood jungle", ["terrapin"] = "marsh jungle", ["kingfisher"] = "farm marsh wood jungle",
            ["robin"] = "farm wood", ["blackbird"] = "farm wood", ["blue_tit"] = "farm wood", ["starling"] = "farm moor isle", ["rabbit"] = "farm moor isle", ["squirrel"] = "wood", ["sparrow"] = "farm isle",
            ["deer"] = "wood moor", ["badger"] = "farm wood", ["owl"] = "farm wood moor", ["gull"] = "farm moor frost isle marsh savanna wood", ["crab"] = "farm isle jungle savanna marsh dunes wood", ["seal"] = "frost moor isle",
        };
        /// <summary>It floats and paddles (and walks out onto the bank); it wades on long legs; it is a frog, a turtle
        /// (pulls its head in), a crab (goes sideways), a seal, a cat.</summary>
        public bool swims, wader, frog, shell, crab, seal, cat;
        /// <summary>How far nose-up its model stands (levelled out in the air), how far it stands up when it perches (an
        /// owl), and whether it has a long neck that reaches down to eat.</summary>
        public float tilt, upright; public bool neck;
        /// <summary>A water bird flying: how far forward its neck stretches out from how it holds it standing (degrees).</summary>
        public float stretch;
        /// <summary>Only out after dark; only out by day.</summary>
        public bool night, day;
        /// <summary>Its young (their kind, and how many at most follow one mother); this is a young one itself (never alone).</summary>
        public string young; public int brood; public bool little;
        /// <summary>It never leaves where it lives: it becomes a friend for life, not a pet that follows.</summary>
        public bool stays;
        /// <summary>More than one coat (or the cock and the hen): which one goes by the animal's own number.</summary>
        public string[] models;
        public string ModelFor(int seed) => models == null || models.Length == 0 ? model : models[(seed & 0x7fffffff) % models.Length];
        /// <summary>Which of its models is the one that has young following (the hen, the doe).</summary>
        public string mother;
        /// <summary>The place it lives, in words (for Help and the hints).</summary>
        public string where = "on open ground anywhere";
        /// <summary>The noise it makes (a sound's name), and seconds between at the least.</summary>
        public string call; public float callEvery = 14f;
        /// <summary>The noise it makes when something startles it, and when it is glad (its ordinary one if none).</summary>
        public string alarm, glad;
        /// <summary>It sings most as the light goes; it is as noisy by night as by day (the others keep quiet after dark).</summary>
        public bool evensong, nightVoice;
        /// <summary>Metres a second walking, running and flying; metres to one whole step; wing beats a second.</summary>
        public float walk, run, fly, stride, flap;
        /// <summary>How near somebody it doesn't know may come before it moves off (metres).</summary>
        public float shy;
        /// <summary>The kinds of food it takes (Ingredient.kind), or single foods by id.</summary>
        public string[] likes;
        /// <summary>The same, in words a person would say (for hints and the phone): never the kinds' own short names.</summary>
        public string[] eats;
        /// <summary>Single foods it is never given, whatever their kind.</summary>
        public string[] never;
        /// <summary>Cured, smoked, salted and breaded things: not for an animal.</summary>
        static readonly string[] Salted = { "bacon", "sausage", "calabresa", "carne_seca", "kolbasa", "gammon", "pigs_in_blankets", "chipolatas", "smoked_salmon", "red_caviar", "fish_fingers" };
        /// <summary>One of the farm's kinds: it is only ever where people keep it.</summary>
        public bool Farm => home == "kept";
        /// <summary>It crows as the light comes.</summary>
        public bool dawnsong;
        public string Eats => eats == null || eats.Length == 0 ? "" : eats.Length == 1 ? eats[0] : string.Join(", ", eats, 0, eats.Length - 1) + " or " + eats[eats.Length - 1];
        /// <summary>Trust for one feed (1 is a friend for life); the most it will give in one real day; minutes before
        /// another feed counts.</summary>
        public float gain, perDay, gapMin;
        /// <summary>How likely a 48 m square of open ground has some, and how many at most together.</summary>
        public float chance; public int most;
        /// <summary>How big its head is round (a hat's fit) and how long its body (a pair of wings' fit), in metres.</summary>
        public float head = 0.05f, body = 0.3f;

        public bool Likes(Together.Cooking.Ingredient i) => i != null && likes != null && (never == null || !never.Contains(i.id) && !(i.like != null && never.Contains(i.like))) && (likes.Contains(i.kind) || likes.Contains(i.id) || i.like != null && likes.Contains(i.like));
        /// <summary>It can be fed at all (a frog can't: it eats flies).</summary>
        public bool Fed => likes != null && likes.Length > 0 && !little;
        public string A => "aeiou".IndexOf(name[0]) >= 0 ? "an " + name : "a " + name;
        /// <summary>How many feeds, and over how many days at the least, make a friend of one.</summary>
        public int Feeds => gain <= 0 ? 0 : UnityEngine.Mathf.CeilToInt(1f / gain - 0.001f);
        public int Days => perDay <= 0 ? 0 : UnityEngine.Mathf.CeilToInt(1f / UnityEngine.Mathf.Min(1f, perDay) - 0.001f);

        public static readonly Species[] All =
        {
            new Species { id = "pigeon", name = "pigeon", plural = "pigeons", model = "animal_pigeon", code = 1, head = 0.033f, body = 0.2f, bird = true, walk = 0.45f, run = 1.3f, fly = 9f, stride = 0.16f, flap = 7f, shy = 3.2f, call = "coo", callEvery = 24f, where = "anywhere out of doors, most of all in the town",
                likes = new[] { "bird_seed", "peas_fresh", "sweetcorn", "oats", "buckwheat", "chickpeas" }, eats = new[] { "bird seed", "garden peas", "sweetcorn", "oats", "buckwheat", "chickpeas" }, gain = 0.25f, perDay = 1f, gapMin = 4f, chance = 0.5f, most = 5 },
            new Species { id = "crow", alarm = "caw", name = "crow", plural = "crows", model = "animal_crow", code = 2, head = 0.047f, body = 0.28f, bird = true, hops = true, walk = 0.6f, run = 1.6f, fly = 10f, stride = 0.3f, flap = 4.2f, shy = 6f, call = "caw", callEvery = 40f,
                likes = new[] { "meat", "egg", "fish", "chestnuts", "apple", "pear", "grapes", "blueberries", "strawberry", "cranberries", "sweetcorn", "peas_fresh" }, eats = new[] { "plain meat", "fish", "egg", "chestnuts", "berries", "apple", "sweetcorn" }, never = Salted, gain = 0.12f, perDay = 0.36f, gapMin = 8f, chance = 0.3f, most = 3 },
            new Species { id = "raven", name = "raven", plural = "ravens", model = "animal_raven", code = 3, head = 0.067f, body = 0.38f, bird = true, hops = true, walk = 0.7f, run = 1.8f, fly = 11f, stride = 0.4f, flap = 3.3f, shy = 9f, call = "kronk", callEvery = 40f,
                likes = new[] { "meat", "egg", "fish", "chestnuts", "blueberries", "cranberries", "apple" }, eats = new[] { "plain meat", "fish", "egg", "chestnuts", "berries" }, never = Salted, gain = 0.1f, perDay = 0.2f, gapMin = 10f, chance = 0.1f, most = 2 },
            new Species { id = "hedgehog", call = "snuffle", callEvery = 25f, nightVoice = true, name = "hedgehog", plural = "hedgehogs", model = "animal_hedgehog", code = 4, head = 0.045f, body = 0.2f, hog = true, walk = 0.3f, run = 1.0f, stride = 0.11f, shy = 2.4f,
                likes = new[] { "meat", "egg", "apple", "banana", "pear", "blueberries", "strawberry" }, eats = new[] { "plain meat", "egg", "a little apple, banana or berries" }, never = Salted, gain = 0.12f, perDay = 0.34f, gapMin = 8f, chance = 0.14f, most = 1 },
            new Species { id = "fox", call = "fox", callEvery = 70f, nightVoice = true, name = "fox", plural = "foxes", model = "animal_fox", code = 5, head = 0.082f, body = 0.42f, walk = 1.0f, run = 6.5f, stride = 0.62f, shy = 11f,
                likes = new[] { "meat", "fish", "egg", "apple", "pear", "banana", "blueberries", "strawberry", "cranberries", "chestnuts", "sweetcorn" }, eats = new[] { "plain meat", "fish", "egg", "berries", "apple", "pear" }, never = Salted, gain = 0.1f, perDay = 0.25f, gapMin = 10f, chance = 0.1f, most = 1 },
            new Species { id = "chihuahua", name = "chihuahua", plural = "chihuahuas", model = "animal_chihuahua", code = 6, head = 0.06f, body = 0.2f, dog = true, walk = 0.7f, run = 3.8f, stride = 0.3f, shy = 2.5f, call = "yip", callEvery = 75f,
                likes = new[] { "dog_food", "meat", "fish", "egg", "carrot", "apple", "banana", "blueberries", "sweet_potato", "green_beans", "peanut_butter" }, eats = new[] { "plain meat", "fish", "egg", "carrot", "apple", "banana", "blueberries" }, never = Salted, gain = 0.2f, perDay = 1f, gapMin = 5f, chance = 0.1f, most = 1 },
            new Species { id = "village_dog", name = "village dog", plural = "village dogs", model = "animal_village_dog", code = 7, head = 0.098f, body = 0.5f, dog = true, walk = 1.1f, run = 6f, stride = 0.8f, shy = 4.5f, call = "woof", callEvery = 90f,
                likes = new[] { "dog_food", "meat", "fish", "egg", "carrot", "apple", "banana", "blueberries", "sweet_potato", "green_beans", "peas_fresh", "peanut_butter" }, eats = new[] { "plain meat", "fish", "egg", "carrot", "apple", "sweet potato", "green beans" }, never = Salted, gain = 0.125f, perDay = 0.5f, gapMin = 8f, chance = 0.14f, most = 2 },

            // ---- ponds and canals
            new Species { id = "duck", alarm = "quack", name = "duck", plural = "ducks", stretch = 70f, model = "animal_mallard", models = new[] { "animal_mallard", "animal_mallard_hen" }, mother = "animal_mallard_hen", young = "duckling", brood = 6, code = 8, head = 0.036f, body = 0.3f,
                bird = true, swims = true, tilt = 6f, home = "water", where = "on ponds and canals", walk = 0.5f, run = 1.5f, fly = 12f, stride = 0.14f, flap = 6f, shy = 3.5f, call = "quack", callEvery = 9f,
                likes = new[] { "peas_fresh", "sweetcorn", "oats", "lettuce", "cabbage", "duck_food" }, eats = new[] { "duck food", "garden peas", "sweetcorn", "oats", "lettuce", "cabbage" }, gain = 0.2f, perDay = 1f, gapMin = 4f, chance = 0.85f, most = 4 },
            new Species { id = "duckling", name = "duckling", plural = "ducklings", model = "animal_duckling", little = true, code = 9, head = 0.024f, body = 0.1f,
                bird = true, swims = true, tilt = 6f, home = "water", where = "behind their mother", walk = 0.55f, run = 1.7f, stride = 0.06f, flap = 9f, shy = 0f, call = "peep", callEvery = 5f },
            new Species { id = "swan", name = "swan", plural = "swans", stretch = 55f, model = "animal_swan", mother = "animal_swan", young = "cygnet", brood = 4, code = 10, head = 0.052f, body = 0.7f,
                bird = true, swims = true, tilt = 4f, neck = true, stays = true, home = "water", where = "on ponds and canals", walk = 0.5f, run = 1.2f, fly = 13f, stride = 0.3f, flap = 2.6f, shy = 4f, call = "swan", callEvery = 40f,
                likes = new[] { "lettuce", "cabbage", "peas_fresh", "sweetcorn", "oats", "duck_food" }, eats = new[] { "duck food", "lettuce", "cabbage", "garden peas", "sweetcorn", "oats" }, gain = 0.125f, perDay = 0.5f, gapMin = 8f, chance = 0.3f, most = 2 },
            new Species { id = "cygnet", name = "cygnet", plural = "cygnets", model = "animal_cygnet", little = true, code = 11, head = 0.03f, body = 0.18f,
                bird = true, swims = true, tilt = 4f, home = "water", where = "behind their mother", walk = 0.55f, run = 1.4f, stride = 0.09f, flap = 8f, shy = 0f, call = "peep", callEvery = 7f },
            new Species { id = "goose", alarm = "honk", name = "goose", plural = "geese", stretch = 76f, model = "animal_goose", code = 12, head = 0.046f, body = 0.5f,
                bird = true, swims = true, tilt = 10f, neck = true, home = "bank", where = "on the grass beside ponds and canals", walk = 0.6f, run = 1.6f, fly = 13f, stride = 0.24f, flap = 3.2f, shy = 4f, call = "honk", callEvery = 16f,
                likes = new[] { "lettuce", "cabbage", "oats", "sweetcorn", "peas_fresh", "duck_food" }, eats = new[] { "duck food", "lettuce", "cabbage", "oats", "sweetcorn" }, gain = 0.125f, perDay = 0.5f, gapMin = 8f, chance = 0.35f, most = 5 },
            new Species { id = "heron", name = "heron", plural = "herons", model = "animal_heron", code = 13, head = 0.035f, body = 0.4f,
                bird = true, wader = true, tilt = 32f, neck = true, stays = true, home = "bank", where = "standing at the edge of ponds and canals", walk = 0.4f, run = 1f, fly = 11f, stride = 0.4f, flap = 2.2f, shy = 10f, call = "heron", callEvery = 60f,
                likes = new[] { "fish" }, eats = new[] { "fresh fish" }, never = Salted, gain = 0.1f, perDay = 0.3f, gapMin = 10f, chance = 0.3f, most = 1 },
            new Species { id = "frog", evensong = true, nightVoice = true, name = "frog", plural = "frogs", model = "animal_frog", code = 14, head = 0.02f, body = 0.08f,
                frog = true, swims = true, home = "bank", where = "at the edge of ponds", walk = 0.5f, run = 1.8f, stride = 0.3f, shy = 2.2f, call = "croak", callEvery = 12f, chance = 0.6f, most = 3 },
            new Species { id = "terrapin", name = "pond turtle", plural = "pond turtles", model = "animal_terrapin", code = 15, head = 0.03f, body = 0.2f,
                shell = true, swims = true, home = "bank", where = "basking beside ponds", walk = 0.12f, run = 0.22f, stride = 0.08f, shy = 3f,
                likes = new[] { "fish", "prawns", "lettuce" }, eats = new[] { "fish", "prawns", "lettuce" }, never = Salted, gain = 0.15f, perDay = 0.5f, gapMin = 8f, chance = 0.35f, most = 2 },
            new Species { id = "kingfisher", name = "kingfisher", plural = "kingfishers", model = "animal_kingfisher", code = 16, head = 0.02f, body = 0.1f,
                bird = true, hops = true, day = true, home = "bank", where = "by ponds and canals", walk = 0.2f, run = 0.5f, fly = 14f, stride = 0.06f, flap = 11f, shy = 9f, call = "kingfisher", callEvery = 30f,
                likes = new[] { "sprats", "herring", "fish" }, eats = new[] { "sprats or any small fresh fish" }, never = Salted, gain = 0.1f, perDay = 0.3f, gapMin = 10f, chance = 0.2f, most = 1 },

            // ---- gardens and grass
            new Species { id = "robin", evensong = true, name = "robin", plural = "robins", model = "animal_robin", code = 17, head = 0.02f, body = 0.09f,
                bird = true, hops = true, day = true, home = "garden", where = "in yards and on the grass", walk = 0.5f, run = 1.2f, fly = 9f, stride = 0.12f, flap = 10f, shy = 2.2f, call = "robin", callEvery = 20f,
                likes = new[] { "bird_seed", "oats", "blueberries", "strawberry", "beef_mince", "pork_mince", "apple" }, eats = new[] { "bird seed", "oats", "berries", "a little mince" }, gain = 0.2f, perDay = 1f, gapMin = 4f, chance = 0.25f, most = 1 },
            new Species { id = "blackbird", evensong = true, name = "blackbird", plural = "blackbirds", model = "animal_blackbird", code = 18, head = 0.027f, body = 0.16f,
                bird = true, hops = true, day = true, home = "garden", where = "in yards and on the grass", walk = 0.5f, run = 1.3f, fly = 9f, stride = 0.16f, flap = 8f, shy = 4f, call = "blackbird", callEvery = 26f,
                likes = new[] { "bird_seed", "apple", "pear", "blueberries", "strawberry", "grapes", "oats", "cranberries" }, eats = new[] { "apple", "pear", "berries", "grapes", "oats", "bird seed" }, gain = 0.15f, perDay = 0.6f, gapMin = 6f, chance = 0.2f, most = 2 },
            new Species { id = "blue_tit", name = "blue tit", plural = "blue tits", model = "animal_blue_tit", code = 19, head = 0.018f, body = 0.075f,
                bird = true, hops = true, day = true, home = "garden", where = "in yards and on the grass", walk = 0.45f, run = 1.1f, fly = 9f, stride = 0.1f, flap = 12f, shy = 3.5f, call = "tit", callEvery = 18f,
                likes = new[] { "bird_seed", "oats", "apple", "pear", "chestnuts" }, eats = new[] { "bird seed", "oats", "apple", "pear", "chestnuts" }, gain = 0.2f, perDay = 1f, gapMin = 4f, chance = 0.2f, most = 3 },
            new Species { id = "starling", name = "starling", plural = "starlings", model = "animal_starling", code = 20, head = 0.025f, body = 0.13f,
                bird = true, day = true, home = "garden", where = "in yards and on the grass", walk = 0.55f, run = 1.3f, fly = 10f, stride = 0.14f, flap = 9f, shy = 4f, call = "starling", callEvery = 22f,
                likes = new[] { "bird_seed", "oats", "apple", "blueberries", "sweetcorn", "beef_mince" }, eats = new[] { "bird seed", "oats", "apple", "berries", "sweetcorn" }, gain = 0.15f, perDay = 0.6f, gapMin = 6f, chance = 0.12f, most = 5 },
            new Species { id = "rabbit", alarm = "thump", name = "rabbit", plural = "rabbits", model = "animal_rabbit", code = 21, head = 0.044f, body = 0.16f,
                hops = true, home = "garden", where = "on the grass around the street and out in the country", walk = 0.8f, run = 7f, stride = 0.35f, shy = 9f,
                likes = new[] { "carrot", "lettuce", "cabbage", "broccoli", "apple", "parsnip", "celery", "cucumber", "pak_choi" }, eats = new[] { "carrot", "lettuce", "cabbage", "broccoli", "a little apple" }, gain = 0.125f, perDay = 0.5f, gapMin = 8f, chance = 0.22f, most = 3 },
            new Species { id = "squirrel", alarm = "chatter", name = "red squirrel", plural = "red squirrels", model = "animal_squirrel", code = 22, head = 0.031f, body = 0.11f,
                home = "woods", where = "out in the country, near trees", walk = 0.9f, run = 5f, stride = 0.25f, shy = 6f, call = "chatter", callEvery = 40f,
                likes = new[] { "chestnuts", "apple", "pear", "sweetcorn", "carrot" }, eats = new[] { "chestnuts", "apple", "pear", "sweetcorn" }, gain = 0.15f, perDay = 0.6f, gapMin = 6f, chance = 0.25f, most = 2 },

            // ---- the town
            new Species { id = "sparrow", name = "sparrow", plural = "sparrows", model = "animal_sparrow", code = 23, head = 0.02f, body = 0.09f,
                bird = true, hops = true, day = true, home = "town", where = "in the streets of the town", walk = 0.45f, run = 1.2f, fly = 9f, stride = 0.1f, flap = 12f, shy = 3f, call = "chirp", callEvery = 10f,
                likes = new[] { "bird_seed", "oats", "buckwheat", "sweetcorn", "peas_fresh" }, eats = new[] { "bird seed", "oats", "buckwheat", "sweetcorn" }, gain = 0.2f, perDay = 1f, gapMin = 4f, chance = 0.3f, most = 5 },
            new Species { id = "cat", glad = "purr", nightVoice = true, name = "cat", plural = "cats", model = "animal_cat_tabby", models = new[] { "animal_cat_tabby", "animal_cat_black", "animal_cat_ginger", "animal_cat_tuxedo", "animal_cat_calico" }, code = 24, head = 0.056f, body = 0.26f,
                cat = true, home = "town", where = "in the streets of the town and around our own", walk = 0.8f, run = 6f, stride = 0.4f, shy = 5f, call = "meow", callEvery = 30f,
                likes = new[] { "cat_food", "meat", "fish", "egg" }, eats = new[] { "cat food", "plain meat", "fish", "egg" }, never = Salted, gain = 0.15f, perDay = 0.5f, gapMin = 8f, chance = 0.3f, most = 1 },

            // ---- the wild country
            new Species { id = "deer", alarm = "bark", name = "deer", plural = "deer", model = "animal_deer", models = new[] { "animal_deer", "animal_deer", "animal_stag" }, mother = "animal_deer", young = "fawn", brood = 1, code = 25, head = 0.078f, body = 0.6f,
                stays = true, home = "woods", where = "out in the wild country", walk = 1.1f, run = 9f, stride = 0.9f, shy = 16f,
                likes = new[] { "apple", "carrot", "pear", "cabbage", "lettuce", "chestnuts", "parsnip", "swede", "beetroot" }, eats = new[] { "apple", "carrot", "pear", "cabbage", "chestnuts" }, gain = 0.1f, perDay = 0.25f, gapMin = 10f, chance = 0.22f, most = 3 },
            new Species { id = "fawn", call = "bleat", callEvery = 30f, name = "fawn", plural = "fawns", model = "animal_fawn", little = true, code = 26, head = 0.058f, body = 0.32f,
                home = "woods", where = "beside their mother", walk = 1.2f, run = 9.5f, stride = 0.5f, shy = 0f },
            new Species { id = "badger", call = "grunt", callEvery = 30f, name = "badger", plural = "badgers", model = "animal_badger", code = 27, head = 0.07f, body = 0.42f,
                night = true, home = "woods", where = "out in the wild country, after dark", walk = 0.6f, run = 3.5f, stride = 0.45f, shy = 8f,
                likes = new[] { "meat", "egg", "apple", "pear", "chestnuts", "carrot", "sweetcorn", "dog_food" }, eats = new[] { "plain meat", "egg", "apple", "pear", "chestnuts" }, never = Salted, gain = 0.1f, perDay = 0.3f, gapMin = 10f, chance = 0.15f, most = 1 },
            new Species { id = "owl", name = "owl", plural = "owls", model = "animal_owl", code = 28, head = 0.07f, body = 0.3f,
                bird = true, hops = true, night = true, upright = 55f, home = "woods", where = "out in the wild country, after dark", walk = 0.2f, run = 0.4f, fly = 9f, stride = 0.1f, flap = 3f, shy = 10f, call = "hoot", callEvery = 25f,
                likes = new[] { "meat" }, eats = new[] { "plain raw meat" }, never = Salted, gain = 0.1f, perDay = 0.25f, gapMin = 10f, chance = 0.15f, most = 1 },

            // ---- the shore
            new Species { id = "gull", alarm = "gull", name = "gull", plural = "gulls", model = "animal_gull", code = 29, head = 0.054f, body = 0.38f,
                bird = true, day = true, home = "shore", where = "on the beach and along the shore", walk = 0.6f, run = 1.5f, fly = 12f, stride = 0.22f, flap = 3.2f, shy = 3.5f, call = "gull", callEvery = 14f,
                likes = new[] { "fish", "prawns", "meat" }, eats = new[] { "fish", "prawns", "plain meat" }, never = Salted, gain = 0.12f, perDay = 0.36f, gapMin = 8f, chance = 0.45f, most = 4 },
            new Species { id = "crab", call = "click", callEvery = 20f, name = "crab", plural = "crabs", model = "animal_crab", code = 30, head = 0.03f, body = 0.08f,
                crab = true, home = "shore", where = "on the beach", walk = 0.35f, run = 1.2f, stride = 0.1f, shy = 3f,
                likes = new[] { "fish", "prawns", "meat" }, eats = new[] { "fish", "prawns", "plain meat" }, never = Salted, gain = 0.15f, perDay = 0.5f, gapMin = 8f, chance = 0.4f, most = 3 },
            new Species { id = "seal", nightVoice = true, name = "seal", plural = "seals", model = "animal_seal", code = 31, head = 0.1f, body = 1.2f,
                seal = true, swims = true, stays = true, home = "shore", where = "hauled out on the beach, and in the sea beside it", walk = 0.35f, run = 0.9f, stride = 0.5f, shy = 9f, call = "seal", callEvery = 35f,
                likes = new[] { "fish" }, eats = new[] { "fresh fish" }, never = Salted, gain = 0.1f, perDay = 0.3f, gapMin = 10f, chance = 0.25f, most = 3 },

            // ---- what the towns of the big land keep (each on its own ground: Wildlife.Kept.cs)
            new Species { id = "sheep", name = "sheep", plural = "sheep", model = "animal_sheep", mother = "animal_sheep", young = "lamb", brood = 1, code = 32, head = 0.085f, body = 0.55f,
                stays = true, home = "kept", where = "in the closes about the towns", walk = 0.55f, run = 4f, stride = 0.62f, shy = 1.3f, call = "baa", callEvery = 34f,
                likes = new[] { "apple", "carrot", "cabbage", "oats", "pear", "swede" }, eats = new[] { "oats", "apple", "carrot", "cabbage", "pear" }, gain = 0.2f, perDay = 0.6f, gapMin = 6f },
            new Species { id = "lamb", call = "lamb", callEvery = 26f, name = "lamb", plural = "lambs", model = "animal_lamb", little = true, code = 33, head = 0.06f, body = 0.28f, home = "kept", where = "beside its mother", walk = 0.7f, run = 4.6f, stride = 0.4f, shy = 0f },
            new Species { id = "cow", name = "cow", plural = "cows", model = "animal_cow", mother = "animal_cow", young = "calf", brood = 1, code = 34, head = 0.15f, body = 1.0f,
                stays = true, home = "kept", where = "in the meadows about the towns", walk = 0.6f, run = 3.4f, stride = 1.05f, shy = 0.4f, call = "moo", callEvery = 60f,
                likes = new[] { "apple", "carrot", "cabbage", "sweetcorn", "oats", "beetroot", "swede" }, eats = new[] { "oats", "sweetcorn", "apple", "carrot", "cabbage" }, gain = 0.2f, perDay = 0.6f, gapMin = 6f },
            new Species { id = "calf", call = "calf", callEvery = 45f, name = "calf", plural = "calves", model = "animal_calf", little = true, code = 35, head = 0.11f, body = 0.55f, home = "kept", where = "beside its mother", walk = 0.75f, run = 4.2f, stride = 0.75f, shy = 0f },
            new Species { id = "donkey", name = "donkey", plural = "donkeys", model = "animal_donkey", code = 36, head = 0.11f, body = 0.72f,
                stays = true, home = "kept", where = "in a meadow near the towns", walk = 0.75f, run = 5f, stride = 0.95f, shy = 0f, call = "heehaw", callEvery = 110f,
                likes = new[] { "carrot", "apple", "pear", "oats", "parsnip" }, eats = new[] { "carrot", "apple", "pear", "oats" }, gain = 0.2f, perDay = 0.8f, gapMin = 5f },
            new Species { id = "pig", name = "pig", plural = "pigs", model = "animal_pig", mother = "animal_pig", young = "piglet", brood = 5, code = 37, head = 0.12f, body = 0.68f,
                stays = true, home = "kept", where = "about their sties in the towns", walk = 0.6f, run = 3.6f, stride = 0.6f, shy = 0.6f, call = "oink", callEvery = 36f,
                likes = new[] { "apple", "pear", "cabbage", "carrot", "sweetcorn", "chestnuts", "parsnip", "swede", "beetroot", "oats" }, eats = new[] { "apple", "pear", "chestnuts", "cabbage", "sweetcorn", "carrot" }, gain = 0.25f, perDay = 1f, gapMin = 4f },
            new Species { id = "piglet", call = "piglet", callEvery = 24f, name = "piglet", plural = "piglets", model = "animal_piglet", little = true, code = 38, head = 0.05f, body = 0.2f, home = "kept", where = "beside its mother", walk = 0.65f, run = 3.4f, stride = 0.26f, shy = 0f },
            new Species { id = "hen", name = "hen", plural = "hens", model = "animal_hen", models = new[] { "animal_hen", "animal_hen_white", "animal_hen_speckled" }, mother = "animal_hen", young = "chick", brood = 5, code = 39, head = 0.032f, body = 0.2f,
                bird = true, stays = true, home = "kept", where = "about their hen houses in the towns", walk = 0.5f, run = 2.2f, stride = 0.2f, flap = 7f, shy = 0.8f, call = "cluck", callEvery = 20f, alarm = "cackle",
                likes = new[] { "bird_seed", "oats", "sweetcorn", "buckwheat", "lettuce", "cabbage", "peas_fresh" }, eats = new[] { "bird seed", "oats", "sweetcorn", "lettuce", "garden peas" }, gain = 0.25f, perDay = 1f, gapMin = 4f },
            new Species { id = "chick", call = "cheep", callEvery = 9f, name = "chick", plural = "chicks", model = "animal_chick", bird = true, little = true, code = 40, head = 0.018f, body = 0.05f, home = "kept", where = "beside its mother", walk = 0.45f, run = 1.4f, stride = 0.07f, flap = 9f, shy = 0f },
            new Species { id = "rooster", dawnsong = true, name = "rooster", plural = "roosters", model = "animal_rooster", code = 41, head = 0.036f, body = 0.22f,
                bird = true, stays = true, home = "kept", where = "among the hens in the towns", walk = 0.55f, run = 2.4f, stride = 0.24f, flap = 6f, shy = 0.6f, call = "crow", callEvery = 32f,
                likes = new[] { "bird_seed", "oats", "sweetcorn", "buckwheat", "peas_fresh" }, eats = new[] { "bird seed", "oats", "sweetcorn", "garden peas" }, gain = 0.2f, perDay = 0.8f, gapMin = 5f },
            new Species { id = "sheepdog", glad = "woof", name = "sheepdog", plural = "sheepdogs", model = "animal_sheepdog", code = 42, head = 0.092f, body = 0.48f, dog = true, stays = true, home = "kept", where = "on the farms by the towns", walk = 1.0f, run = 7f, stride = 0.8f, shy = 0f, call = "woof", callEvery = 90f,
                likes = new[] { "dog_food", "meat", "fish", "egg", "carrot", "apple", "banana", "blueberries", "sweet_potato", "green_beans", "peanut_butter" }, eats = new[] { "plain meat", "fish", "egg", "carrot", "apple" }, never = Salted, gain = 0.2f, perDay = 1f, gapMin = 5f },
        };

        public static Species Get(string id) { foreach (var s in All) if (s.id == id) return s; return null; }
        public static Species ByCode(byte c) { foreach (var s in All) if (s.code == c) return s; return null; }
    }
}

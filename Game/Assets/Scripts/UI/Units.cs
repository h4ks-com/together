using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Together.UI
{
    /// <summary>
    /// Measurements as each player reads them (the wish of 2026-12-22: "user configurable"; and of 2026-12-23: it starts
    /// on whatever the computer's region uses). The game itself works in meters, grams, milliliters and degrees Celsius
    /// and its text is written that way; what a player is shown goes through here: metric as written, or US customary
    /// (feet and inches, miles, ounces and pounds, fluid ounces and quarts, Fahrenheit, miles an hour).
    /// Player settings, MEASUREMENTS: By this computer's region / Metric / US.
    /// Pictures are not changed: the weight printed on a pack's label is part of its picture.
    /// </summary>
    public static class Units
    {
        const string Key = "tg.units";
        static bool? _us; static string _region;
        /// <summary>Somebody changed the setting: text already on the screen should be made again.</summary>
        public static event Action Changed;

        /// <summary>"" by the computer's region, "metric" or "us".</summary>
        public static string Choice
        {
            get => PlayerPrefs.GetString(Key, "");
            set { PlayerPrefs.SetString(Key, value == "us" || value == "metric" ? value : ""); _us = null; Changed?.Invoke(); }
        }
        /// <summary>For a test: one or the other whatever is saved (null: as saved).</summary>
        public static bool? ForTest { set { _forTest = value; _us = null; } }
        static bool? _forTest;

        public static bool US => _us ??= _forTest ?? (Choice == "us" || (Choice == "" && RegionUS));
        public static string ChoiceName => Choice == "us" ? "US (feet, pounds, °F)" : Choice == "metric" ? "Metric (meters, grams, °C)" : "By this computer's region: " + (RegionUS ? "US" : "metric") + (Region.Length > 0 ? " (" + Region + ")" : "");
        public static void Step(int dir)
        {
            string[] all = { "", "metric", "us" }; int i = Array.IndexOf(all, Choice);
            Choice = all[((i < 0 ? 0 : i) + dir + all.Length) % all.Length];
        }

        /// <summary>The countries that measure the US way.</summary>
        public static bool RegionUS => Region == "US" || Region == "LR" || Region == "MM";

        /// <summary>This computer's country as two letters ("US", "GB"), from its region settings; "" if it doesn't say.</summary>
        public static string Region
        {
            get
            {
                if (_region != null) return _region;
                string found = "";
                try { found = Of(CultureInfo.CurrentCulture.Name); } catch { }
                if (found.Length == 0) try { found = Of(CultureInfo.InstalledUICulture.Name); } catch { }
                if (found.Length == 0)
                    foreach (string v in new[] { "LC_MEASUREMENT", "LC_ALL", "LANG" })      // (a Mac or Linux game that wasn't told a culture)
                    {
                        string s = Environment.GetEnvironmentVariable(v); if (string.IsNullOrEmpty(s)) continue;
                        found = Of(s.Split('.')[0].Replace('_', '-')); if (found.Length > 0) break;
                    }
                _region = found;
                Debug.Log($"[Units] this computer's region: {(found.Length > 0 ? found : "not known")}; measurements start {(RegionUS ? "US" : "metric")}; chosen: {(Choice.Length > 0 ? Choice : "by region")}");
                return _region;
            }
        }
        static string Of(string culture)
        {
            if (string.IsNullOrEmpty(culture)) return "";
            int dash = culture.LastIndexOf('-'); if (dash < 0 || dash + 3 != culture.Length) return "";
            string r = culture.Substring(dash + 1).ToUpperInvariant();
            return r.Length == 2 && char.IsLetter(r[0]) && char.IsLetter(r[1]) ? r : "";
        }

        /// <summary>A line for a companion's or the shopkeeper's standing orders, so they speak of sizes the way the people
        /// here read them (what they are told stays in meters).</summary>
        public static string ForMinds => US ? "\n\nThe people here measure the US way: feet, miles, pounds, ounces and degrees Fahrenheit. Distances you are told are in meters (1 meter is about 3 feet). When you speak of a distance, a size, a weight or a temperature, say it their way." : "";

        // ------------------------------------------------------------------ one amount

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string N(double v, bool fine) => v.ToString(fine ? (Math.Abs(v) < 1 ? "0.##" : "0.#") : "0", Inv);
        /// <summary>Whole once it is big enough that a fraction says nothing.</summary>
        static string Round(double v) => N(v, Math.Abs(v) < 9.95);

        /// <summary>A length or a height: "2.5 m", "40 cm"; "8.2 ft", "16 in".</summary>
        public static string Length(float meters)
        {
            double m = meters, a = Math.Abs(m);
            if (!US) return a >= 1 ? N(m, true) + " m" : a >= 0.01 ? N(m * 100, a < 0.1) + " cm" : N(m * 1000, true) + " mm";
            double ft = m * 3.28084;
            return Math.Abs(ft) >= 3 ? Round(ft) + " ft" : Round(ft * 12) + " in";
        }
        /// <summary>How far off something is: "120 m", "1.4 km"; "390 ft", "0.9 mi".</summary>
        public static string Distance(float meters)
        {
            double m = meters, a = Math.Abs(m);
            if (!US) return a >= 1000 ? Round(m / 1000) + " km" : N(m, a < 10) + " m";
            return a >= 402.336 ? Round(m / 1609.344) + " mi" : Round(m * 3.28084) + " ft";
        }
        public static string Speed(float metersASecond) => US ? Round(metersASecond * 2.236936) + " mph" : Round(metersASecond * 3.6) + " km/h";
        public static string Temperature(float celsius) => US ? N(celsius * 9.0 / 5 + 32, false) + "°F" : N(celsius, false) + "°C";
        public static string Weight(float grams)
        {
            double g = grams, a = Math.Abs(g);
            if (!US) return a >= 1000 ? N(g / 1000, true) + " kg" : N(g, a < 10) + " g";
            double oz = g / 28.349523;
            return Math.Abs(oz) >= 16 ? Round(oz / 16) + " lb" : Round(oz) + " oz";
        }
        public static string Volume(float milliliters)
        {
            double ml = milliliters, a = Math.Abs(ml);
            if (!US) return a >= 1000 ? N(ml / 1000, true) + " l" : N(ml, a < 10) + " ml";
            double floz = ml / 29.57353;
            return Math.Abs(floz) >= 128 ? Round(floz / 128) + " gal" : Math.Abs(floz) >= 32 ? Round(floz / 32) + " qt" : Round(floz) + " fl oz";
        }
        public static string Area(float squareMeters) => US ? N(squareMeters * 10.7639, false) + " sq ft" : N(squareMeters, squareMeters < 10) + " m²";

        // ------------------------------------------------------------------ a whole piece of writing

        // a number (or two with "to", a dash, "by" or "×" between), then a unit as the game writes it
        const string Num = @"\d+(?:\.\d+)?";
        static readonly Regex Amount = new Regex(
            @"(?<![\w.,¢$£])(?:(?<a>" + Num + @")(?<sep>\s?(?:to|or|and|by|[-–×x])\s?))?(?<b>" + Num + @")(?<gap>[  ]?)(?<u>km/h|m/s|°C|m²|kilometers?|centimeters?|millimeters?|meters?|kilograms?|grams?|milliliters?|liters?|km|cm|mm|kg|ml|m|g|l)(?![\w²/])",
            RegexOptions.Compiled);

        /// <summary>The same writing with every metric amount in it given the US way, when the player reads those; as it
        /// is otherwise. "at least 6 m each way" reads "at least 20 ft each way"; "500 g" reads "18 oz"; "2 to 4 m"
        /// reads "7 to 13 ft". Words are kept words: "3 meters" reads "10 feet".</summary>
        public static string Text(string s)
        {
            if (!US || string.IsNullOrEmpty(s) || !NeedsLook(s)) return s;
            return Amount.Replace(s, m =>
            {
                string u = m.Groups["u"].Value; bool word = u.Length > 2 && char.IsLetter(u[u.Length - 1]) && u != "km/h";
                if (!double.TryParse(m.Groups["b"].Value, NumberStyles.Float, Inv, out double b)) return m.Value;
                bool pair = m.Groups["a"].Success; double a = 0;
                if (pair && !double.TryParse(m.Groups["a"].Value, NumberStyles.Float, Inv, out a)) return m.Value;
                // (both of a pair go into the unit that suits the bigger one, so "2 to 4 m" doesn't read "79 in to 13 ft")
                var (kind, toBase) = Kind(u); if (kind == null) return m.Value;
                string unit = UsUnit(kind, Math.Max(Math.Abs(a), Math.Abs(b)) * toBase, out double factor, out double add);
                string B = Round(b * toBase * factor + add), A = pair ? Round(a * toBase * factor + add) : null;
                string name = word ? Word(unit, B != "1") : unit;
                string gap = unit == "°F" ? "" : " ";
                return (pair ? A + m.Groups["sep"].Value : "") + B + gap + name;
            });
        }
        static bool NeedsLook(string s) { foreach (char c in s) if (c >= '0' && c <= '9') return true; return false; }

        static (string kind, double toBase) Kind(string u)
        {
            switch (u)
            {
                case "m": case "meter": case "meters": return ("len", 1);
                case "km": case "kilometer": case "kilometers": return ("len", 1000);
                case "cm": case "centimeter": case "centimeters": return ("len", 0.01);
                case "mm": case "millimeter": case "millimeters": return ("len", 0.001);
                case "g": case "gram": case "grams": return ("mass", 1);
                case "kg": case "kilogram": case "kilograms": return ("mass", 1000);
                case "ml": case "milliliter": case "milliliters": return ("vol", 1);
                case "l": case "liter": case "liters": return ("vol", 1000);
                case "°C": return ("temp", 1);
                case "m/s": return ("speed", 1);
                case "km/h": return ("speed", 1 / 3.6);
                case "m²": return ("area", 1);
            }
            return (null, 0);
        }
        /// <summary>The US unit for an amount this big (in meters, grams, milliliters, °C, m/s or m²), and how to get there.</summary>
        static string UsUnit(string kind, double amount, out double factor, out double add)
        {
            add = 0;
            switch (kind)
            {
                case "len":
                    if (amount >= 402.336) { factor = 1 / 1609.344; return "mi"; }
                    if (amount * 3.28084 >= 3) { factor = 3.28084; return "ft"; }
                    factor = 39.37008; return "in";
                case "mass":
                    if (amount / 28.349523 >= 16) { factor = 1 / 453.59237; return "lb"; }
                    factor = 1 / 28.349523; return "oz";
                case "vol":
                    if (amount / 29.57353 >= 128) { factor = 1 / 3785.4118; return "gal"; }
                    if (amount / 29.57353 >= 32) { factor = 1 / 946.35295; return "qt"; }
                    factor = 1 / 29.57353; return "fl oz";
                case "temp": factor = 9.0 / 5; add = 32; return "°F";
                case "speed": factor = 2.236936; return "mph";
                default: factor = 10.7639; return "sq ft";
            }
        }
        static string Word(string unit, bool many)
        {
            switch (unit)
            {
                case "mi": return many ? "miles" : "mile";
                case "ft": return many ? "feet" : "foot";
                case "in": return many ? "inches" : "inch";
                case "lb": return many ? "pounds" : "pound";
                case "oz": return many ? "ounces" : "ounce";
                case "gal": return many ? "gallons" : "gallon";
                case "qt": return many ? "quarts" : "quart";
                case "fl oz": return many ? "fluid ounces" : "fluid ounce";
            }
            return unit;
        }
    }

    /// <summary>On a piece of writing whose words are set from many places (build mode's labels, cards and its line of
    /// tips): whatever is written there is given in the player's measurements. Costs one look a frame, and nothing for
    /// a player who reads metric.</summary>
    public class UnitsFollow : MonoBehaviour
    {
        UnityEngine.UI.Text _t; string _seen;
        void Awake() { _t = GetComponent<UnityEngine.UI.Text>(); }
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (!Units.US || _t == null || ReferenceEquals(_t.text, _seen)) return;
            string now = Units.Text(_t.text);
            if (now != _t.text) _t.text = now;
            _seen = _t.text;
        }
    }
}

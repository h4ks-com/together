using System.Collections;
using System.Linq;
using Together.Build;
using Together.Phone;
using UnityEngine;

namespace Together.Talk
{
    /// <summary>Test only (-tg-ridetest, before the rides): emoji in text, the bursts' timing, and a photo in every kind of frame.</summary>
    public static class EmojiFrameTest
    {
        public static int Wrong;
        static void Say(bool ok, string what) { if (!ok) Wrong++; Debug.Log("[RideTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        public static IEnumerator Run()
        {
            string line = "\U0001FAE8 it's you! \U0001F495";
            string p = Emoji.Pack(line);
            Say(p.Length == 13 && Emoji.In(line).Count == 2 && Emoji.Unpack(p) == line, $"\"shaking face it's you! two hearts\" packs to {p.Length} characters with {Emoji.In(line).Count} emoji, and unpacks the same");
            Say(Emoji.Without(line) == "it's you!", $"a voice says \"{Emoji.Without(line)}\"");
            string joined = "\U0001F469\u200D\U0001F4BB❤\uFE0F❤\U0001F44D\U0001F3FD";
            Say(Emoji.Pack(joined).Length == 4, $"a joined picture, two hearts and a skin tone are {Emoji.Pack(joined).Length} emoji (4)");
            Say(Emoji.Pack("12:30 #1 (c) :nope:") == "12:30 #1 (c) :nope:", "plain writing stays as it is");
            Say(Emoji.In(":heart: :star:").Count == 2, "names between colons become emoji");
            Say(Emoji.Sheet != null && Emoji.Sheet.width == 4092, $"the sheet is {(Emoji.Sheet != null ? Emoji.Sheet.width : 0)} wide");
            Say(Resources.Load<Shader>("Shaders/Emoji") != null, "the emoji shader is in the game");

            EmojiBurst.Began.Clear();
            var head = new GameObject("test head"); head.transform.position = Vector3.up * 1.5f;
            EmojiBurst.Play(head.transform, line, false, 0, null);
            float end = Time.time + 4f;
            while (Time.time < end) yield return null;
            float gap = EmojiBurst.Began.Count == 2 ? EmojiBurst.Began[1].at - EmojiBurst.Began[0].at : -1;
            Say(gap > 0.2f && gap < 0.32f, $"two bursts, the second {gap:0.00} s after the first");
            Say(Object.FindFirstObjectByType<EmojiBurst>() == null, "and they are gone afterwards");
            Object.Destroy(head);

            var tex = new Texture2D(64, 32, TextureFormat.RGB24, false); tex.Apply();
            var jpg = tex.EncodeToPNG();
            foreach (var (id, slots) in new[] { ("corkboard", 1), ("fancy_picture_frame_01", 1), ("fancy_picture_frame_02", 1), ("frame_desk_heart", 1), ("frame_desk_small", 1), ("frame_polaroid_string", 5), ("frame_wall_landscape", 1), ("frame_wall_ornate", 1), ("frame_wall_portrait", 1), ("frame_wall_round", 1),
                ("hanging_picture_frame_01", 1), ("hanging_picture_frame_02", 1), ("hanging_picture_frame_03", 1), ("standing_picture_frame_01", 1), ("standing_picture_frame_02", 1) })
            {
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = new Vector3(0, 1, 0) }, true);
                yield return null;
                Placed.All.TryGetValue(key, out var thing);
                var f = thing != null ? thing.GetComponent<PhotoFrame>() : null;
                if (f == null) { Say(false, id + " can't take a photo"); continue; }
                int last = f.Slots - 1;
                string said = f.Put(last, jpg);
                yield return null;
                var shown = thing.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Photo");
                string kept = HouseLayout.Current(key).id;
                var b = shown != null ? shown.GetComponent<MeshRenderer>().bounds.size : Vector3.zero;
                bool good = f.Slots == slots && said == "it's in" && shown != null && kept.StartsWith(id + "#photo=") && thing.catalogueId == kept;
                f.Put(last, null);
                yield return null;
                bool outAgain = HouseLayout.Current(key).id == id && !f.Has(last);
                Say(good && outAgain, $"{id}: {f.Slots} picture(s), photo {Mathf.Max(b.x, b.z):0.00} by {b.y:0.00} m, {said}{(outAgain ? ", and out again" : ", but it won't come out")}");
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true);
            }
        }
    }
}

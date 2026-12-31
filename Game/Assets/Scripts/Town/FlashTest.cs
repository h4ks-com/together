using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using Together.Build;
using Together.Net;
using Together.World;

namespace Together.Town
{
    /// <summary>Does anything in the picture flash? (-tg-flashtest "folder", -tg-flash "name minute space x y z x y z step pictures; ...", space: land, sea or sky.)
    /// At every place the eye moves in four ways, sixty pictures to the second of the game's own time. It turns, slowly and fast: then near and far shift alike on the screen, so that every
    /// spot of the picture can be followed and compared with itself, thin things and leaves too, and nothing runs past anything else. And it creeps and goes sideways, looking at the same
    /// thing: then what is followed is every spot of a wall, a window, a roof or the ground that one sees whole (what passes before it isn't its own flashing), for what looks different from
    /// every other place, as whatever mirrors does. Counted is how often a spot goes from dark to bright and back in a second: more than three times is too much. Where the eye hardly moves
    /// at all the squares of the screen themselves are counted too, by the rule for web pages (a change of a tenth of the brightest white, the darker below 0.8) and by how bright things look.
    /// And whether any dot of the picture is a wrong number, or far too bright. The weather is held (a line's last number: how much of it), so a place looks the same every time. Silent; nothing is saved but pictures of what flashes.</summary>
    [DefaultExecutionOrder(-9500)]
    public class FlashTest : MonoBehaviour
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static string Role() => Arg("-tg-flashtest");
        [RuntimeInitializeOnLoadMethod] static void Hook() { if (Role() != null) GameScene.WhenIn(() => new GameObject("FlashTest").AddComponent<FlashTest>()); }

        /// <summary>The places it always looks at: those where something flashed once, and one of every kind of country and town.</summary>
        const string Always =
            // what turns, glows or mirrors in a room: the mirror ball as it comes and at its quickest, the lasers in all they do, a mirror one walks past
            "on_disco 50 room:+disco_ball{\"on\":true} 0.15 1.5 0.85 0.55 2.1 0.45 0.03 60;on_disco_fast 50 room:+disco_ball{\"on\":true,\"mode\":\"rainbow\",\"spin\":1,\"dim\":1} 0.15 1.5 0.85 0.55 2.1 0.45 0.03 60;on_disco_near 50 room:+disco_ball{\"on\":true,\"mode\":\"white\",\"spin\":1} 0.42 1.6 0.58 0.55 2.0 0.45 0.02 60;" +
            "on_laser 50 room:+laser_machine{\"on\":true} 0.15 1.5 0.85 0.60 1.2 0.40 0.03 60;on_laser_fast 50 room:+laser_machine{\"on\":true,\"speed\":1,\"mode\":\"rainbow\"} 0.15 1.5 0.85 0.60 1.2 0.40 0.03 60;on_laser_scan 50 room:+laser_machine{\"on\":true,\"speed\":1,\"pattern\":\"scan\",\"mode\":\"white\"} 0.15 1.5 0.85 0.60 1.2 0.40 0.03 60;on_laser_stars 50 room:+laser_machine{\"on\":true,\"speed\":1,\"pattern\":\"stars\"} 0.15 1.5 0.85 0.60 1.2 0.40 0.03 60;" +
            "on_mirror 24 room:+mirror_floor 0.40 1.5 0.60 0.60 1.2 0.40 0.03 60;on_mirror_night 50 room:+mirror_floor 0.40 1.5 0.60 0.60 1.2 0.40 0.03 60;" +
            // Undertow: its plants, by night and by day, near and from further off; hardly moving, and swimming
            "sea_reef_night 50 sea 34 -48 47 -42.6 -44.4 -17.3 0.01 60;sea_reef_night_swim 50 sea 34 -48 47 -42.6 -44.4 -17.3 0.08 60;sea_homes_night 50 sea 10 -46.5 27 27 -45.2 17.5 0.01 60;sea_market_night 50 sea -20 -50 30 -25.4 -59.2 11.6 0.01 60;sea_bell_night 50 sea -60 -40 40 -36 -46 33 0.01 60;" +
            "sea_reef_day 24 sea 34 -48 47 -42.6 -44.4 -17.3 0.01 60;sea_homes_day 24 sea 10 -46.5 27 27 -45.2 17.5 0.01 60;sea_above_night 50 sea -90 6 90 -36 -30 33 0.05 60;" +
// windows of houses whose rooms aren't there yet, from forty meters (running past) and from a hundred (flying past): high sun, low sun, night
            "win_cottage_run 24 land 2266.1 4 -3042.9 2260.5 3 -3082.5 0.1 60;win_cottage_fly 24 land 2273.8 12 -2988.5 2260.5 3 -3082.5 0.5 60;win_cottage_low 36 land 2273.8 12 -2988.5 2260.5 3 -3082.5 0.5 60;win_cottage_night 50 land 2273.8 12 -2988.5 2260.5 3 -3082.5 0.5 60;" +
            "win_tall_run 24 land 2174.4 4 -2249.3 2146 5 -2221.1 0.1 60;win_tall_fly 24 land 2213.4 12 -2288.1 2146 5 -2221.1 0.5 60;win_tall_low 36 land 2213.4 12 -2288.1 2146 5 -2221.1 0.5 60;win_tall_night 50 land 2213.4 12 -2288.1 2146 5 -2221.1 0.5 60;" +
            "win_street_run 24 land -26 6 40 5 5 8 0.1 60;win_street_fly 24 land -60 14 70 5 5 8 0.5 60;win_street_night 50 land -60 14 70 5 5 8 0.5 60;city_front_noon 24 front 250.3 1.7 -405.4 24 5 4 0.05 60;city_front_low 38.5 front 250.3 6 -405.4 34 6 0 0.1 60;city_front_night 50 front 250.3 1.7 -405.4 24 5 4 0.05 60;city_front_fly 24 front 250.3 14 -405.4 90 8 0 0.5 60;city_tower_low 37 front 850 1.7 -1100 40 9 0 0.1 60;city_tower_fly 24 front 850 40 -1100 120 16 0 0.5 60;" +
            // along the fronts of the villages' houses, as one sees them walking down a lane: window frames, doors, gutters, wires and their shadows, at every time of the day
            "lane_still_low 38.5 land 2315.8 6 -3155.9 2375.2 3.2 -3129.7 0.05 60;lane_still_barn 30 land 2519.9 3 -3167.3 2456.7 3.2 -3152.4 0.05 60;lane_still_wires 8 land 2416.9 3 -3066.8 2387.1 3.2 -3070.2 0.05 60;lane_still_cottage 33 land 2371.6 5 -3222.9 2420.4 3.5 -3124.3 0.1 60;lane_still_night 50 land 2335.4 6 -3214.9 2346.8 3.2 -3187.1 0.05 60;" +
            "lane_still_dusk 42 land 2511.4 1.7 -3155.0 2488.9 3.5 -3138.2 0.1 60;lane_halfway_noon 12 land 2502.3 6 -1171.5 2532.3 3.2 -1172.0 0.05 60;lane_halfway_dusk 42 land 2590.7 1.7 -1224.1 2547.8 3.2 -1175.3 0.05 60;lane_orchard_low 38.5 land 1293.1 6 -2912.5 1337.2 3.2 -2921.6 0.05 60;lane_orchard_noon 12 land 1397.3 1.7 -2916.0 1350.6 3.2 -2870.9 0.05 60;" +
            "lane_goose_low 38.5 land 2431.0 1.7 -510.7 2466.5 3.2 -483.0 0.05 60;lane_goose_day 30 land 2508.1 1.7 -496.1 2571.1 3.2 -480.3 0.05 60;lane_mill_noon 12 land 2149.6 3 -2290.1 2100.0 3.2 -2332.1 0.05 60;lane_mill_morning 8 land 2039.6 3 -2335.3 2069.0 3.2 -2329.1 0.05 60;" +
            // villages and the city as a whole, flying past
            "stillmere_fly 24 land 2196 22 -3172 2336 6 -3112 0.5 60;stillmere_night 50 land 2196 22 -3172 2336 6 -3112 0.5 60;halfway_low_sun 36 land 2300 30 -1240 2440 6 -1152 0.5 60;cove_fly 24 land 2174 60 644 2480 20 380 0.6 60;cove_low_sun 37 land 2174 60 644 2480 20 380 0.6 60;cove_night 50 land 2174 60 644 2480 20 380 0.6 60;" +
            // water with the sun on it, the wild land, the sky town
            "sea_low_run 24 land 2420 6 430 2480 10 380 0.1 60;sea_low_fast 24 land 2420 5 430 2480 6 380 0.75 60;sea_low_dusk 41 land 2420 5 430 2480 6 380 0.75 60;sea_low_night 50 land 2420 5 430 2480 6 380 0.75 60;sea_swim 24 land 2420 0.35 430 2480 1.5 380 0.05 60;lake_run 24 lake 3360 5.8 -1080 3420 5.0 -1050 0.1 60;lake_fast 37 lake 3360 6.8 -1080 3420 5.0 -1050 0.5 60;" +
            "shore_sun 24 land 2300 12 560 2420 0 690 0.1 60;shore_low_sun 36 land 2300 12 560 2100 2 760 0.1 60;wood_walk 24 land 1470 1.7 -4400 1500 3 -4370 0.03 60;wood_run 24 land 1470 1.7 -4400 1500 3 -4370 0.1 60;wood_fly 24 land 1470 26 -4400 1540 4 -4330 0.5 60;" +
            // the low sun behind trees and roofs, and in the windows of houses
            "sun_wood 36 sun 1470 1.7 -4400 0 0 0 0.1 60;sun_village 36 sun 2300 1.7 -3130 0 0 0 0.1 60;sun_street 36 sun 0 1.7 0 0 0 0 0.1 60;glint_street 36 glint -30 6 45 5 4 8 0.1 60;glint_cottage 36 glint 2273 6 -3040 2260.5 3.5 -3082.5 0.1 60;glint_tall 35 glint 2200 6 -2280 2146 7 -2221.1 0.1 60;glint_city 34 glint 629 8 -345 629 8 -304 0.1 60;overmorrow_day 24 sky -60 20 -60 0 6 0 0.05 60;overmorrow_night 50 sky -60 20 -60 0 6 0 0.05 60;" +
            // rooms (their own measures: part of the way across, height over the floor)
            "room_kitchen 24 room:kitchen 0.12 1.5 0.12 0.88 0.9 0.88 0.03 60;room_kitchen_night 50 room:kitchen 0.12 1.5 0.12 0.88 0.9 0.88 0.03 60;room_bed 24 room:bed 0.12 1.5 0.12 0.88 0.9 0.88 0.03 60;room_bed_night 50 room:bed 0.12 1.5 0.12 0.88 0.9 0.88 0.03 60;room_big 24 room: 0.12 1.5 0.88 0.88 1.2 0.12 0.03 60;room_big_night 50 room: 0.12 1.5 0.88 0.88 1.2 0.12 0.03 60;" +
            // what falls and blows: snow in the mountains, rain in the jungle, sand, embers, fireflies (the last number: how much of it, 0 to 1); a waterfall, a brook
            "snow_day 24 land 4230 1.7 450 4260 3 480 0.05 60 1;snow_night 50 land 4230 1.7 450 4260 3 480 0.05 60 1;snow_light 24 land 4230 1.7 450 4260 3 480 0.05 60 0.5;rain_day 24 land 3080 1.7 -4770 3110 3 -4740 0.05 60 1;rain_night 50 land 3080 1.7 -4770 3110 3 -4740 0.05 60 1;sand_day 24 land 5330 1.7 -2970 5360 3 -2940 0.05 60 1;" +
            "embers_day 24 land 5220 1.7 -5000 5250 3 -4970 0.05 60 1;embers_night 50 land 5220 1.7 -5000 5250 3 -4970 0.05 60 1;flies_night 50 land 2680 1.7 -3510 2710 3 -3480 0.05 60;fall_day 24 land 1600 6 -2650 1628 3 -2637 0.05 60;fall_low 36 land 1600 6 -2650 1628 3 -2637 0.05 60;brook_low 36 land 2474 2.2 -663 2483.5 0.6 -654.6 0.05 60";

        const int B = 4;      // a little square: 4 by 4 dots
        int _w = 1920, _h = 1080; Vector3? _hold; Quaternion _look; int _drawn; Material _none;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.SetPositionAndRotation(_hold.Value, _look);
        }
        void OnEnable() { RenderPipelineManager.endCameraRendering += Drew; RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { RenderPipelineManager.endCameraRendering -= Drew; RenderPipelineManager.beginCameraRendering -= Before; }

        // how far away what one sees is, for every little square
        RenderTexture _farRt; Texture2D _farRead; RTHandle _farHandle; FarPass _farPass;
        // (from the depth everything was drawn with, leaves, grass and all)
        void Before(ScriptableRenderContext _, Camera c) { if (c != Camera.main || _farRt == null || c.targetTexture != _rt) return; var d = c.GetUniversalAdditionalCameraData(); if (d == null || d.scriptableRenderer == null) return; _farPass ??= new FarPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1, material = new Material(Resources.Load<Shader>("Shaders/HowFar")) }; _farPass.to = _farHandle; _farPass.deep = _rawDeep; _farPass.faces = _rawFaces; d.scriptableRenderer.EnqueuePass(_farPass); }
        sealed class FarPass : ScriptableRenderPass
        {
            public Material material; public RTHandle to, deep, faces;
            class Data { public Material material; public TextureHandle source; public Vector4 size, part; public int pass; }
            static MaterialPropertyBlock _block; static readonly int Depth = Shader.PropertyToID("_TgDepth"), BlitScaleBias = Shader.PropertyToID("_BlitScaleBias"), DepthSize = Shader.PropertyToID("_TgDepthSize"), DepthPart = Shader.PropertyToID("_TgDepthPart");
            // how far away what one sees is: every dot of `to` the nearest of step by step dots of the depth everything was drawn with (HowFar.shader)
            static void HowFar(RenderGraph rg, ContextContainer frame, Material material, TextureHandle to, int step)
            {
                var res = frame.Get<UniversalResourceData>(); var cam = frame.Get<UniversalCameraData>(); var from = res.activeDepthTexture; var desc = rg.GetTextureDesc(from); int dots = desc.bindTextureMS ? (int)desc.msaaSamples : 1, pass = dots >= 8 ? 3 : dots >= 4 ? 2 : dots >= 2 ? 1 : 0;
                using (var builder = rg.AddRasterRenderPass<Data>("Together: how far", out var data))
                {
                    data.material = material; data.source = from; data.pass = pass; data.size = new Vector4(cam.cameraTargetDescriptor.width, cam.cameraTargetDescriptor.height, step, 0); data.part = new Vector4(0, 0, data.size.x, data.size.y); builder.UseTexture(from, AccessFlags.Read); builder.SetRenderAttachment(to, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc((Data d, RasterGraphContext c) => { _block ??= new MaterialPropertyBlock(); _block.Clear(); _block.SetTexture(Depth, d.source); _block.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0)); _block.SetVector(DepthSize, d.size); _block.SetVector(DepthPart, d.part); c.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1, _block); });
                }
            }
            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); if (res.activeDepthTexture.IsValid()) HowFar(rg, frame, material, rg.ImportTexture(to), 2);
                if (deep == null || !res.cameraDepthTexture.IsValid() || !res.cameraNormalsTexture.IsValid()) return;
                rg.AddBlitPass(res.cameraDepthTexture, rg.ImportTexture(deep), Vector2.one, Vector2.zero, filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest);
                rg.AddBlitPass(res.cameraNormalsTexture, rg.ImportTexture(faces), Vector2.one, Vector2.zero, filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest);
            }
        }
        // (to work on the ink lines outside the game: what they are made from, for a part of every picture: -tg-flashraw "x,y,width,height")
        int[] _part; RTHandle _rawDeep, _rawFaces; Texture2D _rawRead; BinaryWriter _raw;
        void RawStart(string to, Camera cam)
        {
            string s = Arg("-tg-flashraw"); if (s == null) return; if (_part == null)
            {
                _part = s.Split(',').Select(int.Parse).ToArray(); var a = new RenderTexture(_w, _h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear); a.Create(); var b = new RenderTexture(_w, _h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); b.Create();
                _rawDeep = RTHandles.Alloc(a); _rawFaces = RTHandles.Alloc(b); _rawRead = new Texture2D(_part[2], _part[3], TextureFormat.RGBAFloat, false, true);
            }
            _raw?.Dispose(); _raw = new BinaryWriter(File.Create(to)); foreach (int q in _part) _raw.Write(q); _raw.Write(_w); _raw.Write(_h); _raw.Write(cam.projectionMatrix.m00); _raw.Write(cam.projectionMatrix.m11); _raw.Write(cam.nearClipPlane); _raw.Write(cam.farClipPlane);
        }
        void RawTake(Camera cam)
        {
            if (_raw == null) return; var m = cam.worldToCameraMatrix; for (int i = 0; i < 16; i++) _raw.Write(m[i / 4, i % 4]);
            foreach (var h in new[] { _rawDeep, _rawFaces }) { RenderTexture.active = h.rt; _rawRead.ReadPixels(new Rect(_part[0], _part[1], _part[2], _part[3]), 0, 0, false); RenderTexture.active = null; _raw.Write(_rawRead.GetRawTextureData()); }
        }
        void TakeFar(float[] to, int offset) { RenderTexture.active = _farRt; _farRead.ReadPixels(new Rect(0, 0, _farRt.width, _farRt.height), 0, 0, false); RenderTexture.active = null; var raw = _farRead.GetRawTextureData(); Buffer.BlockCopy(raw, 0, to, offset * 4, raw.Length); }
        void Drew(ScriptableRenderContext _, Camera c) { if (c == Camera.main) _drawn = Time.frameCount; }

        sealed class Run { public string name, space, line; public float minute, step, weather; public Vector3 eye, at; public int pictures; }
        static List<Run> Runs(string s)
        {
            var l = new List<Run>(); float N(string q) => float.Parse(q, CultureInfo.InvariantCulture);
            foreach (var line in s.Split(';')) { var w = line.Trim().Split(' '); if (w.Length < 11) continue; l.Add(new Run { line = line.Trim(), name = w[0], minute = N(w[1]), space = w[2], eye = new Vector3(N(w[3]), N(w[4]), N(w[5])), at = new Vector3(N(w[6]), N(w[7]), N(w[8])), step = N(w[9]), pictures = int.Parse(w[10]), weather = w.Length > 11 ? N(w[11]) : 0 }); }
            return l;
        }
        /// <summary>Nothing of any house in the way: from where one stands to the front one looks at, and wherever the ways of going take one from there.</summary>
        static bool Open_(TownPlan plan, TownPlan.Building of, Vector2 foot, Vector2 stand, float eye, float step)
        {
            var ahead = (foot - stand).normalized; var side = new Vector2(ahead.y, -ahead.x); float far = Vector2.Distance(foot, stand), goes = step * 66f; if (step >= 0.1f && far < step * 90f + 3f) return false; var near = plan.buildings.Where(q => (q.Centre - stand).magnitude < far + goes + q.Reach && q.Height + 5f > eye).ToList();
            bool Free(Vector2 p) { foreach (var q in near) if (q.Contains(p, q == of ? 0.3f : 1.5f)) return false; return true; }
            for (float d = 0.8f; d < far; d += 0.7f) if (!Free(stand + ahead * d)) return false; for (float d = -step * 24f; d <= goes; d += 0.7f) for (int s = -1; s <= 1; s += 2) if (!Free(stand + side * (s * d) + ahead * (d * 0.25f))) return false; return Free(stand);
        }
        static float Top(float x, float z) => Mathf.Max(BigLand.At(x, z), TownPlan.Sea);

        // one picture, made small: every little square of it the mean of its dots
        RenderTexture _rt; readonly List<RenderTexture> _kept = new List<RenderTexture>();
        static readonly bool _grid = Arg("-tg-flashgrid") != null;
        static readonly string[] Ways = { "standing", "turning", "turning fast", "creeping", "going", "straight on" };      // (straight on: where one goes fast, the way one flies, looking before one)
        void Take(float[] to, int offset, Camera cam, int f)
        {
            while (_kept.Count <= f) _kept.Add(new RenderTexture(_w, _h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Bilinear });
            if (_drawn != Time.frameCount) cam.Render(); Graphics.Blit(_rt, _kept[f]); if (_all == null) _all = new Texture2D(_w, _h, TextureFormat.RGBA32, false); RenderTexture.active = _kept[f]; _all.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false); RenderTexture.active = null;
            // (how bright every dot is, written the way a picture is; and every little square of four by four, counted in light)
            while (_lum.Count <= f) _lum.Add(new byte[_w * _h]); var raw = _all.GetRawTextureData(); var l = _lum[f]; int w = _w, bw = _w / B; Parallel.For(0, _h, y => { for (int x = 0, i = y * w, o = i * 4; x < w; x++, i++, o += 4) l[i] = Code[(int)(Mathf.Min(1f, 0.2126f * Light[raw[o]] + 0.7152f * Light[raw[o + 1]] + 0.0722f * Light[raw[o + 2]]) * 4095f + 0.5f)]; });
            Parallel.For(0, _h / B, y => { for (int x = 0; x < bw; x++) { float sum = 0; for (int j = 0; j < B; j++) for (int i = 0, o = (y * B + j) * w + x * B; i < B; i++) sum += Light[l[o + i]]; to[offset + y * bw + x] = sum / (B * B); } });
        }
        readonly List<byte[]> _lum = new List<byte[]>(); Texture2D _all; static readonly float[] Light = Enumerable.Range(0, 256).Select(i => Mathf.GammaToLinearSpace(i / 255f)).ToArray(); static readonly byte[] Code = Enumerable.Range(0, 4096).Select(i => (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(i / 4095f) * 255f)).ToArray();
        /// <summary>How much light there is round a place of a picture (counted in dots, in parts of one too): the dots about it, fewer of each the further off, h how wide that is.
        /// It is the same wherever the place lies between the dots. (Counted in squares of four by four it wasn't: beside something bright that passed by, a dark wall seemed to flash.)</summary>
        float Round_(byte[] l, float x, float y, int h)
        {
            int n = 4 * h, x0 = Mathf.FloorToInt(x) - 2 * h + 1, y0 = Mathf.FloorToInt(y) - 2 * h + 1; Span<float> wx = stackalloc float[n]; for (int i = 0; i < n; i++) wx[i] = x0 + i < 0 || x0 + i >= _w ? 0 : Spline((x0 + i - x) / h); float sum = 0, all = 0;
            for (int j = 0; j < n; j++) { int yy = y0 + j; if (yy < 0 || yy >= _h) continue; float wy = Spline((yy - y) / h); if (wy <= 0) continue; float s = 0, a = 0; for (int i = 0, o = yy * _w + x0; i < n; i++, o++) { float q = wx[i]; if (q <= 0) continue; s += q * Light[l[o]]; a += q; } sum += wy * s; all += wy * a; } return sum / Mathf.Max(1e-6f, all);
        }
        static float Spline(float t) { t = Mathf.Abs(t); return t < 1f ? 2f / 3f - t * t + t * t * t * 0.5f : t < 2f ? (2f - t) * (2f - t) * (2f - t) / 6f : 0f; }
        /// <summary>How bright it looks, 0 to 100, for a light of so much (1 the brightest white).</summary>
        static float Looks_(float y) => y > 0.008856f ? 116f * Mathf.Pow(y, 1f / 3f) - 16f : 903.3f * y;
        /// <summary>How often it turns round by at least so much.</summary>
        static int Turns(float[] v, float least, float darkest)
        {
            int n = 0, dir = 0; float lo = v[0], hi = v[0]; for (int i = 1; i < v.Length; i++)
            {
                float q = v[i]; if (dir >= 0) hi = Mathf.Max(hi, q); if (dir <= 0) lo = Mathf.Min(lo, q);
                if (dir <= 0 && q - lo >= least && lo < darkest) { n++; dir = 1; hi = q; } else if (dir >= 0 && hi - q >= least && q < darkest) { n++; dir = -1; lo = q; }
            }
            return n;
        }

        /// <summary>For finding out what it is that flashes: the same pictures without shadows, ink lines, contact shadow.</summary>
        static void Without(string what)
        {
            if (what == null) return; foreach (var w in what.Split(','))
            {
                int n = 0; if (w == "shadow") { foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { l.shadows = LightShadows.None; n++; } }
                else foreach (var q in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>()) if (q.GetType().Name.ToLowerInvariant().Contains(w)) { q.SetActive(false); n++; }
                Debug.Log($"[Flash] without {w}: {n} turned off");
            }
        }
        static string Grid(Vector3 p, int most) { var m = Shader.GetGlobalMatrixArray("_MainLightWorldToShadow"); if (m == null) return "none"; float size = Shader.GetGlobalVector("_MainLightShadowmapSize").z; var s = ""; for (int i = 0; i < Mathf.Min(most, m.Length); i++) { double x = (double)m[i].m00 * p.x + (double)m[i].m01 * p.y + (double)m[i].m02 * p.z + m[i].m03, y = (double)m[i].m10 * p.x + (double)m[i].m11 * p.y + (double)m[i].m12 * p.z + m[i].m13; x *= size; y *= size; s += $" {x - Math.Floor(x):0.000},{y - Math.Floor(y):0.000}"; } return s; }

        // a thing that turns, glows or mirrors, put up in a room where one looks and switched on ("room:word+id{settings}"); the one before it is taken away
        string _putKey, _putId;
        void Put(string what, Vector3 at, Vector3 eye)
        {
            if (_putKey != null) { HouseLayout.Do(new HouseLayout.State { key = _putKey, id = _putId, present = false, pos = at, rot = Quaternion.identity }); _putKey = null; } if (string.IsNullOrEmpty(what)) return;
            int b = what.IndexOf('{'); string id = b < 0 ? what : what.Substring(0, b); var set = b < 0 ? new Newtonsoft.Json.Linq.JObject() : Newtonsoft.Json.Linq.JObject.Parse(what.Substring(b)); var to = eye - at; to.y = 0; _putKey = HouseLayout.NewKey(); _putId = id; if (id != "disco_ball" && Physics.Raycast(at, Vector3.down, out var floor, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = floor.point.y;
            HouseLayout.Do(new HouseLayout.State { key = _putKey, id = id, present = true, pos = at, rot = Quaternion.LookRotation(to) }); bool there = Placed.All.TryGetValue(_putKey, out var p) && p != null;
            if (id == "disco_ball") Games.DiscoBall.Heard(_putKey, set); else if (id == "laser_machine") Games.LaserMachine.Heard(_putKey, set); Debug.Log($"[Flash] put up: {id} {(there ? "" : "(NOT THERE) ")}at {at} {set.ToString(Newtonsoft.Json.Formatting.None)}");
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; string folder = Role(); float t0 = Time.realtimeSinceStartup; Directory.CreateDirectory(folder); while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null; if (!Town.Ready || !Ground.HasBig) { Debug.Log("[Flash] done: no land"); yield break; }
            var size = Arg("-tg-flashsize"); if (size != null) { var q = size.Split('x'); _w = int.Parse(q[0]); _h = int.Parse(q[1]); } yield return new WaitForSeconds(4f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true; var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false; var cam = Camera.main; cam.transform.SetParent(null, true); cam.fieldOfView = 60; DayCycle.On = true;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; _rt = new RenderTexture(_w, _h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Mathf.Max(1, asset != null ? asset.msaaSampleCount : 4), name = "the picture" }; _rt.filterMode = FilterMode.Bilinear; _farRt = new RenderTexture(_w / B, _h / B, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { name = "how far" }; _farRt.Create(); _farHandle = RTHandles.Alloc(_farRt); _farRead = new Texture2D(_w / B, _h / B, TextureFormat.RFloat, false, true);
            string asked = Arg("-tg-flash"); var all = Runs(Always); string ways = Arg("-tg-flashways"); var runs = asked == null || asked == "all" ? all : asked.Contains(" ") ? Runs(asked) : asked.Split(',').SelectMany(k => all.Where(r => r.name.StartsWith(k.Trim()))).ToList(); int bad = 0; Debug.Log($"[Flash] {runs.Count} places, {_w} x {_h}, {_rt.antiAliasing} samples a dot, look {Looks.Now.name}, drawn by {SystemInfo.graphicsDeviceName}");
            Without(Arg("-tg-flashwithout"));
            foreach (var r in runs)
            {
                string thing = null; Vector3 eye = r.eye, at = r.at; float level = TownPlan.Sea; bool wet = r.space == "sea" && r.eye.y < level; if (r.space == "sea") { while (!SeaTown.There) yield return null; eye += SeaTown.At; at += SeaTown.At; eye.y = r.eye.y; at.y = r.at.y; } else if (r.space == "sky") { while (!SkyTown.There) yield return null; eye += SkyTown.At; at += SkyTown.At; } else if (r.space.StartsWith("room:"))
                {
                    string word = r.space.Substring(5); int plus = word.IndexOf('+'); if (plus >= 0) { thing = word.Substring(plus + 1); word = word.Substring(0, plus); } var every = (HousePlan.Rooms ?? new List<HousePlan.Room>()).Where(q => q.house == null && q.kind != "outdoor" && q.storey != "*").OrderByDescending(q => q.box.size.x * q.box.size.z).ToList();
                    var room = every.FirstOrDefault(q => word != "" && q.name.ToLowerInvariant().Contains(word)) ?? every.FirstOrDefault(); if (room == null) { Debug.Log($"[Flash] left out: {r.name}: no such room"); continue; }
                    eye = room.Point(r.eye.x, room.Floor + r.eye.y, r.eye.z); at = room.Point(r.at.x, room.Floor + r.at.y, r.at.z); Debug.Log($"[Flash] {r.name}: {room.FullName}");
                }
                else if (r.space == "front" || r.space.StartsWith("front:"))
                {
                    // before the front of the city's house nearest to a place (the first and the third number): how high the eye is; then how far in front of it, how high up it looks, how far aside it stands
                    while (Town.One == null || Town.One.Plan == null || Ground.Field == null) yield return null; // (out in the open: neither the place, nor the way there, nor where one goes from it, lies in another house; as far off as asked, or as far as there is room)
                    var plan = Town.One.Plan; var asks = PlanDoc.Plan(r.eye); string[] only = r.space.Length > 6 ? r.space.Substring(6).Split(',') : null; var fronts = plan.buildings.Where(q => (only != null ? only.Contains(q.style.ToString()) : q.style != TownPlan.Style.shore && q.style != TownPlan.Style.church) && q.floors >= 3 && (only != null || (q.Centre - asks).sqrMagnitude < 700 * 700)).OrderBy(q => (q.Centre - asks).sqrMagnitude).Take(1500).ToList(); TownPlan.Building b = null; Vector2 foot = default, stand = default; float room = 0;
                    foreach (float share in new[] { 1f, 0.8f, 0.6f, 0.45f, 0.3f }) { foreach (var q in fronts) { room = r.at.x * share; foot = q.Centre + q.Out * (q.D / 2); stand = foot + q.Out * room + q.Side * r.at.z; if (Open_(plan, q, foot, stand, r.eye.y, r.step)) { b = q; break; } } if (b != null) break; } if (b == null) { Debug.Log($"[Flash] left out: {r.name}: no house there has room before it"); continue; } eye = PlanDoc.World(stand.x, stand.y, 0); at = PlanDoc.World(foot.x, foot.y, 0); eye.y = Mathf.Max(TownPlan.Sea, Ground.Field.At(eye.x, eye.z)) + r.eye.y; at.y = Ground.Field.At(at.x, at.z) + r.at.y; Debug.Log($"[Flash] {r.name}: {b.id}, {b.style}, {b.floors} floors, from {eye} to {at}");
                }
                else { if (r.space == "sun" && eye.x == 0 && eye.z == 0 && Cooking.Kitchen.FrontGate(out var gate)) { eye.x = gate.x; eye.z = gate.z + 3f; }      // (nowhere given: on the street, before the front gate)
                    eye.y += Top(eye.x, eye.z); at.y += Top(at.x, at.z); if (r.space == "lake" && Together.World.Water.Over(at, out float top, out _)) level = top; }
                Put(thing, at, eye); DayCycle.TestMinute = r.minute; Makers.TestDay = Array.IndexOf(Makers.All, Makers.Wanderer); Weather.Hold = r.weather; FindFirstObjectByType<MoodController>()?.Set("auto");
                if (r.space == "sun" || r.space == "glint")
                {
                    // toward the sun, whatever stands before it; or where the sun is seen in the windows of a house (its middle is given)
                    _hold = eye; _look = Quaternion.LookRotation(at == eye ? Vector3.forward : at - eye); cam.targetTexture = null; yield return new WaitForSeconds(6f); Vector3 sun = Shader.GetGlobalVector("_TgSkySunDir"); sun.Normalize(); if (r.space == "sun") at = eye + sun * 40f;
                    else
                    {
                        Vector3 wall = default, face = default; float best = 0.2f; var flat = new Vector3(sun.x, 0, sun.z).normalized;
                        for (int k = 0; k < 16; k++) { var from = at + Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * 60f; foreach (var q in Physics.RaycastAll(from, (at - from).normalized, 60f, ~0, QueryTriggerInteraction.Ignore)) if (Mathf.Abs(q.normal.y) < 0.1f && Vector3.Dot(q.normal, flat) > best && Vector3.Distance(q.point, at) < 25f) { best = Vector3.Dot(q.normal, flat); wall = q.point; face = q.normal; } }
                        if (face == default) { Debug.Log($"[Flash] left out: {r.name}: no wall of it has the sun on it"); continue; }
                        var way = Vector3.Reflect(-sun, face); float far = 4f; while (far < 90f && wall.y + way.y * (far + 1) > Top(wall.x + way.x * (far + 1), wall.z + way.z * (far + 1)) + 1.7f) far += 1f; at = wall; eye = wall + way * far; Debug.Log($"[Flash] {r.name}: the sun is {Mathf.Asin(sun.y) * Mathf.Rad2Deg:0} degrees up, seen in a wall at {wall} from {far:0} m, {eye}");
                    }
                }
                _hold = eye; _look = Quaternion.LookRotation(at - eye); cam.targetTexture = null; yield return new WaitForSeconds(3f);
                float s0 = Time.realtimeSinceStartup; int calm = 0; string was = null; while (calm < 3 && Time.realtimeSinceStartup - s0 < 40f) { yield return new WaitForSeconds(0.6f); string now = Ground.Shown() + (Forest.One != null ? "; " + Forest.One.Shown() : "") + (Meadow.One != null ? "; " + Meadow.One.Shown() : ""); calm = now == was ? calm + 1 : 0; was = now; }
                if (SeaTown.There && SeaTown.Away(eye) < 400f) { float s1 = Time.realtimeSinceStartup; while (!SeaTown.Up && Time.realtimeSinceStartup - s1 < 90f) yield return null; yield return new WaitForSeconds(2f); }
                if (SkyTown.There && Vector3.Distance(eye, SkyTown.Middle) < 1500f) { float s1 = Time.realtimeSinceStartup; while (!SkyTown.Up && Time.realtimeSinceStartup - s1 < 90f) yield return null; yield return new WaitForSeconds(1f); }

                var ahead = (at - eye).normalized; var side = Vector3.Cross(Vector3.up, ahead).normalized; var look0 = Quaternion.LookRotation(at - eye); cam.targetTexture = _rt; int bw = _w / B, bh = _h / B, n = bw * bh, many = r.pictures, gw = bw / 2, gh = bh / 2;
                var v = new float[n * many]; var z = new float[n * many]; var see = new Matrix4x4[many]; Time.captureDeltaTime = 1f / 60f; float dots = _h * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), farthest = cam.farClipPlane, seconds = many / 60f; bool drawnOnce = false; var level_ = new Vector3(ahead.x, 0, ahead.z).normalized;
                foreach (var way in Ways)
                {
                    if (way == "creeping" && r.step <= 0.02f || way == "straight on" && r.step < 0.1f || ways != null && !ways.Split(',').Contains(way)) continue;
                    // the pictures, a sixtieth of a second apart however long each takes to draw
                    bool turn = way.StartsWith("turning") || way == "standing"; float step = way == "creeping" ? 0.31f * Vector3.Distance(eye, at) / dots : r.step, angle = (way == "standing" ? 0f : way == "turning" ? 0.31f : 13.37f) / dots * Mathf.Rad2Deg; var clock = System.Diagnostics.Stopwatch.StartNew(); bool on = way == "straight on"; int Warm = !turn && step >= 0.1f ? 24 : 4;      // (whoever goes fast has been doing so for a moment)
                    Vector3 Eye(int f) => turn ? eye : on ? eye + level_ * (step * f) : eye + side * (step * f) + ahead * (step * f * 0.25f) + Vector3.up * (step * f * 0.12f);
                    Quaternion Look(int f) => turn ? Quaternion.AngleAxis((f - many / 2) * angle, Vector3.up) * look0 * Quaternion.AngleAxis((f - many / 2) * angle * 0.37f, Vector3.right) : on ? look0 : Quaternion.LookRotation(at - Eye(f));
                    RawStart(Path.Combine(folder, r.name + "_" + way.Replace(' ', '_') + "_raw.bin"), cam); for (int f = -Warm; f < many; f++) { DayCycle.TestMinute = Mathf.Repeat(r.minute + f / 3600f, 60f); _hold = Eye(f); _look = Look(f); yield return new WaitForEndOfFrame(); if (_grid && f >= 0 && f < 14) Debug.Log($"[Flash] {r.name}, {way}, {f}: where the shadows' squares lie:{Grid(at, 4)}"); if (f >= 0) { Take(v, f * n, cam, f); TakeFar(z, f * n); RawTake(cam); see[f] = cam.projectionMatrix * cam.worldToCameraMatrix; } else if (_drawn != Time.frameCount) cam.Render(); }
                    _raw?.Dispose(); _raw = null; float each = (float)clock.Elapsed.TotalMilliseconds / (many + Warm);

                    // the squares of the screen as they are: little ones (by how bright they look), and 2 by 2 of them (both ways of counting)
                    // (and what is there for one or two pictures only, brighter or darker by a good deal, wherever that is: a wrong dot is never in the same place twice)
                    int pops = 0; var web = new float[gw * gh]; var sight = new float[gw * gh];
                    Parallel.For(0, n, i => { var s = new float[many]; for (int f = 0; f < many; f++) s[f] = Looks_(v[f * n + i]); int c_ = 0; for (int f = 2; f < many - 2; f++) { float a = s[f - 2], b = s[f - 1], q = s[f], c = s[f + 1], d = s[f + 2]; if (q > b && q >= c && q - Mathf.Max(Mathf.Min(a, b), Mathf.Min(c, d)) >= 8f || q < b && q <= c && Mathf.Min(Mathf.Max(a, b), Mathf.Max(c, d)) - q >= 8f) c_++; } if (c_ > 0) System.Threading.Interlocked.Add(ref pops, c_); });
                    Parallel.For(0, gw * gh, i => { int x = i % gw * 2, y = i / gw * 2; var s = new float[many]; var l = new float[many]; for (int f = 0; f < many; f++) { int o = f * n + y * bw + x; s[f] = (v[o] + v[o + 1] + v[o + bw] + v[o + bw + 1]) / 4; l[f] = Looks_(s[f]); } web[i] = Turns(s, 0.1f, 0.8f) / 2f / seconds; sight[i] = Turns(l, 8f, 95f) / 2f / seconds; });

                    // a spot of the first picture, followed over the screen: how bright its surroundings are (some twelve dots across), and it itself, in every picture in which it is to be seen
                    var backs = see.Select(m => m.inverse).ToArray(); var rows = see.Select(m => m.GetRow(3)).ToArray();
                    // (a place at that depth: the eye's own way of seeing, undone. Of the sea its surface is what one sees, from above and from below, and also where no ground is drawn under it)
                    bool At_(int x, int y, out Vector3 p, out bool sky, out bool sea, int f = 0)
                    {
                        var back = backs[f]; var row = rows[f]; float nx = (x + 0.5f) / bw * 2 - 1, ny = (y + 0.5f) / bh * 2 - 1, d = z[f * n + y * bw + x]; var a = back.MultiplyPoint(new Vector3(nx, ny, -1)); var b = back.MultiplyPoint(new Vector3(nx, ny, 1)); p = b; sky = true; sea = false; if (turn) return true; if (!(d > 0)) return false;
                        var ray = b - a; float wa = row.x * a.x + row.y * a.y + row.z * a.z + row.w, wb = row.x * b.x + row.y * b.y + row.z * b.z + row.w; sky = d > 0.95f * farthest; float k = sky ? 1f : (d - wa) / Mathf.Max(1e-6f, wb - wa); if (k < 0 || k > 1.001f) return false; p = a + ray * k;
                        sea = a.y > level && p.y < level || wet && p.y > level; if (sea) { p = a + ray * ((a.y - level) / (a.y - p.y) * k); sky = false; } return true;
                    }
                    int Spot(int i, float[] s, float[] s2, Vector3[] where, out int gone)
                    {
                        gone = 0; int x = i % gw * 2 + 1, y = i / gw * 2 + 1; if (x < 2 || y < 2 || x > bw - 3 || y > bh - 3 || !At_(x, y, out var p, out bool sky, out bool sea)) return 0; bool whole = !turn && !sea && !sky, there = true; float gx = 0, gy = 0;
                        if (!turn)
                        {
                            float d = z[y * bw + x];
                            if (whole) { gx = (1f / z[y * bw + x + 2] - 1f / z[y * bw + x - 2]) / 4f; gy = (1f / z[(y + 2) * bw + x] - 1f / z[(y - 2) * bw + x]) / 4f; for (int oy = -2; oy <= 2; oy++) for (int ox = -2; ox <= 2; ox++) if (!Same(z[(y + oy) * bw + x + ox], d, ox, oy)) return 0; }
                        }
                        // (is that the same surface, so far beside the spot? What is flat goes evenly in one over how far)
                        bool Same(float q, float w, float ox, float oy) => sky ? q > 0.95f * farthest : sea ? q >= 0.95f * w : Mathf.Abs(q - 1f / Mathf.Max(1e-5f, 1f / w + gx * ox + gy * oy)) <= 0.03f * w + 0.05f;
                        int got = 0; for (int f = 0; f < many; f++)
                        {
                            var m = see[f]; float w = m.m30 * p.x + m.m31 * p.y + m.m32 * p.z + m.m33, px = ((m.m00 * p.x + m.m01 * p.y + m.m02 * p.z + m.m03) / w * 0.5f + 0.5f) * bw - 0.5f, py = ((m.m10 * p.x + m.m11 * p.y + m.m12 * p.z + m.m13) / w * 0.5f + 0.5f) * bh - 0.5f; int cx = Mathf.RoundToInt(px), cy = Mathf.RoundToInt(py); if (w <= 0 || cx < 2 || cy < 2 || cx > bw - 3 || cy > bh - 3) break;
                            if (!turn)
                            {
                                bool all = true, past = whole; for (int oy = -2; oy <= 2 && (all || past); oy++) for (int ox = -2; ox <= 2; ox++) { float q = z[f * n + (cy + oy) * bw + cx + ox]; if (!Same(q, w, cx + ox - px, cy + oy - py)) all = false; if (past && Mathf.Abs(ox) <= 1 && Mathf.Abs(oy) <= 1 && q < w * 1.1f + 0.2f) past = false; }
                                if (past) { if (there) gone++; there = false; } else if (all) there = true; if (!all) continue;
                            }
                            float dx = (px + 0.5f) * B - 0.5f, dy = (py + 0.5f) * B - 0.5f; s[got] = Looks_(Round_(_lum[f], dx, dy, 4)); s2[got] = Looks_(Round_(_lum[f], dx, dy, 2)); where[got] = new Vector3((px + 0.5f) * B, (py + 0.5f) * B, f); got++;
                        }
                        return got;
                    }
                    var follow = new float[gw * gh]; var kept = new bool[gw * gh]; var by_ = new float[gw * gh]; var tight = new float[gw * gh]; int blinks = 0;
                    Parallel.For(0, gw * gh, i =>
                    {
                        var s = new float[many]; var s2 = new float[many]; int got = Spot(i, s, s2, new Vector3[many], out int gone); if (got < Mathf.Min(many, 30) && gone < 2) return; kept[i] = true;      // (half a second in sight at least)
                        if (got > 0) { Array.Resize(ref s, got); Array.Resize(ref s2, got); by_[i] = s.Max() - s.Min(); follow[i] = Turns(s, 6f, 95f) / 2f / (got / 60f); tight[i] = Turns(s2, 14f, 95f) / 2f / (got / 60f); }
                        if (gone > 1) { System.Threading.Interlocked.Increment(ref blinks); follow[i] = Mathf.Max(follow[i], gone / seconds * 2f); by_[i] = 100; }
                    });

                    // (what flashes side by side is one thing that flashes, a window say, however small a part of the picture that is: the biggest such patch, in spots of eight by eight dots)
                    int patch = 0, patchAt = 0; { var been = new bool[gw * gh]; var heap = new Stack<int>(); for (int i = 0; i < follow.Length; i++) { if (been[i] || !(follow[i] > 3f)) continue; int size_ = 0; been[i] = true; heap.Push(i); while (heap.Count > 0) { int q = heap.Pop(); size_++; int qx = q % gw, qy = q / gw; for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++) { int ux = qx + ox, uy = qy + oy; if (ux < 0 || uy < 0 || ux >= gw || uy >= gh) continue; int u = uy * gw + ux; if (!been[u] && follow[u] > 3f) { been[u] = true; heap.Push(u); } } } if (size_ > patch) { patch = size_; patchAt = i; } } }
                    int seen = Mathf.Max(1, kept.Count(q => q)), spot = 0, pin = 0; for (int i = 0; i < follow.Length; i++) { if (follow[i] * 1000 + by_[i] > follow[spot] * 1000 + by_[spot]) spot = i; if (tight[i] > tight[pin]) pin = i; }
                    float Share(float[] q, float over, float of) => 100f * q.Count(x => x > over) / of; float sFollow = Share(follow, 3f, seen), sTwo = Share(follow, 1.99f, seen), sTight = Share(tight, 3f, seen), sWeb = Share(web, 3f, web.Length), sSight = Share(sight, 3f, sight.Length);
                    // (and of the water that goes by under the eye, which has nothing on it that an eye could hold on to: how much of it flashes on the screen)
                    int water = 0, runs_ = 0; if (!turn) Parallel.For(0, gw * gh, i => { if (wet) return; for (int f = 0; f < many; f++) if (!At_(i % gw * 2 + 1, i / gw * 2 + 1, out _, out _, out bool sea, f) || !sea) return;      // (only where nothing else comes before it meanwhile)
                        System.Threading.Interlocked.Increment(ref water); if (web[i] > 3f || sight[i] > 3f) System.Threading.Interlocked.Increment(ref runs_); }); float sWater = water > gw * gh / 50 ? 100f * runs_ / water : 0f;
                    bool slow = way == "going" && r.step <= 0.02f, wrong = sFollow > 0.05f || patch >= 6 || sTight > (way == "turning fast" ? 0.25f : 0.1f) || slow && (sWeb > 0.01f || sSight > 0.03f) || sWater > 1f; if (wrong) bad++;
                    Debug.Log($"[Flash] {(wrong ? "WRONG" : "ok")}: {r.name}, {way}: {sFollow:0.000}% of the spots flash more than 3 times a second ({100f * seen / kept.Length:0}% of the picture followed), {sTwo:0.000}% twice or more, worst {follow[spot]:0.0} a second by {by_[spot]:0} of 100 at {spot % gw * 2 * B},{_h - spot / gw * 2 * B}; {patch} of them side by side at {patchAt % gw * 2 * B},{_h - patchAt / gw * 2 * B}; the smallest spots {sTight:0.000}%, worst {tight[pin]:0.0} at {pin % gw * 2 * B},{_h - pin / gw * 2 * B}; {blinks} gone and there again; on the screen {sWeb:0.000}% by the rule for web pages, {sSight:0.000}% by looks, {sWater:0.000}% of the water, {pops / seconds:0} dots a second there for a moment only; {each:0} ms a picture");

                    // pictures: the first, once; and where something is wrong, it again with what flashes in red over it, and the worst spot twelve pictures running, four times as big, out of the very pictures that were counted
                    if (!drawnOnce || wrong)
                    {
                        var full = new Texture2D(_w, _h, TextureFormat.RGB24, false); RenderTexture.active = _kept[0]; full.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false); RenderTexture.active = null; full.Apply(false); if (!drawnOnce) File.WriteAllBytes(Path.Combine(folder, r.name + ".jpg"), full.EncodeToJPG(88)); drawnOnce = true;
                        if (wrong)
                        {
                            string to = Path.Combine(folder, r.name + "_" + way.Replace(' ', '_')); var c = full.GetPixels32(); for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++) { int g = Mathf.Min(gh - 1, y / (2 * B)) * gw + Mathf.Min(gw - 1, x / (2 * B)); float much = Mathf.Max(follow[g], tight[g]), k = Mathf.Clamp01(much / 6f); var p = c[y * _w + x]; byte grey = (byte)((p.r * 3 + p.g * 6 + p.b) / 10 / 2); c[y * _w + x] = k > 0.1f ? new Color32((byte)(110 + 145 * k), (byte)(much > 3 ? 20 : 120), 20, 255) : new Color32(grey, grey, grey, 255); } full.SetPixels32(c); full.Apply(false); File.WriteAllBytes(to + "_flashes.jpg", full.EncodeToJPG(85));
                            int it = sFollow > 0.05f ? spot : pin; var s = new float[many]; var s2 = new float[many]; var where = new Vector3[many]; int got = Spot(it, s, s2, where, out _); var its = it == spot ? s : s2; int from = 0; float most = -1; for (int k = 0; k + 12 <= got; k++) { float sum = 0; for (int q = k + 1; q < k + 12; q++) sum += Mathf.Abs(its[q] - its[q - 1]); if (sum > most) { most = sum; from = k; } }
                            Debug.Log($"[Flash]    its brightness from picture {(got > 0 ? where[from].z : 0):0} on: {string.Join(" ", its.Skip(from).Take(Mathf.Min(24, got - from)).Select(q => q.ToString("0")))}");
                            const int P = 72; var strip = new Texture2D(P * 4 * 6, P * 4 * 2, TextureFormat.RGB24, false); var bit = new Texture2D(P, P, TextureFormat.RGB24, false);
                            for (int k = 0; k < 12 && from + k < got; k++) { var q = where[from + k]; RenderTexture.active = _kept[(int)q.z]; bit.ReadPixels(new Rect(Mathf.Clamp(Mathf.RoundToInt(q.x) - P / 2, 0, _w - P), Mathf.Clamp(Mathf.RoundToInt(q.y) - P / 2, 0, _h - P), P, P), 0, 0, false); RenderTexture.active = null; bit.Apply(false); var cut = bit.GetPixels32(); var o = new Color32[P * 4 * P * 4]; for (int y = 0; y < P * 4; y++) for (int x = 0; x < P * 4; x++) o[y * P * 4 + x] = x < 2 || y < 2 ? new Color32(90, 90, 90, 255) : cut[y / 4 * P + x / 4]; strip.SetPixels32(k % 6 * P * 4, (1 - k / 6) * P * 4, P * 4, P * 4, o); }
                            strip.Apply(false); File.WriteAllBytes(to + "_worst.jpg", strip.EncodeToJPG(92)); Destroy(strip); Destroy(bit);
                        }
                        Destroy(full);
                    }
                }

                // the light before the picture is finished: anything that isn't a number, and how bright the brightest is
                _hold = eye; _look = look0; string hdr; int odd_ = 0; { var data = cam.GetComponent<UniversalAdditionalCameraData>(); bool post = data != null && data.renderPostProcessing; var hr = new RenderTexture(_w, _h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = _rt.antiAliasing }; if (data != null) data.renderPostProcessing = false; cam.targetTexture = hr; yield return new WaitForEndOfFrame(); if (_drawn != Time.frameCount) cam.Render(); var flat = RenderTexture.GetTemporary(_w, _h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); Graphics.Blit(hr, flat); RenderTexture.active = flat; var tx = new Texture2D(_w, _h, TextureFormat.RGBAFloat, false, true); tx.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false); RenderTexture.active = null; var raw = tx.GetRawTextureData(); var px = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, px, 0, raw.Length); string where = ""; int odd = 0, over1 = 0, over4 = 0, top = 0; float best = 0; for (int i = 0; i < _w * _h; i++) { float a = px[i * 4], b = px[i * 4 + 1], c = px[i * 4 + 2]; if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(c) || float.IsInfinity(a) || float.IsInfinity(b) || float.IsInfinity(c) || a < -0.01f || b < -0.01f || c < -0.01f) { odd++; if (odd <= 8) where += $" {i % _w},{_h - 1 - i / _w} ({a:0.00} {b:0.00} {c:0.00})"; continue; } float m = Mathf.Max(a, Mathf.Max(b, c)); if (m > 1) over1++; if (m > 4) over4++; if (m > 8.1f) odd_++; if (m > best) { best = m; top = i; } } hdr = $"light: {odd} dots that aren't numbers, brightest {best:0.0} at {top % _w},{_h - 1 - top / _w}, {over1} dots over 1, {over4} over 4, {odd_} over 8{(odd > 0 ? "; not numbers, or less than nothing:" + where : "")}"; odd_ += odd; if (Arg("-tg-flashprobe") != null)
                    {
                        // the lone bright dots of the picture and what each is made of: the same picture again with one part of a window's light left out at a time, then every stuff in a color of its own, then how sharply the rooms' pictures are read
                        // (2026-12-28: this found the white dots in the old town's windows in one run: 24 dots of the room's picture at 8, the most there may be, gone without the room)
                        float PbTop(float[] pa, int pq) => Mathf.Max(pa[pq * 4], Mathf.Max(pa[pq * 4 + 1], pa[pq * 4 + 2]));
                        var pbDots = new List<int>(); float pbLeast = float.Parse(Arg("-tg-flashprobe"), CultureInfo.InvariantCulture);
                        for (int py = 4; py < _h - 4; py++) for (int pxx = 4; pxx < _w - 4; pxx++)
                        {
                            int pq = py * _w + pxx; float pm = PbTop(px, pq); if (!(pm > pbLeast)) continue; bool pbLone = true;
                            for (int pdy = -3; pdy <= 3 && pbLone; pdy += 3) for (int pdx = -3; pdx <= 3; pdx += 3) { if (pdx == 0 && pdy == 0) continue; if (PbTop(px, pq + pdy * _w + pdx) > pm * 0.4f) { pbLone = false; break; } }
                            if (pbLone) pbDots.Add(pq);
                        }
                        int pbAll = pbDots.Count; pbDots = pbDots.OrderByDescending(pq => PbTop(px, pq)).Take(30).ToList(); var pbSeen = new float[6][];
                        for (int pp = 1; pp <= 5; pp++)
                        {
                            Shader.SetGlobalFloat("_TgProbe", pp); yield return new WaitForEndOfFrame(); if (_drawn != Time.frameCount) cam.Render(); Graphics.Blit(hr, flat); RenderTexture.active = flat; tx.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false); RenderTexture.active = null;
                            var pbRaw = tx.GetRawTextureData(); pbSeen[pp] = new float[pbRaw.Length / 4]; Buffer.BlockCopy(pbRaw, 0, pbSeen[pp], 0, pbRaw.Length);
                        }
                        Shader.SetGlobalFloat("_TgProbe", 0); Debug.Log($"[Flash] {r.name}: {pbAll} lone bright dots over {pbLeast:0.0}");
                        { var pbKinds = new Dictionary<string, int>(); for (int py = 4; py < _h - 4; py++) for (int pxx = 4; pxx < _w - 4; pxx++) { int pq = py * _w + pxx; float pm = PbTop(px, pq); if (!(pm > pbLeast)) continue; bool pbLone = true; for (int pdy = -3; pdy <= 3 && pbLone; pdy += 3) for (int pdx = -3; pdx <= 3; pdx += 3) { if (pdx == 0 && pdy == 0) continue; if (PbTop(px, pq + pdy * _w + pdx) > pm * 0.4f) { pbLone = false; break; } } if (!pbLone) continue; var pbM = pbSeen[4]; string pbK = Mathf.Abs(pbM[pq * 4 + 2] - 100.25f) < 0.02f ? $"skin {(int)(pbM[pq * 4] * 32f)} gloss {(pbM[pq * 4 + 1] > 1.5f ? pbM[pq * 4 + 1] - 2f : pbM[pq * 4 + 1]):0.0}{(pbM[pq * 4 + 1] > 1.5f ? " under a pane" : "")}" : "not the town's"; if (pbSeen[1][pq * 4] < pm * 0.5f && PbTop(pbSeen[1], pq) < pm * 0.5f) pbK += ", gone without the pane"; else if (PbTop(pbSeen[2], pq) < pm * 0.5f) pbK += ", gone without the shine"; else if (PbTop(pbSeen[3], pq) < pm * 0.5f) pbK += ", gone without the room"; pbKinds.TryGetValue(pbK, out int pbC); pbKinds[pbK] = pbC + 1; }
                          Debug.Log($"[Flash] {r.name}: the lone dots are: " + string.Join("; ", pbKinds.OrderByDescending(q => q.Value).Select(q => $"{q.Value} {q.Key}"))); }
                        foreach (int pq in pbDots) { string PbV(float[] pa) => $"{pa[pq * 4]:0.00} {pa[pq * 4 + 1]:0.00} {pa[pq * 4 + 2]:0.00}"; Debug.Log($"[Flash]   dot at {pq % _w},{_h - 1 - pq / _w}: {PbV(px)} | pane off {PbV(pbSeen[1])} | shine off {PbV(pbSeen[2])} | room off {PbV(pbSeen[3])} | made of {PbV(pbSeen[4])} (skin {(Mathf.Abs(pbSeen[4][pq * 4 + 2] - 100.25f) < 0.02f ? ((int)(pbSeen[4][pq * 4] * 32f)).ToString() : "-")})"); }
                        double[] pbNow = new double[2], pbWas = new double[2]; int[] pbN = new int[2]; var pbLv = pbSeen[5];
                        for (int pq = 0; pq < _w * _h; pq++) { float pbB = pbLv[pq * 4 + 2]; int pbPart = Mathf.Abs(pbB - 100.75f) < 0.02f ? 0 : Mathf.Abs(pbB - 100.5f) < 0.02f ? 1 : -1; if (pbPart < 0) continue; pbNow[pbPart] += pbLv[pq * 4] * 8; pbWas[pbPart] += pbLv[pq * 4 + 1] * 8; pbN[pbPart]++; }
                        Debug.Log($"[Flash] {r.name}: rooms' pictures, the wall at the back: {pbN[0]} dots, read at level {(pbN[0] > 0 ? pbNow[0] / pbN[0] : 0):0.00}; sides, floors and ceilings: {pbN[1]} dots, read at level {(pbN[1] > 0 ? pbNow[1] / pbN[1] : 0):0.00}");
                    }
                    Destroy(tx); RenderTexture.ReleaseTemporary(flat); cam.targetTexture = _rt; if (data != null) data.renderPostProcessing = post; yield return null; Destroy(hr); }
                if (odd_ > 0) bad++; Debug.Log($"[Flash] {(odd_ > 0 ? "WRONG" : "ok")}: {r.name}, {hdr}");

                Time.captureDeltaTime = 0; cam.targetTexture = null; yield return null;
            }
            Debug.Log($"[Flash] done: {bad} wrong");
        }
    }
}

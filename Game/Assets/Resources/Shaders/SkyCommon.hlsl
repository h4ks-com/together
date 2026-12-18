// The painted sky as one function: the gradient, the sun or moon, the stars, the clouds and the far city. Sky.shader draws
// the sky with it; glass and water use it (the look's live sky: World/LookRig.cs) to mirror the very sky of the moment,
// clouds drifting and all, for the exact direction they reflect.
#ifndef TG_SKY_COMMON
#define TG_SKY_COMMON

struct TgSky
{
    half3 zenith, horizon, ground, sunColor, cloudColor, cloudShade, cityNear, cityFar, windowColor;
    float3 sunDir;
    half sunSize, cloudAmount, windowLit, stars;
    float aloft, island;
    float anime;        // the anime look: tall billowing clouds along the horizon, crisp clouds overhead, a deeper sky, a bigger sun glow
};

float tgsky_hash1(float n) { return frac(sin(n) * 43758.5453); }
float tgsky_hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float tgsky_noise2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(tgsky_hash2(i), tgsky_hash2(i + float2(1, 0)), f.x), lerp(tgsky_hash2(i + float2(0, 1)), tgsky_hash2(i + float2(1, 1)), f.x), f.y);
}

float tgsky_fbm(float2 p)
{
    float v = 0, a = 0.5;
    for (int i = 0; i < 5; i++) { v += a * tgsky_noise2(p); p = p * 2.03 + 17.1; a *= 0.5; }
    return v;
}

// the anime look's clouds along the horizon: towering heaps, some low and broad, a few tall, with gaps of open sky between.
// Each heap is a pile of round bulges, wide at its foot and smaller toward its crown, swaying a little side to side; the
// bulge standing furthest out toward the eye is the one seen, so every bulge has its own rounded outline. Each is lit on
// the side toward the sun with a hard line into blue-violet shade, glows round its rim when the sun is behind the heap,
// and the feet are lost in the haze. Returns the colour, and how much of this direction they cover.
#define TGSKY_HEAP_CELLS 26.0
#define TGSKY_HEAP_LOBES 8
half4 tgsky_heaps(float3 d, float3 sun, half3 lit, half3 shade, half3 low, half amount, float time)
{
    float el = d.y;
    if (el < -0.03 || el > 0.56) return 0;
    float2 hd = normalize(d.xz + float2(1e-5, 0));
    float x = (atan2(hd.x, hd.y) / 6.28318 + 0.5 + time * 0.000015) * TGSKY_HEAP_CELLS;     // round the compass, in heaps; drifting
    float k0 = floor(x);
    float cellAngle = 6.28318 / TGSKY_HEAP_CELLS, across = cellAngle * sqrt(saturate(1.0 - el * el));
    float best = -1.0, cover = 0.0; float3 nb = float3(0, 0, 1);
    [unroll] for (int c = -1; c <= 1; c++)
    {
        float k = k0 + c, kk = fmod(k + TGSKY_HEAP_CELLS, TGSKY_HEAP_CELLS);
        if (tgsky_hash1(kk * 1.71 + 0.3) < 0.3) continue;                                            // open sky here
        float r1 = tgsky_hash1(kk * 3.13 + 1.0), r2 = tgsky_hash1(kk * 5.37 + 2.0);
        float h = (0.045 + 0.24 * r1 * r2) * (0.6 + 0.8 * amount);                                    // how tall (as a rise of the eye)
        float w = 0.3 + 0.25 * tgsky_hash1(kk * 7.71 + 3.0);                                         // how broad its foot (in heaps)
        float cx = k + 0.5 + (tgsky_hash1(kk * 9.13 + 4.0) - 0.5) * 0.35;
        [unroll] for (int j = 0; j < TGSKY_HEAP_LOBES; j++)
        {
            float f = j / (TGSKY_HEAP_LOBES - 1.0);
            float rj = tgsky_hash1(kk * 13.7 + j * 1.37), sj = tgsky_hash1(kk * 17.3 + j * 2.11);
            float ly = h * (0.08 + 0.8 * f + (sj - 0.5) * 0.12);
            float lx = cx + (rj - 0.5) * w * 1.6 * (1.0 - 0.55 * f);
            float R = h * (0.42 - 0.22 * f) * (0.85 + 0.3 * sj) + 0.008;
            float dx = (x - lx) * across, dy = el - ly;
            float q = 1.0 - (dx * dx + dy * dy) / (R * R);
            if (q <= 0) continue;
            cover = max(cover, q);
            float z = sqrt(q) * R;                                                                    // how far this bulge stands out
            if (z > best) { best = z; nb = float3(dx / R, dy / R, sqrt(q)); }
        }
    }
    if (best < 0) return 0;
    // the bulge's facing in the world: across the sky, up, and back toward the eye
    float3 right = float3(hd.y, 0, -hd.x);
    float3 nW = normalize(right * nb.x + float3(0, 1, 0) * nb.y - d * nb.z);
    float3 sd = normalize(sun);
    half l = smoothstep(-0.03, 0.05, dot(nW, sd) + 0.12);                                             // lit or in shade: a hard line
    half3 col = lerp(shade, lit, l);
    half behind = saturate(dot(d, sd));                                                               // the sun behind the heap
    col += lit * 0.55 * pow(behind, 6.0) * pow(1.0 - nb.z, 2.0);                                       // its rim glows
    col = lerp(low, col, 0.4 + 0.6 * smoothstep(-0.02, 0.07, el));                                    // the feet lost in the haze
    return half4(col, smoothstep(0.0, 0.05, cover) * smoothstep(-0.03, 0.0, el));
}

// one layer of skyline; returns coverage in a and colour in rgb
half4 tgsky_cityLayer(TgSky s, float az, float el, float count, float maxH, float seed, half3 tint, half lit)
{
    float x = az * count;
    float cell = floor(x);
    float u = frac(x);
    float h = (0.25 + 0.75 * tgsky_hash1(cell * 1.31 + seed)) * maxH;
    h *= step(0.12, tgsky_hash1(cell * 7.7 + seed + 3.0)) * 0.6 + 0.4;          // a few lower gaps
    float w = 0.55 + 0.45 * tgsky_hash1(cell * 3.3 + seed + 9.0);                // building width inside its cell
    float crown = step(0.5, tgsky_hash1(cell * 5.1 + seed)) * step(abs(u - 0.5), w * 0.22) * 0.24;   // some towers step in at the top
    float inside = step(abs(u - 0.5), w * 0.5) * step(el, h * (1.0 + crown)) * step(-0.02, el);
    float haze = 0.4 + 0.6 * saturate(el / maxH);                                                   // feet dissolve into the horizon haze
    tint = lerp(s.horizon, tint, haze);
    lit *= step(0.3, tgsky_hash1(cell * 2.3 + seed));                                                // not every building has lit windows
    // windows
    float cols = floor(3.0 + 4.0 * tgsky_hash1(cell + seed));
    float2 g = float2((u - 0.5) / w + 0.5, el / maxH * 26.0);
    float2 wc = floor(float2(g.x * cols, g.y));
    float2 wf = frac(float2(g.x * cols, g.y));
    float pane = step(0.22, wf.x) * step(wf.x, 0.78) * step(0.25, wf.y) * step(wf.y, 0.75);
    float wh = tgsky_hash2(wc + cell * 13.0 + seed);
    float on = step(1.0 - lit, wh);
    half3 glow = lerp(half3(1.0, 0.78, 0.5), half3(0.72, 0.88, 1.0), step(0.86, tgsky_hash2(wc * 1.7 + cell))) * (0.55 + 0.6 * tgsky_hash2(wc * 3.1 + seed));
    float mast = step(0.72, tgsky_hash1(cell * 9.7 + seed)) * step(abs(u - 0.5 - (tgsky_hash1(cell + seed) - 0.5) * w * 0.5), 0.02) * step(el, h * (1.0 + crown) + maxH * 0.22) * step(-0.02, el);
    inside = max(inside, mast);
    half3 c = tint * (1.0 - 0.10 * pane) * (0.92 + 0.16 * tgsky_hash1(cell + seed * 2.0)) + s.windowColor * glow * (pane * on * inside * (1.0 - mast) * step(0.001, lit));
    return half4(c, inside);
}

// the sky in direction d (normalised). nearCity: the nearer rooftops below the horizon too (the view from the balcony).
half3 tgSkyColour(TgSky s, float3 d, bool nearCity, float time)
{
    float el = d.y;
    float az = atan2(d.x, d.z) / 6.28318 + 0.5;

    bool anime = s.anime > 0.5;
    half3 hor = anime ? lerp(s.horizon, half3(1, 1, 1), 0.12) : s.horizon;
    half3 col = lerp(hor, s.zenith, pow(saturate(el), anime ? 0.4 : 0.55));      // (anime: the deep blue comes sooner)
    col = lerp(col, s.ground, smoothstep(0.0, -0.25, el));

    // sun or moon
    float3 sd3 = normalize(s.sunDir);
    float sd = saturate(dot(d, sd3));
    col += s.sunColor * (smoothstep(1.0 - s.sunSize, 1.0 - s.sunSize * 0.5, sd) + pow(sd, 24.0) * 0.18 + pow(sd, 4.0) * 0.06);
    if (anime) col += s.sunColor * (pow(sd, 10.0) * 0.16 + pow(sd, 2.0) * 0.05);      // (a big soft glow round it)

    // stars
    float3 sp = floor(d * 190.0);
    float3 sf = frac(d * 190.0) - 0.5;
    float star = step(0.9975, tgsky_hash2(sp.xy + sp.z * 17.0)) * smoothstep(0.38, 0.08, length(sf)) * saturate(el * 3.0);
    col += star * s.stars * (0.35 + 0.5 * tgsky_hash1(sp.x + sp.y)) * half3(1.0, 0.96, 0.88);

    // clouds on a flat layer overhead
    if (el > 0.02)
    {
        float2 uv = d.xz / (el + 0.22) * 1.3;
        float n = tgsky_fbm(uv + float2(time * 0.004, 0));
        float shadeN = tgsky_fbm(uv + float2(0.11, 0.17));
        if (anime)
        {
            // crisp-edged clouds overhead, white where lit and blue-violet in shade, with a hard line between; toward the
            // horizon the layer is seen so slantwise that crisp edges would turn into thin streaks, so there they soften
            // and fade, and the heaps take over
            float c0 = 0.8 - s.cloudAmount * 0.55;
            float slant = 1.0 - smoothstep(0.1, 0.4, el);
            float cover = smoothstep(c0, c0 + 0.02 + 0.13 * slant, n);
            half3 shadeC = lerp(s.cloudShade, s.zenith, 0.3) * 0.95;
            float tone = 0.03 + 0.15 * slant;
            half3 cc = lerp(shadeC, s.cloudColor * 1.04, smoothstep(0.5 - tone, 0.5 + tone, shadeN + sd * 0.25 + (n - c0) * 0.8));
            col = lerp(col, cc, cover * smoothstep(0.06, 0.24, el) * (1.0 - 0.75 * s.aloft));
        }
        else
        {
            float cover = smoothstep(0.78 - s.cloudAmount * 0.55, 0.92 - s.cloudAmount * 0.55, n);
            half3 cc = lerp(s.cloudShade, s.cloudColor, smoothstep(0.35, 0.7, shadeN + sd * 0.25));
            col = lerp(col, cc, cover * smoothstep(0.02, 0.22, el) * 0.92 * (1.0 - 0.75 * s.aloft));
        }
    }
    if (anime)
    {
        half4 h = tgsky_heaps(d, sd3, s.cloudColor * 1.05 + s.sunColor * 0.04, lerp(s.cloudShade, s.zenith, 0.35) * 0.9, hor, s.cloudAmount, time);
        col = lerp(col, h.rgb, h.a);
    }

    // skyline, far to near
    if (s.island > 0.5) return col;
    half4 c1 = tgsky_cityLayer(s, az, el, 260.0, 0.05, 1.0, lerp(s.cityFar, s.horizon, 0.45), s.windowLit * 0.55);
    col = lerp(col, c1.rgb, c1.a);
    half4 c2 = tgsky_cityLayer(s, az + 0.013, el, 170.0, 0.075, 40.0, s.cityFar, s.windowLit * 0.8);
    col = lerp(col, c2.rgb, c2.a);
    half4 c3 = tgsky_cityLayer(s, az + 0.031, el + 0.012, 100.0, 0.105, 90.0, s.cityNear, s.windowLit);
    col = lerp(col, c3.rgb, c3.a);
    if (!nearCity) return col;

    // the city carries on below the horizon: nearer, larger rooftops as you look down from the balcony
    half3 nearTint = s.cityNear;
    half4 c4 = tgsky_cityLayer(s, az + 0.07, el + 0.10, 62.0, 0.15, 130.0, lerp(nearTint, s.ground, 0.25), s.windowLit);
    col = lerp(col, c4.rgb, c4.a);
    half4 c5 = tgsky_cityLayer(s, az + 0.19, el + 0.23, 38.0, 0.22, 170.0, nearTint * 0.93, s.windowLit);
    col = lerp(col, c5.rgb, c5.a);
    half4 c6 = tgsky_cityLayer(s, az + 0.43, el + 0.42, 22.0, 0.32, 210.0, nearTint * 0.85, s.windowLit * 0.9);
    col = lerp(col, c6.rgb, c6.a);
    half4 c7 = tgsky_cityLayer(s, az + 0.61, el + 0.72, 12.0, 0.5, 250.0, nearTint * 0.76, s.windowLit * 0.8);
    col = lerp(col, c7.rgb, c7.a);
    return col;
}

// ---- the sky of the moment as globals (World/LookRig.cs copies them from the sky each frame while a look mirrors it)
half4 _TgSkyZenith, _TgSkyHorizon, _TgSkyGround, _TgSkySunColor, _TgSkyCloudColor, _TgSkyCloudShade, _TgSkyCityNear, _TgSkyCityFar, _TgSkyWindowColor;
float4 _TgSkySunDir, _TgSkyMore;     // more: sun size, cloud amount, lit window share, stars
float _TgAloft, _TgIsland;
float _TgSkyAnime;                   // the anime look's sky (World/Looks.cs; 0 in Painted, where the sky is as it always was)

TgSky tgSkyNow()
{
    TgSky s;
    s.zenith = _TgSkyZenith.rgb; s.horizon = _TgSkyHorizon.rgb; s.ground = _TgSkyGround.rgb; s.sunColor = _TgSkySunColor.rgb;
    s.cloudColor = _TgSkyCloudColor.rgb; s.cloudShade = _TgSkyCloudShade.rgb; s.cityNear = _TgSkyCityNear.rgb; s.cityFar = _TgSkyCityFar.rgb; s.windowColor = _TgSkyWindowColor.rgb;
    s.sunDir = _TgSkySunDir.xyz; s.sunSize = _TgSkyMore.x; s.cloudAmount = _TgSkyMore.y; s.windowLit = _TgSkyMore.z; s.stars = _TgSkyMore.w;
    s.aloft = _TgAloft; s.island = _TgIsland; s.anime = _TgSkyAnime;
    return s;
}

// what a mirror-like surface shows in direction r: the sky of the moment, blurred toward its plain gradient as it roughens
half3 tgSkyMirrored(half3 r, half rough)
{
    TgSky s = tgSkyNow();
    float3 d = normalize(float3(r.x, max(r.y, -0.2), r.z));
    half3 sharp = tgSkyColour(s, d, false, _Time.y);
    half3 plain = lerp(s.horizon, s.zenith, pow(saturate(d.y), 0.55));
    return lerp(sharp, plain, saturate(rough * 2.0));
}
#endif

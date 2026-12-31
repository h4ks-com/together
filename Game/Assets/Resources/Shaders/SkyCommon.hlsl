// The painted sky as one function: the gradient, the sun or moon, the stars, the clouds and the far city. Sky.shader draws
// the sky with it; glass and water use it (the look's live sky: World/LookRig.cs) to mirror the very sky of the moment,
// clouds drifting and all, for the exact direction they reflect.
#ifndef TG_SKY_COMMON
#define TG_SKY_COMMON
#include "Assets/Resources/Shaders/Safe.hlsl"
#include "Assets/Resources/Shaders/SkyWonder.hlsl"

half _TgSunCalm;        // 0 to 1, slowly: going fast near the ground (World/SunRays.cs)

struct TgSky
{
    half3 zenith, horizon, ground, sunColor, cloudColor, cloudShade, cityNear, cityFar, windowColor;
    float3 sunDir;
    half sunSize, cloudAmount, windowLit, stars;
    float aloft, island;
    float anime;        // the anime look: crisp clouds overhead, a deeper sky, a bigger sun glow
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

// ==== THE RICH SKY (_TgSkyRich: 0 the sky as it was, 1 this one, between: a mix of the two)
// Painted after the backgrounds of animated films: a deep zenith that goes through three more colors to a bright horizon, big clouds with
// a lit and a shaded side, brushed streaks very high up, and by night a sky full of stars with a moon that has a face. All its colors come
// from the moment's own (zenith, horizon, sun, cloud), by sums that only bend, never jump, so every minute of the day has its own sky.
// Nothing in it twinkles: a star never gets smaller than a pixel and a half, it gets fainter instead.
#ifndef TG_SKY_FORWARD
#define TG_SKY_FORWARD (-UNITY_MATRIX_V[2].xyz)
#endif
float _TgSkyRich;
float4 _TgTownDome;     // the big town's light in the night air (World/FarAir.cs): xz its middle, y how wide (meters), w how strong (nought by day)

float tgrich_lum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
// from a color as it is written to light
float3 tgrich_light(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float3 tgrich_sat(float3 c, float k) { return max(0.0, lerp(tgrich_lum(c).xxx, c, k)); }

// four corners of a cell at once, without a sine (cells repeat every 71, further apart than one sees)
float4 tgrich_hash(float2 c)
{
    float4 P = c.xyxy + float4(0, 0, 1, 1);
    P -= floor((P + 0.5) / 71.0) * 71.0;
    P += float4(26, 161, 26, 161);
    P *= P;
    return frac(P.xzxz * P.yyww * (1.0 / 951.135664));
}
float tgrich_noise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float4 h = tgrich_hash(i);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}
// the same with its slope: x how much, yz which way it rises
float3 tgrich_slope(float2 p)
{
    float2 i = floor(p), f = p - i;
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
    float4 h = tgrich_hash(i);
    float k1 = h.y - h.x, k2 = h.z - h.x, k3 = h.x - h.y - h.z + h.w;
    return float3(h.x + k1 * u.x + k2 * u.y + k3 * u.x * u.y, du * (float2(k1, k2) + k3 * u.yx));
}
// rounded heaps close together, like a cauliflower: x how high (1 the top of one, 0 far from any), yz where one is on them, from the middle
float3 tgrich_heaps(float2 p)
{
    float2 i = floor(p), f = p - i, at = 0; float all = 1e-5;
    [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 c = i + float2(x, y); c -= floor((c + 0.5) / 71.0) * 71.0; c += float2(26, 161); c *= c;
        float2 o = f - (float2(x, y) + 0.15 + 0.7 * frac(c.x * c.y * float2(1.0 / 951.135664, 1.0 / 642.949883)));
        float w = exp(-9.0 * dot(o, o)); all += w; at += o * w;       // (the nearest counts most, and one goes over softly into the next)
    }
    return float3(saturate(1.0 + log(all) / 9.0), at / all);
}

// ---- the air of it: no clouds, no sun's disc, no stars. el: how high (0 the horizon, 1 overhead).
struct TgTone { float warm, night, blue, low, power, moon, eve, dim; };     // the evening's share; the night's, and how much of that is a blue one (not the eerie green); how low the sun is; how much light the sun or moon gives; it is the moon
TgTone tgrich_tone(TgSky s)
{
    TgTone t;
    float3 H = s.horizon, S = s.sunColor;
    float big = max(S.r, max(S.g, S.b));
    t.warm = smoothstep(0.0, 0.6, (H.r - H.b) / max(H.r, 0.02));
    t.night = 1.0 - smoothstep(0.04, 0.2, tgrich_lum(H));
    t.blue = t.night * smoothstep(0.15, 0.55, (s.zenith.b - s.zenith.g) / max(s.zenith.b, 1e-3));
    t.low = 1.0 - smoothstep(0.1, 0.45, s.sunDir.y / max(length(s.sunDir), 1e-3));
    t.power = smoothstep(0.0, 2.0, big);
    t.moon = smoothstep(-0.05, 0.05, (S.b - S.r) / max(big, 1e-3)) * smoothstep(0.0, 1.2, big);
    t.eve = t.warm * t.low * t.power * (1.0 - t.moon);      // a low sun is shining (nought as sun and moon change places)
    t.dim = 0.057 * pow(max(tgrich_lum(s.zenith), 1e-4) / 0.057, 0.35);             // how light an evening's blue is: 0.057 as dusk was made
    return t;
}

// an orange goes to gold, and what is nearly yellow already goes back to it
float3 tgrich_gold(float3 c) { return c * float3(1.0, lerp(1.45, 0.80, smoothstep(0.27, 0.80, c.g / max(c.r, 1e-3))), 1.0); }
float3 tgrich_air(TgSky s, TgTone t, float3 d, float el)
{
    float3 Z = s.zenith, H = s.horizon, S = s.sunColor;
    float3 sd = normalize(s.sunDir);
    float up = saturate(el), side = saturate(1.0 - up);
    // toward the sun (1) or away from it (0), going round the horizon
    float round = dot(d.xz, sd.xz) / max(length(d.xz) * length(sd.xz), 1e-3) * 0.5 + 0.5;
    float toward = lerp(0.5, smoothstep(0.0, 1.0, round), saturate(length(d.xz) * 3.0) * t.power * (1.0 - t.moon));      // (the sun's side only while there is sun: as it hands over to the moon neither has one, so nothing turns round at once)

    float day = (1.0 - t.warm) * (1.0 - t.night);
    float lh = tgrich_lum(H);
    // overhead, high, middle, low, at the edge
    float3 c0 = tgrich_sat(Z, 1.2) * lerp(0.8, 0.5, day);
    c0 = lerp(c0, tgrich_lum(Z) * float3(0.5, 4.2, 13.0), t.blue);      // (seen through the look's own grade a black is purple: a blue night has to be blue here already)
    float3 c1 = lerp(tgrich_sat(Z, 1.1), H, 0.06); c1 = lerp(c1, tgrich_lum(Z) * float3(1.0, 6.2, 17.0), t.blue);
    float3 c2 = lerp(Z, H, 0.36), c3 = lerp(Z, H, 0.72), c4 = H;
    // by day: clear blue, turquoise, warm milk
    c2 = lerp(c2, c2 * float3(0.62, 1.05, 1.02), day);
    c3 = lerp(c3, c3 * float3(0.80, 1.04, 0.98), day);
    c4 = lerp(c4, float3(0.975, 0.99, 0.98) * lh * 1.15, day * 0.8);
    // in the evening and the morning: deep blue overhead, clear turquoise under it, rose only in between, apricot and gold low by the sun; on the
    // other side a softer blue, the rose band, and the slate blue of the earth's own shadow under it
    float3 rose = tgrich_sat(float3(max(H.r, Z.r) * 0.92, lerp(Z.g, H.g, 0.75) * 1.35, lerp(Z.b, H.b, 0.35) * 1.35), 0.80);
    float3 gold = tgrich_gold(H) * float3(1.02, 1.0, 1.05), apricot = lerp(rose, gold, 0.62);
    c0 = lerp(c0, t.dim * float3(0.45, 1.75, 5.4), t.warm);
    c1 = lerp(c1, t.dim * float3(0.9, 4.5, 8.6), t.warm);
    c2 = lerp(c2, t.dim * lerp(float3(3.4, 5.6, 9.6), float3(4.6, 9.4, 9.8), toward) * lerp(float3(0.42, 0.42, 0.62), 1.0, smoothstep(0.15, 0.42, lh)), t.warm);      // (deeper once the sun is gone)
    c3 = lerp(c3, lerp(rose * 0.85, apricot, smoothstep(0.2, 0.9, toward)), t.warm);
    c4 = lerp(c4, lerp(lerp(t.dim * float3(4.4, 5.2, 8.8), rose * 0.9, smoothstep(0.15, 0.6, toward)), gold, smoothstep(0.35, 0.95, toward)), t.warm);
    // by night: indigo overhead, teal low down
    c2 = lerp(c2, tgrich_lum(H) * float3(0.25, 1.35, 4.6), t.blue);
    c3 = lerp(c3, tgrich_lum(H) * float3(0.45, 2.2, 6.2), t.blue);
    c4 = lerp(c4, tgrich_lum(H) * float3(0.9, 3.4, 7.2), t.blue);

    float3 c = lerp(c4, c3, smoothstep(0.0, 0.17, up));
    c = lerp(c, c2, smoothstep(0.07, lerp(0.38, 0.30, t.warm), up));
    c = lerp(c, c1, smoothstep(0.25, lerp(0.62, 0.55, t.warm), up));
    c = lerp(c, c0, smoothstep(0.48, 1.0, up));

    // the sun's light in the air: close round a high sun, wide and warm round a low one, and lying along the horizon with it
    float m = saturate(dot(d, sd)), m2 = m * m, m4 = m2 * m2, m8 = m4 * m4;
    float close = m8 * m8 * m8 * m8 * 0.22 + m8 * m8 * 0.10 + m4 * 0.035;
    float wide = m8 * m8 * m8 * 0.30 + m8 * 0.17 + m4 * 0.05 + m2 * 0.02 + pow(toward, 6.0) * side * side * side * side * 0.12;
    float3 glow = lerp(S, tgrich_sat(S, 0.62), t.low);
    float k = lerp(close, wide, t.low * (1.0 - t.moon));
    c += glow * k * (1.0 - 0.25 * _TgSunCalm);
    // by night the light of the big town stands low in the air over it: a wide warm dome, seen from far off where the town is, all round when one is in it
    UNITY_BRANCH if (_TgTownDome.w > 0.0005)
    {
        float2 to = _TgTownDome.xz - _WorldSpaceCameraPos.xz; float2 way = d.xz / max(length(d.xz), 1e-3); float along = max(dot(to, way), 0.0); float2 off = to - way * along;
        float r2 = _TgTownDome.y * _TgTownDome.y, dome = r2 / (r2 + dot(off, off)) * (0.35 + 0.65 * smoothstep(0.0, _TgTownDome.y, along + _TgTownDome.y * 0.4));
        float k = _TgTownDome.w * dome * (0.75 * exp(-up * 11.0) + 0.25 * exp(-up * 4.0)) / (1.0 + dot(to, to) / (r2 * 14.0));
        c = c * (1.0 - min(k * 8.0, 0.75) * t.night) + float3(1.25, 0.64, 0.32) * k;      // (it takes the place of the night's blue: laid over it, it would only be gray)
    }
    return c;
}
half3 tgrich_ground(TgSky s, half3 c, float el) { return lerp(c, s.ground, smoothstep(0.0, -0.25, el)); }

// ---- the big clouds, painted: heaps upon heaps, crisp and round above, soft and flat below
float tgrich_mass(float2 p, float time)     // the large shapes: over what is needed there is cloud
{
    return tgrich_noise(p * 1.45 + 3.7) * 0.62 + tgrich_noise(p * 3.3 + float2(11.3 - time * 0.0012, 5.1)) * 0.30 + 0.04;
}
// the three paints of a cloud: its lit side, its shaded side, and the deepest of that. m2: how near the sun it is seen, squared. (Clouds.shader
// takes the clouds one can fly through from the same pots)
void tgrich_paints(TgSky s, TgTone t, float3 air, float m2, out float3 light, out float3 shade, out float3 deepest)
{
    float3 C = s.cloudColor, Z = s.zenith;
    light = C * 1.02 * lerp(1.0, float3(1.25, 2.3, 1.5), t.blue);
    // (an evening's clouds: gold and peach where the low sun reaches them, from the side and from below, on slate blue)
    light = lerp(light, lerp(tgrich_sat(C, 0.75) * float3(1.0, 0.98, 1.12), tgrich_gold(C) * 1.08, saturate(0.25 + m2) * t.power * (1.0 - t.moon)), t.warm);
    shade = lerp(s.cloudShade, Z, 0.22) * 0.97 * lerp(1.0, float3(1.5, 4.0, 2.3), t.blue);
    shade = lerp(shade, t.dim * float3(2.7, 3.5, 6.2), t.warm);
    deepest = lerp(lerp(shade, Z, 0.30) * 0.85, lerp(shade, air, 0.30), t.night);
}
// ---- the clouds of a fair day: each one a cloud by itself, that stands upright wherever in the sky it is: a flat foot, a body, a head heaped on it. All
// of it is measured in the cloud's own upright picture, so that a high one is as crisp and as round as one near the horizon, and never a slab or slices.
// Two of them where one stands before another (front, back). x: how far inside it one is (over nought: in it), in the measure of the layer p; y: a number of
// its own; z: how large it is; at: right and up from its middle (xy), and which way its nearest swell looks (zw).
void tgrich_stand(float2 p, float2 drift, float share, out float3 front, out float4 frontAt, out float3 back, out float4 backAt)
{
    const float G = 1.0; float2 i = floor(p / G); float near = 1e3; front = back = float3(-1.0, 0.0, 1.0); frontAt = backAt = 0;
    [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 c = i + float2(x, y); float4 r = tgrich_hash(c * 2.0 + 5.0);
        float2 mid = (c + 0.5 + (r.xy - 0.5) * 0.44) * G, o = mid - drift; float far = length(o);      // (from the point overhead: none stands right there, where up has no side)
        float size = smoothstep(0.26, 0.60, far) * smoothstep(-0.10, 0.10, share + 0.22 * smoothstep(1.1, 1.5, far) - r.z) * lerp(0.62, 1.12, r.w) * lerp(1.02, 1.5, smoothstep(0.9, 1.5, far));
        float2 up = -o / max(far, 1e-3), q = p - mid; q = float2(dot(q, float2(-up.y, up.x)), dot(q, up) / (0.80 + 0.43 * far)) / max(size, 1e-3);
        UNITY_BRANCH if (size > 0.04 && dot(q, q) < 0.42)
        {
            float s = r.x > 0.5 ? 1.0 : -1.0, h = frac(r.y * 7.3), k = frac(r.w * 5.7), z = frac(r.z * 9.1);
            // its swells: the body, a shoulder on either side, the head, one out at the end; xy where, z how large
            float3 b[5] = { float3(0.0, 0.035, 0.175), float3(-0.19 * s, -0.02 + 0.05 * h, 0.125), float3(0.20 * s, -0.045, 0.105), float3((0.10 * k - 0.03) * s, 0.17 + 0.07 * z, 0.115 + 0.03 * h), float3(-0.325 * s, -0.075, 0.062 + 0.03 * k) };
            float all = 1e-6; float2 w = 0;
            [unroll] for (int j = 0; j < 5; j++) { float2 e = q - b[j].xy; float l = length(e), m = exp(26.0 * (b[j].z - l)); all += m; w += e * (m / b[j].z); }
            w /= all; float f = log(all) / 26.0, foot = q.y + 0.115 + 0.02 * sin(q.x * 17.0 + r.w * 40.0);
            f = min(f, foot) - 0.25 * max(0.02 - abs(f - foot), 0.0); f *= size;
            // (of two that meet, the one higher up is the nearer: its shaded foot stands before the other's lit head)
            if (f > -0.07)
            {
                float3 me = float3(f, r.w * 61.0 + r.z * 13.0, size); float4 meAt = float4(q, w);
                if (far < near) { if (front.x > back.x) { back = front; backAt = frontAt; } front = me; frontAt = meAt; near = far; } else if (f > back.x) { back = me; backAt = meAt; }
            }
        }
    }
}
// from the deepest shade to the full light, in the steps of a brush
float3 tgrich_ramp(TgTone t, float3 light, float3 shade, float3 deepest, float lit)
{
    float3 c = lerp(deepest, shade, smoothstep(0.10, 0.42, lit));
    c = lerp(c, lerp(shade, light, 0.55), smoothstep(0.40, 0.49, lit));
    c = lerp(c, light * lerp(float3(0.90, 0.92, 0.97), 1.0, t.warm * 0.6), smoothstep(0.50, 0.60, lit));
    return lerp(c, light * 1.03, smoothstep(0.66, 0.82, lit));
}
half4 tgrich_one(TgSky s, TgTone t, float3 d, float3 air, float3 it, float4 at, const bool fine)
{
    float el = d.y, n = it.x, which = it.y; float2 q = at.xy, way = at.zw;
    UNITY_BRANCH if (n < -0.07) return half4(0, 0, 0, 0);
    // heaps upon it, three sizes, in its own picture
    float2 w = q + which + (float2(tgrich_noise(q * 5.0 + which), tgrich_noise(q * 5.0 + which + 20.0)) - 0.5) * 0.09;
    float3 h1 = tgrich_heaps(w * 6.2), h2 = tgrich_heaps(w * 13.0 + 13.0), h3 = fine ? tgrich_heaps(w * 27.0 + 29.0) : float3(0.75, 0, 0);
    float top = smoothstep(-0.45, 0.55, way.y * 0.45 + q.y * 3.2), rise = smoothstep(-0.115, -0.02, q.y);
    float puffs = (h1.x - 0.80) * 0.17 + (h2.x - 0.80) * 0.10 + (h3.x - 0.80) * 0.055; puffs *= lerp(1.0, it.z, 0.8);
    n += (min(puffs, 0.0) + max(puffs, 0.0) * smoothstep(-0.06, -0.01, n)) * lerp(0.25, 1.0, rise);
    float a = smoothstep(0.0, lerp(0.030, 0.009, rise), n);
    UNITY_BRANCH if (a <= 0.002) return half4(0, 0, 0, 0);

    // the light: which way each heap looks, and which way the sun is, on the picture of it
    float3 right = normalize(float3(d.z, 0.0, -d.x) + float3(1e-5, 0, 0)), upward = cross(d, right); upward *= upward.y < 0.0 ? -1.0 : 1.0;
    float3 sd = normalize(s.sunDir), L = normalize(float3(sd.x, max(sd.y, 0.05), sd.z)), lv = float3(dot(L, right), dot(L, upward), -dot(L, d));
    float inner = smoothstep(0.0, 0.10, n);
    float3 nn = normalize(float3((h1.yz * 0.95 + (h2.yz * 0.70 + h3.yz * 0.40) * lerp(1.0, 0.45, inner)) * 1.30 + way * 0.85, 0.9));
    float lamb = dot(nn, normalize(lv * float3(1.0, 1.0, 0.45) + float3(0.0, lerp(0.42, -0.30, t.eve), 0.0))) * 0.5 + 0.5;
    float from = saturate(length(lv.xy) * 1.3), shut = smoothstep(-0.06, 0.30, -dot(q, lv.xy / max(length(lv.xy), 1e-3))) * from;      // (the side turned away)
    float heaps = (h1.x + h2.x - 1.6) * 0.34;
    float lit = lamb * 0.95 + (top - 0.5) * lerp(0.40, -0.10, t.eve) - shut * 0.26 + heaps - 0.02;
    float plain = (dot(nn, float3(0.0, 0.85, 0.527)) * 0.5 + 0.5) * 0.95 + (top - 0.5) * 0.40 + heaps - 0.10; lit = lerp(plain, lit, lerp(0.7, 1.0, t.eve));

    float m = saturate(dot(d, sd)), m2 = m * m, m4 = m2 * m2;
    float3 light, shade, deepest; tgrich_paints(s, t, air, m2, light, shade, deepest);
    // (between sun and moon it is lit from above only. The one picture goes over into the other: the edge of the light never runs across a cloud)
    float3 c = lerp(tgrich_ramp(t, light, shade, deepest, plain), tgrich_ramp(t, light, shade, deepest, lit), t.power);
    // a bright rim along the side toward the sun or the moon, and thin places near it let it through
    float rim = (1.0 - smoothstep(0.004, 0.030, n)) * smoothstep(0.05, 0.85, dot(way, lv.xy) + 0.35 * lv.z) * rise;
    c = lerp(c, light * lerp(1.12, float3(1.9, 1.9, 1.7), t.blue), rim * 0.75 * t.power);
    float thin = 1.0 - smoothstep(0.0, 0.035, n);
    c += s.sunColor * (thin * (0.3 + 0.7 * top) * (0.04 * m + 0.20 * m4 + 0.45 * m4 * m4 * m4) * (1.0 - _TgSunCalm * 0.5));
    c += tgrich_sat(s.sunColor, 0.8) * ((1.0 - top) * t.low * (1.0 - t.moon) * (0.05 + 0.12 * m2) * (1.0 - t.night));      // (a low sun reaches under them)
    c = lerp(air, c, smoothstep(0.02, 0.40, el) * 0.85 + 0.15);
    return half4(c, a);
}
half4 tgrich_fair(TgSky s, TgTone t, float3 d, float time, float3 air, const bool fine)
{
    float fade = smoothstep(0.09, 0.25, d.y) * (1.0 - 0.75 * s.aloft); UNITY_BRANCH if (fade <= 0.001) return half4(0, 0, 0, 0);
    float2 drift = float2(time * 0.0014, time * 0.0005); float3 f, b; float4 fa, ba; tgrich_stand(d.xz * (1.2 / (d.y + 0.55)) + drift, drift, 0.45 * smoothstep(0.0, 0.3, s.cloudAmount) + 0.28 * s.cloudAmount, f, fa, b, ba);      // (nearly as many by night as by day: none swells up out of nothing as the hour turns)
    half4 one = tgrich_one(s, t, d, air, f, fa, fine);
    UNITY_BRANCH if (b.x > -0.07 && one.a < 0.998) { half4 two = tgrich_one(s, t, d, air, b, ba, fine); float all = one.a + two.a * (1.0 - one.a); one = half4((one.rgb * one.a + two.rgb * two.a * (1.0 - one.a)) / max(all, 1e-3), all); }
    one.a *= fade; return one;
}
// a sky that clouds over: one wide heaped cover
half4 tgrich_cover(TgSky s, TgTone t, float3 d, float time, float3 air, const bool fine)
{
    const float K = 0.55;      // (the nearer 1, the less the heaps are drawn out toward or across the zenith; low down they still lie flat)
    float el = d.y, fade = smoothstep(0.09, 0.25, el) * (1.0 - 0.75 * s.aloft);
    UNITY_BRANCH if (fade <= 0.001) return half4(0, 0, 0, 0);
    // where on the layer, and which way on it is to the right and up as one looks at it
    float2 p = d.xz * (1.2 / (el + K)) + float2(time * 0.0014, time * 0.0005);
    float3 right = normalize(float3(d.z, 0.0, -d.x) + float3(1e-5, 0, 0)), upward = cross(d, right);
    float2 pr = right.xz, pu = normalize(upward.xz / (el + K) - d.xz * upward.y / ((el + K) * (el + K)));

    float need = 0.79 - s.cloudAmount * 0.50;
    float mass = tgrich_mass(p, time);
    UNITY_BRANCH if (mass < need - 0.16) return half4(0, 0, 0, 0);
    float2 w = p + (float2(tgrich_noise(p * 2.1 + 40.0), tgrich_noise(p * 2.1 + 60.0)) - 0.5) * 0.12;
    // above or below: is there more of it lower down (then this is its upper side), or higher up
    float below = tgrich_mass(p - pu * 0.15, time), above = tgrich_mass(p + pu * 0.15, time);
    float top = smoothstep(-0.12, 0.10, below - above);

    float3 h1 = tgrich_heaps(w * 3.4), h2 = tgrich_heaps(w * 7.7 + 13.0), h3 = fine ? tgrich_heaps(w * 17.0 + 29.0) : float3(0.75, 0, 0);
    float puffs = (h1.x - 0.80) * 0.30 + (h2.x - 0.80) * 0.16 + (h3.x - 0.80) * 0.075;
    // (heaps grow along a cloud, where there is more of it above or below, never by themselves beside it as lone little ovals)
    float along = smoothstep(-0.03, 0.05, max(below, above) - need);
    float n = mass - need + (min(puffs, 0.0) + max(puffs, 0.0) * along) * lerp(0.35, 1.0, top) - 0.09 * (1.0 - along);
    float soft = lerp(0.10, 0.012, top);
    float a = smoothstep(0.0, soft, n);
    UNITY_BRANCH if (a <= 0.002) return half4(0, 0, 0, 0);

    // the light: which way each heap looks, and which way the sun is
    float3 sd = normalize(s.sunDir), L = normalize(float3(sd.x, max(sd.y, 0.05), sd.z));
    float3 lv = float3(dot(L, right), dot(L, upward), -dot(L, d));
    float inner = smoothstep(0.0, 0.22, n);     // (calm inside, all its heaps along the edge)
    float2 o = h1.yz * 0.9 + (h2.yz * 0.75 + h3.yz * 0.45) * lerp(1.0, 0.35, inner);
    float2 big = float2(tgrich_mass(p + pr * 0.12, time) - tgrich_mass(p - pr * 0.12, time), above - below);
    float2 face = float2(dot(o, pr), dot(o, pu)) * 1.35 - big * 2.4;
    float3 nn = normalize(float3(face, 0.9));
    // (painted light: from the sun's side and always a little from above, or a cloud with the sun behind one's back would be one flat white)
    float lamb = dot(nn, normalize(lv * float3(1.0, 1.0, 0.45) + float3(0.0, lerp(0.42, -0.38, t.eve), 0.0))) * 0.5 + 0.5;
    float shut = saturate((tgrich_mass(p + normalize(pr * lv.x + pu * lv.y + 1e-4) * 0.24, time) - need) * 4.0) * saturate(length(lv.xy) * 1.3);
    float lit = lamb * 0.95 + (top - 0.5) * lerp(0.34, -0.16, t.eve) - shut * 0.20 * saturate(1.0 - lv.z) + (h1.x + h2.x - 1.6) * 0.30 - 0.05;
    lit = lerp((dot(nn, float3(0.0, 0.85, 0.527)) * 0.5 + 0.5) * 0.95 + (top - 0.5) * 0.34 + (h1.x + h2.x - 1.6) * 0.30 - 0.10, lit, t.power * lerp(0.7, 1.0, t.eve));      // (part of it always from above; between sun and moon all of it)

    float m = saturate(dot(d, sd)), m2 = m * m, m4 = m2 * m2;
    float3 light, shade, deepest; tgrich_paints(s, t, air, m2, light, shade, deepest);
    float3 c = lerp(deepest, shade, smoothstep(0.10, 0.42, lit));
    c = lerp(c, lerp(shade, light, 0.55), smoothstep(0.40, 0.50, lit));
    c = lerp(c, light * lerp(float3(0.90, 0.92, 0.97), 1.0, t.warm * 0.6), smoothstep(0.50, 0.62, lit));
    c = lerp(c, light * 1.03, smoothstep(0.66, 0.84, lit));
    // toward the light: thin places let it through, a bright rim
    float thin = 1.0 - smoothstep(0.0, 0.07, n);
    c += s.sunColor * (thin * (0.3 + 0.7 * top) * (0.04 * m + 0.20 * m4 + 0.45 * m4 * m4 * m4) * (1.0 - _TgSunCalm * 0.5));
    // a low sun reaches under them
    c += tgrich_sat(s.sunColor, 0.8) * ((1.0 - top) * t.low * (1.0 - t.moon) * (0.05 + 0.12 * m2) * (1.0 - t.night));
    // the far ones go into the air
    c = lerp(air, c, smoothstep(0.02, 0.40, el) * 0.85 + 0.15);
    return half4(c, a * fade);
}

// rgb: its color, a: how much of the sky it hides. fine: with the smallest heaps (the sky itself, not mirrors)
half4 tgrich_clouds(TgSky s, TgTone t, float3 d, float time, float3 air, const bool fine)
{
    float k = smoothstep(0.64, 0.86, s.cloudAmount); half4 a = 0, b = 0;
    UNITY_BRANCH if (k < 0.999) a = tgrich_fair(s, t, d, time, air, fine);
    UNITY_BRANCH if (k > 0.001) b = tgrich_cover(s, t, d, time, air, fine);
    float all = lerp(a.a, b.a, k); return half4(lerp(a.rgb * a.a, b.rgb * b.a, k) / max(all, 1e-3), all);
}

// ---- very high, thin: feathers of ice lying across the sky
// x along a feather, y across it
float tgrich_feather(float2 q)
{
    q.y += (tgrich_noise(q * float2(0.55, 0.7) + 21.0) - 0.5) * 1.1;
    float band = smoothstep(0.46, 0.82, tgrich_noise(q * float2(0.50, 1.35) + 9.0));
    UNITY_BRANCH if (band <= 0.001) return 0.0;
    q.y += q.x * 0.16;        // (its barbs lie a little aslant)
    float f = tgrich_noise(q * float2(0.9, 4.6)) * 0.52 + tgrich_noise(q * float2(1.9, 10.0) + 5.0) * 0.30 + tgrich_noise(q * float2(3.6, 21.0) + 13.0) * 0.18;
    float thread = tgrich_noise(q * float2(1.3, 17.0) + 3.0) * 0.55 + tgrich_noise(q * float2(2.4, 39.0) + 27.0) * 0.45;      // (fine threads, combed out, not a blur)
    return smoothstep(0.34, 0.60, f * (0.65 + 0.5 * band)) * band * lerp(0.28, 1.25, smoothstep(0.36, 0.66, thread));
}
half4 tgrich_streaks(TgSky s, TgTone t, float3 d, float time)
{
    float el = d.y;
    // measured round the sky and up it, so that they lie across it whichever way one looks and never run up toward the zenith as rays. (Two halves, each
    // counted from its own middle: where the count would begin again only the other one is seen.)
    float up = 1.9 * length(d.xz) / (el + 0.42) + time * 0.0002, k = smoothstep(-0.35, 0.35, d.z / max(length(d.xz), 1e-3)), a = 0.0;
    UNITY_BRANCH if (k > 0.001) a += k * tgrich_feather(float2(atan2(d.x, d.z) * 1.9 + time * 0.0006, up));
    UNITY_BRANCH if (k < 0.999) a += (1.0 - k) * tgrich_feather(float2(atan2(-d.x, -d.z) * 1.9 + time * 0.0006 + 31.0, up + 17.0));
    a *= smoothstep(0.12, 0.40, el) * (1.0 - smoothstep(0.52, 0.76, el)) * (1.0 - 0.5 * s.aloft);
    float m = saturate(dot(d, normalize(s.sunDir)));
    float3 c = s.cloudColor * 1.02 + s.sunColor * (0.05 * m + 0.25 * pow(m, 8.0));
    return half4(c, a * 0.6);
}

// ---- night
// one sheet of stars: a square of the sky's six is cut in cells, each with one star or none
half3 tgrich_stars(float2 uv, float face, float cells, float share, float size, float px, float bright)
{
    float2 g = (uv * 0.5 + 0.5) * cells, i = floor(g);
    float4 r = frac(sin(float4(dot(i, float2(127.1, 311.7)), dot(i, float2(269.5, 183.3)), dot(i, float2(419.2, 371.9)), dot(i, float2(97.3, 157.1))) + face * 17.31 + cells) * 43758.5453);
    float here = step(1.0 - share, r.x);
    float big = r.w * r.w * r.w * r.w;                               // few large ones
    float want = size * (0.5 + big), rad = max(want, px * 1.9);      // never narrower than two and a half pixels, soft-edged: fainter instead, or it would sparkle as one turns
    float3 off = normalize(float3(uv, 1.0)) - normalize(float3((i + 0.25 + 0.5 * r.yz) / cells * 2.0 - 1.0, 1.0));      // (measured on the sky itself, so that they are round everywhere)
    float q = dot(off, off) / (rad * rad), fill = want / rad;
    float core = exp(-q * 1.6) * fill * lerp(fill, 1.0, 0.35);
    float hue = frac(r.x * 37.0 + r.w * 11.0);
    half3 tint = lerp(half3(0.72, 0.84, 1.15), half3(1.15, 0.92, 0.72), smoothstep(0.55, 0.95, hue));
    core += big * exp(-sqrt(q) * 1.1) * 0.10;                         // (the large ones have a little glow)
    here *= 1.0 - smoothstep(0.14, 0.26, rad * cells * 0.5);          // (on a small picture the finest dust goes, rather than run together)
    return tint * (core * here * bright * (0.30 + 1.6 * big));
}
half3 tgrich_night(TgSky s, TgTone t, float3 d, float px, const bool fine)
{
    // the soft band across the sky
    float3 axis = float3(0.61, 0.52, 0.598);
    float lat = dot(d, axis), along = dot(d, float3(-0.70, 0.0, 0.714)), across = dot(d, float3(0.371, -0.854, 0.364));
    float2 q = float2(along, across) * ((1.0 + lat) * 3.4);      // (round the band by the angle, across it outward: nowhere drawn out)
    q += (float2(tgrich_noise(q * 1.1 + 5.0), tgrich_noise(q * 1.1 + 25.0)) - 0.5) * 0.9;
    float cloud = tgrich_noise(q * 1.3 + 31.0) * 0.50 + tgrich_noise(q * 2.9 + 12.0) * 0.30 + tgrich_noise(q * 6.3) * 0.20;
    float wander = lat + (tgrich_noise(float2(along, across) * 2.6 + 3.0) - 0.5) * 0.14;
    float band = exp(-wander * wander * 22.0);
    float rift = smoothstep(0.42, 0.66, tgrich_noise(q * 1.7 + 8.0)) * exp(-wander * wander * 90.0);
    float milk = band * (0.34 + 1.15 * cloud * cloud) * (1.0 - 0.75 * rift);
    half3 c = lerp(half3(0.07, 0.19, 0.32), half3(0.30, 0.27, 0.42), smoothstep(0.32, 0.78, cloud) * band) * milk * 1.05;
    if (fine)
    {
        float3 a = abs(d); float2 uv; float face;
        if (a.x >= a.y && a.x >= a.z) { uv = d.yz / a.x; face = d.x > 0 ? 0 : 1; }
        else if (a.y >= a.z) { uv = d.xz / a.y; face = d.y > 0 ? 2 : 3; }
        else { uv = d.xy / a.z; face = d.z > 0 ? 4 : 5; }
        c += tgrich_stars(uv, face, 11.0, 0.60, 0.0021, px, 2.6);
        c += tgrich_stars(uv, face, 31.0, 0.45, 0.0011, px, 1.5);
        c += tgrich_stars(uv, face, 83.0, 0.12 + 0.55 * band, 0.00075, px, 1.1);
        c += tgrich_stars(uv, face, 118.0, saturate(0.05 + milk * 1.6), 0.00055, px, 1.0);
    }
    return c;
}
// the moon's face, x and y from -1 to 1 across it: 1 bright, less in its seas
float tgrich_blot(float2 p, float2 at, float2 r) { float2 q = (p - at) / r; return exp(-dot(q, q) * 1.4); }
float tgrich_face(float2 p)
{
    float m = tgrich_blot(p, float2(-0.28, 0.42), float2(0.36, 0.28)) + tgrich_blot(p, float2(0.24, 0.38), float2(0.21, 0.19)) + tgrich_blot(p, float2(0.42, 0.08), float2(0.26, 0.21))
            + tgrich_blot(p, float2(0.74, 0.28), float2(0.10, 0.13)) + tgrich_blot(p, float2(-0.62, 0.04), float2(0.22, 0.44)) + tgrich_blot(p, float2(-0.28, -0.38), float2(0.30, 0.19)) + tgrich_blot(p, float2(0.62, -0.18), float2(0.13, 0.20)) * 0.8;
    m = saturate(m) * (0.70 + 0.5 * tgrich_noise(p * 3.5 + 9.0));
    return 1.0 - 0.50 * saturate(m) - 0.08 * tgrich_noise(p * 7.0 + 2.0) + 0.10 * tgrich_blot(p, float2(-0.10, -0.68), float2(0.16, 0.14));
}

// the northern light and the rainbow (SkyWonder.hlsl), in their places in this sky: the one far behind the clouds, which only take a little of its color;
// the other before them, where the shower was. A mirror has the first curtain of the light, which is most of it, and the whole bow.
half3 tgrich_north(float3 d, const bool fine)
{
    if (fine) return tgAurora(d) * (_TgWonderSky.x * 0.42);
    float s, c; sincos(_TgWonderWay.w, s, c); float a = atan2(d.x * c - d.z * s, d.x * s + d.z * c);
    return (tgCurtain(a, d.y, _TgWonderSky.z + 0.13, 0.17, _Time.y) * 1.15 + half3(0.05, 0.30, 0.24) * exp(-abs(d.y - 0.14) * 7.5) * 0.5) * ((1.0 - smoothstep(0.7, 1.75, abs(a))) * smoothstep(0.0, 0.13, d.y) * _TgWonderSky.x * 0.42);
}
half3 tgrich_bow(half3 col, float3 d) { return tgBow(d) * (_TgWonderSky.y * 0.50) * (0.35 + 0.65 * saturate(dot(col, half3(0.3, 0.5, 0.2)) * 1.6)); }

// all of it but the town. px: how wide a pixel is (as an angle). fine: the sky itself; else a mirror's, cheaper: no single stars, a rougher look at the same clouds
half3 tgRichSky(TgSky s, float3 d, float time, float px, const bool fine)
{
    float el0 = d.y + s.aloft * saturate(_WorldSpaceCameraPos.y / 13500.0);
    TgTone t = tgrich_tone(s);
    float3 air = tgrich_air(s, t, d, el0), col = air;
    float3 sd = normalize(s.sunDir); float m = saturate(dot(d, sd)), far = sqrt(max(0.0, 2.0 - 2.0 * m)), wide = sqrt(2.0 * s.sunSize) * (1.0 + 0.55 * t.moon);

    UNITY_BRANCH if (s.stars > 0.004 && d.y > 0.0)
    {
        float veil = smoothstep(0.02, 0.30, d.y) * (1.0 - t.moon * 0.7 * exp(-far * far * 18.0));
        col += tgrich_night(s, t, d, px, fine) * (s.stars * veil);
    }
    // the sun's disc, or the moon's with its face
    float soft = max(px * 1.5, wide * 0.06), disc = 1.0 - smoothstep(wide - soft, wide + soft, far);
    // (the sun is measured on the picture and not on the sky: near the edge of a wide view it would be drawn out to an oval)
    float round = far;
    if (fine) { float3 F = TG_SKY_FORWARD; float a = dot(d, F), b = dot(sd, F); if (a > 0.1 && b > 0.1) round = length(d / a - sd / b); }
    // a low one is smaller, softer at its edge, whitest in the middle, and stands in a glow of its own
    float big = wide * lerp(1.0, 0.72, t.low), out_ = round / big, blur = lerp(0.06, 0.16, t.low);
    float ball = 1.0 - smoothstep(1.0 - blur, 1.0 + blur, out_);
    float3 sun = tgrich_sat(s.sunColor, lerp(1.0, 0.55, t.low)) * lerp(1.0, lerp(1.25, float3(1.0, 0.80, 0.62), smoothstep(0.1, 1.0, out_)), t.low) * (1.0 - 0.55 * _TgSunCalm);
    float3 aura = tgrich_sat(s.sunColor, 0.75) * ((exp(-max(out_ - 1.0, 0.0) * 1.1) * 0.40 + exp(-max(out_ - 1.0, 0.0) * 0.35) * 0.14) * (1.0 - ball) * t.low * (1.0 - t.moon) * (1.0 - 0.4 * _TgSunCalm));
    col += s.sunColor * float3(0.34, 0.62, 1.0) * ((exp(-far * far * 14.0) * 0.060 + exp(-far * 3.4) * 0.034) * t.moon * saturate(d.y * 8.0 + 1.0));      // (its light in the air, a third of the sky wide)
    UNITY_BRANCH if (t.moon > 0.001 && far < wide * 9.0)
    {
        float3 right = normalize(float3(sd.z, 0.0, -sd.x)), up = cross(sd, right);
        float2 q = float2(dot(d, right), dot(d, up)) / wide;
        float3 face = s.sunColor * float3(1.02, 0.96, 0.82) * tgrich_face(q) * (1.0 - 0.18 * dot(q, q));
        float halo = (exp(-far / wide * 1.3) * 0.34 + exp(-far / wide * 0.6) * 0.09) * (1.0 - smoothstep(5.0, 9.0, far / wide));
        col += s.sunColor * float3(0.75, 0.92, 1.0) * halo * t.moon * (1.0 - disc);
        col = lerp(col, max(col, face), disc * t.moon);      // (as it comes out of the evening it is never darker than the sky)
    }
    col += sun * ball * (1.0 - t.moon) + aura;

    half3 north = 0;
    UNITY_BRANCH if (_TgWonderSky.x > 0.002 && d.y > 0.0) { north = tgrich_north(d, fine); col += north * (1.0 - disc * t.moon); }
    UNITY_BRANCH if (d.y > 0.05)
    {
        half4 hi = tgrich_streaks(s, t, d, time); col = lerp(col, hi.rgb, hi.a * (1.0 - 0.7 * max(ball, disc * t.moon)));
        half4 c = tgrich_clouds(s, t, d, time, air, fine);
        // (what glows behind a cloud still glows a little before it)
        col = lerp(col, c.rgb + north * 0.22, c.a) + s.sunColor * (c.a * pow(m, 40.0) * 0.12);
    }
    col = tgrich_ground(s, col, el0);
    UNITY_BRANCH if (_TgWonderSky.y > 0.002) col += tgrich_bow(col, d);
    return col;
}
// ==== (end of the rich sky)

// the sky as it was before the rich one, without the town
half3 tgSkyPlainOld(TgSky s, float3 d, float time)
{
    float el = d.y;

    bool anime = s.anime > 0.5;
    half3 hor = anime ? lerp(s.horizon, half3(1, 1, 1), 0.12) : s.horizon;
    // (from high up the edge of the sea lies lower than straight ahead, and the sky begins there: else a bare band lay between them)
    float el0 = el + s.aloft * saturate(_WorldSpaceCameraPos.y / 13500.0);
    half3 col = lerp(hor, s.zenith, pow(saturate(el0), anime ? 0.4 : 0.55));      // (anime: the deep blue comes sooner)
    col = lerp(col, s.ground, smoothstep(0.0, -0.25, el0));

    // sun or moon
    float3 sd3 = normalize(s.sunDir);
    float sd = saturate(dot(d, sd3));
    half disc = smoothstep(1.0 - s.sunSize, 1.0 - s.sunSize * 0.5, sd);
    half wide = pow(sd, 24.0) * 0.18 + pow(sd, 4.0) * 0.06;
    if (anime)
    {
        // a big soft glow round it while it is low (the whole west glows at dusk); high in the sky the glow draws in close,
        // or a noon sun whites out a quarter of the sky and the clouds in it (a tenth of the way out it is half as strong,
        // a sixth of the way out a third)
        half big = wide + pow(sd, 10.0) * 0.16 + pow(sd, 2.0) * 0.05;
        half close = pow(sd, 80.0) * 0.30 + pow(sd, 24.0) * 0.10 + pow(sd, 5.0) * 0.035 + pow(sd, 2.0) * 0.015;
        wide = lerp(big, close, smoothstep(0.12, 0.4, sd3.y));
    }
    // (at speed near the ground what stands by the way passes before the sun: its disc is quieter then, so that it doesn't beat)
    col += s.sunColor * (disc * (1.0 - 0.55 * _TgSunCalm) + wide * (1.0 - 0.25 * _TgSunCalm));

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
            // and fade
            float c0 = 0.8 - s.cloudAmount * 0.55;
            float slant = 1.0 - smoothstep(0.1, 0.4, el);
            float cover = smoothstep(c0, c0 + 0.02 + 0.13 * slant, n);
            half3 shadeC = lerp(s.cloudShade, s.zenith, 0.3) * 0.95;
            float tone = 0.03 + 0.15 * slant;
            half3 cc = lerp(shadeC, s.cloudColor * 1.04, smoothstep(0.5 - tone, 0.5 + tone, shadeN + sd * 0.25 + (n - c0) * 0.8));
            // toward the sun their edges let its light through: a broad warm rim, soft inward
            half thin = 1.0 - smoothstep(c0, c0 + 0.16, n), sd4 = sd * sd * sd * sd;
            cc += s.sunColor * (thin * (0.05 * sd + 0.16 * sd4 + 0.12 * sd4 * sd4) * (1.0 - _TgSunCalm * 0.5));
            col = lerp(col, cc, cover * smoothstep(0.06, 0.24, el) * (1.0 - 0.75 * s.aloft));
        }
        else
        {
            float cover = smoothstep(0.78 - s.cloudAmount * 0.55, 0.92 - s.cloudAmount * 0.55, n);
            half3 cc = lerp(s.cloudShade, s.cloudColor, smoothstep(0.35, 0.7, shadeN + sd * 0.25));
            col = lerp(col, cc, cover * smoothstep(0.02, 0.22, el) * 0.92 * (1.0 - 0.75 * s.aloft));
        }
    }
    // (no tall clouds along the horizon in any look: her choice, 2026-12-18, after two tries read as mountains and icebergs)

    return col;
}

// the sky in direction d (normalised). nearCity: the nearer rooftops below the horizon too (the view from the balcony).
// fine: the sky itself, and px how wide a pixel is there, as an angle; else a mirror's (rougher clouds, no single stars)
half3 tgSkyDrawn(TgSky s, float3 d, bool nearCity, float time, float px, const bool fine)
{
    float el = d.y;
    float az = atan2(d.x, d.z) / 6.28318 + 0.5;
    half3 col = 0;
    UNITY_BRANCH if (_TgSkyRich < 0.999) { col = tgSkyPlainOld(s, d, time); if (fine) col = tgSkyWonder(col, d); }
    UNITY_BRANCH if (_TgSkyRich > 0.001)
    {
        half3 rich = tgRichSky(s, d, time, px, fine);
        col = lerp(col, rich, saturate(_TgSkyRich));
        s.horizon = lerp(s.horizon, tgrich_air(s, tgrich_tone(s), d, 0.0), saturate(_TgSkyRich));      // (what the feet of the town go into)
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

half3 tgSkyColour(TgSky s, float3 d, bool nearCity, float time) { return tgSkyDrawn(s, d, nearCity, time, 0.002, false); }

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
    // (LookRig hands these over as they are written in the look, not as light: SetGlobalColor doesn't turn one into the other as a material does.
    // Mirrored so, the sky came out milky in water and glass. The rich sky turns them here; the sun's is light already.)
    UNITY_BRANCH if (_TgSkyRich > 0.001)
    {
        half k = saturate(_TgSkyRich);
        s.zenith = lerp(s.zenith, tgrich_light(s.zenith), k); s.horizon = lerp(s.horizon, tgrich_light(s.horizon), k); s.ground = lerp(s.ground, tgrich_light(s.ground), k);
        s.cloudColor = lerp(s.cloudColor, tgrich_light(s.cloudColor), k); s.cloudShade = lerp(s.cloudShade, tgrich_light(s.cloudShade), k);
        s.cityNear = lerp(s.cityNear, tgrich_light(s.cityNear), k); s.cityFar = lerp(s.cityFar, tgrich_light(s.cityFar), k);
    }
    return s;
}

// The rich sky's air behind what stands in the direction d (of length one): no clouds, no stars, but the sun's glow and all. Far hills that go into
// this go into the sky without a seam, whichever way one looks and whatever the minute. Below the horizon: what it has right at the horizon.
half3 tgSkyAir(float3 d)
{
    TgSky s = tgSkyNow();
    return tgrich_air(s, tgrich_tone(s), d, max(d.y, 0.0) + s.aloft * saturate(_WorldSpaceCameraPos.y / 13500.0));
}

// what a mirror-like surface shows in direction r: the sky of the moment, blurred toward its plain gradient as it roughens
half3 tgSkyMirrored(half3 r, half rough)
{
    TgSky s = tgSkyNow();
    float3 d = normalize(float3(r.x, max(r.y, -0.2), r.z));
    half3 sharp = tgSkyColour(s, d, false, _Time.y);
    half3 plain = lerp(s.horizon, s.zenith, pow(saturate(d.y), 0.55));
    UNITY_BRANCH if (_TgSkyRich > 0.001) plain = lerp(plain, tgrich_air(s, tgrich_tone(s), d, d.y), saturate(_TgSkyRich));
    return lerp(sharp, plain, saturate(rough * 2.0));
}
#endif

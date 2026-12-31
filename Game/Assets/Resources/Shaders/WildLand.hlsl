// Together: the big land's colors at a spot, for the ground itself (TownGround) and for what grows out of it (Meadow,
// whose grass takes the ground's own color at its foot). In a vertex shader say WL_IN_VERTEX before including it.
#ifndef TG_WILD_LAND
#define TG_WILD_LAND
TEXTURE2D(_KindA); TEXTURE2D(_KindB); TEXTURE2D(_KindC); TEXTURE2D(_Cover); SAMPLER(sampler_Cover); TEXTURE2D(_Lines); SAMPLER(sampler_Lines); TEXTURE2D(_Own);
#ifdef WL_IN_VERTEX
#define WL_PICTURE(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_Cover, uv, 0)
#else
#define WL_PICTURE(t, uv) SAMPLE_TEXTURE2D(t, sampler_Cover, uv)
#endif
#ifndef WL_IN_VERTEX
TEXTURE2D(_TgIsleLines); float4 _TgIsles[9];
// how far inside a road's or trail's edge (x) and a river's (y) a spot is, as it is written down: the old land's picture, or the nine isles' (BigLand.IslePictures)
float2 tgLines(float2 at)
{
    float2 u = (at - float2(-3072, -7168)) / 10240.0; float2 gx = ddx(at), gy = ddy(at);
    UNITY_BRANCH if (all(u > 0) && all(u < 1) && (at.x > -1100 || at.y > -6000)) return SAMPLE_TEXTURE2D_GRAD(_Lines, sampler_Lines, u, gx / 10240.0, gy / 10240.0).rg;
    for (int k = 0; k < 9; k++) { float2 q = (at - _TgIsles[k].xy) / 2816.0; if (all(q > 0.002) && all(q < 0.998)) return SAMPLE_TEXTURE2D_GRAD(_TgIsleLines, sampler_Lines, (q + _TgIsles[k].zw) / 3.0, gx / 8448.0, gy / 8448.0).rg; }
    return 0;
}
#endif
// Many greens in one meadow: sunlit yellow-green and cool blue-green in broad patches, wherever it is green at all (Grass.cs: Greens is the same sum)
half3 tgGreens(float2 p, half much) { half a = smoothstep(0.30, 0.72, tn2(p * 0.0137 + 21.0)), b = 0.95 + 0.10 * tn2(p * 0.043 + 5.0); return lerp(half3(1, 1, 1), lerp(half3(0.82, 0.94, 1.00), half3(1.12, 1.05, 0.80), a) * b, much); }
// ---- what the ground is made of at a spot: how much of each of sixteen kinds (LandMatter.hlsl draws them), each with the color it has here (as the screen shows
// it, times its share): 0 turf, 1 moss, 2 fallen leaves, 3 needles, 4 cracked earth, 5 trodden earth, 6 pebbles, 7 sand, 8 snow, 9 gray rock, 10 a cliff's beds,
// 11 lava, 12 cobbles, 13 flagstones, 14 mud, 15 a wall's stones
struct LandMix { half4 m[16]; };
LandMix landNone() { LandMix x; [unroll] for (int i = 0; i < 16; i++) x.m[i] = 0; return x; }
void landAdd(inout LandMix x, half t, int k, half3 c) { half4 a = half4(c * t, t); if (k == 0) x.m[0] += a; else if (k == 5) x.m[5] += a; }      // (one of the two a town's floor is of; for all others LAND_ADD, which costs nothing)
#define LAND_ADD(x, t, k, c) { half t__ = t; x.m[k] += half4((c) * t__, t__); }
#define LAND_LAY(x, t, k, c) { half u__ = t; landTimes(x, 1 - u__); x.m[k] += half4((c) * u__, u__); }      // (over all there is already)
void landTimes(inout LandMix x, half t) { [unroll] for (int i = 0; i < 16; i++) x.m[i] *= t; }
void landTint(inout LandMix x, half3 c) { [unroll] for (int i = 0; i < 16; i++) x.m[i].rgb *= c; }
void landLay(inout LandMix x, half t, int k, half3 c) { landTimes(x, 1 - t); landAdd(x, t, k, c); }
half3 landColor(LandMix x) { half4 all = 0; [unroll] for (int i = 0; i < 16; i++) all += x.m[i]; return all.rgb / max(all.a, 1e-4); }

#ifdef WL_IN_VERTEX
// (what grows out of the land needs neither the rock's beds nor the snow's ridges)
float2 landFold(float3 ws) { return 0; }
float landDrift(float2 p) { return 0; }
#else
// The beds of the rock: how high up in them a spot is (x, in meters: the land has tilted and folded them, some are thin and some thick), and whether they show there
// at all (y; over most of a mountain the rock is broken and has none)
float2 landFold(float3 ws)
{
    float2 a = ws.xz; float d = ws.y * 0.92 + 230 * tn2(a * 0.0016 + 3.1) + 34 * tn2(a * 0.0075 + float2(ws.y * 0.0045, 11.3)) + 5 * tn2(a * 0.055 + ws.y * 0.02); d += 11 * (2 * tn2(float2(d * 0.021, 5.5)) - 1);
    float there = tn2(float2(a.x + a.y * 0.45, ws.y * 1.4 + a.y * 0.5) * 0.0071 + 17.7) * 0.62 + tn2(float2(a.x - a.y * 0.6, ws.y * 1.7) * 0.026 + 4.1) * 0.38; return float2(d, smoothstep(0.53, 0.66, there));
}
// The snow's own shape, as the wind has laid it: long uneven ridges and drifts (0 to 1)
float landDrift(float2 p) { float2 q = float2(dot(p, float2(0.83, 0.56)), dot(p, float2(-0.56, 0.83))); float bend = tn2(p * 0.013 + 6.6); return tn2(float2(q.x * 0.011 + bend, q.y * 0.034 + bend * 2.2)) * 0.62 + tn2(float2(q.x * 0.034 + bend * 1.5, q.y * 0.125 + bend * 5.0 + 3.7)) * 0.38; }
#endif

// ---- the big land: what grows and lies on it at a spot (all colors as the screen shows them). (Grass.cs: Colors has the greens of it, number for number)
struct LandHere { half snow, snowy, mossy, dune; half3 white, rock; };      // (dune: open dunes, where grass stands in the sand itself; how much snow lies there, how much there is of it round about, how much moss and grass take hold on rock; the snow's own color and the rock's)
LandMix wildMix(float3 ws, half3 n, half4 cover, float big, float mid, float fine, out LandHere here)
{
    // (each kind's border wanders, and one gives way to the next in patches, not in a mist)
    float2 at = ws.xz + (float2(tn2(ws.xz * 0.011), tn2(ws.xz * 0.011 + 37.7)) - 0.5) * 70 + (float2(tn2(ws.xz * 0.07 + 5.1), tn2(ws.xz * 0.07 + 71.3)) - 0.5) * 14;
    float2 uv = ((at - _Big.xy) / 16.0 + 0.5) / 1025.0;
    half4 a = WL_PICTURE(_KindA, uv), b = WL_PICTURE(_KindB, uv), c = WL_PICTURE(_KindC, uv);
    a *= a * a; b *= b * b; c *= c * c; half all = dot(a, 1) + dot(b, 1) + dot(c, 1) + 1e-4; a /= all; b /= all; c /= all;
    float2 p = ws.xz; half patchy = tn2(p * 0.055), tuft = tn2(p * 0.9), broad = tn2(p * 0.0085 + 9.0), spot = patchy + (tuft - 0.5) * 0.25 + (mid - 0.5) * 0.22, other = tn2(p * 0.083 + 41.0) + (tuft - 0.5) * 0.22;      // (spot, other: two kinds of patches, some ten and twenty meters wide)
    LandMix x = landNone(); half3 green = tgGreens(p, 1); half some;
    // city: the lawn. farm: meadow, bare earth worn through it here and there
    LAND_ADD(x, a.x, 0, half3(0.6235, 0.7569, 0.4863) * green);
    some = smoothstep(0.70, 0.90, other) * 0.75; half dry = smoothstep(0.80, 0.92, other); LAND_ADD(x, a.y * (1 - some), 0, lerp(half3(0.445, 0.605, 0.395), half3(0.530, 0.655, 0.410), broad) * lerp(1, green, 0.7)); LAND_ADD(x, a.y * some * (1 - dry), 5, half3(0.560, 0.475, 0.365)); LAND_ADD(x, a.y * some * dry, 4, half3(0.600, 0.505, 0.390));
    // moor: grass, heather in drifts where it slopes, peat in the level hollows, one going softly over into the other
    half flat = smoothstep(0.88, 0.985, n.y); some = smoothstep(0.34, 0.74, spot + (tuft - 0.5) * 0.22 + 0.07 - 0.14 * flat) * 0.85; half peat = smoothstep(0.54, 0.86, other + (tuft - 0.5) * 0.20) * lerp(0.20, 0.85, flat); LAND_ADD(x, a.z * (1 - some) * (1 - peat), 0, lerp(half3(0.430, 0.540, 0.360), half3(0.580, 0.600, 0.400), broad) * lerp(1, green, 0.5)); LAND_ADD(x, a.z * some * (1 - peat), 1, lerp(half3(0.470, 0.405, 0.415), half3(0.550, 0.455, 0.490), tuft)); LAND_ADD(x, a.z * peat, 5, half3(0.430, 0.390, 0.320));
    // frost: short pale turf, stones, needles under the trees
    some = smoothstep(0.52, 0.68, spot); half under = saturate(cover.g * 1.5) * smoothstep(0.25, 0.55, other); LAND_ADD(x, a.w * (1 - some) * (1 - under), 0, half3(0.560, 0.620, 0.490)); LAND_ADD(x, a.w * some * (1 - under), 6, half3(0.560, 0.565, 0.585)); LAND_ADD(x, a.w * under, 3, half3(0.500, 0.415, 0.315));
    // canyon: red earth cracked by the sun, sand blown over it, stones
    some = smoothstep(0.50, 0.68, spot * 0.6 + broad * 0.4); half stony = smoothstep(0.70, 0.80, other); LAND_ADD(x, b.x * (1 - some) * (1 - stony), 4, lerp(half3(0.780, 0.500, 0.350), half3(0.835, 0.590, 0.430), mid)); LAND_ADD(x, b.x * some * (1 - stony), 7, half3(0.880, 0.665, 0.490)); LAND_ADD(x, b.x * stony, 6, half3(0.730, 0.520, 0.420));
    // dunes: sand, and nothing but
    LAND_ADD(x, b.y, 7, lerp(half3(0.895, 0.760, 0.580), half3(0.950, 0.855, 0.690), broad));
    // savanna: golden grass, ocher earth
    some = smoothstep(0.50, 0.66, spot); LAND_ADD(x, b.z * (1 - some), 0, lerp(half3(0.720, 0.660, 0.380), half3(0.810, 0.735, 0.460), patchy)); LAND_ADD(x, b.z * some, 4, lerp(half3(0.720, 0.540, 0.365), half3(0.790, 0.625, 0.435), mid));
    // jungle: moss over everything, leaves rotting under the ferns
    some = smoothstep(0.42, 0.60, spot); half g2 = smoothstep(0.62, 0.74, other); LAND_ADD(x, b.w * (1 - some) * (1 - g2), 1, lerp(half3(0.275, 0.470, 0.230), half3(0.375, 0.570, 0.265), patchy) * lerp(1, green, 0.6)); LAND_ADD(x, b.w * some * (1 - g2), 2, half3(0.470, 0.410, 0.240)); LAND_ADD(x, b.w * g2, 0, half3(0.330, 0.555, 0.280) * lerp(1, green, 0.6));
    // wood: last year's leaves under the trees, needles where the pines are, moss, grass in the light
    some = smoothstep(0.34, 0.52, spot) * (0.25 + 0.75 * saturate(cover.g * 1.4)); half pines = smoothstep(0.58, 0.66, broad + (patchy - 0.5) * 0.2), moss = smoothstep(0.52, 0.66, other); half3 leaf = lerp(half3(0.620, 0.420, 0.220), half3(0.540, 0.410, 0.250), tuft);
    LAND_ADD(x, c.x * some * (1 - moss) * (1 - pines), 2, leaf); LAND_ADD(x, c.x * some * (1 - moss) * pines, 3, half3(0.560, 0.410, 0.255)); LAND_ADD(x, c.x * (some * moss + (1 - some) * 0.35), 1, half3(0.370, 0.530, 0.225) * lerp(1, green, 0.6)); LAND_ADD(x, c.x * (1 - some) * 0.65, 0, half3(0.410, 0.590, 0.330) * lerp(1, green, 0.6));
    // marsh: black mud between hummocks
    some = smoothstep(0.46, 0.60, spot); LAND_ADD(x, c.y * some, 14, half3(0.330, 0.345, 0.225)); LAND_ADD(x, c.y * (1 - some) * 0.6, 0, half3(0.400, 0.540, 0.320) * lerp(1, green, 0.4)); LAND_ADD(x, c.y * (1 - some) * 0.4, 1, half3(0.370, 0.510, 0.250));
    // fire: lava, ash and cinders in its hollows
    some = smoothstep(0.48, 0.64, spot); LAND_ADD(x, c.z * (1 - some), 11, lerp(half3(0.255, 0.240, 0.262), half3(0.330, 0.300, 0.310), patchy)); LAND_ADD(x, c.z * some, 5, half3(0.350, 0.318, 0.320));
    // the isles: sea grass
    some = smoothstep(0.74, 0.84, other) * 0.8; LAND_ADD(x, c.w * (1 - some), 0, lerp(half3(0.440, 0.650, 0.400), half3(0.560, 0.710, 0.430), broad) * green); LAND_ADD(x, c.w * some, 7, half3(0.870, 0.790, 0.620));
    landTint(x, 0.93 + 0.09 * mid + 0.05 * fine);
    // the wind's long ripples on open sand, beyond where each is seen for itself
    half sandy = saturate(b.y + b.x * 0.35); landTint(x, 1 + sandy * 0.045 * sin(dot(p, float2(0.21, 0.32)) + 5 * tn2(p * 0.021) + 2 * mid) * saturate(1.4 - distance(_WorldSpaceCameraPos, ws) * 0.0012));

    // rock: gray in the cold and the hills, red and banded in the Red Land, black round the Kiln, mossed in the woods
    float2 fold = landFold(ws); half close = saturate(1.35 - distance(_WorldSpaceCameraPos, ws) * 0.0032) * fold.y; half band = lerp(0.5, tn2(float2(fold.x * 0.24, 3.7)), 0.35 + 0.65 * fold.y), band2 = tn2(float2(fold.x * 1.1, 8.1)) * close, wide = tn2(float2(dot(p, 0.013), ws.y * 0.021 + 2.0 * tn2(p * 0.004)));
    half3 grey = lerp(half3(0.480, 0.505, 0.560), half3(0.655, 0.645, 0.640), smoothstep(0.25, 0.75, wide)); grey = lerp(grey, half3(0.690, 0.610, 0.520), smoothstep(0.62, 0.80, band) * 0.45 * close);
    half3 red = lerp(lerp(half3(0.640, 0.345, 0.250), half3(0.815, 0.535, 0.375), smoothstep(0.35, 0.65, band)), half3(0.920, 0.760, 0.600), smoothstep(0.70, 0.78, band2) * 0.7); red = lerp(red, half3(0.520, 0.300, 0.285), smoothstep(0.66, 0.80, wide) * 0.6);
    half3 black = lerp(half3(0.185, 0.172, 0.195), half3(0.315, 0.285, 0.290), wide), warm = lerp(half3(0.545, 0.510, 0.475), half3(0.690, 0.640, 0.570), wide);
    half gw = a.z + a.w, rw = b.x + b.y + b.z * 0.6, bw = c.z, ww = saturate(1 - gw - rw - bw);
    half3 rock = (grey * gw + red * rw + black * bw + warm * ww) / max(gw + rw + bw + ww, 0.2); half steep = 1 - smoothstep(0.56, 0.74, n.y + (mid - 0.5) * 0.10);
    half bare = 1 - smoothstep(0.66, 0.85, n.y + (mid - 0.5) * 0.14 + (tuft - 0.5) * 0.08 + (fine - 0.5) * 0.05); bare = max(bare, smoothstep(0.35, 0.65, cover.a + (mid - 0.5) * 0.5));
    landTimes(x, 1 - bare); LAND_ADD(x, bare * steep, 10, rock); LAND_ADD(x, bare * (1 - steep) * (1 - bw), 9, rock); LAND_ADD(x, bare * (1 - steep) * bw, 11, rock);
    // sand along the beaches (black round the Kiln)
    half3 sand = lerp(half3(0.925, 0.835, 0.665), half3(0.36, 0.34, 0.36), c.z) * (0.95 + 0.07 * mid);
    half beach = smoothstep(0.38, 0.58, cover.b + (mid - 0.5) * 0.25) * (1 - bare); beach = max(beach, (1 - smoothstep(-1.02, -0.80, ws.y + (mid - 0.5) * 0.2)) * (1 - bare * 0.6)); LAND_LAY(x, beach, 7, sand);
    // snow, lying where it can
    // (never plain white: the light and the bloom make it that, and then a snowfield has no shape. Its own blue, long drifts the
    // wind has laid, and the side of every swell that is turned from the sun bluer still, however little it slopes)
    float2 to = _MainLightPosition.xz; float eye = distance(_WorldSpaceCameraPos, ws); half form = (landDrift(p) - landDrift(p + to * 4.0)) * 1.5 * (1 - smoothstep(500, 1900, eye)), lit = dot(n, _MainLightPosition.xyz) - saturate(_MainLightPosition.y) + form;
    half sunlit = smoothstep(0.28, 0.72, tn2(p * 0.019 + 2.2) * 0.6 + broad * 0.4); half3 white = lerp(half3(0.590, 0.670, 0.835), half3(0.700, 0.705, 0.765), sunlit);
    white = lerp(white, white * half3(0.755, 0.775, 0.935), smoothstep(0.015, 0.26, -lit)); white *= 1 + 0.15 * smoothstep(0.02, 0.26, lit);
    // (where the wind has scoured it off, in long tracks, stones and rock stand out of it)
    half scour = smoothstep(0.60, 0.76, tn2(float2(dot(p, float2(0.83, 0.56)) * 0.017 + 9.1, dot(p, float2(-0.56, 0.83)) * 0.062 + 2.0 * tn2(p * 0.013 + 6.6))) + (mid - 0.5) * 0.24) * smoothstep(0.30, 0.55, cover.r); LAND_LAY(x, scour * 0.8 * (1 - bare), 9, rock * 0.92);
    half snow = smoothstep(0.40, 0.60, cover.r + (mid - 0.5) * 0.35 + (fine - 0.5) * 0.12 - scour * 0.62) * smoothstep(0.60, 0.74, n.y + (patchy - 0.5) * 0.18 + (mid - 0.5) * 0.05); LAND_LAY(x, snow, 8, white);
    // the bottom of the sea and the lakes, deeper
    LAND_LAY(x, smoothstep(-2.6, -4.5, ws.y), 7, half3(0.52, 0.62, 0.50) * (0.8 + 0.3 * mid));
    here.snow = snow; here.dune = b.y; here.snowy = smoothstep(0.30, 0.55, cover.r); here.mossy = saturate(a.x + a.y + b.w + c.x + c.w + c.y + a.z * 0.6) * (1 - here.snowy); here.white = white; here.rock = rock; return x;
}
// its color alone, for what grows out of it (Meadow)
half3 wildLand(float3 ws, half3 n, half4 cover, float big, float mid, float fine) { LandHere here; return landColor(wildMix(ws, n, cover, big, mid, fine, here)); }
#endif

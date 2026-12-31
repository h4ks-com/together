// The ground of a town of the big land, near enough to see what each bit of it is for (World/TownPaint.cs hands over the pictures of
// the nearest one): kitchen gardens and allotments in rows, orchards, hay, yards of trodden earth, the squares' cobbles. Half a meter
// to a spot; between two uses the grass comes up, so no edge is a stair.
#ifndef TOWN_FLOOR
#define TOWN_FLOOR
TEXTURE2D(_TownUse); TEXTURE2D(_TownMap); TEXTURE2D(_TownUse2); TEXTURE2D(_TownMap2); SAMPLER(sampler_TownMap); SAMPLER(sampler_TownUse);
float4 _TownAt, _TownSize, _TownAt2, _TownSize2;      // (its first spot's x and z, one over its size in meters; how many spots each way, half a spot, is there one)

struct TownSpot { half k; int use; half edge, lane; float turn; };
TownSpot townSpot(float3 ws)
{
    TownSpot t; t.k = 0; t.use = 0; t.edge = 0; t.lane = 8; t.turn = 0; float4 at = _TownAt, size = _TownSize; float2 q = (ws.xz - at.xy) * at.zw; bool other = false;
    if (size.w < 0.5 || any(q < 0) || any(q > 1)) { at = _TownAt2; size = _TownSize2; q = (ws.xz - at.xy) * at.zw; other = true; if (size.w < 0.5 || any(q < 0) || any(q > 1)) return t; }      // (the nearest town, or the next)
    float2 uv = (q * (size.xy - 1) + 0.5) / size.xy; half4 u, m; float2 r = min(q, 1 - q) / at.zw;
    UNITY_BRANCH if (other) { u = SAMPLE_TEXTURE2D_LOD(_TownUse2, sampler_TownUse, uv, 0); m = SAMPLE_TEXTURE2D_LOD(_TownMap2, sampler_TownMap, uv, 0); } else { u = SAMPLE_TEXTURE2D_LOD(_TownUse, sampler_TownUse, uv, 0); m = SAMPLE_TEXTURE2D_LOD(_TownMap, sampler_TownMap, uv, 0); }
    t.k = smoothstep(0, 12, min(r.x, r.y)); t.use = (int)(u.r * 255 + 0.5); t.turn = u.g * 3.14159265; t.edge = m.r * 8; t.lane = m.g * 10 - 2; return t;
}
half3 townTint(half3 a, half3 b, half3 c, half t) { return t < 0.5 ? lerp(a, b, t * 2) : lerp(b, c, t * 2 - 1); }
half3 townFloor(half3 col, TownSpot t, float3 ws, float big, float mid, float fine)
{
    float2 p = ws.xz; float along = p.x * cos(t.turn) + p.y * sin(t.turn), n = tn2(p * 0.077), m = tn2(p * 0.33 + 7), f = tn2(p * 1.7);
    // rows: earth between, the crop's green on top; close up the furrow's own light and shade. From far they run together
    float fw = fwidth(along) / 1.5; half see = saturate(1.6 - fw * 2.2); half row = 0.5 + 0.5 * sin(along / 1.5 * 6.2831853), broad = 0.5 + 0.5 * sin(along / 5.2 * 6.2831853 + 3 * (n - 0.5)); row = lerp(0.5, row, see);
    // (every color here is a quiet one: the anime look's light makes them strong. The grass is the land's own around the town, a little
    // paler where people and geese keep it short, so that the town has no edge)
    half3 dapple = lerp(half3(0.88, 0.94, 0.95), half3(1.12, 1.06, 0.92), saturate(0.55 * m + 0.30 * f + 0.45 * tn2(p * 0.115 + 31) - 0.15)) * lerp(half3(1, 1, 1), tgGreens(p, 1), 0.6); float round_ = (n - 0.5) * 5 + (m - 0.5) * 3;      // (lawns are never one green: clover, moss, dry spots; and no border of tone runs round a house at an even distance)
    half3 land = lerp(col, townTint(srgb(half3(0.455, 0.680, 0.470)), srgb(half3(0.520, 0.725, 0.505)), srgb(half3(0.585, 0.750, 0.535)), saturate(0.5 + 0.7 * (big - 0.5) + 0.5 * (m - 0.5))) * dapple, 0.40 * smoothstep(8, 1, t.lane + round_) * (t.use > 0 ? 1 : smoothstep(8, 0, t.edge + round_)));      // (on open ground edge is how far the town's own is: out on the road its verges are the land's)
    half3 grass = lerp(land, townTint(srgb(half3(0.500, 0.705, 0.480)), srgb(half3(0.555, 0.735, 0.515)), srgb(half3(0.620, 0.760, 0.555)), saturate(0.5 + 0.7 * (big - 0.5) + 0.5 * (m - 0.5))) * dapple, 0.7);
    half away = smoothstep(18, 70, distance(_WorldSpaceCameraPos, ws)); half3 c = grass;      // (near by the plants themselves stand in the rows)
    half3 soil = lerp(srgb(half3(0.350, 0.285, 0.240)), srgb(half3(0.440, 0.365, 0.305)), saturate(0.6 * m + 0.5 * f - 0.05)); soil *= lerp(1, 0.86 + 0.20 * row, see);
    switch (t.use)
    {
        case 1: c = lerp(soil, srgb(half3(0.440, 0.600, 0.415)), row * lerp(0.22, 0.75, away)); break;
        case 8: c = lerp(soil * half3(1.06, 1.05, 1.03), srgb(half3(0.500, 0.625, 0.430)), row * lerp(0.22, 0.70, away)); break;
        case 10: c = lerp(soil * half3(1.10, 1.08, 1.06), srgb(half3(0.475, 0.655, 0.460)), row * lerp(0.25, 0.78, away)); break;
        case 9: c = lerp(lerp(srgb(half3(0.735, 0.715, 0.590)), srgb(half3(0.785, 0.765, 0.640)), m), srgb(half3(0.655, 0.700, 0.545)), broad * 0.75); break;
        case 7: c = lerp(lerp(srgb(half3(0.545, 0.700, 0.485)), srgb(half3(0.605, 0.730, 0.520)), m), srgb(half3(0.680, 0.725, 0.560)), n * 0.6); break;
        case 6: c = lerp(lerp(srgb(half3(0.480, 0.690, 0.470)), srgb(half3(0.535, 0.725, 0.505)), m), srgb(half3(0.435, 0.640, 0.430)), f * 0.6); break;
        case 2: c = lerp(lerp(srgb(half3(0.465, 0.675, 0.455)), srgb(half3(0.520, 0.710, 0.490)), m), srgb(half3(0.420, 0.620, 0.415)), f * 0.6); break;
        case 3: c = lerp(lerp(srgb(half3(0.500, 0.665, 0.475)), srgb(half3(0.545, 0.690, 0.505)), m), srgb(half3(0.680, 0.645, 0.590)), saturate(f * 1.6 - 0.5) * 0.75); break;
        case 4: c = lerp(lerp(srgb(half3(0.640, 0.600, 0.550)), srgb(half3(0.710, 0.670, 0.615)), m), srgb(half3(0.590, 0.555, 0.510)), f * 0.6); break;
        case 5: c = lerp(lerp(srgb(half3(0.515, 0.725, 0.490)), srgb(half3(0.565, 0.750, 0.525)), m), srgb(half3(0.470, 0.690, 0.455)), broad * 0.55); break;
        case 12: c = lerp(lerp(srgb(half3(0.495, 0.725, 0.480)), srgb(half3(0.550, 0.755, 0.520)), m), srgb(half3(0.460, 0.695, 0.450)), f * 0.5); break;
        case 11: c = lerp(grass, srgb(half3(0.770, 0.755, 0.705)), 0.35 + 0.35 * m); break;
        default: c = land; break;
    }
    if (t.use == 2 || t.use == 3 || t.use == 5 || t.use == 6 || t.use == 7 || t.use == 12) c *= dapple; c *= 0.96 + 0.07 * fine; half in_ = smoothstep(0.15, 0.95, t.edge + (f - 0.5) * 0.4); return lerp(col, lerp(land, c, in_), t.k);
}
#endif

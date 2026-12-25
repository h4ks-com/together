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
// ---- the big land: what grows and lies on it at a spot (all colours as the screen shows them)
half3 wildLand(float3 ws, half3 n, half4 cover, float big, float mid, float fine)
{
    // (each kind's border wanders, and one gives way to the next in patches, not in a mist)
    float2 at = ws.xz + (float2(tn2(ws.xz * 0.011), tn2(ws.xz * 0.011 + 37.7)) - 0.5) * 70 + (float2(tn2(ws.xz * 0.07 + 5.1), tn2(ws.xz * 0.07 + 71.3)) - 0.5) * 14;
    float2 uv = ((at - _Big.xy) / 16.0 + 0.5) / 641.0;
    half4 a = WL_PICTURE(_KindA, uv), b = WL_PICTURE(_KindB, uv), c = WL_PICTURE(_KindC, uv);
    a *= a * a; b *= b * b; c *= c * c; half all = dot(a, 1) + dot(b, 1) + dot(c, 1) + 1e-4; a /= all; b /= all; c /= all;
    float2 p = ws.xz; half patchy = tn2(p * 0.055), tuft = tn2(p * 0.9), broad = tn2(p * 0.0085 + 9.0);
    half3 lawn = half3(0.6235, 0.7569, 0.4863);
    half3 farm = lerp(half3(0.430, 0.680, 0.480), half3(0.520, 0.725, 0.510), broad);
    half3 moor = lerp(lerp(half3(0.440, 0.570, 0.440), half3(0.530, 0.600, 0.480), broad), half3(0.570, 0.465, 0.585), smoothstep(0.52, 0.66, patchy + (tuft - 0.5) * 0.25));      // grass, and heather in drifts
    half3 frost = lerp(half3(0.520, 0.640, 0.560), half3(0.600, 0.645, 0.590), smoothstep(0.4, 0.7, patchy));
    half3 canyon = lerp(half3(0.770, 0.550, 0.430), half3(0.825, 0.635, 0.505), broad);
    half3 dunes = lerp(half3(0.905, 0.795, 0.655), half3(0.945, 0.855, 0.725), broad);
    half3 savanna = lerp(half3(0.725, 0.700, 0.505), half3(0.800, 0.750, 0.575), patchy);
    half3 jungle = lerp(half3(0.300, 0.530, 0.330), half3(0.385, 0.600, 0.355), patchy);
    half3 wood = lerp(half3(0.405, 0.580, 0.375), half3(0.525, 0.480, 0.360), smoothstep(0.45, 0.72, patchy) * (0.35 + 0.65 * cover.g));      // moss and grass, and last year's leaves under the trees
    half3 marsh = lerp(half3(0.390, 0.550, 0.420), half3(0.365, 0.430, 0.375), smoothstep(0.5, 0.68, patchy));
    half3 fire = lerp(half3(0.265, 0.250, 0.260), half3(0.360, 0.330, 0.325), patchy);
    half3 isle = lerp(half3(0.455, 0.695, 0.520), half3(0.535, 0.725, 0.535), broad);
    half3 soil = lawn * a.x + farm * a.y + moor * a.z + frost * a.w + canyon * b.x + dunes * b.y + savanna * b.z + jungle * b.w + wood * c.x + marsh * c.y + fire * c.z + isle * c.w;
    soil *= 0.93 + 0.09 * mid + 0.05 * fine;
    // the wind's ripples on open sand
    half sandy = saturate(b.y + b.x * 0.35); soil *= 1 + sandy * 0.055 * sin(dot(p, float2(1.9, 2.9)) + 4 * tn2(p * 0.21) + 2 * mid) * saturate(1.4 - distance(_WorldSpaceCameraPos, ws) * 0.012);
    // rock: grey in the cold and the hills, red and banded in the Red Land, black round the Kiln, mossed in the woods
    half band = tn2(float2(ws.y * 0.42 + 3.0 * tn2(p * 0.012), 3.7)), band2 = tn2(float2(ws.y * 1.9 + 2.0 * tn2(p * 0.03), 8.1)), grain = tn2(float2(dot(p, 0.7), ws.y * 0.9)) * 0.6 + fine * 0.4;
    half3 grey = lerp(half3(0.575, 0.560, 0.565), half3(0.705, 0.690, 0.680), grain);
    half3 red = lerp(lerp(half3(0.655, 0.405, 0.310), half3(0.830, 0.610, 0.480), smoothstep(0.35, 0.65, band)), half3(0.905, 0.760, 0.640), smoothstep(0.70, 0.78, band2) * 0.7);
    half3 black = lerp(half3(0.185, 0.175, 0.190), half3(0.300, 0.280, 0.285), grain);
    half3 warm = lerp(half3(0.600, 0.555, 0.500), half3(0.700, 0.655, 0.600), grain);
    half gw = a.z + a.w, rw = b.x + b.y + b.z * 0.6, bw = c.z, ww = saturate(1 - gw - rw - bw);
    half3 rock = grey * gw + red * rw + black * bw + lerp(warm, half3(0.430, 0.520, 0.350), 0.45 * (b.w + c.x) * smoothstep(0.35, 0.7, patchy)) * ww; rock /= max(gw + rw + bw + ww, 0.2);
    half bare = 1 - smoothstep(0.70, 0.82, n.y + (mid - 0.5) * 0.10 + (fine - 0.5) * 0.04); bare = max(bare, smoothstep(0.35, 0.65, cover.a + (mid - 0.5) * 0.5));
    half3 col = lerp(soil, rock, bare);
    // sand along the beaches (black round the Kiln)
    half3 sand = lerp(half3(0.93, 0.85, 0.68), half3(0.36, 0.34, 0.36), c.z) * (0.93 + 0.08 * mid + 0.05 * fine);
    sand = lerp(sand * half3(0.70, 0.68, 0.70), sand, smoothstep(-1.1, -0.72, ws.y));
    half beach = smoothstep(0.38, 0.58, cover.b + (mid - 0.5) * 0.25) * (1 - bare); beach = max(beach, (1 - smoothstep(-1.02, -0.80, ws.y + (mid - 0.5) * 0.2)) * (1 - bare * 0.6)); col = lerp(col, sand, beach);
    // snow, lying where it can
    half snow = smoothstep(0.40, 0.60, cover.r + (mid - 0.5) * 0.35 + (fine - 0.5) * 0.12) * smoothstep(0.44, 0.60, n.y + (mid - 0.5) * 0.12 + (grain - 0.5) * 0.10);
    // (never plain white: the light and the bloom make it that, and then a snowfield has no shape. Its own blue, long drifts the
    // wind has laid, and the side of every swell that is turned from the sun bluer still, however little it slopes)
    if (snow > 0.002)
    {
        half drift = tn2(float2(dot(p, float2(0.83, 0.56)) * 0.045 + tn2(p * 0.02) * 1.6, dot(p, float2(-0.56, 0.83)) * 0.34 + tn2(p * 0.031 + 4.4) * 2.4)), ripple = tn2(float2(dot(p, float2(0.83, 0.56)) * 0.22, dot(p, float2(-0.56, 0.83)) * 1.9 + 2.2 * tn2(p * 0.11)));
        half near = saturate(1.5 - distance(_WorldSpaceCameraPos, ws) * 0.018), away = dot(n, _MainLightPosition.xyz) - saturate(_MainLightPosition.y) + (drift - 0.5) * 0.16 + (ripple - 0.5) * 0.10 * near;
        half3 white = lerp(half3(0.735, 0.810, 0.915), half3(0.800, 0.865, 0.950), broad);
        white = lerp(white, white * half3(0.70, 0.79, 0.965), smoothstep(0.02, 0.30, -away)); white *= 1 + 0.07 * smoothstep(0.02, 0.22, away) + 0.035 * (drift - 0.5);
        col = lerp(col, white, snow);
    }
    // the bottom of the sea and the lakes, deeper
    return lerp(col, half3(0.52, 0.62, 0.50) * (0.8 + 0.3 * mid), smoothstep(-2.6, -4.5, ws.y));
}
#endif

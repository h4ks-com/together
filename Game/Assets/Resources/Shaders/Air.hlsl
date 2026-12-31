// The air between here and far away, one sum for everything that is drawn out of doors: land, trees, towns, ships, the sea and the glass
// in windows (World/FarAir.cs sets it). Near by it is as good as nothing; a mountain a kilometer off is about a fifth gone, one three
// kilometers off half, and nothing is ever quite gone, so that what stands on the horizon still stands there. Its color is painted, not
// grey: first the blue of the sky overhead, then, further, the light color low in the sky, and toward a low sun the sun's own gold,
// just as the sky behind it has it, so that the last hills go into the sky without a seam. It lies thicker low down, over water and in
// valleys: the feet of the hills go before their tops, and one range stands clear of the next. Rooms have none of it.
#ifndef TG_AIR
#define TG_AIR
#include "Assets/Resources/Shaders/LookCommon.hlsl"
#include "Assets/Resources/Shaders/SkyCommon.hlsl"
float _TgAirClear;      // how much of the painted sky behind it the far air takes on (1 on a clear day, 0 under a veil)
half4 _TgAirNear;       // rgb: its color a kilometer off or so; w: how bright a veil of weather is at this moment
float4 _TgAirFar;       // rgb: its color at the edge of the world; w: the most it ever hides
half4 _TgAirSun;        // rgb: the sun's color in it (nought by a high sun and in bad weather); w: how much more of it there is toward the sun
float4 _TgAirDir;       // xyz: the way to the sun; w: how thick it is, per meter (0: none at all)
float4 _TgAirLay;       // x: how high the sea lies; y, z: one over how high the two layers reach; w: how much thicker the low one makes it
float _TgAirDeep;       // one over how far off its color turns from the near one to the far one
// the weather of the whole land (World/FarWeather.cs): rgb the color the air goes to there, a how much thicker it is than on a fair day
TEXTURE2D(_TgStorm); SAMPLER(sampler_TgStorm); float4 _TgStormAt;      // xy, z: from a place in the world to its place on the picture (z nought: there is none yet); w: how much thicker it is where the eyes are
// the shadows of the clouds one can fly through (World/Clouds.cs)
TEXTURE2D(_TgCloud); SAMPLER(sampler_TgCloud); float4 _TgCloudAt;      // x: how far they have drifted; y: how many there are; z, w: how much light comes between them, and how much less under one
float4 _TgCloudTo;      // xy: how far to the side the sun looks per meter up; z: how high they hang; w: one over how deep they are

// how much of the sun's light comes through the clouds overhead: big soft patches of light and shade that go slowly over the land. Multiply
// the sun's color by it (not its shadow: that one is made hard at the edge in the anime look, and these have no edge)
half tgCloud(float3 ws)
{
    UNITY_BRANCH if (_TgCloudAt.w <= 0) return 1;
    float2 p = ws.xz + _TgCloudTo.xy * max(0, _TgCloudTo.z - ws.y); p.x -= _TgCloudAt.x; float d = distance(ws, _WorldSpaceCameraPos), lod = log2(max(1, d * 0.0006));
    half n = SAMPLE_TEXTURE2D_LOD(_TgCloud, sampler_TgCloud, p / 2600.0, lod).r * 0.5 + SAMPLE_TEXTURE2D_LOD(_TgCloud, sampler_TgCloud, p / 610.0 + 0.37, lod).g * 0.36 + 0.07;
    half shade = smoothstep(-0.12, 0.16, n - (1 - _TgCloudAt.y)) * saturate(1 - (ws.y - _TgCloudTo.z) * _TgCloudTo.w);      // (what stands out above them has the sun)
    return lerp(1 + _TgCloudAt.z - shade * _TgCloudAt.w, 1, tgRoomAt(ws));
}

// The light of the fireworks on what is under them (Fireworks/Sky.cs): the six largest things in the sky, each a wide soft lamp. It comes and goes as
// slowly as they do, and all of it together is held under one measure there.
float _TgFireN; float4 _TgFireAt[6]; float4 _TgFireColor[6];
half3 tgFire(float3 ws, half3 n)
{
    UNITY_BRANCH if (_TgFireN < 0.5) return 0;
    float3 sum = 0; for (int i = 0; i < 6; i++) { float3 d = _TgFireAt[i].xyz - ws; float q = dot(d, d) + 400; sum += _TgFireColor[i].rgb * (saturate(dot(n, d * rsqrt(q)) * 0.6 + 0.4) / (1 + q / 78000)); }
    return min(sum * 0.30, 0.6) * (1 - tgRoomAt(ws));
}
// and lying on the water: a long soft road under each, as wide as the waves are rough
half3 tgFireRoad(float3 ws, half3 n, half3 v)
{
    UNITY_BRANCH if (_TgFireN < 0.5) return 0;
    float3 r = reflect(-(float3)v, normalize(float3(n.x * 0.35, 1, n.z * 0.35))), sum = 0; float2 rh = r.xz * rsqrt(max(dot(r.xz, r.xz), 1e-5));
    for (int i = 0; i < 6; i++) { float3 d = _TgFireAt[i].xyz - ws; float far = length(d.xz) + 1, side = dot(rh, float2(-d.z, d.x)) / far, up = (r.y - d.y * rsqrt(dot(d, d) + 1)); sum += _TgFireColor[i].rgb * (exp(-side * side * 42) * exp(-up * up * 5.5) * step(0, dot(rh, d.xz)) * smoothstep(3400, 1200, far)); }
    return min(sum * 0.55, 0.9);
}

// how much of a layer there is on the way from one height to another (heights in its own measure)
float tgAirLayer(float a, float b) { float e = b - a; return abs(e) < 0.02 ? exp(-0.5 * (a + b)) : (exp(-a) - exp(-b)) / e; }

// its color there, and how much of what stands there it hides
half4 tgAirAt(float3 ws)
{
    if (_TgAirDir.w <= 0) return half4(0, 0, 0, 0);
    float3 r = ws - _WorldSpaceCameraPos; float d = max(length(r), 0.001);
    float a = max(0, _WorldSpaceCameraPos.y - _TgAirLay.x), b = max(0, ws.y - _TgAirLay.x);
    float thick = tgAirLayer(a * _TgAirLay.y, b * _TgAirLay.y) + _TgAirLay.w * tgAirLayer(a * _TgAirLay.z, b * _TgAirLay.z);
    // (the same glow as the sky has round a low sun: SkyCommon.hlsl)
    // (near by, the weather where one is; further off, that of the places looked at and looked through)
    float bad = _TgStormAt.w; half4 veil = 0;
    UNITY_BRANCH if (d > 150 && _TgStormAt.z > 0)
    {
        half4 there = SAMPLE_TEXTURE2D_LOD(_TgStorm, sampler_TgStorm, ws.xz * _TgStormAt.z + _TgStormAt.xy, 0), way = SAMPLE_TEXTURE2D_LOD(_TgStorm, sampler_TgStorm, (_WorldSpaceCameraPos.xz + r.xz * 0.55) * _TgStormAt.z + _TgStormAt.xy, 0);
        half far = smoothstep(150, 900, d), more = (there.a + way.a) * 0.375; bad = lerp(bad, bad * 0.25 + more, far);
        veil = half4((there.rgb * there.a + way.rgb * way.a) / max(there.a + way.a, 0.01) * _TgAirNear.w, 0.55 * more / (more + 1.5) * far);
    }
    thick *= 1 + bad;
    half s = saturate(dot(r / d, _TgAirDir.xyz)), s2 = s * s, s4 = s2 * s2, s8 = s4 * s4;
    half glow = s8 * s8 * s8 * 0.18 + s8 * s2 * 0.16 + s4 * 0.06 + s2 * 0.05;
    // (from half a kilometer on it gathers faster than it would: near things stay clear, and each range of hills stands off from the one behind it)
    float gone = d * (1 + 0.85 * smoothstep(500, 3000, d));
    half hides = (1 - exp(-gone * _TgAirDir.w * thick * (1 + glow * _TgAirSun.w))) * _TgAirFar.w * (1 - tgRoomAt(ws));
    half3 c = lerp(_TgAirNear.rgb, (half3)_TgAirFar.rgb, 1 - exp(-d * _TgAirDeep)) + _TgAirSun.rgb * glow;
    UNITY_BRANCH if (_TgSkyRich > 0.001 && d > 250) c = lerp(c, tgSkyAir(r / d), saturate(_TgSkyRich) * _TgAirClear * (1 - exp(-d * _TgAirDeep)) * smoothstep(250, 900, d));
    c = lerp(c, veil.rgb, veil.a);
    return half4(c, hides);
}
half3 tgAir(half3 c, float3 ws) { half4 a = tgAirAt(ws); return lerp(c, a.rgb, a.a); }
// the same for what lets things through and is already multiplied by how solid it is (water, glass)
half3 tgAirOver(half3 c, half solid, float3 ws) { half4 a = tgAirAt(ws); return lerp(c, a.rgb * solid, a.a); }
#endif

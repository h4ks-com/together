// Together: what glows of itself in the night, one sum for all who draw it (World/Wonder.cs): moss, mushrooms and the paler flowers of the old
// woods from an hour after sunset till dawn, and the sea where a wave breaks or a swimmer stirs it. Everything in it is a wide soft patch, comes over
// many seconds, and swells and sinks as slowly as somebody asleep breathes. Nothing in it is a point.
#ifndef TG_WONDER_GLOW
#define TG_WONDER_GLOW
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
TEXTURE2D(_TgLie);        // how the land lies round here, every 8 m: r the ground (or the water over it), g the top of the mist (both over _TgLieHow.x), b how much mist gathers, a: over nought the warmth of houses, under it old wood
float4 _TgLieAt;          // xy: its corner; z: one over how wide it is; w: 1 when there is one
TEXTURE2D(_TgNear);       // the ground (or water) close by, every 2 m
float4 _TgNearAt;         // the same for that
float4 _TgLieHow;         // x: what the heights are over; y: the same for the close one
float4 _TgWonderNight;    // x: how much the old woods glow; y: how much the sea does; z: lamps and windows; w: how damp the air is
#define TG_WAKES 24
float4 _TgWakes[TG_WAKES];      // where the sea was stirred: x, z, how wide, how bright

float4 tgLie(float2 xz)
{
    float2 u = (xz - _TgLieAt.xy) * _TgLieAt.z; UNITY_BRANCH if (_TgLieAt.w < 0.5) return float4(0, -1000, 0, 0);
    float2 e = abs(xz - _WorldSpaceCameraPos.xz); float in_ = 1 - smoothstep(560.0, 820.0, max(e.x, e.y));
    float4 l = SAMPLE_TEXTURE2D_LOD(_TgLie, sampler_LinearClamp, u, 0); return float4(l.rg, l.ba * in_);
}
// how high the ground lies at a spot close by
float tgNearGround(float2 xz, float els)
{
    float2 u = (xz - _TgNearAt.xy) * _TgNearAt.z; float g = els; if (_TgNearAt.w > 0.5) g = SAMPLE_TEXTURE2D_LOD(_TgNear, sampler_LinearClamp, u, 0).r + _TgLieHow.y; return g;
}

float tgW2(float2 p)
{
    float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); float4 h = frac(sin(float4(dot(i, float2(127.1, 311.7)), dot(i + float2(1, 0), float2(127.1, 311.7)), dot(i + float2(0, 1), float2(127.1, 311.7)), dot(i + 1, float2(127.1, 311.7)))) * 43758.5453);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}
// how much of the old woods' light there is at a spot (it gathers in drifts), and its color there
float tgOldWood(float2 xz)
{
    UNITY_BRANCH if (_TgWonderNight.x < 0.003) return 0;
    float old = saturate(-tgLie(xz).a); UNITY_BRANCH if (old < 0.01) return 0;
    float drift = smoothstep(0.30, 0.68, tgW2(xz / 19.0) * 0.7 + tgW2(xz / 7.3 + 31) * 0.3), breath = 0.86 + 0.14 * sin(_Time.y * 0.42 + tgW2(xz / 11.0 + 7) * 12.0);
    return old * drift * breath * _TgWonderNight.x;
}
half3 tgWoodHue(float2 xz) { float k = tgW2(xz / 31.0 + 11); return lerp(half3(0.10, 0.80, 0.62), lerp(half3(0.16, 0.48, 0.95), half3(0.58, 0.32, 0.95), smoothstep(0.55, 0.8, k)), smoothstep(0.32, 0.55, k)); }

// for the flowers and small things underfoot: what one gives off. own: its color; up: how far up its plant (nought at the root)
half3 tgNightBloom(half3 own, float3 ws, half up)
{
    float g = tgOldWood(ws.xz); UNITY_BRANCH if (g < 0.004) return 0;
    half petal = saturate((max(own.r, own.b) - own.g * 0.92) * 5.0 / max(max(own.r, own.b), 0.05)), most = max(max(own.r, own.g), max(own.b, 0.05));
    float far = 1 - smoothstep(28.0, 60.0, distance(ws, _WorldSpaceCameraPos));      // (further off a flower is a dot: there only the moss under it shines)
    return lerp(tgWoodHue(ws.xz) * 0.055 * up, lerp(own / most, tgWoodHue(ws.xz), 0.45) * 0.62, petal * up) * (g * far);
}
// for the ground (and stones, and the feet of trunks): moss that glows in wide soft patches. n: which way it faces
half3 tgMossGlow(float3 ws, half3 n)
{
    float g = tgOldWood(ws.xz); UNITY_BRANCH if (g < 0.004) return 0;
    float p = tgW2(ws.xz / 2.1 + ws.y * 0.3), q = tgW2(ws.xz / 0.61 + 17), far = distance(ws, _WorldSpaceCameraPos); q = lerp(q, 0.5, smoothstep(12.0, 40.0, far)); p = lerp(p, 0.55, smoothstep(50.0, 130.0, far));
    return tgWoodHue(ws.xz) * (smoothstep(0.30, 0.82, p * 0.8 + q * 0.2) * smoothstep(-0.1, 0.6, n.y) * (1 - smoothstep(45.0, 115.0, far)) * g * 0.20);
}
// for the sea: living light where it is stirred. foam: how much this spot breaks or foams just now, 0 to 1 (as soft as the caller can say it);
// add what it gives to the water's color after its light
half3 tgSeaFire(float3 ws, half foam)
{
    UNITY_BRANCH if (_TgWonderNight.y < 0.003) return 0;
    float t = _Time.y, w = 0;
    for (int i = 0; i < TG_WAKES; i++) { float4 k = _TgWakes[i]; if (k.w <= 0.001) continue; float2 e = ws.xz - k.xy; float q = saturate(1 - dot(e, e) / (k.z * k.z)); w += k.w * q * q; }
    // (it lies in soft skeins that drift, not in sparks)
    float skein = tgW2(ws.xz / 1.7 + float2(t * 0.05, -t * 0.04)) * 0.6 + tgW2(ws.xz / 0.7 - float2(t * 0.06, t * 0.03) + 9) * 0.4, far = distance(ws, _WorldSpaceCameraPos); skein = lerp(smoothstep(0.22, 0.85, skein), 0.45, smoothstep(14.0, 60.0, far));
    float bay = 0.35 + 0.65 * tgW2(ws.xz / 140.0 + 3), much = min(w, 1.2) * (0.35 + 0.9 * skein) + foam * (0.25 + 0.75 * skein) * 0.5 * bay * (1 - smoothstep(120.0, 420.0, far));
    return lerp(half3(0.03, 0.28, 0.75), half3(0.12, 0.92, 0.86), saturate(much)) * (much * 0.55 * _TgWonderNight.y);
}
#endif

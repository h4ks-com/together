// The town's shared light: the same soft painted light as the rest of the game, and the air between here and far away.
#ifndef TG_TOWN_LIGHT
#define TG_TOWN_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SkyCommon.hlsl"
half4 _TgAmbient, _TgTownFar, _TgTownGlow;      // the mood's fill; the colour distance goes; lit windows and lamps
float _TgTownHaze, _TgTownLit;                  // how thick the air is (per metre); what share of windows are lit
// the look on this computer (World/Looks.cs), all nought in Painted: x more or less wrap of light round a shape, y more or
// less violet in the shade, z a higher ceiling on bright light, w more or less of the far distance hidden by air;
// _TgLook2: x the violet in creases and contact shadows turned grey, y glass and wet stone mirror the real sky
half4 _TgLook, _TgLook2;
// what the painted look tints contact shadow and creases, and the same turned a neutral grey as the look asks
half3 lookShadeTint(half3 painted) { return lerp(painted, dot(painted, half3(0.3333, 0.3333, 0.3333)).xxx, _TgLook2.x); }
// a colour written the way a screen shows it, as light (every colour typed in or painted on a corner of a mesh needs this)
half3 srgb(half3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
// the same brushwork as the rest of the game (Painted.shader), so the two meet without a line
float tg_hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float tg_noise(float3 x)
{
    float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(tg_hash(i), tg_hash(i + float3(1, 0, 0)), f.x), lerp(tg_hash(i + float3(0, 1, 0)), tg_hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(tg_hash(i + float3(0, 0, 1)), tg_hash(i + float3(1, 0, 1)), f.x), lerp(tg_hash(i + float3(0, 1, 1)), tg_hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}
float townBrush(float3 p, float scale, float paint)
{
    float n = tg_noise(p * scale) * 0.6 + tg_noise(p * scale * 2.7 + 11.3) * 0.4;
    return lerp(1.0 - paint * 1.2, 1.0 + paint, (smoothstep(0.36, 0.42, n) + smoothstep(0.58, 0.64, n)) * 0.5);
}
float th2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.y); }
float tn2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(th2(i), th2(i + float2(1, 0)), f.x), lerp(th2(i + float2(0, 1)), th2(i + float2(1, 1)), f.x), f.y); }
half3 townDiffuse(Light l, half3 n) { half w = max(0, 0.45 + _TgLook.x); return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate((dot(n, l.direction) + w) / (1 + w))); }
half3 townLight(float3 ws, half3 n, float4 cs)
{
    half3 light = SampleSH(n) + _TgAmbient.rgb;
    light += townDiffuse(GetMainLight(TransformWorldToShadowCoord(ws), ws, half4(1, 1, 1, 1)), n);
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    InputData inputData = (InputData)0; inputData.positionWS = ws; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(cs); inputData.positionCS = cs;
    LIGHT_LOOP_BEGIN(count)
        light += townDiffuse(GetAdditionalLight(lightIndex, ws, half4(1, 1, 1, 1)), n);
    LIGHT_LOOP_END
#endif
    half lum = dot(light, half3(0.2126, 0.7152, 0.0722));
    light = lerp(light, light * half3(0.86, 0.80, 1.06), saturate(1 - lum * 1.6) * 0.05 * max(0, 1 + _TgLook.y));
    return min(light, half3(1.55, 1.5, 1.42) * (1 + _TgLook.z));
}
half3 townAir(half3 c, float3 ws)
{
    float d = distance(_WorldSpaceCameraPos, ws);
    float low = exp(-max(0, (ws.y + _WorldSpaceCameraPos.y) * 0.5) * 0.004);      // thinner up high
    return lerp(c, _TgTownFar.rgb, (1 - exp(-d * _TgTownHaze * low)) * (0.9 + _TgLook.w));
}
// the real sky of the moment in a mirror-like surface (the look's live sky: World/LookRig.cs), clouds drifting and all
half3 townRealSky(half3 r, half rough) { return tgSkyMirrored(r, rough); }
#endif

// The town's shared light: the same soft painted light as the rest of the game, and the air between here and far away.
#ifndef TG_TOWN_LIGHT
#define TG_TOWN_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
half4 _TgAmbient, _TgTownFar, _TgTownGlow;      // the mood's fill; the colour distance goes; lit windows and lamps
float _TgTownHaze, _TgTownLit;                  // how thick the air is (per metre); what share of windows are lit
float th2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.y); }
float tn2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(th2(i), th2(i + float2(1, 0)), f.x), lerp(th2(i + float2(0, 1)), th2(i + float2(1, 1)), f.x), f.y); }
half3 townDiffuse(Light l, half3 n) { return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate((dot(n, l.direction) + 0.45) / 1.45)); }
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
    light = lerp(light, light * half3(0.86, 0.80, 1.06), saturate(1 - lum * 1.6) * 0.05);
    return min(light, half3(1.55, 1.5, 1.42));
}
half3 townAir(half3 c, float3 ws)
{
    float d = distance(_WorldSpaceCameraPos, ws);
    float low = exp(-max(0, (ws.y + _WorldSpaceCameraPos.y) * 0.5) * 0.004);      // thinner up high
    return lerp(c, _TgTownFar.rgb, (1 - exp(-d * _TgTownHaze * low)) * 0.9);
}
#endif

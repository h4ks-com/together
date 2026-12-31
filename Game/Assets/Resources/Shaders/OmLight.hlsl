// The light in the sky town (World/SkyTown.cs). It hangs in a room inside a cloud, so its light comes from the cloud's own walls all
// round, brighter from above, and from the sun only as far as the sun finds its way in: how far, the cloud's own shape says (_OmLit,
// worked out beforehand: Art/world/towns/overmorrow_cloud.py).
#ifndef TG_OM_LIGHT
#define TG_OM_LIGHT
#include "TownLight.hlsl"
#include "OpenHome.hlsl"
TEXTURE3D(_OmLit); SAMPLER(sampler_OmLit);
float4 _OmLo, _OmSize, _OmSunDir;               // the bank's box in the world; where the sun is
half4 _OmLight, _OmShade, _OmDeep, _OmSun, _OmFar;      // the cloud in the light, in the shade, in its depths; the sun's color; where distance goes
float _OmClock; half _OmVeil;      // (how much of the see-through things gets through the cloud to whoever looks: they are drawn after it)

// what of the sun's light gets to a place, and how open to the sky it is
half2 omReach(float3 ws)
{
    half4 l = SAMPLE_TEXTURE3D_LOD(_OmLit, sampler_OmLit, (ws - _OmLo.xyz) / _OmSize.xyz, 0); half3 c = (l.gba * 255 - 128) / 127;
    half s = saturate(l.r + dot(c, _OmSunDir.xyz)); return half2(smoothstep(0.03, 0.75, s), sqrt(saturate(l.r + 0.8 * c.y)));
}
// the walls round about, as light on whatever faces that way
half3 omSurround(half3 n, half open)
{
    half up = n.y * 0.5 + 0.5; half3 high = lerp(_OmShade.rgb, _OmLight.rgb, 0.45 + 0.35 * open), low = lerp(_OmDeep.rgb, _OmShade.rgb, 0.45);
    return lerp(low, high, up) * (0.72 + 0.25 * open) + _TgAmbient.rgb * 0.35;
}
// the same walls in a mirror
half3 omMirror(half3 r, half2 reach)
{
    half3 c = lerp(_OmDeep.rgb, lerp(_OmShade.rgb, _OmLight.rgb, 0.5), smoothstep(-0.75, 0.85, r.y)); half s = saturate(dot(r, _OmSunDir.xyz));
    return c + _OmSun.rgb * (pow(s, 5) * 0.22 + pow(s, 60) * 1.2 * reach.x);
}
half3 omLit(float3 ws, half3 n, float4 cs, half2 reach, out half3 sun)
{
    half3 light = omSurround(n, reach.y) * tgCelShade(); Light m = GetMainLight(TransformWorldToShadowCoord(ws + n * 0.16), ws, half4(1, 1, 1, 1));      // (felt for a little off the skin: at the edge of its own shade a round thing had a torn line)
     sun = m.color * m.shadowAttenuation * reach.x; light += townDiffuse(m, n) * reach.x;
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    InputData inputData = (InputData)0; inputData.positionWS = ws; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(cs); inputData.positionCS = cs;
    LIGHT_LOOP_BEGIN(count)
        light += townDiffuse(GetAdditionalLight(lightIndex, ws, half4(1, 1, 1, 1)), n);
    LIGHT_LOOP_END
#endif
    return min(light, half3(1.55, 1.5, 1.45) * (1 + _TgLook.z));
}
// the colors that run over mother of pearl as one looks at it more and more from the side
half3 omPearl(half f)
{
    half3 a = half3(0.976, 0.931, 0.924); half3 c = lerp(a, half3(0.940, 0.855, 0.922), smoothstep(0.0, 0.34, f)); c = lerp(c, half3(0.975, 0.760, 0.791), smoothstep(0.34, 0.52, f));
    c = lerp(c, half3(1.0, 0.880, 0.645), smoothstep(0.52, 0.66, f)); c = lerp(c, half3(0.716, 0.905, 0.807), smoothstep(0.66, 0.80, f)); return lerp(c, half3(0.597, 0.723, 0.965), smoothstep(0.80, 1.0, f));
}
half4 omVeil(half4 c) { return c * _OmVeil; }
half omNight() { return saturate(max(_TgTownGlow.r, max(_TgTownGlow.g, _TgTownGlow.b)) * 0.85); }
half3 omAir(half3 c, float3 ws) { float d = distance(_WorldSpaceCameraPos, ws); return lerp(c, _OmFar.rgb, (1 - exp(-d * 0.0011)) * 0.8); }
#endif

// The sun's shadow as it is seen in a room (after Lighting.hlsl and LookCommon.hlsl): the shadow map itself, so a pool of sun has the window's true shape, its bars
// and what stands in the way; softer the further it lies from its window; and full, where out of doors a share of the sun is let through every shadow.
#ifndef TG_ROOM_SUN
#define TG_ROOM_SUN
half tgRoomShadow(float3 ws, half given)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    UNITY_BRANCH if (tgr_i >= 0 && tgr_in * _TgDaz.w > 0.001)
    {
        // how far the light has come from the window it fell in by
        float3 sun = _MainLightPosition.xyz; float come = 1.0;
        for (int i = 0; i < (int)_TgWinN; i++)
        {
            float3 in_ = _TgWinIn[i].xyz, d = _TgWinAt[i].xyz - ws; float to = dot(sun, in_); if (to > -0.02) continue; float t = dot(d, in_) / to; if (t <= 0) continue;
            float3 o = sun * t - d; if (abs(dot(o, float3(in_.z, 0, -in_.x))) < _TgWinIn[i].w + 0.25 && abs(o.y) < _TgWinColor[i].w + 0.3) { come = t; break; }
        }
        float wide = clamp(come * 0.016 * _TgRmSun.y, 0.010, 0.085); float3 a = normalize(cross(sun, abs(sun.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0))), b = cross(sun, a);
    #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        half c = ComputeCascadeIndex(ws);
    #else
        half c = 0;
    #endif
        half sum = 0;
        UNITY_LOOP for (int k = 0; k < 24; k++)
        {
            float r = sqrt((k + 0.5) / 24.0) * wide, si, co; sincos(k * 2.399963, si, co); float3 q = mul(_MainLightWorldToShadow[c], float4(ws + a * (r * co) + b * (r * si), 1)).xyz;
            sum += (q.z <= 0.0 || q.z >= 1.0) ? 1.0 : SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, q);
        }
        return lerp(given, sum / 24.0, tgr_in * _TgDaz.w);
    }
#endif
    return given;
}
#endif

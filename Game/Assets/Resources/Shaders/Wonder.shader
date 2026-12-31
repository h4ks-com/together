// Together: light one can see in the air (World/Wonder.cs): mist lying in the valleys and over water, blue until the sun comes over the hill and
// gold where it does; soft shafts of sun between trees and houses; the round glow of a lamp in damp air; the breath of lit houses and of old woods
// at night; and the foot of a rainbow over the land. Six small steps: how far one sees (a quarter as fine as the picture), the shadows made soft,
// the hills' shadows, the walk through the air, evened out, and laid over the picture to the exact edge of everything in it.
// There is no chance in it from one picture to the next and nothing is kept of the last: what stands still looks still.
Shader "Hidden/Together/Wonder"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "Assets/Resources/Shaders/Air.hlsl"
    #include "Assets/Resources/Shaders/Wind.hlsl"
    #include "Assets/Resources/Shaders/WonderGlow.hlsl"
    #include "Assets/Resources/Shaders/SkyWonder.hlsl"
    float4 _AirMist;       // x: how much mist; y: how strong the shafts are; z: how strong the lamps' glow; w: how much of the sun gets into mist
    float4 _AirSize;       // xy: the small picture's size in dots; zw: the whole one's
    float4 _AirRay0, _AirRayX, _AirRayY;      // from the eye to the corner the picture's own measure begins at, at one meter, and its two sides
    float4 _AirAhead;      // xyz: the way one looks
    float4 _AirMistColor, _AirWarm;           // the mist's own color out of the sun; the color of lit houses
    #define HALOS 24
    float4 _HaloAt[HALOS], _HaloColor[HALOS]; float _HaloN;
    // the way from the eye through a spot of the picture, one meter deep
    float3 rayAt(float2 uv) { return _AirRay0.xyz + _AirRayX.xyz * uv.x + _AirRayY.xyz * uv.y; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass { Name "Deep 1"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment deep
            #define DOTS 1
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Deep 2"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment deep
            #define DOTS 2
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Deep 4"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment deep
            #define DOTS 4
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Deep 8"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment deep
            #define DOTS 8
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Soft shadows"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment soften
            Texture2D<float> _ShadowRaw; float4 _ShadowSize;      // its size in dots
            // the mean of how near the light things stand, and of its square, over a patch some 15 to 40 cm wide: a shadow's edge as soft as air makes it
            float2 soften(Varyings i) : SV_Target
            {
                float2 tile = _ShadowSize.xy * 0.5, at = i.texcoord * _ShadowSize.xy, which = min(floor(at / tile), 1), lo = which * tile + 1, hi = (which + 1) * tile - 2; if (_ShadowSize.z < 1.5) { lo = 1; hi = _ShadowSize.xy - 2; which = 0; }
                float apart = which.y < 0.5 ? (which.x < 0.5 ? 7 : 4) : 2; if (_ShadowSize.z < 1.5) apart = 3; float2 m = 0;
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                {
                    float z = _ShadowRaw.Load(int3((int2)clamp(at + (float2(x, y) - 1.5) * apart, lo, hi), 0)).r;
                #if !UNITY_REVERSED_Z
                    z = 1 - z;
                #endif
                    m += float2(z, z * z);
                }
                return m / 16;
            }
            ENDHLSL
        }
        Pass { Name "Hills' shadows"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment hills
            // how high the shadow of the hills toward the sun reaches at each spot of the map of the land
            float hills(Varyings i) : SV_Target
            {
                float3 s = _MainLightPosition.xyz; float flat_ = max(length(s.xz), 1e-3), up = s.y / flat_; float2 way = s.xz / flat_ * _TgLieAt.z; float o = -2000, go = 26;
                for (int k = 0; k < 26; k++) { float2 u = i.texcoord + way * go; float in_ = all(u > 0) && all(u < 1); o = max(o, lerp(-2000, SAMPLE_TEXTURE2D_LOD(_TgLie, sampler_LinearClamp, u, 0).r - up * go, in_)); go *= 1.155; }
                return o;
            }
            ENDHLSL
        }
        Pass { Name "Through the air"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment walk
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            TEXTURE2D(_AirDeep); TEXTURE2D(_AirShade); TEXTURE2D(_AirHills); TEXTURE3D(_AirPuffs); float4 _AirShadeHow;      // xy: one dot of the soft shadows; z: 1 when there are any
            #define STEPS 34
            // how much of the sun comes to a spot past what stands near by
            float sunTo(float3 ws, float d)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float2 lo = 0, hi = 1; int c = 0;
            #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                c = (int)ComputeCascadeIndex(ws); if (c > 3) return 1; lo = float2(c & 1, c >> 1) * 0.5; hi = lo + 0.5;
            #endif
                float3 p = mul(_MainLightWorldToShadow[c], float4(ws, 1)).xyz;
            #if !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (any(p.xy < 0) || any(p.xy > 1)) return 1;
            #endif
            #if !UNITY_REVERSED_Z
                p.z = 1 - p.z;
            #endif
                if (p.z <= 0 || p.z >= 1) return 1;
                float2 m = SAMPLE_TEXTURE2D_LOD(_AirShade, sampler_LinearClamp, clamp(p.xy, lo + _AirShadeHow.xy, hi - _AirShadeHow.xy), 0).rg; float e = m.x - p.z - 0.0004;      // (nearer the light is more)
                float v = max(m.y - m.x * m.x, 2e-7), k = e <= 0 ? 1 : smoothstep(0.22, 1.0, v / (v + e * e)); return lerp(k, 1, smoothstep(120.0, 160.0, d));
            #else
                return 1;
            #endif
            }
            struct Two { float4 near_ : SV_Target0; float4 far_ : SV_Target1; };
            Two walk(Varyings i)
            {
                float2 deep = SAMPLE_TEXTURE2D_LOD(_AirDeep, sampler_PointClamp, i.texcoord, 0).rg; float3 ray = rayAt(i.texcoord), eye = _WorldSpaceCameraPos; float long_ = length(ray); float3 d = ray / long_;
                float zn = deep.x * long_, zf = deep.y * long_, end = min(zf, _AirMist.x > 0.002 ? 760.0 : 125.0);
                int2 q = (int2)i.positionCS.xy & 3; static const float D[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; float jit = (D[q.y * 4 + q.x] + 0.5) / 16.0;
                half3 sun = _MainLightColor.rgb; float to = dot(d, _MainLightPosition.xyz), g = to * 0.5 + 0.5; g *= g; float ahead = 0.20 + 1.25 * g * g * g, wide = 0.45 + 0.55 * g * g;
                float cloud = tgCloud(eye + d * min(zf, 45.0)), cloudFar = tgCloud(eye + d * min(zf, 260.0));
                float3 cn = 0, cf = 0; float tn = 1, tf = 1; float2 wn = 0, wf = 0, ln = 0, lf = 0; float was = 0; float warmN = 0, warmF = 0; float3 oldN = 0, oldF = 0;
                [loop] for (int k = 0; k < STEPS; k++)
                {
                    float a = (k + 1.0) / STEPS, next = end * a * a, dt = next - was, t = was + dt * jit, inN = saturate((zn - was) / max(dt, 1e-4)); float3 ws = eye + d * t; was = next;
                    float room = 1 - tgRoomAt(ws), sh = _AirShadeHow.z > 0.5 && t < 160 ? sunTo(ws, t) : 1;
                    // shafts: the sun near by, wherever some of the way is lit and some is not
                    float w = dt * exp(-t / 46.0) * room * (1 - smoothstep(90.0, 122.0, t)); wf.x += w; lf.x += w * sh; wn.x += w * inN; ln.x += w * sh * inN;
                    float4 lie = tgLie(ws.xz); float over = ws.y - _TgLieHow.x, ground = over - lie.r;
                    // mist: a pool with a level top, thinner toward it, in slow billows
                    float mist = 0;
                    UNITY_BRANCH if (_AirMist.x > 0.002 && lie.b > 0.004 && over < lie.g + 7)
                    {
                        float3 u = ws / float3(74, 31, 74) - float3(_TgGustAt.x * 1.1, _Time.y * 0.0022, _TgGustAt.y * 1.1); float lod = log2(max(1, t / 90.0));
                        float puff = SAMPLE_TEXTURE3D_LOD(_AirPuffs, sampler_LinearRepeat, u, lod).r * 0.66 + SAMPLE_TEXTURE3D_LOD(_AirPuffs, sampler_LinearRepeat, u * 2.7 + 0.31, lod + 1).r * 0.34;
                        float top = lie.g + (puff - 0.5) * 9.0, in_ = smoothstep(0.0, 5.5, top - over) * smoothstep(-2.0, -0.5, ground); mist = in_ * lie.b * (0.35 + 1.3 * smoothstep(0.25, 0.8, puff)) * _AirMist.x * 0.024 * room;
                        mist *= smoothstep(1.0, 14.0, t);      // (none before one's very eyes)
                    }
                    UNITY_BRANCH if (mist > 1e-6)
                    {
                        float hill = smoothstep(-5.0, 9.0, over - SAMPLE_TEXTURE2D_LOD(_AirHills, sampler_LinearClamp, (ws.xz - _TgLieAt.xy) * _TgLieAt.z, 0).r);
                        float3 c = _AirMistColor.rgb * (0.86 + 0.14 * saturate((over - lie.r) * 0.1)) + sun * (lerp(sh, 1, smoothstep(130.0, 170.0, t)) * hill * cloudFar * ahead * _AirMist.w);
                        float hide = 1 - exp(-mist * dt); cf += c * (tf * hide); tf *= 1 - hide; float hn = 1 - exp(-mist * dt * inN); cn += c * (tn * hn); tn *= 1 - hn;
                    }
                    // the night's own: the breath of warm windows, and of the old woods
                    UNITY_BRANCH if (_TgWonderNight.x + _TgWonderNight.z > 0.004 && ground < 26)
                    {
                        float low = exp(-max(ground, 0) / 6.5) * dt * room * exp(-t / 260.0) * smoothstep(2.0, 16.0, t); float warm = saturate(lie.a) * _TgWonderNight.z * low; warmF += warm; warmN += warm * inN;
                        UNITY_BRANCH if (lie.a < -0.01 && _TgWonderNight.x > 0.004) { float3 o = tgWoodHue(ws.xz) * (tgOldWood(ws.xz) * low); oldF += o; oldN += o * inN; }
                    }
                }
                // (a field in the full sun has no shafts, nor has a room without any)
                float2 part = float2(1 - ln.x / max(wn.x, 1e-3), 1 - lf.x / max(wf.x, 1e-3)); float2 shaft = float2(ln.x, lf.x) * smoothstep(0.04, 0.42, part) * (_AirMist.y * wide * cloud * 0.0105); cn += sun * shaft.x; cf += sun * shaft.y;
                cn += _AirWarm.rgb * (warmN * 0.0016) + oldN * 0.0024; cf += _AirWarm.rgb * (warmF * 0.0016) + oldF * 0.0024;
                // the round glow of a lamp in the damp: how much of its light the way through the air catches
                for (int h = 0; h < (int)_HaloN; h++)
                {
                    float3 to_ = _HaloAt[h].xyz - eye; float b = dot(to_, d), off = dot(to_, to_) - b * b, r = _HaloAt[h].w; if (off > r * r || b < -r) continue;
                    float win = 1 - off / (r * r), H = sqrt(max(off, 0) + 0.05 + b * b * 0.00012), back = atan(b / H); float2 lit = (atan((float2(zn, zf) - b) / H) + back) / H; win *= win * (1 - 0.65 * tgRoomAt(_HaloAt[h].xyz));
                    cn += _HaloColor[h].rgb * (lit.x * win * smoothstep(-0.3, 0.5, zn - b + r * 0.5)); cf += _HaloColor[h].rgb * (lit.y * win * smoothstep(-0.3, 0.5, zf - b + r * 0.5));
                }
                Two o; o.near_ = float4(tgSafe(cn), saturate(tn)); o.far_ = float4(tgSafe(cf), saturate(tf)); return o;
            }
            ENDHLSL
        }
        Pass { Name "Evened out"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment even
            TEXTURE2D(_AirDeep); TEXTURE2D(_AirA); TEXTURE2D(_AirB);
            struct Two { float4 near_ : SV_Target0; float4 far_ : SV_Target1; };
            // four by four, just as the steps were set off against each other, and only with dots as far away
            Two even(Varyings i)
            {
                int2 p = (int2)i.positionCS.xy, m = (int2)_AirSize.xy - 1; float2 z = LOAD_TEXTURE2D(_AirDeep, p).rg, all_ = 0; float4 a = 0, b = 0;
                for (int y = -2; y < 2; y++) for (int x = -2; x < 2; x++)
                {
                    int2 q = p + int2(x, y); q = min(max(q, -q), 2 * m - q); float2 e = abs(LOAD_TEXTURE2D(_AirDeep, q).rg - z) / (z * 0.06 + 0.25), w = 1e-3 + exp(-e * e);
                    a += LOAD_TEXTURE2D(_AirA, q) * w.x; b += LOAD_TEXTURE2D(_AirB, q) * w.y; all_ += w;
                }
                Two o; o.near_ = a / all_.x; o.far_ = b / all_.y; return o;
            }
            ENDHLSL
        }
        Pass { Name "Laid over 1" Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment lay
            #define DOTS 1
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Laid over 2" Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment lay
            #define DOTS 2
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Laid over 4" Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment lay
            #define DOTS 4
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
        Pass { Name "Laid over 8" Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment lay
            #define DOTS 8
            #include "WonderDepth.hlsl"
            ENDHLSL
        }
    }
}

// Together: sun rays, the anime look's shafts of light streaming from the sun through the gaps between roofs, trees and
// clouds (World/SunRays.cs). The open sky round the sun is picked out small, smeared out along lines from the sun in two
// goes, and added over the picture in the sun's colour, with a soft lens flare. How open the sun is and how bright it stands
// there is kept in a picture of one point that follows slowly (pass 3), and everything else goes by that: what passes before
// the sun never makes the light pulse. Drawn only in the anime look; Painted never runs it.
Shader "Hidden/Together/SunRays"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _RaySun;             // xy: where the sun is on the picture (the camera's viewport, bottom left 0,0, as full-screen
                                    // passes see it: URP's SSAO makes the same assumption), z: how far each go smears toward it
        half4 _RayTint;             // the sun's colour times how strong
        half4 _RayFlare;            // the same for the lens flare
        TEXTURE2D(_RaySeen);        // one point, slow to follow: x how open the sun is, y how bright, times x
        half2 SunSeen() { half2 s = LOAD_TEXTURE2D(_RaySeen, int2(0, 0)).xy; return half2(s.x, s.y / max(s.x, 0.001)); }

        float2 SunUV() { return _RaySun.xy; }

        bool IsSky(float2 uv)
        {
            float raw = SampleSceneDepth(uv);
        #if UNITY_REVERSED_Z
            return raw <= 1e-6;
        #else
            return raw >= 1.0 - 1e-6;
        #endif
        }
        half Disc(float2 p, float r) { return 1.0 - smoothstep(r * 0.72, r, length(p)); }
        ENDHLSL

        // 0: the open sky round the sun, small
        Pass
        {
            Name "Sky round the sun"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                // four looks into this small texel's patch, so thin twigs and wires neither vanish nor flicker
                float2 o = 1.5 / _ScaledScreenParams.xy;
                half sky = (IsSky(uv + float2(-o.x, -o.y)) + IsSky(uv + float2(o.x, -o.y)) + IsSky(uv + float2(-o.x, o.y)) + IsSky(uv + float2(o.x, o.y))) * 0.25;
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float2 sun = SunUV();
                float2 dv = (uv - sun) * float2(_ScaledScreenParams.x / _ScaledScreenParams.y, 1.0);
                half near = exp(-dot(dv, dv) * 14.0);                                  // the sky near the sun, falling away fast
                half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
                // only the glare round the sun and sunlit cloud, not plain sky: the bar is set by how bright the sun has been standing
                // there (a dusk sun is far dimmer than a noon one), not by what is before it this very moment
                half sunLum = SunSeen().y;
                half bar = max(0.3, sunLum * 0.62);
                half bright = saturate((lum - bar) / max(0.05, sunLum * 0.3));
                return half4(c * (sky * near * bright), 1);
            }
            ENDHLSL
        }

        // 1: smeared out along lines from the sun (run twice: a long smear, then a short one that fills its gaps)
        Pass
        {
            Name "Smear"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                const int N = 24;
                float2 toSun = (SunUV() - uv) * (_RaySun.z / N);
                half3 sum = 0; half wsum = 0; half w = 1;
                [unroll] for (int k = 0; k < N; k++)
                {
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + toSun * k, 0).rgb * w;
                    wsum += w; w *= 0.955;
                }
                return half4(sum / wsum, 1);
            }
            ENDHLSL
        }

        // 2: added over the picture in the sun's colour
        Pass
        {
            Name "Add"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord; half open = smoothstep(0.02, 0.6, SunSeen().x);
                half3 r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * _RayTint.rgb;
                // the flare: a wide glow, a broad faint band, and pale discs with soft rims on the line through the middle of the picture
                float wide = _ScaledScreenParams.x / _ScaledScreenParams.y; float2 sun = SunUV(), p = (uv - sun) * float2(wide, 1);
                half3 f = (half3)(0.13 * exp(-dot(p, p) * 5.0) + 0.10 * exp(-dot(p, p) * 40.0));
                f += half3(1.0, 0.86, 0.72) * (0.045 * exp(-p.y * p.y * 900.0 - abs(p.x) * 2.4));
                float2 line2 = (0.5 - sun) * float2(wide, 1);
                f += half3(1.0, 0.72, 0.46) * (0.030 * Disc(p - line2 * 0.55, 0.045));
                f += half3(1.0, 0.62, 0.80) * (0.022 * Disc(p - line2 * 0.85, 0.080));
                f += half3(0.70, 1.0, 0.84) * (0.026 * Disc(p - line2 * 1.30, 0.035));
                f += half3(0.55, 0.85, 1.0) * (0.020 * Disc(p - line2 * 2.00, 0.150));
                return half4((r + f * _RayFlare.rgb) * open, 0);
            }
            ENDHLSL
        }

        // 3: one point: how much of the sun is open and how bright it is, mixed in a little each frame (_RaySun.z: how little)
        Pass
        {
            Name "How open the sun is"
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 sun = SunUV(), k = float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1); float open = 0, all = 0, top = 0;
                [unroll] for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.39996, q = 0.030 * sqrt((i + 0.5) / 16.0); float2 at = sun + float2(cos(a), sin(a)) * q * k;
                    if (any(at < 0) || any(at > 1)) continue;
                    all += 1; if (!IsSky(at)) continue; open += 1;
                    top = max(top, dot(min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, at, 0).rgb, 30.0), float3(0.2126, 0.7152, 0.0722)));
                }
                // (the sun off the picture: what was last seen stays)
                open /= max(all, 1); return half4(open, open * top, 0, all < 0.5 ? 0 : _RaySun.z);
            }
            ENDHLSL
        }
    }
}

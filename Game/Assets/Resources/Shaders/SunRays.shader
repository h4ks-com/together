// Together: sun rays, the anime look's shafts of light streaming from the sun through the gaps between roofs, trees and
// clouds (World/SunRays.cs). The open sky round the sun is picked out small, smeared out along lines from the sun in two
// goes, and added over the picture in the sun's colour. Drawn only in the anime look; Painted never runs it.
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
                // only the glare round the sun and sunlit cloud, not plain sky: as bright as the brightest near the sun (a dusk
                // sun is far dimmer than a noon one, so the bar is set by the sun of the moment)
                half3 l3 = half3(0.2126, 0.7152, 0.0722); float2 r = float2(0.012 * _ScaledScreenParams.y / _ScaledScreenParams.x, 0.012);
                half sunLum = max(max(dot(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sun, 0).rgb, l3),
                                      dot(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sun + float2(r.x, 0), 0).rgb, l3)),
                                  max(dot(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sun - float2(r.x, 0), 0).rgb, l3),
                                      dot(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sun + float2(0, r.y), 0).rgb, l3)));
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
                half3 r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord).rgb;
                return half4(r * _RayTint.rgb, 0);
            }
            ENDHLSL
        }
    }
}

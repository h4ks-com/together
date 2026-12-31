// Together: soft reflections in what is smooth: polished boards, tiles, varnished wood, wet sand (World/Reflections.cs; how
// smooth a thing is, it says itself in its DepthNormals pass: see Reflections.hlsl). Drawn over the solid things and the sky,
// under the ink lines and all that one can see through.
Shader "Hidden/Together/Reflections"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        #include "Reflections.hlsl"
        ENDHLSL

        // 0: the picture so far, half as wide and high. No lamp counts for more than a bright wall would: a tiny strong light
        // would crawl and sparkle in the floor
        Pass
        {
            Name "Small"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 one(float2 uv)
            {
                half3 c = max(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb, 0.0);
                c *= min(1.0, 1.6 / max(max(c.r, max(c.g, c.b)), 1e-3));
                half w = 1.0 / (1.0 + dot(c, half3(0.2126, 0.7152, 0.0722))); return half4(c * w, w);
            }
            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord, o = _ReflSize.zw;
                half4 s = one(uv + float2(-o.x, -o.y)) + one(uv + float2(o.x, -o.y)) + one(uv + float2(-o.x, o.y)) + one(uv + float2(o.x, o.y));
                return half4(s.rgb / s.a, 1);
            }
            ENDHLSL
        }

        // 1 to 4: what is seen in each smooth surface (for a depth of 1, 2, 4 and 8 places to a dot)
        Pass
        {
            Name "Find, 1"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 1
            #include "ReflectionsTrace.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Find, 2"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 2
            #include "ReflectionsTrace.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Find, 4"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 4
            #include "ReflectionsTrace.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Find, 8"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #define DOTS 8
            #include "ReflectionsTrace.hlsl"
            ENDHLSL
        }

        // 5: made soft: the mean of what lies round it on the same surface, wide, and wider the way things stand in it (a floor's
        // reflections are drawn out downward). Always the same places round every dot
        Pass
        {
            Name "Soften"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 p = (int2)input.positionCS.xy, last = (int2)_ReflHalf.xy - 1, big = (int2)_ReflSize.xy - 1;
                half4 mid = LOAD_TEXTURE2D(_ReflFound, p);
                UNITY_BRANCH if (mid.a < 0) return mid;
                int2 q = min(p * 2, big); float4 face = reflFace(q); float eye = reflEye(q);
                float3 n = reflNormal(face.xyz), at = reflAt((q + 0.5) * _ReflSize.zw, eye);
                float wide = _ReflHalf.y * lerp(0.021, 0.010, saturate(-face.w)), slack = 1.0 / (0.02 + 0.006 * eye);
                float2 up = n.xy * float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11) * float2(_ReflSize.x * _ReflSize.w, 1.0);
            #if UNITY_UV_STARTS_AT_TOP
                up.y = -up.y;
            #endif
                float len = length(up); up = len > 1e-3 ? up / len : float2(0, 1);
                half4 sum = mid; half all = 1;
                [unroll] for (int i = 0; i < 24; i++)
                {
                    float r = sqrt((i + 0.5) / 24.0), turn = (i + 1) * 2.39996; float2 o = float2(cos(turn), sin(turn)) * r;
                    o += up * (dot(o, up) * 0.8 * saturate(len));
                    int2 g = p + (int2)round(o * wide); if (any(g < 0) || any(g > last)) continue;
                    half4 c = LOAD_TEXTURE2D(_ReflFound, g); if (c.a < 0) continue;
                    int2 gq = min(g * 2, big); float off = abs(dot(reflAt((gq + 0.5) * _ReflSize.zw, reflEye(gq)) - at, n));      // (how far out of this surface's plane)
                    half w = exp(-1.8 * r * r) * saturate(1.5 - off * slack); sum += c * w; all += w;
                }
                return sum / all;
            }
            ENDHLSL
        }

        // 6: laid over the picture: strongest along a surface, weak looking straight down on it. Tested against the depth everything
        // was really drawn with, as the ink lines are, so nobody standing before a floor has it drawn over them
        Pass
        {
            Name "Lay over"
            ZTest LEqual
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings input, out float outDepth : SV_Depth) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 q = min((int2)input.positionCS.xy, (int2)_ReflSize.xy - 1), last = (int2)_ReflHalf.xy - 1, big = (int2)_ReflSize.xy - 1;
                float raw = LOAD_TEXTURE2D_X(_CameraDepthTexture, q).r;
            #if UNITY_REVERSED_Z
                outDepth = saturate(raw * 1.0005 + 0.00002);      // (a hair nearer, as the ink lines have it)
            #else
                outDepth = saturate(raw * 0.9995 - 0.00002);
            #endif
                float4 face = reflFace(q); half gloss = -face.w; float eye = LinearEyeDepth(raw, _ZBufferParams); half near = reflNear(eye);
                clip(min(gloss - 0.01, near - 0.004));
                float3 at = reflAt((q + 0.5) * _ReflSize.zw, eye), n = reflNormal(face.xyz);

                // the four small dots round this one, each as far as it lies on the same surface
                int2 b = q >> 1; float2 f = (q - b * 2) * 0.5; float slack = 1.0 / (0.02 + 0.006 * eye); half4 sum = 0; half all = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    int2 k = int2(i & 1, i >> 1), g = min(b + k, last); half4 c = LOAD_TEXTURE2D(_ReflFound, g);
                    int2 gq = min(g * 2, big); float off = abs(dot(reflAt((gq + 0.5) * _ReflSize.zw, reflEye(gq)) - at, n));
                    float2 share = lerp(1.0 - f, f, k); half w = (share.x * share.y + 0.002) * saturate(1.5 - off * slack) * step(0, c.a);
                    sum += c * w; all += w;
                }
                clip(all - 1e-4); sum /= max(all, 1e-4);
                half flat = saturate(-dot(n, normalize(at))), slant = 1.0 - flat; slant *= slant * slant;
                return sum * (min(0.62, gloss * lerp(0.20, 1.0, slant)) * _TgGloss);
            }
            ENDHLSL
        }
    }
}

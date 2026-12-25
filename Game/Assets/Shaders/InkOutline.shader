// Together: ink outline drawn over the finished frame from depth and normal edges.
Shader "Together/InkOutline"
{
    Properties
    {
        _InkColor ("Ink colour", Color) = (0.22, 0.11, 0.2, 1)
        _Thickness ("Thickness (px at 1080p)", Range(0, 4)) = 1.25
        _DepthThreshold ("Depth threshold", Range(0.001, 0.2)) = 0.03
        _NormalThreshold ("Normal threshold", Range(0.05, 2)) = 0.42
        _Strength ("Strength", Range(0, 1)) = 0.9
        _FadeDistance ("Fade distance", Float) = 22
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        // The lines are worked out from the scene depth picture, which only holds the room. Avatars use their own
        // shaders and are not in it. So each pixel is tested against the real depth buffer: where something nearer
        // (an avatar) was drawn, the pass is rejected and no line shows through.
        ZWrite Off Cull Off ZTest LEqual

        Pass
        {
            Name "Ink"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            half4 _InkColor;
            half _Thickness;
            half _DepthThreshold;
            half _NormalThreshold;
            half _Strength;
            half _FadeDistance;
            // the look on this computer (World/Looks.cs), all nought in Painted: x how much further the lines reach (times),
            // y how much thicker (pixels), z how much stronger, w how much darker the ink
            half4 _TgInk;
            // x: each edge inked on one side only (the anime look: one clean line instead of a pair, so thin rails and
            // bevelled corners do not turn into heavy bars or double lines); 0 in Painted
            half4 _TgInk2;

            float eyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            // Which way a pixel faces (xyz), and how strongly it is marked (w; nought for nearly everything). Marked: a flat
            // panel that stands for a thing with a shape of its own: the windows, shutters, doors and bands of the plain
            // wall pieces the town uses above a tall building's tenth floor and far off (Town.shader). Nothing in such a
            // panel's shape tells the rules below where it is (a finger's width off the wall, facing the same way), so those
            // floors had no lines round their windows while the floors under them, whole pieces with real depth, had. Where
            // the mark changes a line is drawn as at a crease, as strong as the mark is.
            half4 facing(float2 uv)
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(SampleSceneNormals(uv), 0);
            #else
                return SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraNormalsTexture_TexelSize.xy));
            #endif
            }

            // a crease on one side only: the normal a step and two steps further along differs, and the surface there is not
            // something standing in front (that is an outline, drawn on the nearer thing's own rim)
            // (x: the crease; y: a marked thing begins or ends there, 0..1)
            float2 creaseAhead(float2 uv, float2 dir, half4 n, float d, float threshold)
            {
                float da = eyeDepth(uv + dir);
                if ((d - da) / max(d, 0.001) > threshold) return 0;
                half4 a = facing(uv + dir);
                half4 b = facing(uv + dir * 2.0);
                return float2(min(length(a.xyz - n.xyz), length(b.xyz - n.xyz)), saturate(min(abs(a.w - n.w), abs(b.w - n.w)) * 2.5));
            }

            // A crease in one direction: the normal must stay different at one step AND two steps out.
            // A sub-pixel bevel strip is only caught by one of the two, which is what used to draw dashes.
            float2 creaseAlong(float2 uv, float2 dir, half4 n)
            {
                half4 a = facing(uv + dir);
                half4 b = facing(uv + dir * 2.0);
                return float2(min(length(a.xyz - n.xyz), length(b.xyz - n.xyz)), saturate(min(abs(a.w - n.w), abs(b.w - n.w)) * 2.5));
            }

            half4 frag(Varyings input, out float outDepth : SV_Depth) : SV_Target
            {
                float rawDepth = SampleSceneDepth(input.texcoord);
            #if UNITY_REVERSED_Z
                outDepth = saturate(rawDepth * 1.0005 + 0.00002);      // a hair nearer, so the room itself always passes
            #else
                outDepth = saturate(rawDepth * 0.9995 - 0.00002);
            #endif
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 px = (_Thickness + _TgInk.y) * (_ScreenParams.y / 1080.0) / _ScreenParams.xy;
                float d = eyeDepth(uv);
                float d0 = eyeDepth(uv + float2(-px.x, -px.y)), d1 = eyeDepth(uv + float2(px.x, px.y));
                float d2 = eyeDepth(uv + float2(px.x, -px.y)), d3 = eyeDepth(uv + float2(-px.x, px.y));
                half4 n = facing(uv);

                // depth edge, relative to distance and relaxed on surfaces seen at a grazing angle
                float3 viewDirVS = normalize(float3((uv * 2 - 1) / float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11), -1));
                half3 nVS = mul((float3x3)UNITY_MATRIX_V, n.xyz);
                float grazing = 1.0 - saturate(dot(nVS, -viewDirVS));
                float threshold = _DepthThreshold * (1.0 + grazing * grazing * 12.0);
                float depthDiff; float2 c;
                UNITY_BRANCH if (_TgInk2.x > 0.5)
                {
                    // one side only: an outline sits on the nearer thing's own rim (something further off just beside it),
                    // a crease on the side before it
                    depthDiff = (max(max(d0, d1), max(d2, d3)) - d) / max(d, 0.001);
                    c = max(creaseAhead(uv, float2(px.x, 0), n, d, threshold), creaseAhead(uv, float2(0, px.y), n, d, threshold));
                }
                else
                {
                    depthDiff = (abs(d0 - d1) + abs(d2 - d3)) / max(d, 0.001);
                    c = max(max(creaseAlong(uv, float2(px.x, 0), n), creaseAlong(uv, float2(-px.x, 0), n)),
                            max(creaseAlong(uv, float2(0, px.y), n), creaseAlong(uv, float2(0, -px.y), n)));
                }
                float depthEdge = smoothstep(threshold, threshold * 2.0, depthDiff);
                float normalEdge = max(smoothstep(_NormalThreshold, _NormalThreshold * 1.5, c.x), c.y);

                float edge = saturate(max(depthEdge, normalEdge));
                edge *= saturate(_Strength + _TgInk.z) * saturate(1.0 - d / (_FadeDistance * (1.0 + _TgInk.x)) * 0.6);
                edge *= step(d, _ProjectionParams.z * 0.95);   // nothing on the sky
                // glowing things (bulbs, lamp shades) keep their light instead of being inked over
                half lum = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                edge *= saturate(2.2 - lum);

                // ink is a dark, warm violet carrying a little of the colour underneath, so it shows on white too
                half3 ink = _InkColor.rgb * (0.55 + 0.45 * saturate(color.rgb / max(lum, 0.05)));
                ink *= 1.0 - 0.55 * _TgInk.w;
                color.rgb = lerp(color.rgb, ink, edge);
                return color;
            }
            ENDHLSL
        }
    }
}

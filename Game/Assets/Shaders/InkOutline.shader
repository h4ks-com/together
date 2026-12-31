// Together: ink outline drawn over all that is solid, from depth and normal edges (before clouds, glass and water: World/InkOutlineFeature.cs).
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
        // (what is marked with 64 has no lines at all: the grass of the town in the clouds, Resources/Shaders/OmSolid.shader)
        Stencil { Ref 64 ReadMask 64 Comp NotEqual }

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
            float _TgInkFog;      // in the hollow of the town's cloud (World/SkyTown.Cloud.cs), where the air is thick with light: how fast the lines are lost in it, per meter; else 0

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
                half4 f = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraNormalsTexture_TexelSize.xy));
                f.w = max(f.w, 0.0);      // (less than nought is gloss: Reflections.hlsl)
                return f;
            #endif
            }

            // How sure it is that the surface k steps along a row of points is another one than here (n; r: the depths as the depth picture holds them, at one step
            // behind, here, and up to four ahead). Either it faces another way, or it lies on another level: on a flat face those depths change evenly, so a step
            // in them shows even where the narrow slope between two levels, thinner than a dot, fell between the dots. (By the facing alone a line was there on the
            // rows of the picture whose dot hit the slope and gone on the next: the dashes on cupboard doors.) A step smaller than a dot fades out.
            half turned(half3 a, half3 n) { return smoothstep(_NormalThreshold, _NormalThreshold * 1.5, length(a - n)); }
            half other(half3 a, half3 n, float back, float here, float there, float past, float k, float dots)
            {
                float before = here - back, after = past - there, jump = abs(there - here - k * 0.5 * (before + after)) - 0.75 * k * abs(before - after);
                return max(turned(a, n), smoothstep(0.35, 1.0, jump * dots));
            }

            // a crease on one side only: another surface begins at the next dot and goes on there, and that surface is not something standing in front (that is an
            // outline, drawn on the nearer thing's own rim). What is only a dot or two wide (a groove, a rounded edge, far off) gets less ink the narrower it is
            // (x: the crease; y: a marked thing begins or ends there, 0..1)
            float2 creaseAhead(float2 uv, float2 dir, half4 n, float here, float d, float threshold, float dots)
            {
                float r1 = SampleSceneDepth(uv + dir);
                if ((d - LinearEyeDepth(r1, _ZBufferParams)) / max(d, 0.001) > threshold) return 0;
                half4 a = facing(uv + dir); float back = SampleSceneDepth(uv - dir), r2 = SampleSceneDepth(uv + dir * 2.0);
                half one = other(a.xyz, n.xyz, back, here, r1, r2, 1.0, dots), mark = abs(a.w - n.w);
                UNITY_BRANCH if (max(one, mark) < 0.01) return 0;
                half4 b = facing(uv + dir * 2.0); float r3 = SampleSceneDepth(uv + dir * 3.0), r4 = SampleSceneDepth(uv + dir * 4.0);
                half two = other(b.xyz, n.xyz, back, here, r2, r3, 2.0, dots), three = other(facing(uv + dir * 3.0).xyz, n.xyz, back, here, r3, r4, 3.0, dots);
                half thin = max(turned(facing(uv - dir).xyz, n.xyz), 0.75 * turned(facing(uv - dir * 2.0).xyz, n.xyz));      // (here itself is on such a narrow strip)
                return float2(one * two * (0.25 + 0.75 * three) * (1.0 - thin), saturate(min(mark, abs(b.w - n.w)) * 2.5));
            }

            // how much something further off (0..1) lies on both sides of here, so many dots away: here is on a thing thinner than that
            half between(float2 uv, float2 o, float d, float threshold)
            {
                float2 e = float2(eyeDepth(uv - o), eyeDepth(uv + o)); return smoothstep(threshold, threshold * 2.0, (min(e.x, e.y) - d) / max(d, 0.001));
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
                float depthDiff; float2 c; half crease = 0, slight = 0;
                UNITY_BRANCH if (_TgInk2.x > 0.5)
                {
                    // one side only: an outline sits on the nearer thing's own rim (something further off just beside it),
                    // a crease on the side before it
                    depthDiff = (max(max(d0, d1), max(d2, d3)) - d) / max(d, 0.001);
                    float dots = abs(_ZBufferParams.z) * d * abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(1.0, round(px.y * _ScreenParams.y));      // (a step in the depth picture, in dots' widths)
                    float2 whole = max(1.0, round(px * _ScreenParams.xy)) / _ScreenParams.xy;      // (whole dots, so that the places looked at lie evenly)
                    c = max(creaseAhead(uv, float2(whole.x, 0), n, rawDepth, d, threshold, dots), creaseAhead(uv, float2(0, whole.y), n, rawDepth, d, threshold, dots)); crease = c.x; c.x = 0;
                    // a thing hardly wider than the line itself (a spoke, a wire, a glazing bar far off) shows its own color: inked, it was nothing but ink, and many side
                    // by side ran together into black or into patterns that crawl
                    UNITY_BRANCH if (depthDiff > threshold || max(crease, c.y) > 0.01)
                    {
                        float2 w = float2(whole.x, 0), h = float2(0, whole.y);
                        half at1 = max(max(between(uv, whole, d, threshold), between(uv, w - h, d, threshold)), max(between(uv, w, d, threshold), between(uv, h, d, threshold)));
                        half at2 = max(max(between(uv, whole * 2.0, d, threshold), between(uv, (w - h) * 2.0, d, threshold)), max(between(uv, w * 2.0, d, threshold), between(uv, h * 2.0, d, threshold)));
                        slight = 0.45 * (at1 + at2);
                    }
                }
                else
                {
                    depthDiff = (abs(d0 - d1) + abs(d2 - d3)) / max(d, 0.001);
                    c = max(max(creaseAlong(uv, float2(px.x, 0), n), creaseAlong(uv, float2(-px.x, 0), n)),
                            max(creaseAlong(uv, float2(0, px.y), n), creaseAlong(uv, float2(0, -px.y), n)));
                }
                float depthEdge = smoothstep(threshold, threshold * 2.0, depthDiff);
                float normalEdge = max(max(crease, smoothstep(_NormalThreshold, _NormalThreshold * 1.5, c.x)), c.y);

                float edge = saturate(max(depthEdge, normalEdge)) * (1.0 - slight);
                edge *= saturate(_Strength + _TgInk.z) * saturate(1.0 - d / (_FadeDistance * (1.0 + _TgInk.x)) * 0.6) * exp(-d * _TgInkFog);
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

// Together: painted world shader. Flat hand-painted colour, soft diffuse light, baked lightmaps,
// purple-tinted contact shadows and emission. Deliberately not physically based.
// made by Art/ships/ship_shader.py out of Painted.shader: change it there
Shader "Together/Ship"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _BaseMap ("Picture (optional)", 2D) = "white" {}
        _RecolourTo ("Recolour to", Color) = (1, 1, 1, 1)
        _Recolour ("Recolour amount", Range(0, 1)) = 0
        _TexLum ("Picture's average brightness", Float) = 0.5
        _Paint ("Paint variation", Range(0, 0.3)) = 0.05
        _PaintScale ("Paint scale", Float) = 3
        [Enum(None,0,Floorboards,1,Tiles,2,Fabric,3,Wallpaper,4,WoodGrain,5,Brickwork,6,RoofTiles,7)] _Pattern ("Pattern", Float) = 0
        _PatternScale ("Pattern size (m)", Float) = 0.14
        _PatternStrength ("Pattern strength", Range(0, 2)) = 1
        _Checker ("Tile checker contrast", Range(0, 0.4)) = 0
        [Toggle] _Cover ("Wall or floor covering (Coverings.cs)", Float) = 0
        _CoverMap ("Covering: R first ink, G second ink, B light and shade", 2D) = "black" {}
        _CoverSize ("Covering: one repeat in metres (x, y), floor height (z)", Vector) = (1, 1, 0, 0)
        _Ink ("Covering: first ink", Color) = (1, 1, 1, 1)
        _Ink2 ("Covering: second ink", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _AOTint ("Contact shadow tint", Color) = (0.74, 0.66, 0.84, 1)
        _Wrap ("Light wrap", Range(0, 1)) = 0.45
        _Bands ("Painted light bands", Range(0, 1)) = 0.15
        _SelfLight ("Cloth light floor", Range(0, 1)) = 0
        [Toggle] _Soft ("Soft: sinks under weight", Float) = 0
        [Toggle] _Sway ("The wind moves it, by the corners' alpha (1: stands still)", Float) = 0
        [Toggle] _Turned ("Part of a house that stands at an angle: patterns run along its own walls", Float) = 0
        _VertexPaint ("Painted by its points (wings somebody designed): 1, its glow in those colours too; 2, the glow its own", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Tatter ("Worn into tatters (cloth)", Range(0, 1)) = 0
        _Grain ("The way boards and grain run in its own space: 0 as Painted, 1 the other way, 2 by its uv (meters, along the board first)", Float) = 0
        _OffsetF ("Depth offset, slope (paving drawn over the ground it lies on)", Float) = 0
        _OffsetU ("Depth offset, units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _BaseMap_ST;
            half4 _RecolourTo;
            half _Recolour;
            half _TexLum;
            half4 _EmissionColor;
            half4 _AOTint;
            half _Paint;
            half _PaintScale;
            half _Pattern;
            half _PatternScale;
            half _PatternStrength;
            half _Checker;
            half _Cover;
            float4 _CoverSize;
            half4 _Ink;
            half4 _Ink2;
            half _Wrap;
            half _Bands;
            half _SelfLight;
            half _Soft;
            half _Sway;
            half _Cull;
            half _VertexPaint;
            half _Turned;
            half _Tatter;
            half _Grain;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CoverMap); SAMPLER(sampler_CoverMap);
        half4 _TgClothLight;
        half4 _TgAmbient;       // the mood's flat fill: reaches every surface, so shadows are soft, never black
        // the look on this computer (_TgLook, _TgLook2, _TgCel: World/Looks.cs), all nought in Painted
        #include "Assets/Resources/Shaders/LookCommon.hlsl"
        #include "Assets/Resources/Shaders/Wind.hlsl"
        half3 tg_lookTint(half3 painted) { return lookShadeTint(painted); }

        // The air of the whole outdoors (World/FarAir.cs sets it, Air.hlsl is the sum): the further off, the more a thing
        // is lost toward the colour of the distance, thinner up high. The island has always had it; her street and house
        // had none, so from above or far off they stood out from the island as a sharper square. Across a room it is
        // under 1%; with no island (or the map open) the haze is nought and nothing changes.
        #include "Assets/Resources/Shaders/Air.hlsl"
        half3 tg_air(half3 c, float3 ws) { return tgAir(c, ws); }

        // Rooms dimmed for a mirror ball (DiscoBall.TickRooms): up to four boxes; min.w = how much the light goes down.
        float4 _TgDimMin[4];
        float4 _TgDimMax[4];

        half tg_dim(float3 p)
        {
            half dim = 0;
            for (int i = 0; i < 4; i++)
            {
                float amount = _TgDimMin[i].w;
                if (amount <= 0.001) continue;
                float3 o = max(_TgDimMin[i].xyz - p, p - _TgDimMax[i].xyz);
                float outside = max(o.x, max(o.y, o.z));          // < 0 inside the room
                dim = max(dim, amount * saturate(1.0 - (outside + 0.02) / 0.1));
            }
            return dim;
        }

        // Rooms filled with a smoke machine's haze (SmokeMachine.TickRooms): up to four boxes; min.w = how thick.
        float4 _TgHazeMin[4];
        float4 _TgHazeMax[4];
        half4 _TgHazeColour;

        half tg_haze(float3 p)
        {
            half haze = 0;
            for (int i = 0; i < 4; i++)
            {
                float amount = _TgHazeMin[i].w;
                if (amount <= 0.001) continue;
                float3 o = max(_TgHazeMin[i].xyz - p, p - _TgHazeMax[i].xyz);
                float outside = max(o.x, max(o.y, o.z));
                haze = max(haze, amount * saturate(1.0 - (outside + 0.02) / 0.3));
            }
            return haze;
        }

        // Soft furnishings: up to eight places where something is pressing into a cushion (set by SoftSeats).
        float4 _TgImprints[8];      // xyz = where (world), w = radius
        float4 _TgImprintDepth[8];  // x = how deep right now (metres)

        // What hangs or grows on a model of the land: 1 - alpha is how many metres a point is from where it is held.
        float3 tg_sway(float3 ws, half held)
        {
            if (_Sway < 0.5 || held > 0.996) return ws;
            float w = 1 - held;
            return ws + tgWind(ws, w * 0.32, w * 0.10, dot(ws.xz, float2(0.31, 0.23)) - w * 0.25);
        }

        float3 tg_soften(float3 positionWS, inout float3 normalWS)
        {
            if (_Soft < 0.5) return positionWS;
            for (int i = 0; i < 8; i++)
            {
                float depth = _TgImprintDepth[i].x;
                if (depth <= 0.0005) continue;
                float3 c = _TgImprints[i].xyz;
                float R = _TgImprints[i].w;
                float2 d = positionWS.xz - c.xz;
                float len = length(d);
                float r = len / R;
                if (r >= 1.0) continue;
                // only the padding gives: the top of the cushion moves fully, deeper material less, the base not at all
                float give = saturate((positionWS.y - (c.y - 0.22)) / 0.2) * saturate(normalWS.y * 2.0 + 0.6);
                float bell = (1.0 - r * r);
                bell *= bell;
                positionWS.y -= depth * bell * give;
                float slope = depth * (-4.0 * r * (1.0 - r * r)) / R * give;
                float2 g = len > 1e-5 ? d / len * slope : float2(0, 0);
                normalWS = normalize(normalWS + float3(g.x, 0, g.y) * saturate(normalWS.y));
            }
            return positionWS;
        }

        float tg_hash(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float tg_noise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(tg_hash(i + float3(0, 0, 0)), tg_hash(i + float3(1, 0, 0)), f.x),
                             lerp(tg_hash(i + float3(0, 1, 0)), tg_hash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(tg_hash(i + float3(0, 0, 1)), tg_hash(i + float3(1, 0, 1)), f.x),
                             lerp(tg_hash(i + float3(0, 1, 1)), tg_hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }

        float tg_hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

        // flat projection chosen by which way the surface faces, so patterns need no UVs
        float2 tg_planar(float3 p, float3 n)
        {
            float3 a = abs(n);
            if (a.y > a.x && a.y > a.z) return p.xz;
            return a.x > a.z ? float2(p.z, p.y) : float2(p.x, p.y);
        }

        // brushwork: three soft value steps, like flat paint laid down in passes
        float tg_brush(float3 p)
        {
            float n = tg_noise(p * _PaintScale) * 0.6 + tg_noise(p * _PaintScale * 2.7 + 11.3) * 0.4;
            float a = smoothstep(0.36, 0.42, n);
            float b = smoothstep(0.58, 0.64, n);
            return (a + b) * 0.5;
        }

        #include "Assets/Resources/Shaders/OpenHome.hlsl"
        // its own space in meters
        float3 tg_mine(float3 os) { return os * float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22)); }
        void tg_worn(float2 uv)
        {
            if (_Tatter <= 0.01) return;
            float e = min(uv.y, min(uv.x, 1 - uv.x) * 1.4);                      // from the foot and the sides
            float n = tg_noise(float3(uv * float2(13, 9), 3.0)) * 0.65 + tg_noise(float3(uv * float2(47, 31), 9.0)) * 0.35;
            if (n * n * 0.34 * _Tatter > e + 0.012) discard;
            float h = tg_noise(float3(uv * float2(7, 6), 31.0)) * 0.8 + tg_noise(float3(uv * 44, 5.0)) * 0.2; if (h > 1.02 - 0.24 * _Tatter) discard;
        }

        half3 tg_albedo(float3 positionWS, float3 normalWS, float2 uv0)
        {
            // a painted picture, if the thing has one; it can be recoloured (same light and dark, a new colour)
            half3 pic = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0).rgb;
            half ratio = dot(pic, half3(0.2126, 0.7152, 0.0722)) / max(_TexLum, 0.02);
            half shade = ratio < 1.0 ? pow(max(ratio, 0.0001), 0.8) : 1.0 + (ratio - 1.0) * 0.3;
            half3 base = _BaseColor.rgb * lerp(pic, _RecolourTo.rgb * shade, _Recolour);
            // (a house at an angle to the map: its boards and papers are measured from the house, along its walls)
            if (_Turned > 0.5)
            {
                float2 ax = normalize(float2(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m20)), from = positionWS.xz - UNITY_MATRIX_M._m03_m23, nn = normalWS.xz;
                positionWS.xz = float2(dot(from, ax), dot(from, float2(-ax.y, ax.x))); normalWS.xz = float2(dot(nn, ax), dot(nn, float2(-ax.y, ax.x)));
            }
            float value = lerp(1.0 - _Paint * 1.2, 1.0 + _Paint, tg_brush(positionWS));
            value = lerp(value, 1.0, _TgCel.w);      // (the anime look: flat colour fields)
            float2 uv = tg_planar(positionWS, normalWS); if (_Grain > 1.5) uv = uv0; else if (_Grain > 0.5) uv = uv.yx;
            float s = _PatternStrength;

            if (_Cover > 0.5)      // a wallpaper, panelling or floor from the builder: a repeating tile of two inks and shading
            {
                float2 cuv = uv;
                if (abs(normalWS.y) < 0.5) cuv.y -= _CoverSize.z;      // up a wall is measured from its floor (rails and panels sit at their heights)
                half4 m = SAMPLE_TEXTURE2D(_CoverMap, sampler_CoverMap, cuv / _CoverSize.xy);
                base = lerp(lerp(base, _Ink.rgb, m.r * _Ink.a), _Ink2.rgb, m.g * _Ink2.a);
                value *= m.b * 2.0;
            }

            if (_Pattern > 0.5 && _Pattern < 1.5)          // 1: floorboards
            {
                float2 q = float2(uv.x / 1.7, uv.y / _PatternScale);
                float row = floor(q.y);
                q.x += tg_hash2(float2(row, 3.0)) * 7.0;                       // stagger the end joints
                float board = tg_hash2(float2(row, floor(q.x)));
                float seam = smoothstep(0.0, 0.035, frac(q.y)) * smoothstep(1.0, 0.965, frac(q.y));
                float joint = smoothstep(0.0, 0.004, frac(q.x)) * smoothstep(1.0, 0.996, frac(q.x));
                float grain = tg_noise(float3(uv.x * 2.2, uv.y * 46.0, row)) - 0.5;
                value *= (1.0 + (board - 0.5) * 0.16 * s + grain * 0.07 * s) * lerp(1.0 - 0.28 * s, 1.0, seam * joint);
            }
            else if (_Pattern > 1.5 && _Pattern < 2.5)     // 2: tiles
            {
                float2 q = uv / _PatternScale;
                float2 f = frac(q);
                float grout = smoothstep(0.0, 0.04, f.x) * smoothstep(1.0, 0.96, f.x) * smoothstep(0.0, 0.04, f.y) * smoothstep(1.0, 0.96, f.y);
                float tile = tg_hash2(floor(q));
                float glaze = smoothstep(0.75, 0.2, f.y) * 0.05;                // lighter toward each tile's top edge
                float checker = (fmod(abs(floor(q.x) + floor(q.y)), 2.0) - 0.5) * _Checker;
                value *= (1.0 + (tile - 0.5) * 0.10 * s + glaze * s + checker) * lerp(1.0 - 0.22 * s, 1.0, grout);
            }
            else if (_Pattern > 2.5 && _Pattern < 3.5)     // 3: woven fabric
            {
                float w = sin(uv.x * 190.0 / _PatternScale) * sin(uv.y * 190.0 / _PatternScale);
                float slub = tg_noise(float3(uv.x * 9.0, uv.y * 90.0, 0)) - 0.5;
                value *= 1.0 + w * 0.035 * s + slub * 0.05 * s;
            }
            else if (_Pattern > 3.5 && _Pattern < 4.5)     // 4: striped wallpaper with a small dot motif
            {
                float q = uv.x / _PatternScale;
                float stripe = smoothstep(0.46, 0.5, abs(frac(q) - 0.5) * 2.0 * 0.5 + 0.25);
                float2 d = float2(frac(q + 0.5) - 0.5, frac(uv.y / _PatternScale * 0.5 + floor(q + 0.5) * 0.5) - 0.5);
                float dot_ = smoothstep(0.09, 0.07, length(d * float2(1.0, 2.0)));
                value *= 1.0 - stripe * 0.05 * s + dot_ * 0.07 * s;
            }
            else if (_Pattern > 5.5 && _Pattern < 6.5)     // 6: brickwork, stretcher bond: courses level and at one height on every wall
            {
                // (_PatternScale: one course, brick and joint; a brick is three courses long)
                float2 q = uv / float2(_PatternScale * 3.0, _PatternScale);
                float row = floor(q.y);
                q.x += 0.5 * fmod(abs(row), 2.0);
                float2 f = frac(q), id = float2(floor(q.x), row), px = fwidth(uv / float2(_PatternScale * 3.0, _PatternScale));
                const float jx = 0.045, jy = 0.15;                             // the joint's share of a brick's length and of a course
                float bx = saturate((min(f.x, 1.0 - f.x) - jx * 0.5) / max(px.x, 1e-4) + 0.5);
                float by = saturate((min(f.y, 1.0 - f.y) - jy * 0.5) / max(px.y, 1e-4) + 0.5);
                float brick = bx * by;                                         // 1 on a brick, 0 in the joint
                float fade = saturate(1.6 - max(px.x * 0.5, px.y) * 2.2);      // far off, where a course is less than a pixel, it melts into the wall's color
                float tone = tg_hash2(id);
                float vary = (tone - 0.5) * 0.15 - step(0.9, tone) * 0.09;     // every brick its own shade; one in ten fired darker
                // light from above catches each brick's top edge, and its bottom edge is in its own shade
                float lit = smoothstep(1.0 - jy * 0.5 - 0.16, 1.0 - jy * 0.5, f.y) * 0.05 - smoothstep(jy * 0.5 + 0.16, jy * 0.5, f.y) * 0.07;
                half lum = dot(base, half3(0.2126, 0.7152, 0.0722));
                // painted brick (a pale wall): the joint is the wall's own color in shade; bare brick: pale lime mortar
                half3 mortar = lerp(lerp(base, half3(0.80, 0.77, 0.70), 0.72), base * half3(0.72, 0.70, 0.71), smoothstep(0.42, 0.62, lum));
                half3 laid = lerp(mortar, base * (1.0 + (vary + lit) * s), brick);
                base = lerp(lerp(mortar, base, 0.84), laid, fade);
            }
            else if (_Pattern > 6.5 && _Pattern < 7.5)     // 7: roof tiles in courses, by the roof's own measure (uv0: x across in metres, y in courses)
            {
                if (abs(uv0.x) + abs(uv0.y) > 1e-5)        // (a flat slab has no courses: it stays plain)
                {
                    float row = floor(uv0.y), fy = frac(uv0.y);
                    float qx = uv0.x / _PatternScale + 0.5 * fmod(abs(row), 2.0);
                    float fx = frac(qx);
                    float2 px = float2(fwidth(uv0.x / _PatternScale), fwidth(uv0.y));
                    float joint = saturate((min(fx, 1.0 - fx) - 0.03) / max(px.x, 1e-4) + 0.5);       // the gap between two tiles of a course
                    float fade = saturate(1.6 - max(px.x, min(px.y, 1.0)) * 2.2);
                    float tone = tg_hash2(float2(floor(qx), row));
                    float vary = (tone - 0.5) * 0.17 + step(0.93, tone) * 0.09 - step(tone, 0.07) * 0.12;   // weathered, a new one, a mossy one
                    // each tile's lower edge catches the light; its top lies in the shade of the course above; its lower corners are rounded off
                    float shade = smoothstep(0.5, 1.0, fy) * -0.15 + smoothstep(0.14, 0.0, fy) * 0.06;
                    float corner = smoothstep(0.10, 0.0, fy) * smoothstep(0.10, 0.03, min(fx, 1.0 - fx)) * 0.2;
                    value *= lerp(1.0, (1.0 + (vary + shade) * s) * lerp(0.62, 1.0, joint) * (1.0 - corner), fade);
                }
            }
            else if (_Pattern > 4.5)                       // 5: furniture wood grain
            {
                float2 g = abs(normalWS.y) < 0.5 ? uv.yx : uv;   // on upright faces the grain runs up the piece
                float grain = tg_noise(float3(g.x * 3.0, g.y * 60.0, 1.7)) * 0.6 + tg_noise(float3(g.x * 1.2, g.y * 14.0, 4.1)) * 0.4;
                value *= 1.0 + (smoothstep(0.35, 0.65, grain) - 0.5) * 0.12 * s;
            }
            return base * value;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Offset [_OffsetF], [_OffsetU]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                half4 color : COLOR;            // painted-in fold shading from Blender (white where there is none)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                centroid half3 normalWS : TEXCOORD1;
                float2 lightmapUV : TEXCOORD2;
                float2 uv0 : TEXCOORD3;
                centroid half4 color : COLOR;
                float3 mine : TEXCOORD4;
                half3 mineN : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 nws = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), nws), input.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = nws;
                o.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                o.color = input.color;
                o.uv0 = input.uv0 * _BaseMap_ST.xy + _BaseMap_ST.zw; o.mine = tg_mine(input.positionOS.xyz); o.mineN = input.normalOS;
                return o;
            }

            half3 tg_diffuse(Light l, half3 n)
            {
                half w = max(0, _Wrap + _TgLook.x);
                half nl = saturate((dot(n, l.direction) + w) / (1.0 + w));
                return l.color * (l.distanceAttenuation * tgCelReach(nl, l.shadowAttenuation));
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS) * (facing >= 0 ? 1 : -1);
                tgOpen(input.positionWS); tg_worn(input.uv0);
                half3 albedo = tg_albedo(input.mine, normalize(input.mineN), input.uv0);
                if (_VertexPaint > 0.5) albedo *= input.color.rgb;      // (wings somebody designed: each point carries its colour)
                else albedo *= lerp(tg_lookTint(half3(0.60, 0.50, 0.72)), half3(1, 1, 1), saturate(input.color.r));   // folds and creases, tinted violet
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

            #if defined(LIGHTMAP_ON)
                half3 gi = SampleLightmap(input.lightmapUV, float2(0, 0), n);
                half4 shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
            #else
                half3 gi = SampleSH(n);
                UNITY_BRANCH if (_TgCel.z > 0) gi = lerp(gi, SampleSH(normalize(half3(0, 1, 0) + n * 0.35)), _TgCel.z);      // (the anime look: one flat shade)
                half4 shadowMask = unity_ProbesOcclusion;
            #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask); mainLight.color *= tgCloud(input.positionWS);
                half3 direct = 0;
                half3 extra = 0;        // the additional (real-time) lights alone
            #if defined(LIGHTMAP_ON) && !defined(LIGHTMAP_SHADOW_MIXING) && !defined(SHADOWS_SHADOWMASK)
                // fully baked lighting: the lightmap already holds every baked light
            #else
                { half w_ = max(0, _Wrap + _TgLook.x); direct += tg_diffuse(mainLight, n) * tgTurn(saturate((dot(n, mainLight.direction) + w_) / (1.0 + w_)), mainLight.shadowAttenuation); }
            #endif

            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                inputData.positionCS = input.positionCS;
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    { half3 add = tg_diffuse(l, n); direct += add; extra += add; }
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    { half3 add = tg_diffuse(l, n); direct += add; extra += add; }
                LIGHT_LOOP_END
            #endif

                half room = tgRoomAt(input.positionWS); half3 light = (gi + lerp(_TgAmbient.rgb, _TgRoomFill.rgb, room)) * tgCelShade(room) * tgFillFrom(n, room) + direct + tgFire(input.positionWS, input.normalWS);
                // cloth hung at windows has no baked light of its own; the mood gives it a floor so it never goes black
                light = max(light, _TgClothLight.rgb * _SelfLight);

                // tint the darker light violet (the old stepped "painted bands" drew target rings round every light, so they're gone)
                half lum = dot(light, half3(0.2126, 0.7152, 0.0722));
                half shadeAmount = saturate(1.0 - lum * 1.6) * 0.35 * _Bands * max(0, 1 + _TgLook.y);
                light = lerp(light, light * half3(0.86, 0.80, 1.06), shadeAmount);
                // whites stay a warm cream instead of clipping
                light = min(light, half3(1.55, 1.5, 1.42) * (1 + _TgLook.z));
                float3 toEyes = _WorldSpaceCameraPos - input.positionWS; float away = max(length(toEyes), 0.01);
                light += tgEdge(n, toEyes / away, mainLight.direction, mainLight.color * mainLight.shadowAttenuation, away);
                // a mirror ball's room, dimmed so its dots stand out (a cool, dark-violet night rather than plain grey)
                half dim = tg_dim(input.positionWS);
                light = lerp(light, light * half3(0.10, 0.08, 0.16), dim) + extra * dim * 0.9;      // (real lights in the room, like the ball's own wash, still shine)

                half3 color = albedo * light;

            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = SampleAmbientOcclusion(screenUV);
                ao = smoothstep(0.25, 0.8, ao);                 // tighter, crisper contact shadow, no wide halo
                color *= lerp(tg_lookTint(_AOTint.rgb), half3(1, 1, 1), ao);
            #endif

                color += _EmissionColor.rgb * (abs(_VertexPaint - 1.0) < 0.5 ? input.color.rgb : half3(1, 1, 1));
                // a smoke machine's haze: the further away, the more it's lost in a soft glow (darker where the room's dimmed)
                half haze = tg_haze(input.positionWS);
                if (haze > 0.001)
                {
                    float far = distance(_WorldSpaceCameraPos, input.positionWS);
                    half veil = haze * (1.0 - exp(-far * 0.42)) * 0.78;
                    half3 hazeLit = _TgHazeColour.rgb * lerp(1.0, 0.22, dim);
                    color = lerp(color, hazeLit, veil);
                }
                color = tg_air(color, input.positionWS);      // (the island's air over distance, as on every island thing)
                return half4(tgSafe(color), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv0 : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), normalWS), input.color.a);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS; o.uv0 = input.uv0;
                return o;
            }

            half4 frag(Varyings input) : SV_Target { tg_worn(input.uv0); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            Offset [_OffsetF], [_OffsetU]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uvw : TEXCOORD0; float2 uv0 : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 nws = float3(0, 1, 0);
                o.uvw = tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), nws), input.color.a); o.uv0 = input.uv0; o.positionCS = TransformWorldToHClip(o.uvw);
                return o;
            }

            half4 frag(Varyings input) : SV_Target { tgOpen(input.uvw); tg_worn(input.uv0); return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            Offset [_OffsetF], [_OffsetU]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 uvw : TEXCOORD1; float2 uv0 : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 nws = TransformObjectToWorldNormal(input.normalOS);
                o.uvw = tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), nws), input.color.a); o.uv0 = input.uv0; o.positionCS = TransformWorldToHClip(o.uvw);
                o.normalWS = nws;
                return o;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                tgOpen(input.uvw); tg_worn(input.uv0); return half4(normalize(input.normalWS) * (facing >= 0 ? 1 : -1), 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = _BaseColor.rgb;
                meta.Emission = _EmissionColor.rgb;
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }
}

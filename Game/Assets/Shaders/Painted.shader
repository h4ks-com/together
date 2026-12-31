// Together: painted world shader. Flat hand-painted colour, soft diffuse light, baked lightmaps,
// purple-tinted contact shadows and emission. Deliberately not physically based.
Shader "Together/Painted"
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
        _Matter ("What it is made of (Matters.cs; 0: by its pattern)", Float) = 0
        _MatterSize ("Its grain, thread or grit: 1 as in life", Float) = 1
        _MatterDepth ("How much of it", Range(0, 1.5)) = 1
        _MatterGloss ("How glossy, times", Range(0, 2)) = 1
        _CoverLay ("Covering's boards: 1 herringbone, 2 chevron, 3 basket, 4 upright, 5 lying", Float) = 0
        [Toggle] _Cover ("Wall or floor covering (Coverings.cs)", Float) = 0
        _CoverMap ("Covering: R first ink, G second ink, B light and shade", 2D) = "black" {}
        _CoverSize ("Covering: one repeat in metres (x, y), floor height (z), how far its first ink stands up (w)", Vector) = (1, 1, 0, 0)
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
            half _Matter;
            half _MatterSize;
            half _MatterDepth;
            half _MatterGloss;
            half _CoverLay;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CoverMap); SAMPLER(sampler_CoverMap);
        half4 _TgClothLight;
        half4 _TgAmbient;       // the mood's flat fill: reaches every surface, so shadows are soft, never black
        // the look on this computer (_TgLook, _TgLook2, _TgCel: World/Looks.cs), all nought in Painted
        #include "Assets/Resources/Shaders/LookCommon.hlsl"
        #include "Assets/Resources/Shaders/Wind.hlsl"
        half3 tg_lookTint(half3 painted) { return lookShadeTint(painted); }

        // The island's air (Town.Air sets it; TownLight.hlsl townAir is the same sum): the further off, the more a thing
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

        // its color, relief and shine by what it is made of: tg_albedo, tg_relief, tg_shine
        #include "Assets/Shaders/Matter.hlsl"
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
            #include "Assets/Resources/Shaders/RoomSun.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                float4 piece : TEXCOORD3;       // which board or panel of the thing this is (Editor/TogetherPieces.cs)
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
                float3 inside : TEXCOORD4;
                float4 piece : TEXCOORD5;
                centroid half4 color : COLOR;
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
                o.inside = tg_inside(input.positionOS.xyz); o.piece = input.piece;
                o.uv0 = input.uv0 * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            half3 tg_diffuse(Light l, half3 n)
            {
                half w = max(0, _Wrap + _TgLook.x);
                half nl = saturate((dot(n, l.direction) + w) / (1.0 + w));
                return l.color * (l.distanceAttenuation * tgCelReach(nl, l.shadowAttenuation));
            }

            // the light a smooth thing throws back: broad and soft on satin, small on glaze, in the metal's own color on metal. It is held under a measure, so that
            // nothing small sparkles as one walks by
            half3 tg_gleam(Light l, half3 n, half3 v, half2 shine, half3 f0)
            {
                float3 h = normalize((float3)l.direction + v); float p = exp2(2.0 + shine.x * 6.0);
                float s = pow(saturate(dot((float3)n, h)), p) * (p + 8.0) * 0.04 * smoothstep(0.02, 0.3, shine.x) * saturate(dot(n, l.direction) * 4.0);
                return l.color * (l.distanceAttenuation * l.shadowAttenuation) * min(s, 4.0) * f0;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS) * (facing >= 0 ? 1 : -1);
                tg_at(input.inside, input.piece, input.color.rgb);
                half3 albedo = tg_albedo(input.positionWS, n, input.uv0);
                half3 smoothN = n; n = tg_relief(n); half2 shine = tg_shine();
                half room = tgRoomAt(input.positionWS);
                if (_VertexPaint > 0.5) albedo *= input.color.rgb;      // (wings somebody designed: each point carries its colour)
                else albedo *= tgPaintedOn(input.color.rgb, albedo, room) * tg_foot(input.color.rgb, room);      // folds and creases, light on edges, shade low down
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

            #if defined(LIGHTMAP_ON)
                half3 gi = SampleLightmap(input.lightmapUV, float2(0, 0), n);
                half4 shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
            #else
                half3 gi = SampleSH(n);
                UNITY_BRANCH if (_TgCel.z > 0) gi = lerp(gi, SampleSH(normalize(half3(0, 1, 0) + n * 0.35)), _TgCel.z * (1.0 - 0.65 * room));      // (the anime look: one flat shade; in a room things keep their roundness)
                half4 shadowMask = unity_ProbesOcclusion;
            #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);
                mainLight.color *= tgCloud(input.positionWS);      // (the clouds' shade goes over it as over the land)
                mainLight.shadowAttenuation = tgRoomShadow(input.positionWS, mainLight.shadowAttenuation); half inRoom = tgr_in * _TgDaz.w;
                half3 direct = 0;
                half3 extra = 0;        // the additional (real-time) lights alone
                half3 toEye = normalize(_WorldSpaceCameraPos - input.positionWS), f0 = lerp(half3(0.045, 0.045, 0.045), albedo, shine.y), gleam = tg_gleam(mainLight, n, toEye, shine, f0);
            #if defined(LIGHTMAP_ON) && !defined(LIGHTMAP_SHADOW_MIXING) && !defined(SHADOWS_SHADOWMASK)
                // fully baked lighting: the lightmap already holds every baked light
            #else
                { half w_ = max(0, _Wrap + _TgLook.x), f_ = saturate((dot(n, mainLight.direction) + w_) / (1.0 + w_)); direct += lerp(tg_diffuse(mainLight, n) * tgTurn(f_, mainLight.shadowAttenuation), mainLight.color * tgRoomSun(f_, mainLight.shadowAttenuation), inRoom); }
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
                    { half3 add = tg_diffuse(l, n); direct += add; extra += add; gleam += tg_gleam(l, n, toEye, shine, f0); }
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    { half3 add = tg_diffuse(l, n); direct += add; extra += add; gleam += tg_gleam(l, n, toEye, shine, f0); }
                LIGHT_LOOP_END
            #endif

                tgRoomOpen(input.positionWS, smoothN);
                half3 light = (gi + lerp(_TgAmbient.rgb, _TgRoomFill.rgb, room) * (1.0 + room * (n.y * 0.14 - 0.02))) * tgCelShade(room) * tgFillFrom(n, room) + tgRoomLight(input.positionWS, n, room) + direct - extra + tgRoomLamps(extra) + tgFire(input.positionWS, n);
                gleam += tgRoomSheen(input.positionWS, smoothN, toEye, shine.x) * shine.x;
                // cloth hung at windows has no baked light of its own; the mood gives it a floor so it never goes black
                light = max(light, _TgClothLight.rgb * _SelfLight);

                // tint the darker light violet (the old stepped "painted bands" drew target rings round every light, so they're gone)
                half lum = dot(light, half3(0.2126, 0.7152, 0.0722));
                half shadeAmount = saturate(1.0 - lum * 1.6) * 0.35 * _Bands * max(0, 1 + _TgLook.y);
                light = lerp(light, light * half3(0.86, 0.80, 1.06), shadeAmount);
                // whites stay a warm cream instead of clipping
                light = min(light, half3(1.55, 1.5, 1.42) * (1 + _TgLook.z));
                float3 toEyes = _WorldSpaceCameraPos - input.positionWS; float away = max(length(toEyes), 0.01);
                light += tgEdge(smoothN, toEyes / away, mainLight.direction, mainLight.color * mainLight.shadowAttenuation, away);
                // a mirror ball's room, dimmed so its dots stand out (a cool, dark-violet night rather than plain grey)
                half dim = tg_dim(input.positionWS);
                light = lerp(light, light * half3(0.10, 0.08, 0.16), dim) + extra * dim * 0.9;      // (real lights in the room, like the ball's own wash, still shine)

                half3 color = albedo * light * (1.0 - 0.45 * shine.y) + min(gleam, 1.6) * (1.0 - 0.8 * dim);

            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = SampleAmbientOcclusion(screenUV);
                ao = smoothstep(0.25, 0.8, ao);                 // tighter, crisper contact shadow, no wide halo
                half3 deep = tg_lookTint(_AOTint.rgb); deep = lerp(deep, lerp(deep * deep, half3(0.60, 0.46, 0.42), room), _TgDaz.x);      // (the richer light: deeper, and warm in a room)
                color *= lerp(lerp(deep, half3(1, 1, 1), room * 0.5 * (1.0 - _TgDaz.w)), half3(1, 1, 1), ao);      // (in a room the corners are painted dark already)
            #endif

                half3 glow = _EmissionColor.rgb * (abs(_VertexPaint - 1.0) < 0.5 ? input.color.rgb : half3(1, 1, 1));
                // a paper shade with a lamp in it: brightest where one looks straight through to the bulb, deeper and warmer round its edge and in the dips between its
                // hoops. (The glow alone, the same all over and far over white, made a flat yellow disc of a round lantern.) Unlit, it is as it was
                UNITY_BRANCH if (abs(_Matter - TGM_PAPER) < 0.5)
                {
                    half through = saturate(dot(smoothN, toEye)); through *= through; half lit = saturate(max(glow.r, max(glow.g, glow.b)) * 1.5);
                    color *= lerp(1.0, lerp(0.45, 0.80, through), lit); glow *= lerp(half3(1, 1, 1), lerp(half3(0.16, 0.12, 0.07), half3(0.42, 0.52, 0.72), through), lit);
                }
                color += glow;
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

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
                o.positionCS = positionCS;
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return 0; }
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

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 nws = float3(0, 1, 0);
                o.positionCS = TransformWorldToHClip(tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), nws), input.color.a));
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return input.positionCS.z; }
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 nws = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = tg_sway(tg_soften(TransformObjectToWorld(input.positionOS.xyz), nws), input.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = nws;
                return o;
            }

            // How smooth it is, for the soft reflections (Resources/Shaders/Reflections.hlsl): 0 dull .. 1 a mirror. The same all over
            // a surface: no joints or grain in it, which would sparkle. Out of doors boards and paving are dry and all but dull.
            float _TgGloss;
            half tg_smooth(float3 ws, half3 n)
            {
                half up = smoothstep(0.90, 0.98, n.y), upright = 1.0 - smoothstep(0.05, 0.20, abs(n.y)), s = 0;      // (a roof's slope is neither)
                if (_Pattern > 0.5 && _Pattern < 1.5) s = 0.55 * up;                                   // floorboards, polished
                else if (_Pattern > 1.5 && _Pattern < 2.5) s = 0.65 * up + 0.38 * upright;             // tiles, glazed
                else if (_Pattern > 4.5 && _Pattern < 5.5) s = lerp(0.14, 0.42, up);                   // furniture, varnished: its tops most
                else if (_Pattern < 0.5 && _Cover > 0.5) s = 0.52 * up;                                // the builder's parquets, marbles and patterned tiles (its carpets are fabric)
                int matter = (int)(_Matter + 0.5);      // (Matters.cs: what it is made of, by its name)
                if (matter == TGM_STONE) s *= 0.3;                                                     // unglazed
                else if (_Pattern < 0.5 && _Cover < 0.5)
                    s = matter == TGM_WOOD ? lerp(0.14, 0.42, up) : matter == TGM_PAINTEDWOOD ? 0.12 : matter == TGM_GLAZE ? 0.30 : matter == TGM_ENAMEL ? 0.28 : matter == 10 ? 0.45 : matter == 8 || matter == 9 ? 0.20 : 0.0;      // (10 polished, 8 brushed, 9 beaten metal)
                s = min(s * _MatterGloss, 0.8);
                if (_Soft + _Sway + _VertexPaint > 0.5 || _SelfLight > 0.01) s = 0;                    // cushions, leaves, cloth
                s *= saturate(1.0 - 4.0 * max(_EmissionColor.r, max(_EmissionColor.g, _EmissionColor.b)));      // (what glows shows its own light)
                return s * lerp(0.12, 1.0, tgRoomAt(ws));
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (facing >= 0 ? 1 : -1); half smooth_ = 0;
                half3 bend = fwidth(input.normalWS);      // (what turns within a dot or two, a rim, a knob, a cup far off, would only glint)
                UNITY_BRANCH if (_TgGloss > 0.001) smooth_ = tg_smooth(input.positionWS, n) * saturate(1.0 - 20.0 * length(bend));
                return half4(n, -smooth_);      // (less than nought: smooth; more is the ink lines' mark, which nothing here has)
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

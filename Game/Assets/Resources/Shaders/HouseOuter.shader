// Together: the outside of the houses made from a plan (Build/HouseBuilder.Outside.cs: hers and the street's): the town's own painted sheets and years
// (TownWalls.hlsl) on walls that know nothing but their color, where they stand and which way they face. Brick, stone, tiles; a pale wall is painted brick,
// and here and there the paint has come off it.
Shader "Together/HouseOuter"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Sheet ("Which sheet (Art/town/skins.js): 0 brick, 2 stone, 7 flat tiles", Float) = 0
        _Own ("Pattern from where it stands, not from the mesh; either side may be the outer one", Float) = 0
        [Enum(Off, 0, Front, 1, Back, 2)] _Cull ("Cull", Float) = 2
        [NoScaleOffset] _SkinA ("Color of the sheets", 2DArray) = "" {}
        [NoScaleOffset] _SkinB ("Relief of the sheets", 2DArray) = "" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "TownLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _Sheet, _Own, _Cull;
            CBUFFER_END
            TEXTURE2D_ARRAY(_SkinA); SAMPLER(sampler_SkinA); TEXTURE2D_ARRAY(_SkinB); SAMPLER(sampler_SkinB);
            #include "TownWalls.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; float2 uv : TEXCOORD2; float high : TEXCOORD3; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.high = _Own > 0.5 ? o.ws.y + 0.2 : o.ws.y - UNITY_MATRIX_M._m13; return o; }
            half4 frag(V i) : SV_Target
            {
                half3 n0 = normalize(i.n); int skin = (int)(_Sheet + 0.5); float3 v = normalize(_WorldSpaceCameraPos - i.ws); if (_Own > 0.5 && dot((float3)n0, v) < 0) n0 = -n0; float3 d1 = ddx(i.ws), d2 = ddy(i.ws);
                // which way along the face, which way up it: meters from the middle of the world, so that a course runs on over every piece of a wall. The roofs bring their own: how far along, and which course of tiles
                float3 side = abs(n0.y) > 0.97 ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), (float3)n0)), up = cross((float3)n0, side); bool roofs = skin == 7, tiled = roofs && _Own < 0.5; float2 uv = tiled ? float2(i.uv.x * (0.2 / 0.24), i.uv.y / 6.0) : float2(dot(i.ws, side), dot(i.ws, up));
                float2 u1 = tiled ? ddx(uv) : float2(dot(d1, side), dot(d1, up)), u2 = tiled ? ddy(uv) : float2(dot(d2, side), dot(d2, up)); bool ridge = tiled && i.uv.x > 299.0; if (ridge) { uv = i.uv.xy * float2(0.5, 0.35); u1 = ddx(i.uv) * float2(0.5, 0.35); u2 = ddy(i.uv) * float2(0.5, 0.35); }
                float det = u1.x * u2.y - u2.x * u1.y, inv = abs(det) > 1e-14 ? 1 / det : 0; float3 pu = tiled ? (d1 * u2.y - d2 * u1.y) * inv : side, pv = tiled ? (d2 * u1.x - d1 * u2.x) * inv : up;
                Wall w; w.skin = ridge ? 2 : skin; w.sheet = w.skin; w.kind = skin == 0 || roofs ? TW_OLD : 0; w.much = 0; w.across = 0.5; w.ws = i.ws; w.v = v; w.tu = pu / max(1e-5, length(pu)); w.tv = pv / max(1e-5, length(pv)); w.n0 = n0; w.uv = uv; w.u1 = u1; w.u2 = u2; w.px = max(length(d1), length(d2)); w.high = i.high;
                float2 suv = twLook(w, uv * 0.5); half4 a = twA(suv, w.sheet, u1 * 0.5, u2 * 0.5), b = twB(suv, w.sheet, u1 * 0.5, u2 * 0.5), wear = twA(uv * 0.41 + 0.13, 1, u1 * 0.41, u2 * 0.41);
                half3 t = a.rgb * 2; t *= t; half3 paint = _BaseColor.rgb, base; half2 q = b.rg * 2 - 1; half ao = lerp(0.45, 1, b.b), gloss = b.a;
                if (skin == 0)
                {
                    // a pale wall is brick that was painted: brick and joint one color, their own tones only just coming through; off it the paint has come in places, most low down
                    half pale = smoothstep(0.28, 0.50, dot(paint, half3(0.3, 0.6, 0.1))); half3 bare = lerp(half3(0.42, 0.165, 0.090) * t, half3(0.50, 0.44, 0.35) * t, a.a), raw = lerp(paint * t * 1.25, half3(0.60, 0.54, 0.45) * t, a.a * 0.8);
                    half tone = dot(t, half3(0.3, 0.6, 0.1)) / 0.735; half3 coat = paint * lerp(1, clamp(tone, 0.5, 1.4), lerp(0.42, 0.20, a.a)) * lerp(1, 0.90, a.a);
                    float2 f = float2(uv.x, uv.y); half drift = twA(f * 0.055 + 0.37, 1, u1 * 0.055, u2 * 0.055).a; half order = drift * 0.50 + wear.a * 0.42 + 0.08 * (1 - a.a) + 0.10 * saturate(1 - i.high * 0.8), off = smoothstep(0.805, 0.835, order) * twSee(w.px, 0.20), rim = smoothstep(0.775, 0.805, order) * (1 - off) * twSee(w.px, 0.10);
                    coat *= 1 + 0.10 * rim; base = lerp(raw, lerp(coat, bare, off * 0.9), pale); gloss *= 1 - off;
                }
                else base = paint * t * (roofs ? 1.32 : 1.07);
                if (ridge) base *= 0.92;
                twYears(w, paint, wear.a, a, base, q, ao, gloss); half own = twShade(w, suv, b.b, _MainLightPosition.xyz);
                // rain that has run down from the eaves, long and faint
                if (skin == 0) { half run = smoothstep(0.50, 0.85, tn2(float2(uv.x * 5.3, uv.y * 0.16))) * 0.6 + smoothstep(0.5, 0.85, tn2(float2(uv.x * 17.0, uv.y * 0.35 + 9.0))) * 0.4; base *= lerp(1, half3(0.80, 0.80, 0.76), run * 0.75 * twSee(w.px, 0.30)); }
                half3 n = normalize(n0 * sqrt(saturate(1 - dot(q, q)) + 0.02) + w.tu * q.x + w.tv * q.y);
                half3 light = townLight(i.ws, n, i.cs) * lerp(lookShadeTint(half3(0.50, 0.44, 0.58)), 1, own);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                light *= lerp(lookShadeTint(half3(0.74, 0.66, 0.84)), 1, smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))));
            #endif
                light *= lerp(lookShadeTint(half3(0.42, 0.36, 0.50)), 1, saturate(ao));
                {
                    // from dusk on a town lights itself: what its lamps and windows throw about comes back off everything a little, warm, and dark wood and slate still show what they are
                    half eve = smoothstep(0.02, 0.10, _TgTownLit); light += eve * half3(0.105, 0.076, 0.050) * (0.55 + 0.45 * saturate(1 - n.y)); base *= lerp(1, clamp(0.085 / max(dot(base, half3(0.2126, 0.7152, 0.0722)), 0.01), 1, 3), eve);
                }
                return half4(tgSafe(townAir(base * light, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "TownShadow.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _Sheet, _Own, _Cull;
            CBUFFER_END
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _Sheet, _Own, _Cull;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; centroid half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { half3 n = normalize(i.n); if (_Own > 0.5 && dot((float3)n, _WorldSpaceCameraPos - i.ws) < 0) n = -n; return half4(n, 0); }
            ENDHLSL
        }
    }
}

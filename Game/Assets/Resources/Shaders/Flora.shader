// Together: a tree, bush or rock of the big land close by (World/Forest.cs), drawn many at a time. Painted by its corners;
// colour.a 255: something glowing. uv.x: 1 a leaf or petal (it flutters, light comes through it, no ink lines round it),
// 0 bark or stone; uv.y: how far up the whole thing a corner is, 0 to 1. The grown trees (_Tree.x 1: World/TreeShapes.cs) have more: uv.x .5 is a
// painted sprig cut out by its picture (t: where on it), uv.z how deep in the shade of the crown a corner lies, uv.w a sprig's own number or
// how mossy the bark is, n.w how far out on its sprig a corner is (Tree.hlsl).
Shader "Together/Flora"
{
    Properties
    {
        [HideInInspector] _Dummy ("", Float) = 0
        [HideInInspector] _LeafMap ("", 2D) = "grey" {} [HideInInspector] _LeafMapN ("", 2D) = "grey" {} [HideInInspector] _BarkMap ("", 2D) = "grey" {} [HideInInspector] _BarkMapN ("", 2D) = "grey" {}
    }
    HLSLINCLUDE
    #pragma multi_compile_instancing
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            #include "Tree.hlsl"
            #include "LandMatter.hlsl"
            float _Sway; half4 _Lit;      // (_Lit: a little light of its own: the pointer is on it)
            struct A { float4 p : POSITION; float4 n : NORMAL; float4 uv : TEXCOORD0; float2 t : TEXCOORD1; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            // (centroid: a leaf is often narrower than a dot of the picture, and what is worked out for the dot's middle then lies outside of it, where its colors run on to
            // less than nothing or far too bright: single wrong dots along the edges. What is measured from dot to dot, at and t, is not: there it must be even)
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half4 uv : TEXCOORD2; centroid half4 c : COLOR; nointerpolation half2 band : TEXCOORD3; centroid half gust : TEXCOORD4; float3 at : TEXCOORD5; float2 t : TEXCOORD6; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 foot = TransformObjectToWorld(float3(0, 0, 0)); o.ws = TransformObjectToWorld(i.p.xyz); bool sprig = tgSprig(i.uv.x), grown = _Tree.x > 0.5; float leaf = sprig ? 1 : i.uv.x > 0.75 ? 1 : 0;
                float gust; o.ws += tgTree(o.ws, foot, i.uv.y, (sprig ? 0 : leaf) * 0.026 * step(0.0001, _Sway), _Sway, gust); o.gust = (gust - 0.4) * leaf;
                if (sprig && _Sway > 0) o.ws += tgNod(i.uv.w, saturate(i.n.w), gust);
                o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n.xyz); o.uv = half4(i.uv.xy, grown ? i.uv.zw : half2(0, 0)); o.t = i.t; o.at = o.ws; half3 c = srgb(i.c.rgb);
                // (its own green: but snow stays white, and blossom nearly its own pink)
                half most = max(c.r, max(c.g, c.b)), full = grown ? saturate((most - min(c.r, min(c.g, c.b))) / max(most, 0.001) * 2.5) * (1 - _Tree.y) : 1; o.c = half4(c * (leaf > 0.5 && _Sway > 0 ? lerp(half3(1, 1, 1), tgLeafTint(foot.xz), full) : 1), i.c.a);
                float d = distance(foot, _TgFloraEye); o.band = half2(saturate((d - _Band.x) / max(_Band.y - _Band.x, 0.01)), saturate((d - _Band.z) / max(_Band.w - _Band.z, 0.01))); if (o.band.x <= 0 || o.band.y >= 1) o.cs = float4(2, 2, 2, 1); return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace, out uint parts : SV_Coverage) : SV_Target
            {
                float3 dx = ddx(i.at), dy = ddy(i.at); half3 v = normalize(i.ws - _WorldSpaceCameraPos); parts = 15;
                if (i.band.x < 0.999 || i.band.y > 0) parts = tgParts(i.cs.xy, i.band.y, i.band.x < 0.999 ? i.band.x : 2);
                half3 n = tgUnit(i.n, float3(0, 1, 0)), base = i.c.rgb, shaded = 1; half thin = 1; bool leaf = i.uv.x > 0.37;
                UNITY_BRANCH if (_Tree.x > 0.5)
                {
                    shaded = tgInnerShade(i.uv.z);
                    if (i.uv.x > 0.37 && i.uv.x < 0.75) { Leafage f = tgLeafage(i.t, base, n, dx, dy, v, i.uv.w); parts &= f.parts; n = f.n; base = f.c; thin = f.thin; }
                    else { if (!front && !leaf) n = -n; if (i.uv.x < 0.12) { float3 m = n; base = tgBarkOf(i.t, base, m, dx, dy, i.ws, i.uv.w, i.uv.z); n = m; } }
                }
                else if (!front && !leaf) n = -n;
                if (parts == 0) discard;
                UNITY_BRANCH if (_Tree.x < 0.5 && i.uv.x > 0.12 && i.uv.x < 0.37) base = tgStone(base, i.ws, n, i.uv.y);      // (rocks are stone: LandMatter.hlsl)
                half paint = lerp(townBrush(i.ws, 2.2, 0.07), 1.0, _TgCel.w); half3 light = townLight(i.ws, n, i.cs) * shaded;
                half white = leaf && _Tree.x > 0.5 ? tgWhite(base) * (1 - _Tree.y) : 0; if (white > 0) light = lerp(light, dot(light, half3(0.3333, 0.3333, 0.3333)) * half3(1.03, 1.0, 0.98), 0.80 * white);      // (white petals among green leaves stay white)
                if (leaf && _Tree.y > 0) light = lerp(light, dot(light, half3(0.3333, 0.3333, 0.3333)) * half3(1.03, 0.96, 1.08), 0.62 * _Tree.y);      // (blossom keeps its own clear pink in a warm light and a blue one)
                half3 c = base * paint * light * (1 + 0.07 * i.gust);      // (a gust turns the pale side of the leaves up)
                // the sun through a leaf, seen against it
                if (leaf)
                {
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1)); half3 s = sun.color * townClouded;
                    c += _Tree.x > 0.5 ? base * lerp(_Thru.rgb * s, dot(s, half3(0.3333, 0.3333, 0.3333)) * 0.45, white) * (_Thru.w * tgGlowing(v, i.n, sun.direction, thin, i.uv.z) * (0.42 + 0.58 * sun.shadowAttenuation)) : base * half3(1.10, 1.08, 0.52) * s * (tgThrough(v, n, sun.direction) * (0.35 + 0.65 * sun.shadowAttenuation));
                }
                if (i.c.a * 255.0 > 250.0) c += i.c.rgb * max(_TgTownGlow.rgb, 0.8) * 1.6;
                return half4(tgSafe(townAir(c + _Lit.rgb, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Flora.hlsl"
            #include "TreeCut.hlsl"
            // (as TownShadow.hlsl, but it goes with the wind as the tree does; the leaves' own flutter is left out, for steady shade)
            float3 _LightDirection, _LightPosition; float _Sway;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 t : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 t : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); o.t = float3(i.t, tgCutOut(i.uv.x) ? 1 : 0); float3 foot = TransformObjectToWorld(float3(0, 0, 0)), ws = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n); float gust; ws += tgTree(ws, foot, i.uv.y, 0, _Sway, gust);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 d = normalize(_LightPosition - ws);
            #else
                float3 d = _LightDirection;
            #endif
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, d))); return o;
            }
            // (sprigs throw the shade of their leaves, with the sun between them)
            half4 frag(V i) : SV_Target { UNITY_BRANCH if (i.t.z > 0.5) clip(SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, i.t.xy).a - 0.5); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Flora.hlsl"
            float _Sway;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; half leaf : TEXCOORD1; nointerpolation half2 band : TEXCOORD2; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 foot = TransformObjectToWorld(float3(0, 0, 0)), ws = TransformObjectToWorld(i.p.xyz);
                float gust; ws += tgTree(ws, foot, i.uv.y, 0, _Sway, gust); o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(i.n); o.leaf = i.uv.x;
                float d = distance(foot, _TgFloraEye); o.band = half2(saturate((d - _Band.x) / max(_Band.y - _Band.x, 0.01)), saturate((d - _Band.z) / max(_Band.w - _Band.z, 0.01))); return o;
            }
            half4 frag(V i) : SV_Target { clip(0.37 - i.leaf); clip(i.band.x - 0.999); clip(0.001 - i.band.y); return half4(tgUnit(i.n, float3(0, 1, 0)), 0); }
            ENDHLSL
        }
    }
}

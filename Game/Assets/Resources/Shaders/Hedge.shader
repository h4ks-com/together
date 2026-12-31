// Together: what is under a clipped hedge's leaves (World/Hedges.cs): dark, as one sees into it between them; and from where the leaves end on, the leaves' own
// color, dabbed on. The dabs melt into one another before they are finer than a dot of the picture.
Shader "Together/Hedge"
{
    Properties { [HideInInspector] _Leaves ("", Color) = (0.263, 0.451, 0.247, 1) [HideInInspector] _From ("", Vector) = (52, 74, 0, 0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Leaves, _From;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            struct A { float3 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half c : TEXCOORD2; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c.r; return o; }
            half4 frag(V i) : SV_Target
            {
                half3 n = tgUnit(i.n, float3(0, 1, 0)), a = abs(n); float2 p = a.y > 0.6 ? i.ws.xz : a.x > a.z ? i.ws.zy : i.ws.xy; float w = max(length(ddx(p)), length(ddy(p)));
                half big = tn2(p * 1.3 + 3.1), mid = lerp(0.5, tn2(p * 6.1 + 11.3), 1 - smoothstep(0.05, 0.16, w)), leaf = lerp(0.5, tn2(p * float2(31, 24) + 5.7), 1 - smoothstep(0.012, 0.035, w));
                half off = smoothstep(_From.x, _From.y, distance(i.ws, _TgFloraEye)); half3 c = srgb(_Leaves.rgb); c *= lerp(half3(0.88, 0.94, 1.04), half3(1.12, 1.05, 0.86), big) * (1 + 0.5 * (mid - 0.5) + 0.9 * (leaf - 0.5)) * (0.55 + 0.45 * i.c); c *= lerp(0.30, 1, off);
                half3 lit = c * townLight(i.ws, normalize(n + half3(0, 0.2, 0)), i.cs); return half4(tgSafe(townAir(lit, i.ws)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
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
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return 0; }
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
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.cs = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

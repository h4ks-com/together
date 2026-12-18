// Together: draws one of the town's things into its impostor (Town/Impostor.cs): its colour as light (alpha: the glass or
// lamp code painted on its corners) into the first picture, which way each bit faces (in its own frame) and that something
// is there into the second.
Shader "Hidden/Together/ImpostorBake"
{
    SubShader
    {
        Pass
        {
            ZTest LEqual ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; half4 c : COLOR; };
            struct F { half4 colour : SV_Target0; half4 facing : SV_Target1; };
            half3 srgb(half3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.n = i.n; o.c = i.c; return o; }
            F frag(V i)
            {
                F f; f.colour = half4(srgb(i.c.rgb), i.c.a); f.facing = half4(normalize(i.n) * 0.5 + 0.5, 1); return f;
            }
            ENDHLSL
        }
    }
}

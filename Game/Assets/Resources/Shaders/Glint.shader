// Together: light that lies on what is there: sparks, glittering snow (soft round specks), and the colors a window throws (uv 0: even).
Shader "Together/Glint"
{
    Properties { _Bright ("Bright", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off Cull Off Offset -1, -1
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Bright;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.c = i.c; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv); half a = saturate(1 - r); a = r < 0.001 ? 1 : a * a * (3 - 2 * a) * 1.4;
                return half4(i.c.rgb * i.c.a * a * _Bright, 0);
            }
            ENDHLSL
        }
    }
}

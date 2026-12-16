// Together: drops of water (and any other soft round speck), lit by the light of the place.
Shader "Together/Drop"
{
    Properties { _Tint ("Tint", Color) = (0.85, 0.96, 1, 0.8) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.p.xyz); o.c = i.c; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2;
                half a = smoothstep(1, 0.75, r);
                half shine = smoothstep(0.5, 0.2, length(i.uv - float2(0.36, 0.66)) * 2);
                Light sun = GetMainLight();
                half3 lit = SampleSH(half3(0, 1, 0)) + sun.color * saturate(sun.direction.y) * 0.5;
                return half4(lerp(_Tint.rgb * lit, lit * 1.2, shine * 0.7), a * _Tint.a * i.c.a);
            }
            ENDHLSL
        }
    }
}

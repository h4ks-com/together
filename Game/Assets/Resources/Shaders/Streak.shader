// Together: the streak behind somebody in flying shoes, and the rings of air they leave. A band through a row of points; the
// normal is the way it runs, the second uv how far this edge stands from the middle: it turns its face to whichever camera
// draws it (a mirror's as well).
Shader "Together/Streak"
{
    Properties { _Glow ("Glow", Float) = 1.15 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Streak"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 along : NORMAL; float2 uv : TEXCOORD0; float2 off : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz), t = TransformObjectToWorldDir(i.along);
                float3 side = cross(t, GetCameraPositionWS() - w);
                side = side / max(length(side), 1e-4);
                o.positionCS = TransformWorldToHClip(w + side * i.off.x);
                o.uv = i.uv; o.color = i.color; o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x * 2 - 1), soft = fwidth(i.uv.x * 2) + 0.10;
                float edge = 1 - smoothstep(1 - soft, 1, x);                                       // a clean edge, only just soft
                float core = 1 - smoothstep(0.0, 0.62, x);                                         // paler along the middle
                float run = 0.5 + 0.5 * sin(i.uv.y * 1.1 + _Time.y * 1.6) * sin(i.uv.y * 0.37 - _Time.y * 0.7);      // light running down it
                half3 c = lerp(i.color.rgb, half3(1, 1, 1), core * (0.20 + 0.22 * run)) * _Glow;
                return half4(MixFog(c, i.fog), i.color.a * edge);
            }
            ENDHLSL
        }
    }
}

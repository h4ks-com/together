// Together: a mirror ball's light. Added on top of whatever it lands on (vertex colour = colour, alpha = brightness).
// _Kind 0: a sharp dot on a surface (uv -1..1). 1: a faint beam through the air (uv.x across -1..1, uv.y metres from
// the ball). 2: a star-shaped glint on the ball's tiles (uv -1..1).
Shader "Together/DiscoLight"
{
    Properties
    {
        [Enum(Dot,0,Beam,1,Glint,2)] _Kind ("Kind", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Disco"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Kind;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.color.rgb;
                half k = i.color.a;
                if (_Kind < 0.5)
                {
                    // a crisp-edged spot with a brighter middle and the faintest halo
                    float r = length(i.uv);
                    float spot = smoothstep(1.0, 0.82, r);
                    float core = smoothstep(0.7, 0.0, r) * 0.6;
                    float halo = saturate(1.0 - r) * 0.15;
                    return half4(c * k * (spot + core + halo), 1);
                }
                if (_Kind < 1.5)
                {
                    // soft across, fading in from the ball and out with distance, with a slow drift of dust in the air
                    float x = i.uv.x;
                    float across = (1.0 - x * x); across *= across;
                    float d = i.uv.y;
                    float along = smoothstep(0.0, 0.25, d) * (1.0 / (1.0 + d * 0.22));
                    float dust = 0.7 + 0.3 * sin(d * 9.0 - _Time.y * 0.9 + i.positionWS.x * 3.0 + i.positionWS.z * 2.0);
                    return half4(c * k * across * along * dust, 1);
                }
                // a four-pointed star
                float2 a = abs(i.uv);
                float star = exp(-a.x * 16.0) * exp(-a.y * 2.6) + exp(-a.y * 16.0) * exp(-a.x * 2.6);
                float dot_ = exp(-dot(i.uv, i.uv) * 9.0);
                return half4(c * k * saturate(star + dot_) , 1);
            }
            ENDHLSL
        }
    }
}

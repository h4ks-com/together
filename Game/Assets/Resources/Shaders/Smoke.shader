// Together: a puff of stage fog or room haze, drawn as a soft billowy disc that fades where it meets the floor, a wall
// or furniture (no hard lines) and as it nears the eye. Vertex colour = its colour (already lit), alpha = how thick.
// uv -1..1 across the puff; uv1.x = its own seed (for the cloud's shape), uv1.y = its size in metres.
Shader "Together/Smoke"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Smoke"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float2 info : TEXCOORD1; float eye : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.eye = -TransformWorldToView(ws).z;
                o.uv = i.uv;
                o.color = i.color;
                o.info = i.uv1;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += noise(p) * a; p = p * 2.03 + 11.7; a *= 0.5; }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float seed = i.info.x;
                float size = max(i.info.y, 0.05);
                float r = length(i.uv);
                if (r > 1.0) discard;
                // a billow: the soft disc broken up by slowly churning cloud
                float2 q = i.uv * 1.35 + float2(seed * 3.17, seed * 5.71);
                float cloud = fbm(q + float2(_Time.y * 0.045, -_Time.y * 0.03));
                cloud = fbm(q + cloud * 1.6);
                float body = saturate(1.0 - r);
                body = body * body * (3.0 - 2.0 * body);
                float a = body * saturate(cloud * 1.9 - 0.35);
                // fades into whatever it touches, and away right in front of the eye
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                a *= saturate((scene - i.eye) / (size * 0.45));
                a *= saturate((i.eye - 0.15) / 0.7);
                half3 c = i.color.rgb * (0.82 + 0.3 * cloud);
                return half4(c, saturate(a * i.color.a));
            }
            ENDHLSL
        }
    }
}

// Together: the smoke of ships' guns, puff by puff: as the smoke of a mountain (Plume.shader), but soft all the way out from its middle, so that no edge of light crosses the
// picture as it rolls by, and never thick right before the eye. uv -1..1 across a puff; uv1.x its own seed, uv1.y its size in metres. Vertex colour = its own colour, alpha how thick.
Shader "Together/ShipSmoke"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-12" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ShipSmoke"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TownLight.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; half4 color : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 info : TEXCOORD2; half4 color : COLOR; float3 n : TEXCOORD3; float eye : TEXCOORD4; };
            V vert(A i) { V o; o.ws = i.p.xyz; o.cs = TransformWorldToHClip(o.ws); o.eye = -TransformWorldToView(o.ws).z; o.uv = i.uv; o.info = float4(i.uv1, i.uv2); o.color = i.color; o.n = i.n; return o; }
            float billow(float2 p) { float v = 0, a = 0.5; for (int k = 0; k < 4; k++) { v += (1 - abs(tn2(p) * 2 - 1)) * a; p = p * 2.05 + 7.3; a *= 0.5; } return v; }
            half4 frag(V i) : SV_Target
            {
                float3 toEye = normalize(_WorldSpaceCameraPos - i.ws); float3 n; float a; float size = max(i.info.y, 1);
                {
                    float r = length(i.uv); if (r > 1) discard;
                    float2 q = i.uv * 1.25 + float2(i.info.x * 3.17, i.info.x * 5.71); float t = _Time.y * 0.012; float c = billow(q + float2(0, -t)), cx = billow(q + float2(0.09, -t)), cy = billow(q + float2(0, 0.09 - t));
                    float edge = 1 - r - (1 - c) * 0.30; a = smoothstep(0.0, 0.65, edge);
                    float3 nv = normalize(float3(i.uv + float2(c - cx, c - cy) * 2.2, sqrt(saturate(1 - r * r)) + 0.25));
                    n = normalize(mul((float3x3)UNITY_MATRIX_I_V, nv));
                }
                Light sun = GetMainLight(); half wrap = saturate((dot(n, sun.direction) + 0.35) / 1.35); wrap = lerp(wrap, smoothstep(0.30, 0.52, wrap), 0.7);
                half3 light = SampleSH(n) + _TgAmbient.rgb + sun.color * wrap * 0.85; half3 c3 = i.color.rgb * min(light, 1.4);
                float2 suv = GetNormalizedScreenSpaceUV(i.cs); float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams); a *= saturate((scene - i.eye) / (size * 0.35)); a *= smoothstep(1.5, 7 + size, length(_WorldSpaceCameraPos - i.ws));
                return half4(townAir(c3, i.ws), saturate(a * i.color.a));
            }
            ENDHLSL
        }
    }
}

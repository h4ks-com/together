// Together: what being under the water does to everything seen: blue-green with distance, light netted over the bottom.
// One sheet over the whole view; it only touches what is below the waterline, so the line crosses the view as you bob.
Shader "Together/Underwater"
{
    Properties { _Tint ("Tint", Color) = (0.16, 0.52, 0.62, 1) _Thick ("Thickness", Float) = 0.12 _Glow ("Lit from within", Color) = (0, 0, 0, 0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+450" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "TogetherWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Glow; float _Thick;
            CBUFFER_END
            float _TgWaterY;
            struct A { float4 p : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A i) { V o; o.positionCS = float4(i.p.xy * 2, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            half4 frag(V i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                float3 at = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 eye = GetCameraPositionWS();
                float3 dir = at - eye; float len = length(dir); dir /= max(len, 1e-4);
                float3 lens = eye + dir * 0.06;
                float line0 = _TgWaterY - lens.y + 0.004 * sin(uv.x * 9 + _TgWaterTime * 2.3);
                clip(line0);
                float d = len;
                if (dir.y > 1e-4) d = min(d, (_TgWaterY - eye.y) / dir.y);
                half3 ambient = SampleSH(half3(0, 1, 0));
                Light sun = GetMainLight();
                half3 lit = ambient + sun.color * saturate(sun.direction.y) * 0.5;
                half a = 1 - exp(-d * _Thick) * 0.88;
                half3 c = (_Tint.rgb * lit + _Glow.rgb * 0.5) * a;
                if (at.y < _TgWaterY && len < 40)
                {
                    half3 nn = normalize(cross(ddy(at), ddx(at)));
                    half net = TgCaustic(at.xz, _TgWaterTime) * saturate(abs(nn.y)) * exp(-d * 0.14);
                    c += net * (sun.color * saturate(sun.direction.y * 1.5) * 0.5 + ambient * 0.15 + _Glow.rgb * 0.5);
                }
                // the waterline itself: a thin bright rim
                c += (1 - smoothstep(0, 0.006, line0)) * 0.25 * lit;
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}

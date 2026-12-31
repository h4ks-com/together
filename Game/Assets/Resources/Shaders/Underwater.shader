// Together: what being under the water does to everything seen: pale green up toward the light, blue ahead, dark blue below and further off; a net of light over
// the bottom; and soft shafts that come down from the waves and sway as slowly as they do.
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
            #include "SeaWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Glow; float _Thick;
            CBUFFER_END
            float _TgWaterY;
            // the light the waves let down, along the way one looks: wide soft curtains, each followed up along the sun's way to the surface it came through
            half shafts(float3 eye, float3 dir, float d, float3 sun, float t)
            {
                float2 lean = sun.xz / max(0.45, sun.y) * 0.72; float most = min(d, 16), sum = 0;
                [loop] for (int i = 0; i < 10; i++)
                {
                    float l = most * (i + 0.5) / 10; float3 p = eye + dir * l; float low = max(0, _TgWaterY - p.y); float2 q = p.xz + lean * low; float n = tgwNoise(q * 0.62 + t * 0.10) * 0.62 + tgwNoise(q * 1.35 + 7 - t * 0.13) * 0.38;
                    sum += smoothstep(0.50, 0.80, n) * exp(-low * 0.13 - l * 0.09) * smoothstep(0, 0.5, low);
                }
                return sum / 10 * (1 - exp(-most * 0.35));
            }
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
                float deep = max(0, _TgWaterY - eye.y), dots = tgwDot(at.xz); half3 hue = lerp(lerp(half3(0.30, 0.50, 0.92), half3(0.72, 0.92, 1.06), smoothstep(-0.85, 0.05, dir.y)), half3(1.75, 1.45, 1.12), smoothstep(0.0, 0.85, dir.y)) * lerp(0.45, 1.08, exp(-deep * 0.07));
                half3 c = (_Tint.rgb * hue * lit + _Glow.rgb * 0.5) * a;
                if (at.y < _TgWaterY && len < 40)
                {
                    half3 nn = normalize(cross(ddy(at), ddx(at)));
                    half net = TgCaustic(at.xz, _TgWaterTime, saturate(0.25 + (_TgWaterY - at.y) * 0.12), dots) * saturate(abs(nn.y)) * exp(-d * 0.11) * smoothstep(0.02, 0.5, _TgWaterY - at.y);
                    c += net * (sun.color * saturate(sun.direction.y * 1.5) * 0.5 + ambient * 0.15 + _Glow.rgb * 0.5);
                }
                UNITY_BRANCH if (_TgSea.x < 0.99 && sun.direction.y > 0.02) c += shafts(eye, dir, d, sun.direction, _TgWaterTime) * (0.35 + 0.65 * pow(saturate(dot(dir, sun.direction) * 0.5 + 0.5), 2)) * saturate(sun.direction.y * 4) * 0.62 * sun.color * half3(0.55, 0.95, 0.88);
                // (round Undertow the water is another: clearer, dark below, its color going by where one looks)
                if (_TgSea.x > 0) { half w = seaThick(d); a = lerp(a, w, _TgSea.x); c = lerp(c, seaColor(dir, eye.y) * w + seaShafts(eye, dir, d, _TgWaterTime), _TgSea.x); }
                // the waterline itself: a thin bright rim
                c += (1 - smoothstep(0, 0.006, line0)) * 0.25 * lit;
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}

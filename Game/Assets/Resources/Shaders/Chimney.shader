// Together: smoke from the chimneys of a town, puff by puff. Nothing is sent and nothing is kept: where a puff is comes from the
// clock alone, here in the shader, so a whole town's chimneys are one mesh and one draw. A corner knows the top of its pot
// (POSITION), which corner it is (uv), its puff's place in the line and its pot's own number (uv1), and which pot of the list it
// belongs to (uv2.x: how strongly that one smokes just now is _Pot[n]). Vertex color: the color of that smoke.
Shader "Together/Chimney"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Chimney"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "TownLight.hlsl"
            #include "Wind.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _Pot[256];
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; half4 color : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 info : TEXCOORD2; half4 color : COLOR; float eye : TEXCOORD3; };
            V vert(A i)
            {
                V o = (V)0; float much = _Pot[(int)i.uv2.x], seed = i.uv1.y, life = 11 + 5 * seed;
                if (much < 0.01) { o.cs = float4(2, 2, 2, 1); return o; }
                float turn = _Time.y / life + i.uv1.x + seed * 7.31, age = frac(turn), mine = frac(sin(floor(turn) * 12.9898 + i.uv1.x * 78.233 + seed * 37.7) * 43758.5453);
                float3 pot = i.p.xyz; float gust = 0.15 + 0.85 * tgGust(pot.xz);
                // up quickly while it is hot, then over with the wind, wider and thinner
                float up = (2.2 + 5.6 * much) * pow(age, 0.88) / (1 + 0.8 * _TgBlow); float3 at = pot + float3(0, up, 0) + float3(0.86, 0, 0.5) * ((1.1 + 2.6 * gust) * pow(age, 1.5) * 2.6 * (1 + _TgBlow));
                float curl = age * 1.1; at += float3(sin(turn * 9 + seed * 40), 0.25 * sin(turn * 13 + mine * 6), cos(turn * 8 + seed * 23)) * (0.42 * curl);
                float size = lerp(0.15, 1.35, pow(age, 0.62)) * (0.72 + 0.5 * much) * (0.8 + 0.4 * mine), a = (mine - 0.5) * 2.4 + age * (mine - 0.5) * 2, c = cos(a), s = sin(a);
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20, high = UNITY_MATRIX_I_V._m01_m11_m21; at += (right * (c * i.uv.x - s * i.uv.y) + high * (s * i.uv.x + c * i.uv.y)) * size;
                o.ws = at; o.cs = TransformWorldToHClip(at); o.eye = -TransformWorldToView(at).z; o.uv = i.uv; o.info = float4(mine + seed, size, age, much);
                o.color = i.color; o.color.a *= smoothstep(0, 0.07, age) * pow(1 - age, 1.35) * lerp(0.24, 0.62, much) * saturate(much * 6); return o;
            }
            float billow(float2 p) { float v = 0, a = 0.5; for (int k = 0; k < 3; k++) { v += (1 - abs(tn2(p) * 2 - 1)) * a; p = p * 2.05 + 7.3; a *= 0.5; } return v; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv); if (r > 1) discard;
                float2 q = i.uv * 1.15 + float2(i.info.x * 3.17, i.info.x * 5.71); float t = _Time.y * 0.05; float c = billow(q + float2(0, -t)), cx = billow(q + float2(0.11, -t)), cy = billow(q + float2(0, 0.11 - t));
                float edge = 1 - r - (1 - c) * 0.44, a = smoothstep(0.0, 0.30, edge);      // (round heads of smoke, as it is painted)
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_I_V, normalize(float3(i.uv + float2(c - cx, c - cy) * 2.6, sqrt(saturate(1 - r * r)) + 0.3))));
                Light sun = GetMainLight(); half wrap = saturate((dot(n, sun.direction) + 0.4) / 1.4); wrap = lerp(wrap, smoothstep(0.28, 0.55, wrap), 0.65);
                half3 light = SampleSH(n) + _TgAmbient.rgb + sun.color * wrap * 0.8; half3 col = i.color.rgb * min(light, 1.35);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)), _ZBufferParams); a *= saturate((scene - i.eye) / max(0.05, i.info.y * 0.6)); a *= saturate((i.eye - 0.4) / 1.2);
                return half4(townAir(col, i.ws), saturate(a * i.color.a));
            }
            ENDHLSL
        }
    }
}

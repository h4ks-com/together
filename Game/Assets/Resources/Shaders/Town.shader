// Together: the town's buildings and things, all painted by their own vertices. colour.a: 0 plain; 1..200 a pane of
// glass (its number decides whether it is lit tonight); 255 a lamp. uv: windows drawn on the plain far-off shapes
// (x counts bays, y floors), or x = -2 for roof tiles (y: metres down the slope).
Shader "Together/Town"
{
    Properties { [HideInInspector] _Dummy ("", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #include "TownLight.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : COLOR; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = half4(srgb(i.c.rgb), i.c.a); return o; }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); half3 base = i.c.rgb; half code = i.c.a * 255.0; half glow = 0;
                float2 flat2 = abs(n.y) > 0.6 ? i.ws.xz : float2(dot(i.ws.xz, float2(-n.z, n.x)), i.ws.y);
                half paint = 0.93 + 0.09 * smoothstep(0.35, 0.65, tn2(flat2 * 0.9)) + 0.05 * smoothstep(0.4, 0.6, tn2(flat2 * 3.1));
                bool glass = code > 0.5 && code < 250.0;
                if (i.uv.x > -0.5)
                {
                    // a far-off wall: its windows
                    float2 cell = floor(i.uv), f = frac(i.uv); float fw = max(fwidth(i.uv.x), fwidth(i.uv.y));
                    half soft = saturate(1.4 - fw * 1.6);
                    float2 e = smoothstep(0.0, 0.02 + fw, f - float2(0.27, 0.28)) * smoothstep(0.0, 0.02 + fw, float2(0.73, 0.82) - f);
                    half w = e.x * e.y * soft + (1 - soft) * 0.24;
                    half r = th2(cell + 0.5);
                    base = lerp(base, srgb(half3(0.50, 0.60, 0.70)), w * 0.85);
                    glow = w * lerp(_TgTownLit, step(1 - _TgTownLit, r) * (0.6 + 0.5 * frac(r * 37.0)), soft);
                }
                else if (i.uv.x < -1.5)
                {
                    float q = frac(i.uv.y / 0.36); float far = saturate(fwidth(i.uv.y) * 2.2);      // rows of tiles
                    paint *= lerp(0.80 + 0.22 * smoothstep(0.0, 0.35, q), 0.97, far) * (0.94 + 0.12 * th2(floor(float2(dot(i.ws.xz, normalize(float2(-n.z, n.x) + 1e-4)) / 0.25, i.uv.y / 0.36))) * (1 - far));
                }
                if (glass) { glow = step(1 - _TgTownLit, (code - 1) / 199.0) * (0.55 + 0.4 * frac(code * 0.37)); paint = 0.92 + 0.12 * saturate(frac(flat2.x * 0.35 + flat2.y * 0.5) * 3 - 1.8); }
                half3 light = townLight(i.ws, n, i.cs);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(half3(0.74, 0.66, 0.84), 1, ao);
            #endif
                half3 c = base * paint * light;
                if (glass) { half3 v = normalize(_WorldSpaceCameraPos - i.ws); half fr = 0.08 + 0.5 * pow(1 - saturate(dot(n, v)), 4); c = lerp(c, _TgTownFar.rgb * 0.9 + 0.05, fr); }
                c += glow * _TgTownGlow.rgb;
                if (code > 250.0) c += base * _TgTownGlow.rgb * 1.6;
                return half4(townAir(c, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "TownShadow.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

// Together: what hovers in the sky town by the hundred (World/SkyTown.Drift.cs): umbrellas with their prints, balloons, paper lanterns, paper
// planes. The sun comes through the cloth of an umbrella to whoever stands under it; lanterns are lit from the inside, more after dark.
Shader "Together/OmDrift"
{
    Properties { _Prints ("The umbrellas' prints, eight by four", 2D) = "white" {} _Wishes ("What is written on the lanterns, eight by four", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "OmLight.hlsl"
        TEXTURE2D(_Prints); SAMPLER(sampler_Prints); TEXTURE2D(_Wishes); SAMPLER(sampler_Wishes);
        #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
        #include "UnityIndirect.cginc"
        struct Row { float3 at; float yaw; float3 look; float print, tilt, size, wide, seed; };      // print: which one; below 0: none, -2 a balloon, -3 a lantern, -4 paper
        StructuredBuffer<Row> _Rows; StructuredBuffer<uint> _Which;
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
        struct P { float3 ws; float3 n; float4 look; };
        float3 turn(float3 v, float3 a)      // (degrees: leaning forward, heading, leaning over; the last first)
        {
            float3 s, c; sincos(radians(a), s, c); v = float3(v.x * c.z - v.y * s.z, v.x * s.z + v.y * c.z, v.z);
            v = float3(v.x, v.y * c.x - v.z * s.x, v.y * s.x + v.z * c.x); return float3(v.x * c.y + v.z * s.y, v.y, v.z * c.y - v.x * s.y);
        }
        P place(A i, uint id)
        {
            Row r = _Rows[_Which[id]]; float t = _OmClock, s = r.seed, w; float3 at = r.at, a;
            if (r.print < -3.5) { w = t * 1.6 / max(3, r.wide) + s; at += float3(cos(w) * r.wide, sin(w * 2.3 + s) * 0.7, sin(w) * r.wide); a = float3(-cos(w * 2.3 + s) * 9, -degrees(w), 14); }      // (a paper plane goes round and round, its nose along its way)
            else { w = t * 0.05 + s; at += float3(cos(w) * r.wide, sin(t * 0.55 + s * 3) * 0.10 * r.size, sin(w * 1.3) * r.wide); a = float3(r.tilt + sin(t * 0.43 + s * 5) * (r.print < -1.5 && r.print > -2.5 ? 5 : 2.5), r.yaw + sin(t * 0.17 + s) * 12, sin(t * 0.37 + s * 2) * 2.5); }
            P o; o.ws = at + turn(i.p.xyz * r.size, a); o.n = turn(i.n, a); o.look = float4(r.look, r.print); return o;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : COLOR; nointerpolation float4 look : TEXCOORD3; };
            V vert(A i, uint id : SV_InstanceID)
            {
                InitIndirectDrawArgs(0); P q = place(i, GetIndirectInstanceID(id)); V o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; o.uv = i.uv; o.c = i.c; o.look = q.look; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 eye = normalize(_WorldSpaceCameraPos - i.ws); half3 n = normalize(i.n); half3 out_ = n; if (dot(n, eye) < 0) n = -n; bool cloth = i.uv.x >= 0 && i.uv.x < 1.5, lamp = i.look.w < -2.5 && i.look.w > -3.5, rubber = i.look.w < -1.5 && i.look.w > -2.5;
                float cell = max(i.look.w, 0); float2 uv = (float2(fmod(cell, 8), 3 - floor(cell / 8)) + clamp(i.uv, 0.004, 0.996)) / float2(8, 4);
                half3 c = SAMPLE_TEXTURE2D_GRAD(_Prints, sampler_Prints, uv, ddx(i.uv) / float2(8, 4), ddy(i.uv) / float2(8, 4)).rgb; c = cloth ? c : i.c.rgb * (i.look.w < 0 ? i.look.rgb : half3(1, 1, 1));
                if (lamp && i.uv.x > 1.5)      // somebody's wish, by hand, on both its sides
                {
                    float k = round((-3 - i.look.w) * 100); float2 at = (float2(fmod(k, 8), 3 - floor(k / 8)) + float2(clamp((frac(i.uv.x) - 0.5) * 1.5 + 0.5, 0.01, 0.99), clamp((i.uv.y - 0.5) * 1.12 + 0.5, 0.01, 0.99))) / float2(8, 4);
                    c *= lerp(0.22, 1, SAMPLE_TEXTURE2D_GRAD(_Wishes, sampler_Wishes, at, ddx(i.uv) / float2(8, 4), ddy(i.uv) / float2(8, 4)).r);
                }
                half3 sun; half2 reach = omReach(i.ws); half3 light = omLit(i.ws, n, i.cs, reach, sun); half night = omNight(), f = 1 - saturate(dot(n, eye)); half3 col = c * light * 0.95;
                if (cloth) { half under = saturate(-dot(n, _OmSunDir.xyz)); col += c * (0.17 + 0.10 * night) + c * _OmSun.rgb * reach.x * under * 0.75 + c * omSurround(out_, reach.y) * (dot(out_, eye) < 0 ? 0.42 : 0.0); }      // (from below: the light on its other side comes through)
                if (rubber) { half3 r = reflect(-eye, n); col += omMirror(r, reach) * (0.05 + 0.32 * f * f * f) + c * f * 0.16 + c * 0.08; half g = pow(saturate(dot(r, normalize(_OmSunDir.xyz + float3(0, 0.4, 0)))), 40); col += g * 0.55; }
                if (lamp) col += c * i.c.a * lerp(0.42, 1.75, night) * (0.9 + 0.1 * sin(_OmClock * 5 + i.look.x * 60 + i.ws.x));
                if (i.look.w < -3.5) col += c * 0.12;
                return half4(omAir(col, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float3 _LightDirection;
            float4 vert(A i, uint id : SV_InstanceID) : SV_POSITION { InitIndirectDrawArgs(0); float3 ws = place(i, GetIndirectInstanceID(id)).ws; float4 cs = TransformWorldToHClip(ws + _LightDirection * 0.02);
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs; }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A i, uint id : SV_InstanceID) : SV_POSITION { InitIndirectDrawArgs(0); return TransformWorldToHClip(place(i, GetIndirectInstanceID(id)).ws); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct N { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            N vert(A i, uint id : SV_InstanceID) { InitIndirectDrawArgs(0); P q = place(i, GetIndirectInstanceID(id)); N o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; return o; }
            half4 frag(N i) : SV_Target { half3 n = normalize(i.n); if (dot(n, _WorldSpaceCameraPos - i.ws) < 0) n = -n; return half4(n, 0); }
            ENDHLSL
        }
    }
}

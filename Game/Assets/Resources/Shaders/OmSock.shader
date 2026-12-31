// Together: odd socks by the thousand, each drawn from a row of numbers (World/SkySocks.cs): where, which way its leg points, how it is
// turned, how big, its two colors, its pattern, and what it does: hangs still, goes slowly round the Hall, or is on its way there on the wind.
Shader "Together/OmSock"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "OmLight.hlsl"
        #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
        #include "UnityIndirect.cginc"
        struct Sock { float3 at; float turn; float3 leg; float size; uint look; float seed; float2 more; };      // look: first color, second, pattern, what it does (a byte each); more: on a stream, how far off its line
        StructuredBuffer<Sock> _Socks; StructuredBuffer<uint> _Which; StructuredBuffer<float4> _Way;      // _Way: the streams' lines, one after the other
        float4 _OmHues[24]; float4 _OmMid, _OmHall;      // where the town hangs; the Hall's axis (x, z), how fast its socks go round
        float4 _WayAt[8];                                // of every stream: where its line begins in _Way, how many places, meters a second
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 k : TEXCOORD0; };      // k: which ring along the sock (0 cuff .. 13 toe), how far round
        struct P { float3 ws; half3 n; half3 c; };
        half3 hue(uint i) { return _OmHues[min(i, 23)].rgb; }
        P place(A i, uint id)
        {
            Sock s = _Socks[_Which[id]]; float3 z = normalize(s.leg), x = normalize(cross(z, abs(z.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), y = cross(z, x); uint what = s.look >> 24; float g = s.turn, sway = sin(_OmClock * 1.3 + s.seed * 40); float3 at = s.at;
            if (what == 0) g += sway * 0.10;
            if (what >= 10)
            {
                float4 w = _WayAt[what - 10]; float m = frac(s.at.x + _OmClock * w.z / w.w) * (w.y - 1); int j = (int)m; float3 p = lerp(_Way[(int)w.x + j].xyz, _Way[(int)w.x + min(j + 1, (int)w.y - 1)].xyz, m - j); float a = _OmClock * 0.5 + s.seed * 6.283; at = p + float3(sin(a) * s.at.y + s.more.x, cos(a * 0.8) * s.at.z, cos(a) * s.more.y) * 1.2; g += _OmClock * (0.5 + s.seed); z = normalize(z + 0.6 * float3(sin(a), cos(a * 1.3), sin(a * 0.7))); x = normalize(cross(z, abs(z.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))); y = cross(z, x);
                s.size *= smoothstep(0, 0.04, m / (w.y - 1)) * smoothstep(1, 0.97, m / (w.y - 1));
            }
            float cg = cos(g), sg = sin(g); float3 X = x * cg + y * sg, Y = y * cg - x * sg; float3 l = i.p.xyz; 
            if (what == 2) l.xz += float2(sin(_OmClock * 3.1 - l.z * 9), 0) * (0.30 - l.z) * 0.18;      // (the big one that shows the wind)
            float3 r = (X * l.x + Y * l.y + z * l.z) * s.size; half3 n = X * i.n.x + Y * i.n.y + z * i.n.z;
            if (what == 1)
            {
                float h = _OmHall.z * _OmClock, c = cos(h), d = sin(h); at.xz -= _OmHall.xy; at.y += sin(_OmClock * 0.6 + s.seed * 30) * 0.14; at.xz = float2(at.x * c - at.z * d, at.x * d + at.z * c) + _OmHall.xy; r.xz = float2(r.x * c - r.z * d, r.x * d + r.z * c); n.xz = half2(n.x * c - n.z * d, n.x * d + n.z * c);
            }
            uint k = (uint)(i.k.x + 0.5), pat = (s.look >> 16) & 255; bool heel = k == 6 || k == 7, toe = k >= 11, cuff = k == 0; bool two = pat == 0 ? heel || toe || cuff : pat == 1 ? (k % 2 == 0 && !toe) || cuff : pat == 2 ? cuff : pat == 3 ? k >= 7 : (k / 2) % 2 == 0 || toe;
            P o; o.ws = at + r + _OmMid.xyz; o.n = n; o.c = two ? hue((s.look >> 8) & 255) : hue(s.look & 255); return o;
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
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half3 c : COLOR; };
            V vert(A i, uint id : SV_InstanceID) { InitIndirectDrawArgs(0); P q = place(i, GetIndirectInstanceID(id)); V o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; o.c = q.c; return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.n) * (front ? 1 : -1), sun; half2 reach = omReach(i.ws); half3 light = omLit(i.ws, n, i.cs, reach, sun); half f = 1 - saturate(dot(n, normalize(_WorldSpaceCameraPos - i.ws)));
                half3 c = i.c * light * 0.92 + i.c * (0.16 + 0.42 * omNight()) + i.c * f * f * 0.14; return half4(omAir(c, i.ws), 1);      // (wool: a soft edge of light; and they shine a little, after dark more)
            }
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
            struct N { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            N vert(A i, uint id : SV_InstanceID) { InitIndirectDrawArgs(0); P q = place(i, GetIndirectInstanceID(id)); N o; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; return o; }
            half4 frag(N i, bool front : SV_IsFrontFace) : SV_Target { return half4(normalize(i.n) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}

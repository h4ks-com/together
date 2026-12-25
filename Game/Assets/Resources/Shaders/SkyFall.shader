// Together: what is in the air of the big land (World/Weather.cs): snowflakes, rain, blown sand, embers, pollen, fireflies.
// One cloud of specks around whoever looks: each keeps its own place in the world as they walk and comes round again on the
// other side of a box, so nothing is made or thrown away.
Shader "Together/SkyFall"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 0.9) _Box ("Box", Vector) = (36, 22, 36, 0) _Shift ("Shift", Vector) = (0, 0, 0, 0) _Way ("Way it falls (m/s)", Vector) = (0, -1, 0, 0)
        _Look ("Size, stretch, sway, how round", Vector) = (0.03, 0, 0.4, 1) _Much ("Share there, nearest, glow, blink", Vector) = (1, 0.4, 0, 0) _Low ("Keeps to: from, to (m over the ground), the ground", Vector) = (-1000, 1000, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; float4 _Box, _Shift, _Way, _Look, _Much, _Low;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 r : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 eye = _WorldSpaceCameraPos, box = _Box.xyz; float t = _Time.y;
                float3 at = i.p.xyz * box + _Shift.xyz; at += _Look.z * float3(sin(t * (0.7 + i.r.x) + i.r.y * 6.28), 0.35 * sin(t * (0.9 + i.r.z) + i.r.x * 6.28), cos(t * (0.6 + i.r.y) + i.r.z * 6.28));
                float3 off = frac((at - eye) / box + 0.5) - 0.5; float3 ws = eye + off * box; float d = length(off * box);
                half a = saturate((0.5 - max(abs(off.x), max(abs(off.y), abs(off.z)))) * 7) * smoothstep(_Much.y, _Much.y + 1.2, d) * step(i.r.w, _Much.x);
                float over = ws.y - _Low.z; a *= smoothstep(_Low.x, _Low.x + 0.6, over) * (1 - smoothstep(_Low.y * 0.6, _Low.y, over));
                float size = _Look.x * (0.6 + 0.8 * i.r.z); size = max(size, d * 0.0009);
                float3 look = normalize(ws - eye), up, side;
                if (_Look.y > 0) { up = normalize(_Way.xyz - look * dot(_Way.xyz, look) + 1e-4); side = normalize(cross(look, up)); }
                else { side = normalize(cross(look, float3(0, 1, 0.01))); up = cross(side, look); }
                if (_Much.w > 0) a *= smoothstep(0.35, 0.8, sin(t * (0.6 + 0.9 * i.r.x) + i.r.y * 6.28) * 0.5 + 0.5) ;
                ws += (side * (i.uv.x - 0.5) + up * (i.uv.y - 0.5) * (1 + _Look.y)) * size * 2 * step(0.004, a);
                Light sun = GetMainLight(); half3 lit = lerp(SampleSH(half3(0, 1, 0)) + sun.color * (0.25 + 0.45 * saturate(sun.direction.y)), half3(1, 1, 1), saturate(_Much.z));
                o.c = half4(_Tint.rgb * lit * (1 + _Much.z * 1.6), _Tint.a * a); o.uv = i.uv; o.cs = TransformWorldToHClip(ws); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2; half a = lerp(saturate(1 - abs(i.uv.x - 0.5) * 2) * saturate(sin(i.uv.y * 3.14159)), smoothstep(1, 0.55, r), _Look.w); return half4(i.c.rgb, i.c.a * a);
            }
            ENDHLSL
        }
    }
}

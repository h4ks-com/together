// Together: small warm lights near by (a sparkler's sparks and the line it writes, the ember of a fuse, a sky lantern's flame far off). The game says
// each frame where each one is and how bright (Fireworks/Sparks.cs); here it is only turned to the eye. One too small for a dot of the picture is
// drawn a dot wide and fainter, as the stars of the fireworks are, so nothing sparkles as it moves.
Shader "Together/Sparks"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+19" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off Cull Off ZTest LEqual
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Safe.hlsl"
            // corner: x, y of the quad; size: how large, and 1 for a round light or 0 for a line (whose y is how faint along it)
            struct A { float3 at : POSITION; float3 way : NORMAL; half4 c : COLOR; float2 corner : TEXCOORD0; float2 size : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float3 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 ws = i.at; float w = max(TransformWorldToHClip(ws).w, 0.01), dot1 = 2.0 / (UNITY_MATRIX_P._m11 * _ScreenParams.y) * w; bool head = i.size.y > 0.5;
                float wide = max(i.size.x, abs(dot1) * (head ? 2.2 : 0.9)), thin = saturate(i.size.x / wide); half dim = head ? thin * thin : thin;
                if (head) { ws += (UNITY_MATRIX_V[0].xyz * i.corner.x + UNITY_MATRIX_V[1].xyz * i.corner.y) * wide; o.uv = float3(i.corner, 1); }
                else { ws += tgUnit(cross(ws - _WorldSpaceCameraPos, i.way), UNITY_MATRIX_V[0].xyz) * i.corner.x * wide; o.uv = float3(i.corner.x, 0, 0); }
                o.cs = TransformWorldToHClip(ws); o.c = half4(i.c.rgb * dim, 1); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half a; if (i.uv.z > 0.5) { half r = saturate(dot(i.uv.xy, i.uv.xy)), s = 1 - r; a = s * s * s * 0.55 + smoothstep(0.16, 0.0, r) * 1.3; } else { half s = 1 - abs(i.uv.x); a = s * s * (3 - 2 * s); }
                return half4(tgSafe(i.c.rgb * a), 0);
            }
            ENDHLSL
        }
    }
}

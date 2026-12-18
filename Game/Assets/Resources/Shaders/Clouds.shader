// Together: the clouds that can be flown through: a stack of thin sheets, each a slice through the same rounded heaps.
// uv.y = how high in the stack (0 the flat undersides, 1 the tops). Colours are the sky's own (Clouds.cs).
Shader "Together/Clouds"
{
    Properties { _Noise ("Noise", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Clouds"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            half4 _Light, _Shade, _Far, _Sun; float4 _SunDir; float _Cover, _Drift, _Reach;
            half4 _TgCel;       // the look on this computer (World/Looks.cs): x, the anime look's crisp clouds (0 in Painted)
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float h : TEXCOORD1; };
            Varyings vert(Attributes i) { Varyings o; o.ws = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.h = i.uv.y; return o; }
            // how deep in a heap (over 0: cloud), the same sum as Clouds.Thick
            float thick(float2 p, float h)
            {
                p.x -= _Drift;
                float big = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, p / 2600.0, 0).r, mid = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, p / 610.0 + 0.37, 0).r, small = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, p / 143.0 + h * 0.07, 0).r;
                float n = big * 0.5 + mid * 0.36 + small * 0.14;
                float need = 1.0 - _Cover + 0.34 * h * h + 0.10 * pow(1.0 - h, 6.0);
                return (n - need) * 7.0;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 to = i.ws - _WorldSpaceCameraPos; float d = length(to);
                float t = thick(i.ws.xz, i.h);
                float a = saturate(t);
                a = a * a * (3 - 2 * a) * 0.62;
                UNITY_BRANCH if (_TgCel.x > 0) a = lerp(a, smoothstep(0.0, 0.3, t) * 0.8, _TgCel.x);      // (the anime look: crisp edges)
                a *= smoothstep(6.0, 70.0, d) * (1.0 - smoothstep(_Reach * 0.55, _Reach, d));
                clip(a - 0.004);
                float toSun = thick(i.ws.xz + _SunDir.xz * 55.0, i.h);
                half lit = saturate(0.25 + 0.75 * i.h + saturate(t - toSun) * 0.35 - saturate(toSun - t) * 0.2);
                lit = lerp(lit, smoothstep(0.5, 0.56, lit) * 0.85 + 0.15, _TgCel.x);      // (the anime look: lit and shaded, a hard line between)
                half3 c = lerp(_Shade.rgb, _Light.rgb, lit);
                c += _Sun.rgb * pow(saturate(dot(to / d, normalize(_SunDir.xyz))), 10.0) * 0.12 * (1 - saturate(t * 0.5));
                c = lerp(c, _Far.rgb, saturate(d / _Reach) * 0.55);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}

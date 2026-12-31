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
            #include "Assets/Resources/Shaders/SkyCommon.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            half4 _Light, _Shade, _Far, _Sun; float4 _SunDir; float _Cover, _Drift, _Reach;
            float _Under;               // how high the eyes are when the first of them is seen (Clouds.cs)
            float _Slab, _Depth;        // how deep a slab each sheet stands for, and the whole deck, in metres (Clouds.cs)
            float _Gather;              // 1: each sheet gathers its slab (0: the old way, one look per sheet: the test compares)
            // a different small offset for every pixel (interleaved gradient noise), so the few looks along a slab leave no bands
            float ign(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float h : TEXCOORD1; half3 light : TEXCOORD2; half3 shade : TEXCOORD3; half3 far : TEXCOORD4; float seen : TEXCOORD5; };
            Varyings vert(Attributes i) { Varyings o; o.ws = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.h = i.uv.y;
                // Their paints: with the rich sky from the same pots as its painted clouds (SkyCommon.hlsl), so that the two never disagree about the light.
                o.light = _Light.rgb; o.shade = _Shade.rgb; o.far = _Far.rgb;
                UNITY_BRANCH if (_TgSkyRich > 0.001)
                {
                    TgSky s = tgSkyNow(); TgTone t = tgrich_tone(s);
                    float3 d = normalize(o.ws - _WorldSpaceCameraPos + float3(0, 1e-3, 0)); float m = saturate(dot(d, normalize(s.sunDir)));
                    float3 air = tgrich_air(s, t, d, max(d.y, 0.0)), light, shade, deepest; tgrich_paints(s, t, air, m * m, light, shade, deepest);
                    half k = saturate(_TgSkyRich); o.light = lerp(o.light, light, k); o.shade = lerp(o.shade, lerp(shade, deepest, 0.4), k); o.far = lerp(o.far, air, k);
                }
                // From far below the sheets run into one another as smears, before the painted clouds that say it better: there they are out, and come
                // as one rises to them (Clouds.cs doesn't draw them at all while there is nothing of them).
                o.seen = 1 - saturate(_TgSkyRich) * (1 - smoothstep(_Under, _Under + 75.0, _WorldSpaceCameraPos.y));
                return o; }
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
                float3 to = i.ws - _WorldSpaceCameraPos; float d = length(to); float3 dir = to / max(d, 1e-3);
                // Each sheet stands for the slab of cloud between it and its neighbours. The cloud is gathered along the stretch
                // of the line of sight that crosses that slab (long when the deck is seen slantwise, from the shore or a
                // balloon), so the sheets meet with no gaps between them: one sheet's edge no longer shows as a stripe of its own.
                float span = min(_Slab * 0.5 / max(abs(dir.y), 1e-3), 160.0) * _Gather;
                float j = ign(i.positionCS.xy);
                float t = 0, a = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float s = ((k + j) * 0.25 * 2.0 - 1.0) * span;
                    float3 p = i.ws + dir * s;
                    float tk = thick(p.xz, saturate(i.h + (p.y - i.ws.y) / _Depth));
                    float ak = saturate(tk);
                    t += tk * 0.25; a += ak * ak * (3 - 2 * ak) * 0.25;
                }
                a *= 0.62 * i.seen;
                a *= smoothstep(6.0, 70.0, d) * (1.0 - smoothstep(_Reach * 0.55, _Reach, d));
                clip(a - 0.004);
                float toSun = thick(i.ws.xz + _SunDir.xz * 55.0, i.h);
                half lit = saturate(0.25 + 0.75 * i.h + saturate(t - toSun) * 0.35 - saturate(toSun - t) * 0.2);
                // (no hard edges here, in any look: a hard edge on each sheet shows as a stripe per sheet when seen from low
                // down; the anime look's crisp clouds are the sky's own)
                half3 c = lerp(i.shade, i.light, lit);
                c += _Sun.rgb * pow(saturate(dot(to / d, normalize(_SunDir.xyz))), 10.0) * 0.12 * (1 - saturate(t * 0.5));
                c = lerp(c, i.far, saturate(d / _Reach) * 0.55);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}

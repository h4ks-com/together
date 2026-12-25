// Together: water to swim in. Clear at the edge and deeper blue the further you look through it, with a net of light on
// the bottom, the sky lying on it, small glints, rings where something went in, and a line of foam where it meets a
// shore. Looked at from below it is the bright rippling ceiling it is.
Shader "Together/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.55, 0.88, 0.90, 1)
        _Deep ("Deep", Color) = (0.10, 0.42, 0.58, 1)
        _Fade ("Metres to deep", Float) = 3.5
        _Max ("How solid when deep", Range(0, 1)) = 0.85
        _Ripple ("Ripples", Range(0, 1)) = 0.35
        _Wave ("Swell height", Float) = 0
        _Foam ("Foam at the edge (metres deep)", Float) = 0
        _Net ("Net of light", Range(0, 2)) = 0.7
        _Glow ("Lit from within", Color) = (0, 0, 0, 0)
        _Flow ("A river (its corners say which way it runs, and where it breaks white)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "TogetherWater.hlsl"
            #include "SkyCommon.hlsl"
            half4 _TgLook2;     // the look on this computer (World/Looks.cs): z, the very sky of the moment lies on the water
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Glow;
                float _Fade, _Max, _Ripple, _Wave, _Foam, _Net, _Flow;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };      // (color.r: how much of the swell reaches this point; the sea says, and it dies away towards the shore)
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float fog : TEXCOORD1; half4 color : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                if (_Wave > 0) o.ws.y += TgSwell(o.ws.xz, _TgWaterTime, _Wave) * i.color.r;
                o.positionCS = TransformWorldToHClip(o.ws); o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                float3 bed = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 toEye = GetWorldSpaceViewDir(i.ws);
                float dist = length(toEye);
                half3 v = toEye / max(dist, 1e-4);
                bool above = v.y > 0;
                float t = _TgWaterTime;
                float2 slope = TgRipples(i.ws.xz, t) * _Ripple * saturate(1.3 - dist * 0.012); half white = 0;
                UNITY_BRANCH if (_Flow > 0)
                {
                    // carried along by the stream: the ripples slide with it, two lots by turns so neither is ever seen to jump back
                    float2 run = (i.color.gb * 2 - 1) * 3.0; float a0 = frac(t * 0.45), a1 = frac(t * 0.45 + 0.5); half even = abs(1 - 2 * a0);
                    float2 q0 = i.ws.xz - run * (a0 / 0.45), q1 = i.ws.xz - run * (a1 / 0.45);
                    slope = lerp(TgRipples(q0, t * 0.5), TgRipples(q1 + 7.7, t * 0.5), even) * _Ripple * (0.7 + 0.5 * length(run)) * saturate(1.3 - dist * 0.012);
                    float lace2 = lerp(TgCaustic(q0 * 0.9, t * 0.3), TgCaustic(q1 * 0.9 + 3.1, t * 0.3), even); white = saturate(i.color.a * (0.35 + 1.1 * lace2) + smoothstep(0.75, 1, i.color.a) * 0.5);
                }
                if (_Wave > 0) slope += TgRipples(i.ws.xz * 0.23, t * 0.6) * _Ripple * 0.8;
                float3 ring = TgRings(i.ws.xz);
                slope += ring.xy * 0.9;
                half3 n = normalize(half3(-slope.x, 1.6, -slope.y));
                Light sun = GetMainLight();
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 lit = ambient + sun.color * saturate(sun.direction.y) * 0.55;
                if (!above)
                {
                    // from below: a bright ceiling straight up, dim and blue towards the sides
                    half up = saturate(-v.y);
                    half window = smoothstep(0.45, 0.8, up + dot(slope, half2(0.25, 0.25)));
                    half3 c = lerp(_Deep.rgb * 0.9, lerp(_Shallow.rgb, half3(1, 1, 1), 0.5), window) * lit + _Glow.rgb * 0.5;
                    c += ring.z * 0.3 * lit;
                    half a = lerp(0.9, 0.35, window);
                    return half4(c * a, a);
                }
                float path = raw == UNITY_RAW_FAR_CLIP_VALUE ? 60 : length(bed - i.ws);
                float down = max(0, i.ws.y - bed.y);
                half far = 1 - exp(-path / _Fade);
                half a = lerp(0.16, _Max, far);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, saturate(far * 1.15)) * lit + _Glow.rgb * (0.35 + 0.65 * far);
                half3 c = body * a;
                // the net of light on the bottom, fading as the water deepens
                if (_Net > 0 && path < 14)
                {
                    half net = TgCaustic(bed.xz + sun.direction.xz / max(0.3, sun.direction.y) * down, t) * exp(-path * 0.28) * saturate(down * 4);
                    c += net * _Net * (sun.color * saturate(sun.direction.y * 1.5) * 0.45 + ambient * 0.12 + _Glow.rgb * 0.5);
                }
                // the sky lying on it
                half fres = 0.03 + 0.97 * pow(1 - saturate(dot(n, v)), 5);
                fres = min(fres, 0.75);
                half3 r = reflect(-v, n); r.y = abs(r.y);
                half3 sky;
                UNITY_BRANCH if (_TgLook2.z > 0.5) sky = tgSkyMirrored(r, 0.12h); else sky = GlossyEnvironmentReflection(r, 0.12h, 1.0h);
                sky = max(sky, ambient * 0.6);
                c = lerp(c, sky, fres); a = lerp(a, 1, fres);
                // glints
                half3 h = normalize(v + sun.direction);
                half g = smoothstep(0.55, 0.75, pow(saturate(dot(n, h)), 260));
                c += g * sun.color * 0.9;
                c += ring.z * 0.35 * lit; a = saturate(a + ring.z * 0.2);
                if (_Foam > 0)
                {
                    float lap = sin(t * 0.7 + dot(i.ws.xz, float2(0.11, 0.07))) * 0.35 + 0.65;
                    float edge = 1 - saturate(down / (_Foam * lap));
                    float lace = TgCaustic(i.ws.xz * 0.7, t * 0.5) * 0.8 + 0.2;
                    half f = saturate(smoothstep(0.55, 0.8, edge) + edge * lace * 0.9) * 0.85;
                    c = lerp(c, half3(0.96, 0.98, 1) * lit, f); a = lerp(a, 1, f);
                }
                c = lerp(c, half3(0.95, 0.98, 1) * lit, white * 0.9); a = lerp(a, 1, white * 0.9);
                c = MixFogColor(c, unity_FogColor.rgb * a, i.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}

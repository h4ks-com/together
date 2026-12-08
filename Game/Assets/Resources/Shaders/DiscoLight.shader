// Together: a mirror ball's light. Added on top of whatever it lands on (vertex colour = colour, alpha = brightness).
// _Kind 0: a sharp dot on a surface (uv -1..1). 1: a faint beam through the air (uv.x across -1..1, uv.y metres from
// the ball). 2: a star-shaped glint on the ball's tiles (uv -1..1). 3: a laser line, through the air or on a surface
// (uv.x across -1..1, uv.y metres along).
Shader "Together/DiscoLight"
{
    Properties
    {
        [Enum(Dot,0,Beam,1,Glint,2,Laser,3)] _Kind ("Kind", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Disco"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Kind;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 positionWS : TEXCOORD1; nointerpolation float shape : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                o.color = i.color;
                o.shape = i.uv1.x;
                return o;
            }

            // ---- the dots' shapes, as signed distances (negative inside) in the quad's -1..1 space, +y up
            float sdSeg(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }
            float sdEllipse(float2 p, float2 c, float2 r) { float2 q = (p - c) / r; return (length(q) - 1.0) * min(r.x, r.y); }
            float sdBox(float2 p, float2 b, float rad) { float2 d = abs(p) - b + rad; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - rad; }
            float2 rot2(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
            // folds the plane into one of n equal wedges round the middle (the wedge pointing up)
            float2 fold(float2 p, float n)
            {
                float sector = 6.2831853 / n;
                float a = atan2(p.x, p.y);
                a = (frac(a / sector + 0.5) - 0.5) * sector;
                float r = length(p);
                return float2(abs(sin(a)) * r, cos(a) * r);
            }
            float sdHeart(float2 p)
            {
                p = float2(p.x, p.y + 0.95) * 0.56;
                p.x = abs(p.x);
                float d;
                if (p.y + p.x > 1.0) d = length(p - float2(0.25, 0.75)) - 0.35355;
                else d = sqrt(min(dot(p - float2(0, 1), p - float2(0, 1)), dot(p - 0.5 * max(p.x + p.y, 0.0), p - 0.5 * max(p.x + p.y, 0.0)))) * sign(p.x - p.y);
                return d / 0.56;
            }
            float sdStar(float2 p)
            {
                const float2 k1 = float2(0.809016994, -0.587785252);
                const float2 k2 = float2(-k1.x, k1.y);
                float r = 0.95, rf = 0.45;
                p.y += 0.08;
                p.x = abs(p.x);
                p -= 2.0 * max(dot(k1, p), 0.0) * k1;
                p -= 2.0 * max(dot(k2, p), 0.0) * k2;
                p.x = abs(p.x);
                p.y -= r;
                float2 ba = rf * float2(-k1.y, k1.x) - float2(0, 1);
                float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
                return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
            }
            float sdMoon(float2 p) { return max(length(p) - 0.82, -(length(p - float2(0.4, 0.22)) - 0.66)); }
            float sdDiamond(float2 p) { float2 q = abs(p); return (q.x * 0.95 + q.y * 0.58 - 0.55) / 1.113; }
            float sdSnowflake(float2 p)
            {
                float2 q = fold(p, 6.0);
                float d = sdSeg(q, float2(0, 0), float2(0, 0.88)) - 0.075;
                d = min(d, sdSeg(q, float2(0, 0.42), float2(0.24, 0.64)) - 0.055);
                d = min(d, sdSeg(q, float2(0, 0.66), float2(0.15, 0.8)) - 0.045);
                return min(d, length(p) - 0.17);
            }
            float sdButterfly(float2 p)
            {
                float2 q = float2(abs(p.x), p.y);
                float d = sdEllipse(rot2(q - float2(0.42, 0.28), 0.5), 0, float2(0.44, 0.34));
                d = min(d, sdEllipse(rot2(q - float2(0.3, -0.36), -0.45), 0, float2(0.3, 0.24)));
                d = min(d, sdSeg(p, float2(0, -0.55), float2(0, 0.42)) - 0.07);
                d = min(d, sdSeg(q, float2(0.02, 0.42), float2(0.22, 0.86)) - 0.025);
                return d;
            }
            float sdNote(float2 p)
            {
                float d = sdEllipse(rot2(p - float2(-0.22, -0.58), 0.35), 0, float2(0.3, 0.21));
                d = min(d, sdSeg(p, float2(0.05, -0.55), float2(0.05, 0.85)) - 0.055);
                d = min(d, sdSeg(p, float2(0.05, 0.85), float2(0.38, 0.5)) - 0.06);
                d = min(d, sdSeg(p, float2(0.38, 0.5), float2(0.32, 0.18)) - 0.05);
                return d;
            }
            float sdNotes(float2 p)
            {
                float d = sdEllipse(rot2(p - float2(-0.55, -0.6), 0.35), 0, float2(0.25, 0.18));
                d = min(d, sdEllipse(rot2(p - float2(0.4, -0.45), 0.35), 0, float2(0.25, 0.18)));
                d = min(d, sdSeg(p, float2(-0.33, -0.58), float2(-0.33, 0.62)) - 0.05);
                d = min(d, sdSeg(p, float2(0.62, -0.43), float2(0.62, 0.78)) - 0.05);
                d = min(d, sdSeg(p, float2(-0.33, 0.62), float2(0.62, 0.78)) - 0.1);
                return d;
            }
            float sdFlower(float2 p)
            {
                float2 q = fold(p, 5.0);
                return min(sdEllipse(q, float2(0, 0.52), float2(0.27, 0.42)), length(p) - 0.24);
            }
            // 0 circle, 1 rectangle, 2 heart, 3 star, 4 moon, 5 diamond, 6 snowflake, 7 butterfly, 8 note, 9 two notes, 10 flower
            float shapeDist(float2 p, float s)
            {
                if (s < 0.5) return length(p) - 0.9;
                if (s < 1.5) return sdBox(p, float2(0.38, 0.95), 0.05);
                if (s < 2.5) return sdHeart(p);
                if (s < 3.5) return sdStar(p);
                if (s < 4.5) return sdMoon(p);
                if (s < 5.5) return sdDiamond(p);
                if (s < 6.5) return sdSnowflake(p);
                if (s < 7.5) return sdButterfly(p);
                if (s < 8.5) return sdNote(p);
                if (s < 9.5) return sdNotes(p);
                return sdFlower(p);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.color.rgb;
                half k = i.color.a;
                if (_Kind < 0.5)
                {
                    // a crisp-edged shape with a brighter middle and the faintest halo
                    float d = shapeDist(i.uv, i.shape);
                    float fw = max(fwidth(d), 1e-4) * 0.75;
                    float fill = saturate(0.5 - d / fw);
                    float core = saturate(-d * 3.0) * 0.5;
                    float halo = saturate(1.0 - max(d, 0.0) * 6.0) * (1.0 - fill) * 0.12;
                    return half4(c * k * (fill + core * fill + halo), 1);
                }
                if (_Kind < 1.5)
                {
                    // soft across, fading in from the ball and out with distance, with a slow drift of dust in the air
                    float x = i.uv.x;
                    float across = (1.0 - x * x); across *= across;
                    float d = i.uv.y;
                    float along = smoothstep(0.0, 0.25, d) * (1.0 / (1.0 + d * 0.22));
                    float dust = 0.7 + 0.3 * sin(d * 9.0 - _Time.y * 0.9 + i.positionWS.x * 3.0 + i.positionWS.z * 2.0);
                    return half4(c * k * across * along * dust, 1);
                }
                if (_Kind > 2.5)
                {
                    // a laser line (through the air, or drawn on a surface): a hot, thin core in a faint glow, with the
                    // air's dust sparkling along it
                    float x = i.uv.x;
                    float core = exp(-x * x * 14.0);
                    float glow = exp(-x * x * 2.2) * 0.28;
                    float d = i.uv.y;
                    float dust = 0.78 + 0.22 * sin(d * 23.0 - _Time.y * 2.1 + i.positionWS.y * 5.0);
                    return half4(c * k * (core + glow) * dust + k * core * 0.35, 1);
                }
                // a four-pointed star
                float2 a = abs(i.uv);
                float star = exp(-a.x * 16.0) * exp(-a.y * 2.6) + exp(-a.y * 16.0) * exp(-a.x * 2.6);
                float dot_ = exp(-dot(i.uv, i.uv) * 9.0);
                return half4(c * k * saturate(star + dot_) , 1);
            }
            ENDHLSL
        }
    }
}

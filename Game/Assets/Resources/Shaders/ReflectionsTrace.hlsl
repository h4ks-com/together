// Following the look bounced off a smooth surface over the picture (Reflections.shader, one pass for each number of places the
// depth holds in a dot: DOTS). It goes by the depth everything was really drawn with, so people, who are missing from
// _CameraDepthTexture, stand in the floor like everything else, and nothing is worked out for a floor hidden behind them.
#if DOTS > 1
Texture2DMS<float, DOTS> _TgDepth;
float reflSolid(int2 q) { return LinearEyeDepth(_TgDepth.Load(q, 0).r, _ZBufferParams); }
#else
Texture2D<float> _TgDepth;
float reflSolid(int2 q) { return LinearEyeDepth(_TgDepth.Load(int3(q, 0)).r, _ZBufferParams); }
#endif
float reflSolidAt(float2 uv) { return reflSolid(clamp((int2)(uv * _ReflSize.xy), 0, (int2)_ReflSize.xy - 1)); }

// nothing at the picture's edge, so that nothing pops as it leaves the picture
half reflEdge(float2 uv) { float2 e = min(uv, 1.0 - uv); return smoothstep(0.0, 0.10, e.x) * smoothstep(0.0, 0.14, e.y); }

half4 frag(Varyings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    const half4 none = half4(0, 0, 0, -1);
    int2 q = min((int2)input.positionCS.xy * 2, (int2)_ReflSize.xy - 1);
    float4 face = reflFace(q); half gloss = -face.w;
    UNITY_BRANCH if (gloss < 0.01) return none;
    float eye = reflEye(q); half much = reflNear(eye);
    UNITY_BRANCH if (much < 0.004) return none;

    float2 uv = (q + 0.5) * _ReflSize.zw;
    float3 at = reflAt(uv, eye), v = normalize(at), n = reflNormal(face.xyz), go = reflect(v, n);
    // somebody stands before it: nearer than the surface's own slope makes it over a dot and a half
    float slope = 3.0 * _ReflSize.w / abs(UNITY_MATRIX_P._m11) / max(0.05, -dot(n, v));
    UNITY_BRANCH if (reflSolid(q) < eye * (0.998 - slope) - 0.002) return none;
    much *= 1.0 - smoothstep(-0.05, 0.40, go.z);      // (what comes back at the eye would show the backs of things, which the picture hasn't got)
    UNITY_BRANCH if (much < 0.004) return half4(0, 0, 0, 0);

    // the way it goes, as a straight line over the picture, as far as the picture's edge
    float3 from = at + n * (0.004 + 0.002 * eye);
    float reach = go.z > 1e-4 ? min(REFL_FAR, max(0.0, (-1.5 * _ProjectionParams.y - from.z) / go.z)) : REFL_FAR;
    float3 to = from + go * reach;
    float2 a = saturate(reflOn(from)), way = reflOn(to) - a;
    float2 room = float2(way.x > 0 ? 1.0 - a.x : a.x, way.y > 0 ? 1.0 - a.y : a.y) / max(abs(way), 1e-6);
    float end = min(1.0, min(room.x, room.y)), ka = 1.0 / max(-from.z, 1e-4), kb = 1.0 / max(-to.z, 1e-4);

    const int STEPS = 48;
    half4 seen = 0; float was = 0; bool under = false; half blur = lerp(0.22, 0.07, gloss);
    [loop] for (int i = 1; i <= STEPS; i++)
    {
        float x = i / (float)STEPS, s = end * lerp(x * x, x, 0.5), ray = 1.0 / lerp(ka, kb, s);      // (closer together where it sets out)
        bool behind = ray > reflSolidAt(a + way * s);
        UNITY_BRANCH if (behind && !under)
        {
            // it went under something between the last place and this one: where?
            float lo = was, hi = s;
            [unroll] for (int k = 0; k < 6; k++) { float mid = (lo + hi) * 0.5; if (1.0 / lerp(ka, kb, mid) > reflSolidAt(a + way * mid)) hi = mid; else lo = mid; }
            float2 h = a + way * hi; float rh = 1.0 / lerp(ka, kb, hi), deep = rh - reflSolidAt(h), thick = 0.10 + 0.03 * rh;
            half hit = 1.0 - smoothstep(0.35 * thick, thick, deep);      // (gone in through its face; or only passed behind it, and then it goes on)
            UNITY_BRANCH if (hit > 0.004)
            {
                float dots = length(way * hi * _ReflHalf.xy);
                half3 c = SAMPLE_TEXTURE2D_LOD(_ReflScene, sampler_TrilinearClamp, h, clamp(log2(max(dots * blur, 1.0)), 1.0, 3.0)).rgb;
                hit *= reflEdge(h) * (1.0 - 0.45 * smoothstep(4.0, 25.0, distance(reflAt(h, rh), from))) * (1.0 - seen.a);
                seen += half4(c * hit, hit);
                if (seen.a > 0.97) break;
            }
        }
        under = behind; was = s;
    }
    // it met nothing: out through a window, or over the roofs, to whatever is there
    UNITY_BRANCH if (!under && seen.a < 0.97)
    {
        float2 h = a + way * end; half sky = reflEdge(h) * smoothstep(0.0, 0.12, -go.z) * (1.0 - seen.a);
        seen += half4(SAMPLE_TEXTURE2D_LOD(_ReflScene, sampler_TrilinearClamp, h, 3.0).rgb * sky, sky);
    }
    return seen * much;
}

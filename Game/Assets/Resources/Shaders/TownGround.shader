// Together: the island's ground. One picture says how far inside the paving, the cobbles, the sand and the grass strips
// each spot is (so their edges stay crisp however near you stand); each has its own stones or grain. And the big land
// round it: twelve kinds of country run into each other (their shares every 16 m), with the snow, sand and bare rock on
// them (every 8 m), the roads and the river banks (how far from each, every 2.5 m). One ground, one shader: how much of a
// spot is the island's own is a number between nought and one, and everything is worked out for both and run together.
Shader "Together/TownGround"
{
    Properties { _Ctl ("Where", 2D) = "black" {} _Flag ("Flagstones", 2D) = "grey" {} _Cob ("Cobbles", 2D) = "grey" {} _Area ("Area", Vector) = (0, 0, 1, 1) _Wall ("A quay wall", Float) = 0
        _KindA ("City, farm, moor, frost", 2D) = "black" {} _KindB ("Canyon, dunes, savanna, jungle", 2D) = "black" {} _KindC ("Wood, marsh, fire, isle", 2D) = "black" {} _Cover ("Snow, trees, sand, rock", 2D) = "black" {} _Lines ("Roads, rivers", 2D) = "black" {} _Own ("The island's own", 2D) = "white" {} _Big ("The big land: x, z, size, there", Vector) = (0, 0, 1, 0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "TownLight.hlsl"
            TEXTURE2D(_Ctl); SAMPLER(sampler_Ctl); TEXTURE2D(_Flag); SAMPLER(sampler_Flag); TEXTURE2D(_Cob); SAMPLER(sampler_Cob);
            float4 _Area, _TgHomeLand, _Big; float _Wall;
            #include "WildLand.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half3 stones(half4 m, half3 base, half3 joint, half ja, half3 other, half oa) { return lerp(lerp(base, joint, m.r * ja), other, m.g * oa) * m.b * 2.0; }
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n); float2 p = -i.ws.xz; half3 col; half LAID = 0;
                if (_Wall > 0.5 && n.y < 0.5)
                {
                    float2 q = float2(dot(i.ws.xz, float2(-n.z, n.x)), i.ws.y);
                    half4 m = SAMPLE_TEXTURE2D(_Cob, sampler_Cob, float2(q.x, q.y * 1.5) / 4.2);
                    col = stones(m, srgb(half3(0.70, 0.66, 0.61)), srgb(half3(0.40, 0.38, 0.38)), 0.8, srgb(half3(0.80, 0.75, 0.68)), 0.5);
                    col = lerp(col * half3(0.55, 0.66, 0.52), col, smoothstep(-1.15, -0.65, i.ws.y));      // green where the water wets it
                }
                else
                {
                    float4 d = (SAMPLE_TEXTURE2D(_Ctl, sampler_Ctl, (p - _Area.xy) / (_Area.zw - _Area.xy)) - 0.5) * 16.0;
                    float e = max(length(fwidth(p)) * 0.6, 0.03);
                    float big = tn2(p * 0.021), mid = tn2(p * 0.19), fine = tn2(p * 2.3);
                    // the very lawn of the street at home (ground_lawn); further from home it drifts a little, greener here, drier there
                    float2 off = max(_TgHomeLand.xy - p, p - _TgHomeLand.zw); half wild = saturate(max(off.x, off.y) / 60.0);
                    half3 grass = srgb(half3(0.6235, 0.7569, 0.4863)) * townBrush(i.ws, 3.0, 0.08);
                    // (centred on her lawn: on average the drift is the lawn itself, so the island's grass as a whole is no darker
                    // or yellower than the street's; it used to lean 1.5% darker and a tenth less blue, which the anime grade showed)
                    grass *= lerp(1, lerp(half3(0.855, 0.945, 0.91), half3(1.145, 1.055, 1.09), big) * (0.94 + 0.08 * mid + 0.04 * fine), wild);
                    half3 rock = srgb(half3(0.66, 0.61, 0.56)) * (0.8 + 0.35 * tn2(p * 0.7 + i.ws.y));
                    col = lerp(rock, grass, smoothstep(0.80, 0.90, n.y + (mid - 0.5) * 0.06));
                    float sd = d.b + (mid - 0.5) * 1.2 + (fine - 0.5) * 0.3;
                    half3 sand = srgb(half3(0.93, 0.85, 0.68)) * (0.93 + 0.08 * mid + 0.05 * fine + 0.03 * sin(dot(p, float2(1.7, 2.9)) + 3 * mid));
                    sand = lerp(sand * half3(0.70, 0.68, 0.70), sand, smoothstep(-1.1, -0.72, i.ws.y));      // wet by the water
                    col = lerp(col, sand, smoothstep(-0.25 - e, 0.25 + e, sd));
                    col = lerp(col, srgb(half3(0.52, 0.62, 0.50)) * (0.8 + 0.3 * mid), smoothstep(-2.6, -4.5, i.ws.y));      // the bottom, deeper
                    float c = smoothstep(-e, e, d.g);
                    half3 cob = stones(SAMPLE_TEXTURE2D(_Cob, sampler_Cob, i.ws.xz / 1.5), srgb(half3(0.612, 0.580, 0.561)), srgb(half3(0.369, 0.353, 0.361)), 0.85, srgb(half3(0.718, 0.678, 0.635)), 0.45) * townBrush(i.ws, 0.8, 0.04);
                    cob *= lerp(0.80, 1, smoothstep(0.0, 0.5, d.g)); col = lerp(col * lerp(0.86, 1, smoothstep(0, -0.5, d.g)), cob, c);
                    float f = smoothstep(-e, e, d.r);
                    half3 flag = stones(SAMPLE_TEXTURE2D(_Flag, sampler_Flag, i.ws.xz / 3.0), srgb(half3(0.863, 0.804, 0.714)), srgb(half3(0.561, 0.518, 0.455)), 0.8, srgb(half3(0.788, 0.718, 0.620)), 0.5) * townBrush(i.ws, 0.6, 0.05);
                    half kerb = smoothstep(0.34 + e, 0.34 - e, d.r); flag = lerp(flag, srgb(half3(0.80, 0.76, 0.70)) * (0.95 + 0.06 * fine), kerb * 0.9); flag *= lerp(0.78, 1, smoothstep(0.30, 0.40 + e, abs(d.r - 0.34) + 0.3));
                    col = lerp(col * lerp(0.86, 1, smoothstep(0, -0.4, d.r)), flag, f);
                    float g = smoothstep(-e, e, d.a); LAID = max(max(c, f), g) * step(max(abs(p.x - (_Area.x + _Area.z) * 0.5) - (_Area.z - _Area.x) * 0.5, abs(p.y - (_Area.y + _Area.w) * 0.5) - (_Area.w - _Area.y) * 0.5), 0); col = lerp(col, grass, g); col *= lerp(1, 0.85, saturate(1 - abs(d.a) / (0.12 + e)) * step(-7.5, d.a));
                }
                UNITY_BRANCH if (_Big.w > 0.5 && !(_Wall > 0.5 && n.y < 0.5))
                {
                    half4 cover = SAMPLE_TEXTURE2D(_Cover, sampler_Cover, ((i.ws.xz - _Big.xy) / 8.0 + 0.5) / 1281.0); half own = SAMPLE_TEXTURE2D(_Own, sampler_Cover, ((i.ws.xz - _Big.xy) / 8.0 + 0.5) / 1281.0).r;
                    float mid2 = tn2(p * 0.19), fine2 = tn2(p * 2.3), big2 = tn2(p * 0.021);
                    UNITY_BRANCH if (own < 0.999) { half3 there = srgb(wildLand(i.ws, n, cover, big2, mid2, fine2)) * townBrush(i.ws, 3.0, 0.08); col = lerp(there, col, smoothstep(0.35, 0.65, own + (mid2 - 0.5) * 0.3)); }
                    // roads: earth trodden hard, two worn lines along it, grass creeping in from the sides; and the rivers' stony edges
                    float2 l = (SAMPLE_TEXTURE2D(_Lines, sampler_Lines, (i.ws.xz - _Big.xy) / _Big.z).rg - 0.5) * 32.0; float el = max(length(fwidth(p)) * 0.6, 0.05);
                    half3 earth = lerp(half3(0.640, 0.600, 0.545), half3(0.725, 0.685, 0.625), mid2); half red2 = saturate(col.r * 1.6 - col.g * 2.0); earth = lerp(earth, half3(0.800, 0.545, 0.390), red2); earth = lerp(earth, half3(0.840, 0.860, 0.900), smoothstep(0.45, 0.65, cover.r) * 0.75);
                    half road = smoothstep(-0.35 - el, 0.35 + el, l.x + (mid2 - 0.5) * 0.9 + (fine2 - 0.5) * 0.35) * (1 - LAID);
                    col = lerp(col, srgb(earth * (0.95 + 0.07 * fine2)) * townBrush(i.ws, 0.9, 0.05) * lerp(0.88, 1, smoothstep(0.0, 0.7, l.x)), road);
                    half shore = smoothstep(-1.5, 0.4, l.y + (mid2 - 0.5) * 1.6); half3 stones2 = lerp(half3(0.600, 0.590, 0.560), half3(0.720, 0.700, 0.660), smoothstep(0.35, 0.65, tn2(p * 3.1))); stones2 = lerp(stones2, half3(0.420, 0.450, 0.360), smoothstep(0.2, 2.5, l.y));
                    col = lerp(col, srgb(stones2), shore * (1 - road));
                    // (from so far that its water is less than a pixel deep, a river is the colour of its water)
                    col = lerp(col, srgb(half3(0.36, 0.58, 0.64)), smoothstep(0.0, 1.2, l.y) * smoothstep(500, 1100, distance(_WorldSpaceCameraPos, i.ws)));
                }
                // the anime look lights gently rolling ground as level (a slope of more than about 15 degrees keeps its own
                // light): its hard light steps turn a roll of a few degrees into darker blue patches, and her street's lawn
                // rolls while the island beside it is level, so the street showed as a mottled square. Nought in Painted.
                half level = smoothstep(0.966, 0.985, n.y) * _TgCel.x;
                half3 light = townLight(i.ws, normalize(lerp(n, half3(0, 1, 0), level)), i.cs);
            #if defined(_SCREEN_SPACE_OCCLUSION)
                half ao = smoothstep(0.25, 0.8, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs))); light *= lerp(half3(0.74, 0.66, 0.84), 1, ao);
            #endif
                return half4(townAir(col * light, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.cs = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

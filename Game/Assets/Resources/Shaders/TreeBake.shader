// Together: draws a tree of the big land (or a tor, a rock tower) into its picture from far off (World/TreeShapes.cs, Pictures). First picture: its color as light,
// already times how much of the dot it covers, and that share; second: which way each bit faces (in its own frame) and how much sun its leaves let through
// (over 0.9: something glowing), both times the same share. The leaves are cut out and shaded inside the crown just as they are close by (Tree.hlsl).
Shader "Hidden/Together/TreeBake"
{
    Properties { [HideInInspector] _AsTown ("", Float) = 0 [HideInInspector] _LeafMap ("", 2D) = "grey" {} [HideInInspector] _LeafMapN ("", 2D) = "grey" {} [HideInInspector] _BarkMap ("", 2D) = "grey" {} [HideInInspector] _BarkMapN ("", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Bake"
            ZTest LEqual ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "TownLight.hlsl"
            #include "Flora.hlsl"
            #include "Tree.hlsl"
            float _AsTown;      // (1: as Town/Impostor.cs has it: in the first picture's alpha what glows, in the second's only that something is there)
            struct A { float4 p : POSITION; float4 n : NORMAL; float4 uv : TEXCOORD0; float2 t : TEXCOORD1; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 os : TEXCOORD0; float3 n : TEXCOORD1; half4 uv : TEXCOORD2; float2 t : TEXCOORD3; half4 c : COLOR; };
            struct F { half4 color : SV_Target0; half4 facing : SV_Target1; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.os = i.p.xyz; o.n = i.n.xyz; o.uv = half4(i.uv.xy, _Tree.x > 0.5 ? i.uv.zw : half2(0, 0)); o.t = i.t; o.c = half4(srgb(i.c.rgb), i.c.a); return o; }
            F frag(V i)
            {
                float3 n = tgUnit(i.n, float3(0, 1, 0)), dx = ddx(i.os), dy = ddy(i.os), eye = normalize(cross(dy, dx)); half3 c = i.c.rgb; half thin = i.uv.x > 0.37 ? 0.6 : 0;
                if (tgSprig(i.uv.x))
                {
                    // (seen square on, whichever way it lies: from far off no sprig is thought of as a sheet)
                    Leafage f = tgLeafage(i.t, c, n, dx, dy, eye, i.uv.w); clip(SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, i.t).a - 0.5); c = f.c; n = f.n; thin = f.thin * _Thru.w * 0.55 * (1 - i.uv.z) * (1 - 0.7 * tgWhite(f.c) * (1 - _Tree.y));
                }
                else if (tgBark(i.uv.x)) c = tgBarkOf(i.t, c, n, dx, dy, i.os, i.uv.w, i.uv.z);
                if (_Tree.x > 0.5) c *= tgInnerShade(i.uv.z);
                F o; o.color = half4(c, 1); o.facing = half4(n * 0.5 + 0.5, i.c.a * 255.0 > 250.0 ? 1 : min(thin, 0.85)); if (_AsTown > 0.5) { o.color.a = i.c.a; o.facing.a = 1; } return o;
            }
            ENDHLSL
        }
    }
}

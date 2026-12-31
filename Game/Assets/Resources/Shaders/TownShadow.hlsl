// The town's shapes as the sun sees them.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection, _LightPosition;
struct A { float4 p : POSITION; float4 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
float4 vert(A i) : SV_POSITION
{
#if defined(TOWN_THIN)
    if (i.n.w > 0.5) return float4(2, 2, 2, 1);      // (a wire, the rods of an aerial: no shadow at all, see Mason.thin)
#endif
    UNITY_SETUP_INSTANCE_ID(i); float3 ws = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n.xyz);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 d = normalize(_LightPosition - ws);
#else
    float3 d = _LightDirection;
#endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, d)));
}
half4 frag(float4 p : SV_POSITION) : SV_Target { return 0; }

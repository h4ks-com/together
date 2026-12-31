// Together: painted sky for the view from the balcony and windows. Gradient, soft clouds, a sun or moon glow,
// stars, and a layered city skyline whose windows light up at night. Everything is driven by the mood.
// The sky itself is one function (Resources/Shaders/SkyCommon.hlsl), shared with the glass and water that mirror it.
Shader "Together/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.45, 0.68, 0.93, 1)
        _Horizon ("Horizon", Color) = (1.0, 0.87, 0.78, 1)
        _Ground ("Below horizon", Color) = (0.75, 0.70, 0.72, 1)
        _SunDir ("Sun direction", Vector) = (0.3, 0.5, -0.8, 0)
        [HDR] _SunColor ("Sun colour", Color) = (1.6, 1.3, 1.0, 1)
        _SunSize ("Sun size", Range(0.0001, 0.02)) = 0.0012
        _CloudColor ("Cloud colour", Color) = (1, 0.97, 0.94, 1)
        _CloudShade ("Cloud shade", Color) = (0.86, 0.80, 0.88, 1)
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.45
        _CityNear ("City near", Color) = (0.55, 0.50, 0.62, 1)
        _CityFar ("City far", Color) = (0.80, 0.74, 0.80, 1)
        [HDR] _WindowColor ("Lit windows", Color) = (2.0, 1.5, 0.8, 1)
        _WindowLit ("Lit window share", Range(0, 1)) = 0.0
        _Stars ("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Resources/Shaders/SkyCommon.hlsl"      // (also holds _TgAloft and _TgIsland: up above the weather; the island is there, so no painted town round it)

            half4 _Zenith, _Horizon, _Ground, _SunColor, _CloudColor, _CloudShade, _CityNear, _CityFar, _WindowColor;
            float4 _SunDir;
            half _SunSize, _CloudAmount, _WindowLit, _Stars;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                TgSky s;
                s.zenith = _Zenith.rgb; s.horizon = _Horizon.rgb; s.ground = _Ground.rgb; s.sunColor = _SunColor.rgb;
                s.cloudColor = _CloudColor.rgb; s.cloudShade = _CloudShade.rgb; s.cityNear = _CityNear.rgb; s.cityFar = _CityFar.rgb; s.windowColor = _WindowColor.rgb;
                s.sunDir = _SunDir.xyz; s.sunSize = _SunSize; s.cloudAmount = _CloudAmount; s.windowLit = _WindowLit; s.stars = _Stars;
                s.aloft = _TgAloft; s.island = _TgIsland; s.anime = _TgSkyAnime;
                float3 d = normalize(input.dir); float px = max(length(ddx(d)), length(ddy(d)));      // (how wide a pixel is here, for the stars)
                return half4(tgSafe(tgSkyDrawn(s, d, true, _Time.y, px, true)), 1);
            }
            ENDHLSL
        }
    }
}

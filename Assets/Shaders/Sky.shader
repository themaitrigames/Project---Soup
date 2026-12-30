// Anime sky: a clean blue gradient, a soft sun and painted clouds that drift slowly.
// Cloud texture: red is how sunlit a cloud is, green its shape, blue thin high cloud.
Shader "Valley/Sky"
{
    Properties
    {
        _Zenith ("Top", Color) = (0.10, 0.33, 0.80, 1)
        _Middle ("Middle", Color) = (0.30, 0.62, 0.96, 1)
        _Horizon ("Horizon", Color) = (0.74, 0.90, 0.99, 1)
        _CloudLight ("Cloud, sunny side", Color) = (1, 0.99, 0.96, 1)
        _CloudShade ("Cloud, shaded side", Color) = (0.62, 0.74, 0.93, 1)
        [NoScaleOffset] _Clouds ("Clouds", 2D) = "black" {}
        _Drift ("Cloud speed", Range(0, 5)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Middle, _Horizon, _CloudLight, _CloudShade;
                half _Drift;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(position.xyz);
                output.direction = position.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = direction.y;
                half3 color = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.30, height));
                color = lerp(color, _Zenith.rgb, smoothstep(0.18, 0.95, height));

                float toSun = saturate(dot(direction, _MainLightPosition.xyz));
                color += half3(1, 0.86, 0.62) * (pow(toSun, 90) * 0.45 + pow(toSun, 9) * 0.16);
                color = lerp(color, half3(1.5, 1.42, 1.25), smoothstep(0.9988, 0.9993, toSun));

                // Clouds wrap around the horizon. Mip 0 avoids a seam behind the viewer.
                float around = atan2(direction.x, direction.z) * 0.1591549, up = asin(clamp(height, -1, 1));
                float time = _Time.y * 0.00035 * _Drift;
                half3 low = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(around * 2 + 0.31 + time * 0.6, (up + 0.01) / 0.42), 0).rgb;
                half3 high = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(around + time, (up - 0.03) / 0.92), 0).rgb;
                high *= step(up, 0.94);
                low *= step(up, 0.40);
                half wisps = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(around * 2 - time * 1.6, up / 1.3), 0).b;
                color = lerp(color, 1, wisps * 0.38 * smoothstep(0.12, 0.5, height) * step(up, 1.29));

                half3 lit = _CloudLight.rgb + half3(1, 0.85, 0.6) * pow(toSun, 6) * 0.25;
                half3 far = lerp(lerp(_CloudShade.rgb, lit, low.r), _Horizon.rgb, 0.45);
                color = lerp(color, far, low.g * 0.85);
                half3 near = lerp(lerp(_CloudShade.rgb, lit, high.r), _Horizon.rgb, 0.5 * smoothstep(0.22, 0.0, height));
                color = lerp(color, near, high.g);

                color = lerp(color, _Horizon.rgb, smoothstep(0.02, -0.03, height));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}

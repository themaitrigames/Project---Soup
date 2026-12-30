// Soft clouds on cards that face the middle of the valley. The picture stores how a cloud is lit from above (red),
// from the right (green) and from the left (blue), so the light follows the sun. Alpha is its shape.
Shader "Valley/Cloud"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Clouds", 2D) = "white" {}
        [NoScaleOffset] _Noise ("Noise for the drifting edges", 2D) = "gray" {}
        _Light ("Sunny side", Color) = (1, 0.99, 0.96, 1)
        _Shade ("Shaded side", Color) = (0.60, 0.74, 0.95, 1)
        _Haze ("Near the horizon", Color) = (0.62, 0.86, 0.99, 1)
        _Rim ("Glow around the sun", Color) = (1, 0.93, 0.76, 1)
        _Reach ("Fades out between, in metres", Vector) = (1250, 1500, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Weather.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Light, _Shade, _Haze, _Rim;
                float4 _Reach;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 place : TEXCOORD1;
                float3 toPoint : TEXCOORD2;
                half3 sun : TEXCOORD3;  // Along the card's right, its up, and away from the valley.
                half visible : TEXCOORD4;
            };

            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                float3 middle = TransformObjectToWorld(float3(0, 0, 0));
                // Faces the middle of the valley, where the player is. The camera has no part in this, so clouds stay put when it turns.
                float3 forward = normalize(middle);
                float3 right = normalize(cross(float3(0, 1, 0), forward)), up = cross(forward, right);
                float size = length(unity_ObjectToWorld._m00_m10_m20);
                float3 positionWS = middle + (right * position.x + up * position.y) * size;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = uv;
                output.place = position.xy * 1.3 + middle.y * 0.013;
                output.toPoint = positionWS - _WorldSpaceCameraPos;
                output.sun = half3(dot(_MainLightPosition.xyz, right), dot(_MainLightPosition.xyz, up), dot(_MainLightPosition.xyz, forward));
                output.visible = 1 - smoothstep(_Reach.x, _Reach.y, length(middle.xz - _WorldSpaceCameraPos.xz));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The edges curl slowly.
                float2 curl = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.place + _Time.y * float2(0.004, 0.0025)).rg - 0.5;
                half4 cloud = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + curl * float2(0.010, 0.006));

                half side = input.sun.x, above = max(input.sun.y, 0.25), front = max(-input.sun.z, 0) * 0.5;
                half lit = cloud.r * above + (side > 0 ? cloud.g : cloud.b) * abs(side) + max(cloud.r, max(cloud.g, cloud.b)) * front;
                lit = smoothstep(0.10, 0.66, lit / (above + abs(side) + front));
                half3 color = lerp(_Shade.rgb, _Light.rgb, lit);

                // Thin edges glow where the sun is behind them.
                float3 view = normalize(input.toPoint);
                half toSun = saturate(dot(view, _MainLightPosition.xyz));
                color += _Rim.rgb * pow(toSun, 6) * (1 - cloud.a * 0.8) * 0.45;

                color = lerp(color, _Haze.rgb, 0.50 * smoothstep(0.42, 0.10, view.y));
                color *= lerp(1, lerp(half3(0.42, 0.49, 0.58), half3(0.66, 0.73, 0.83), _Weather.x), _Weather.z) * (1 + _Lightning.z * 0.6);
                return half4(color, cloud.a * input.visible * (1 - 0.55 * _Weather.z)); // Half lost in the grey.
            }
            ENDHLSL
        }
    }
}

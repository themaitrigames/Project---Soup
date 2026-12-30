// River, lake and paddy water. The mesh carries what the shader needs, so no depth texture is required:
// vertex colour red is the depth in metres, blue marks still paddy water, and the second UV is the current.
Shader "Valley/Water"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.42, 0.68, 0.58, 1)
        _Deep ("Deep colour", Color) = (0.09, 0.36, 0.36, 1)
        _SkyLow ("Reflected sky, low", Color) = (0.72, 0.89, 0.98, 1)
        _SkyHigh ("Reflected sky, high", Color) = (0.25, 0.56, 0.93, 1)
        _Foam ("Foam colour", Color) = (0.93, 0.97, 0.96, 1)
        [Normal] _NormalMap ("Ripples", 2D) = "bump" {}
        _Ripples ("Ripple strength", Range(0, 1)) = 0.35
        _Speed ("Current speed", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Toon.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                half4 _Shallow, _Deep, _SkyLow, _SkyHigh, _Foam;
                half _Ripples, _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float4 color : COLOR;
                float2 current : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 currentAndFog : TEXCOORD1;
                float2 depthAndPaddy : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.currentAndFog = float3(input.current, ComputeFogFactor(output.positionCS.z));
                output.depthAndPaddy = input.color.rb;
                return output;
            }

            half2 Ripple(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv)).xy;
            }

            // Drifts the ripples along the current. Two copies fade in and out so they never stretch.
            half2 Flow(float2 position, float2 current, float scale)
            {
                float time = _Time.y * 0.35 * _Speed;
                float a = frac(time), b = frac(time + 0.5);
                half2 first = Ripple((position - current * a * 2.6) * scale);
                half2 second = Ripple((position - current * b * 2.6) * scale + 0.37);
                return lerp(first, second, abs(1 - 2 * a));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 position = input.positionWS.xz, current = input.currentAndFog.xy;
                float depth = input.depthAndPaddy.x;
                half paddy = input.depthAndPaddy.y;

                half2 ripple = Flow(position, current, 0.16) + 0.6 * Flow(position + 7.3, current, 0.41);
                ripple += 0.4 * Ripple(position * 0.09 + _Time.y * float2(0.011, 0.007)); // A light breeze.
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half calm = saturate(1.4 - length(_WorldSpaceCameraPos - input.positionWS) / 160) * lerp(1, 0.4, paddy);
                half3 normal = normalize(half3(ripple.x * _Ripples * calm, 1, ripple.y * _Ripples * calm));

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half open = smoothstep(0.3, 0.7, light.shadowAttenuation) * CloudShadow(input.positionWS);
                half3 brightness = lerp(SkyLight(half3(0, 1, 0)) * half3(0.75, 0.82, 1.05), light.color * 0.8 + SkyLight(half3(0, 1, 0)) * 0.35, open);

                // Depth in three flat steps with soft borders.
                half murk = smoothstep(0.18, 0.34, depth) * 0.5 + smoothstep(0.75, 1.05, depth) * 0.5;
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, murk) * brightness;

                half fresnel = 0.05 + 0.75 * pow(1 - saturate(dot(normal, view)), 3);
                half3 bounce = reflect(-view, normal);
                half3 mirror = lerp(_SkyLow.rgb, _SkyHigh.rgb, smoothstep(0.05, 0.6, bounce.y)) * lerp(0.7, 1, open);
                half sparkle = smoothstep(0.972, 0.98, dot(normal, normalize(light.direction + view))) * open;
                half3 color = lerp(body, mirror, fresnel) + light.color * sparkle * 0.7;
                half alpha = saturate(lerp(0.45, 0.94, murk) + fresnel * 0.5 + sparkle);

                // Foam where the water meets the shore, with a few streaks on the current.
                half pattern = 0.5 + ripple.x * 0.9 + ripple.y * 0.5;
                half foam = smoothstep(0.075, 0.055, depth - pattern * 0.08) * 0.8;
                foam = max(foam, smoothstep(0.98, 1.02, pattern) * saturate(length(current) - 0.4) * 0.45) * (1 - paddy);
                color = lerp(color, _Foam.rgb * brightness, foam);
                alpha = max(alpha, foam) * smoothstep(0, 0.035, depth);

                return half4(MixFog(color, input.currentAndFog.z), alpha);
            }
            ENDHLSL
        }
    }
}

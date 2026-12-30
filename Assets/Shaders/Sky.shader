// A flat, deep blue sky. The clouds are models, see Cloud.shader.
Shader "Valley/Sky"
{
    Properties
    {
        _Zenith ("Top", Color) = (0.10, 0.33, 0.80, 1)
        _Middle ("Middle", Color) = (0.30, 0.62, 0.96, 1)
        _Horizon ("Horizon", Color) = (0.74, 0.90, 0.99, 1)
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
            #include "Toon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Middle, _Horizon;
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

            // Bands of colour from inside to outside.
            half3 Rainbow(float3 direction, float radius, float width)
            {
                // A real one would sit too low behind the hills at this height of the sun, so its middle is lifted.
                float3 middle = normalize(float3(-_MainLightPosition.x, -0.12, -_MainLightPosition.z));
                float across = (degrees(acos(dot(direction, middle))) - radius) / width + 0.5;
                half3 color = saturate(1.6 - abs(across * 5 - float3(3.9, 2.4, 1.1)) * float3(0.95, 0.9, 0.9));
                return color * smoothstep(0, 0.15, across) * smoothstep(1, 0.85, across);
            }

            // A crooked line made of straight pieces.
            float Crooked(float along, float seed)
            {
                float piece = floor(along);
                return lerp(ToonHash(float2(piece, seed)), ToonHash(float2(piece + 1, seed)), along - piece) - 0.5;
            }

            // The bolt with one branch: x is the bright core, y the glow around it.
            half2 Bolt(float3 direction)
            {
                float2 ahead = _Lightning.xy;
                float depth = dot(direction.xz, ahead);
                if (depth < 0.2) return 0;
                float across = dot(direction.xz, float2(-ahead.y, ahead.x)) / depth, up = direction.y / depth, seed = _Lightning.w;
                float path = Crooked(up * 7, seed) * 0.22 + Crooked(up * 26, seed + 3) * 0.07;
                float away = abs(across - path);
                float fork = 0.30 + 0.2 * ToonHash(float2(seed, 9)), below = fork - up;
                float side = Crooked(fork * 7, seed) * 0.22 + (ToonHash(float2(seed, 5)) > 0.5 ? 0.75 : -0.75) * below + Crooked(up * 30, seed + 7) * 0.06;
                float branch = below > 0 && below < 0.2 ? abs(across - side) + below * 0.012 : 9;
                half top = smoothstep(0.95, 0.60, up);
                return half2(max(smoothstep(0.0055, 0.0025, away), smoothstep(0.0035, 0.0012, branch)), exp(-away * 14) * 0.55) * top;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = direction.y;
                half3 color = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.30, height));
                color = lerp(color, _Zenith.rgb, smoothstep(0.18, 0.95, height));

                float toSun = saturate(dot(direction, _MainLightPosition.xyz));
                color += half3(1, 0.86, 0.62) * (pow(toSun, 90) * 0.30 + pow(toSun, 9) * 0.05);
                color = lerp(color, half3(1.5, 1.42, 1.25), smoothstep(0.9988, 0.9993, toSun));

                // A grey day: one soft blanket of cloud from horizon to horizon.
                float2 place = direction.xz / (max(height, 0) + 0.22) * 1.6 + _Time.y * float2(0.010, 0.004);
                half blanket = ToonNoise(place) * 0.55 + ToonNoise(place * 2.3 + 5) * 0.3 + ToonNoise(place * 5.1) * 0.15;
                half3 bright = lerp(half3(0.40, 0.50, 0.60), half3(0.66, 0.74, 0.83), _Weather.x), dark = lerp(half3(0.17, 0.23, 0.31), half3(0.46, 0.55, 0.68), _Weather.x);
                half3 grey = lerp(dark, bright, smoothstep(0.32, 0.66, blanket));
                grey = lerp(grey, bright, smoothstep(0.35, 0.02, height));
                color = lerp(color, grey, smoothstep(0.15, 0.85, _Weather.z));
                if (_Falling.z > 0) color += (Rainbow(direction, 46, 6.5) * 0.34 + Rainbow(direction, 57, 6).bgr * 0.06) * _Falling.z;

                color = lerp(color, lerp(_Horizon.rgb, bright, smoothstep(0.15, 0.85, _Weather.z)), smoothstep(0.02, -0.03, height));
                if (_Lightning.z > 0)
                {
                    half2 bolt = Bolt(direction);
                    color += _Lightning.z * half3(0.55, 0.65, 0.90) * (0.30 + bolt.y);
                    color = lerp(color, half3(1.35, 1.40, 1.60), bolt.x * saturate(_Lightning.z * 2.5));
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}

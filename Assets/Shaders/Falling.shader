// Rain or snowflakes around the camera. One mesh with thousands of small cards, wrapped into a box that follows the view.
Shader "Valley/Falling"
{
    Properties
    {
        [Toggle] _Snowflakes ("Snowflakes instead of rain", Float) = 0
        _Color ("Colour", Color) = (0.80, 0.90, 1, 0.4)
        _Size ("Half width, length", Vector) = (0.006, 0.55, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" }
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

            float4 _FallingBox, _RainMoved, _SnowMoved, _RainDirection; // Set by Weather.cs.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Size;
                half _Snowflakes;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half fade : TEXCOORD1;
            };

            Varyings Vert(float3 place : POSITION, float2 corner : TEXCOORD0, float2 pick : TEXCOORD1)
            {
                Varyings output;
                bool snow = _Snowflakes > 0.5;
                float3 box = _FallingBox.xyz, camera = _WorldSpaceCameraPos;
                float3 position = place * box + (snow ? _SnowMoved.xyz : _RainMoved.xyz);
                if (snow) position.xz += float2(sin(_Time.y * 0.9 + pick.x * 40), cos(_Time.y * 0.7 + pick.y * 40)) * 0.35;
                float3 away = position - camera;
                away -= floor(away / box + 0.5) * box;
                position = camera + away;

                float amount = snow ? _Falling.y : _Falling.x;
                float size = pick.x < amount && Open(position) > 0.5 ? lerp(0.7, 1.4, pick.y) : 0;
                float3 view = normalize(away), side, along;
                if (snow)
                {
                    side = normalize(cross(float3(0, 1, 0), view)) * _Size.x;
                    along = cross(view, normalize(side)) * _Size.x;
                }
                else
                {
                    along = _RainDirection.xyz * _Size.y * 0.5;
                    side = normalize(cross(_RainDirection.xyz, view)) * _Size.x * (1 + length(away) * 0.08); // Far drops stay visible.
                }
                output.positionCS = TransformWorldToHClip(position + (side * corner.x + along * corner.y) * size);
                output.corner = corner;
                output.fade = smoothstep(snow ? 1.2 : 0.8, snow ? 2.5 : 2.0, length(away)) * smoothstep(box.x * 0.5, box.x * 0.36, length(away.xz));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape = _Snowflakes > 0.5 ? smoothstep(1, 0.75, length(input.corner)) : 1 - input.corner.y * input.corner.y;
                return half4(_Color.rgb * lerp(1, 0.88, _Weather.z), _Color.a * shape * input.fade);
            }
            ENDHLSL
        }
    }
}

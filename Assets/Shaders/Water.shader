// River, lake and paddy water. The mesh carries what the shader needs, so no depth texture is required:
// vertex colour red is the depth in metres, blue marks still paddy water, and the second UV is the current.
Shader "Valley/Water"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.42, 0.80, 0.93, 1)
        _Deep ("Deep colour", Color) = (0.17, 0.58, 0.88, 1)
        _Paddy ("Paddy colour", Color) = (0.50, 0.82, 0.86, 1)
        _Foam ("Foam colour", Color) = (0.95, 0.99, 1, 1)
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Toon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Paddy, _Foam;
                half _Speed;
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
                float2 current : TEXCOORD1;
                float2 depthAndPaddy : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.current = input.current;
                output.depthAndPaddy = input.color.rb;
                return output;
            }

            // Long strokes that drift along the current. Two copies fade in and out so they never stretch.
            half Drift(float2 position, float2 current, float2 along)
            {
                float time = _Time.y * 0.3 * _Speed;
                float a = frac(time), b = frac(time + 0.5);
                float2 across = float2(-along.y, along.x);
                float2 first = position - current * a * 2.6, second = position - current * b * 2.6 + 11;
                half one = ToonNoise(float2(dot(first, along) * 0.4, dot(first, across) * 2.1)), two = ToonNoise(float2(dot(second, along) * 0.45, dot(second, across) * 2.1));
                return lerp(one, two, abs(1 - 2 * a));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 position = input.positionWS.xz, current = input.current;
                float depth = input.depthAndPaddy.x;
                half paddy = input.depthAndPaddy.y;
                const float2 along = float2(0.17, 0.985); // Down the valley. One direction everywhere, or the strokes would swirl.

                half strokes = Drift(position, current, along);
                float near = saturate(1.3 - distance(input.positionWS, _WorldSpaceCameraPos) / 90);
                half murk = smoothstep(0.58, 0.62, depth + (strokes - 0.5) * 0.5);
                half3 color = lerp(lerp(_Shallow.rgb, _Deep.rgb, murk), _Paddy.rgb, paddy);
                color = lerp(color, lerp(color, 1, 0.42), smoothstep(0.74, 0.755, strokes) * near);
                color *= lerp(1, half3(0.80, 0.90, 0.95), smoothstep(0.30, 0.28, strokes) * near);

                // White foam where the water meets the shore, and a few flecks on the current.
                half pattern = ToonNoise(position * 2.3 + _Time.y * 0.25);
                half foam = smoothstep(0.075, 0.068, depth - pattern * 0.09) * (1 - 0.6 * paddy);
                foam = max(foam, smoothstep(0.86, 0.87, strokes) * saturate(length(current) - 0.3) * near * (1 - paddy));
                color = lerp(color, _Foam.rgb, foam);
                half lit = Sunlight(input.positionWS);
                color = lerp(color, _Foam.rgb, RainRings(input.positionWS) * 0.7);
                color *= lerp(half3(0.34, 0.55, 0.78), 1, lit);

                // Ice grows from the shore. The shallow paddies freeze over.
                half frost = ToonNoise(position * 0.8) * 0.6 + ToonNoise(position * 2.9) * 0.4;
                half ice = _Weather.x > 0 ? smoothstep(0, 0.02, _Weather.x * (0.78 + paddy) - depth * 0.9 - frost * 0.22 - 0.05) : 0;
                color = lerp(color, lerp(half3(0.50, 0.74, 0.92) * lerp(0.6, 1, lit), SnowColor(lit), smoothstep(0.44, 0.46, frost)), ice);
                return half4(Haze(color, input.positionWS), smoothstep(0, 0.03, depth) * lerp(0.92, 1, foam));
            }
            ENDHLSL
        }
    }
}

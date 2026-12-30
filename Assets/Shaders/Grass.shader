// Grass blades that take the colour of the terrain at their root, so they cut ragged edges into every patch,
// path and shadow. First UV: up the blade, and a random number. Second UV: from the blade's root to the vertex.
Shader "Valley/Grass"
{
    Properties
    {
        [NoScaleOffset] _Control ("Terrain layers", 2D) = "red" {}
        _Area ("Terrain corner and size", Vector) = (-120, -120, 240, 0)
        _Wind ("Wind", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off

        HLSLINCLUDE
        #include "Toon.hlsl"
        TEXTURE2D(_Control); SAMPLER(sampler_Control);
        CBUFFER_START(UnityPerMaterial)
            float4 _Area;
            half _Wind;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float2 uv : TEXCOORD0;
            float2 root : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 root : TEXCOORD0;
            float2 blade : TEXCOORD1;
            half forest : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            float3 root = TransformObjectToWorld(float3(input.position.x - input.root.x, 0, input.position.z - input.root.y));
            float3 position = TransformObjectToWorld(input.position.xyz);
            half4 weight = SAMPLE_TEXTURE2D_LOD(_Control, sampler_Control, (root.xz - _Area.xy) / _Area.z, 0);
            half bare = max(weight.z, weight.w);

            // Grows longer along the edge of paths and fields, and not at all on them.
            half size = bare > 0.42 ? 0 : lerp(0.85, 1.45, smoothstep(0.05, 0.3, bare)) * (0.55 + 0.9 * ToonNoise(root.xz * 0.8)) * (1 - 0.45 * _Weather.x); // Snow buries part of it.
            position = root + (position - root) * size;
            position.xz += float2(sin(_Time.y * 1.6 + root.x * 0.7 + root.z * 0.4), cos(_Time.y * 1.3 + root.z * 0.6)) * 0.03 * _Wind * (1 + 1.8 * _Weather.w) * input.uv.x;
            output.positionCS = TransformWorldToHClip(position);
            output.root = root + float3(0, 0.03, 0);
            output.blade = input.uv;
            output.forest = weight.y / max(weight.x + weight.y, 0.001);
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half4 Frag(Varyings input) : SV_Target
            {
                GroundPaint ground;
                ground.meadow = 1;
                ground.forest = smoothstep(0.47, 0.53, input.forest);
                ground.soil = ground.path = 0;
                half lit = Sunlight(input.root);
                half3 color = PaintGround(PaintPlace(input.root), ground, lit) * lerp(1, 0.80, _Weather.y);
                if (_Weather.x > 0) color = lerp(color, SnowGround(PaintPlace(input.root), lit), SnowCover(input.root, 1, 0) * (input.blade.y > 0.35 ? 1 : 0.45)); // Some blades poke through.
                color *= 0.97 + 0.12 * input.blade.x * step(0.55, input.blade.y); // A few blades are painted lighter or darker.
                color *= lerp(1, half3(0.62, 0.80, 0.80), step(input.blade.y, 0.13)) * lerp(1, half3(1.22, 1.10, 1.05), step(0.93, input.blade.y));
                return half4(Haze(color, input.root), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}

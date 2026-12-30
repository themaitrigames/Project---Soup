// Painted ground for the terrain. Works with up to four layers in the order meadow, forest, soil, path,
// and needs Draw Instanced turned off on the terrain.
Shader "Valley/Toon Terrain"
{
    Properties
    {
        [HideInInspector] _Control ("Control", 2D) = "red" {}
        [HideInInspector] _Splat0 ("Layer 0", 2D) = "grey" {}
        [HideInInspector] _Splat1 ("Layer 1", 2D) = "grey" {}
        [HideInInspector] _Splat2 ("Layer 2", 2D) = "grey" {}
        [HideInInspector] _Splat3 ("Layer 3", 2D) = "grey" {}
        [HideInInspector] _MainTex ("Base", 2D) = "grey" {}
        [HideInInspector] _BaseColor ("Base colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100" "RenderType" = "Opaque" "TerrainCompatible" = "True" "SplatCount" = "4" }

        HLSLINCLUDE
        #include "Toon.hlsl"

        TEXTURE2D(_Control); SAMPLER(sampler_Control);
        CBUFFER_START(UnityPerMaterial)
            float4 _Control_ST, _Control_TexelSize, _Splat0_ST, _Splat1_ST, _Splat2_ST, _Splat3_ST, _MainTex_ST;
            half4 _BaseColor;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.uv = input.uv;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half4 Frag(Varyings input) : SV_Target
            {
                half4 weight = SAMPLE_TEXTURE2D(_Control, sampler_Control, (input.uv * (_Control_TexelSize.zw - 1) + 0.5) * _Control_TexelSize.xy);

                // Every kind of ground gets a crisp, slightly wobbly edge, like a painted shape.
                float2 place = PaintPlace(input.positionWS);
                float wobble = (ToonNoise(place * 1.7) - 0.5) * 0.24 + (ToonNoise(place * 5) - 0.5) * 0.14;
                half2 bare = weight.zw + wobble * saturate(weight.zw * (1 - weight.zw) * 4);
                GroundPaint ground;
                ground.soil = smoothstep(0.48, 0.52, bare.x);
                ground.path = smoothstep(0.48, 0.52, bare.y);
                ground.forest = smoothstep(0.47, 0.53, weight.y / max(weight.x + weight.y, 0.001) + wobble);
                ground.meadow = 1;

                float3 normal = normalize(input.normalWS);
                half lit = smoothstep(0.14, 0.28, dot(normal, _MainLightPosition.xyz)) * Sunlight(input.positionWS);
                half3 color = PaintGround(place, ground, lit);
                half rim = max(ground.soil * smoothstep(0.62, 0.58, bare.x), ground.path * smoothstep(0.60, 0.56, bare.y));
                color *= lerp(1, half3(0.72, 0.64, 0.60), rim * (1 - max(ground.soil * ground.path, 0))); // Dark rim under the grass.

                if (_Weather.y > 0)
                {
                    half wet = _Weather.y * Open(input.positionWS);
                    color *= lerp(1, lerp(0.80, 0.58, max(ground.soil, ground.path)), wet);
                    float hollow = ToonNoise(place * 0.55) * 0.7 + ToonNoise(place * 1.9) * 0.3 + (wet - 1) * 0.5;
                    half puddle = smoothstep(0.60, 0.615, hollow - 0.20 * (1 - ground.path) - ground.soil * 0.06) * smoothstep(0.965, 0.98, normal.y);
                    half grazing = 1 - saturate(GetWorldSpaceNormalizeViewDir(input.positionWS).y);
                    half3 water = lerp(color * 0.75, WetSky() * lerp(0.75, 1, lit), 0.35 + 0.6 * smoothstep(0.4, 0.95, grazing));
                    color = lerp(color, water + RainRings(input.positionWS) * 0.35, puddle);
                }
                if (_Weather.x > 0) color = lerp(color, SnowGround(place, lit), SnowCover(input.positionWS, normal.y, ground.path * 0.62 + ground.soil * 0.42));
                return half4(Haze(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            float3 _LightDirection;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 position = TransformObjectToWorld(input.position.xyz);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(input.normal), _LightDirection)));
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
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

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalsFrag

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}

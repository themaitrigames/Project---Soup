// Cel shading for the terrain. Works with up to four layers in the order meadow, forest, soil, path,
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
        _Flatten ("Simplify textures", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100" "RenderType" = "Opaque" "TerrainCompatible" = "True" "SplatCount" = "4" }

        HLSLINCLUDE
        #include "Toon.hlsl"

        TEXTURE2D(_Control); SAMPLER(sampler_Control);
        TEXTURE2D(_Splat0); SAMPLER(sampler_Splat0);
        TEXTURE2D(_Splat1);
        TEXTURE2D(_Splat2);
        TEXTURE2D(_Splat3);
        CBUFFER_START(UnityPerMaterial)
            float4 _Control_ST, _Control_TexelSize, _Splat0_ST, _Splat1_ST, _Splat2_ST, _Splat3_ST, _MainTex_ST;
            half4 _BaseColor;
            half _Flatten;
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
            float3 uvAndFog : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.uvAndFog = float3(input.uv, ComputeFogFactor(output.positionCS.z));
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half3 Layer(TEXTURE2D_PARAM(map, samp), float2 uv)
            {
                return lerp(SAMPLE_TEXTURE2D(map, samp, uv).rgb, SAMPLE_TEXTURE2D_LOD(map, samp, uv, 7).rgb, _Flatten);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndFog.xy;
                half4 weight = SAMPLE_TEXTURE2D(_Control, sampler_Control, (uv * (_Control_TexelSize.zw - 1) + 0.5) * _Control_TexelSize.xy);

                // Soil and paths get a crisp, slightly wobbly edge, like a painted shape.
                float wobble = (ToonNoise(input.positionWS.xz * 2.1) - 0.5) * 0.28;
                weight.zw = smoothstep(0.42, 0.58, weight.zw + wobble * saturate(weight.zw * (1 - weight.zw) * 4));
                half green = saturate(1 - weight.z - weight.w);
                half forest = smoothstep(0.35, 0.65, weight.y / max(weight.x + weight.y, 0.001) + wobble);

                half3 meadow = Layer(TEXTURE2D_ARGS(_Splat0, sampler_Splat0), uv * _Splat0_ST.xy + _Splat0_ST.zw);
                half3 woods = Layer(TEXTURE2D_ARGS(_Splat1, sampler_Splat0), uv * _Splat1_ST.xy + _Splat1_ST.zw);
                half3 soil = Layer(TEXTURE2D_ARGS(_Splat2, sampler_Splat0), uv * _Splat2_ST.xy + _Splat2_ST.zw);
                half3 path = Layer(TEXTURE2D_ARGS(_Splat3, sampler_Splat0), uv * _Splat3_ST.xy + _Splat3_ST.zw);
                half3 color = lerp(meadow, woods, forest * 0.75) * MeadowTint(input.positionWS.xz) * green + soil * weight.z + path * weight.w;

                ToonSurface surface;
                surface.albedo = color;
                surface.normal = normalize(input.normalWS);
                surface.position = input.positionWS;
                surface.shade = 1;
                surface.gloss = 0;
                surface.glow = 0;
                surface.warmth = 0;
                return half4(MixFog(ToonLighting(surface), input.uvAndFog.z), 1);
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

// Cel shading for solid things: houses, rocks, wood, crops and tomatoes.
Shader "Valley/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 0.6
        _Smoothness ("Shine", Range(0, 1)) = 0
        _Flatten ("Simplify texture", Range(0, 1)) = 0.45
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Toggle] _Meadow ("Take on the colour of the meadow", Float) = 0
        [Toggle] _VertexColors ("Coloured by the mesh, for characters", Float) = 0
        [Toggle] _NearLines ("Outline only up close", Float) = 0
        [Enum(Off, 0, Front, 1, Back, 2)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Toon.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor;
            half _BumpScale, _Smoothness, _Flatten, _Meadow, _VertexColors, _NearLines, _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 tangentWS : TEXCOORD2;
            float3 uvAndFog : TEXCOORD3;
            half3 color : TEXCOORD4;
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.tangentWS = float4(TransformObjectToWorldDir(input.tangent.xyz), input.tangent.w * GetOddNegativeScale());
            output.uvAndFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(output.positionCS.z));
            output.color = _VertexColors > 0.5 ? input.color.rgb : 1; // Meshes without colours are left alone.
            return output;
        }

        void Fade(Varyings input)
        {
            #if defined(LOD_FADE_CROSSFADE)
            UNITY_SETUP_INSTANCE_ID(input);
            LODFadeCrossFade(input.positionCS);
            #endif
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma target 4.5
            #pragma multi_compile_fog
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                Fade(input);
                float2 uv = input.uvAndFog.xy;
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                color = lerp(color, SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 6).rgb, _Flatten) * _BaseColor.rgb * input.color;
                if (_Meadow > 0.5) color *= MeadowTint(input.positionWS.xz);

                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale * 0.55);
                half3 normal = normalize(input.normalWS), tangent = normalize(input.tangentWS.xyz + 1e-5); // Characters have no tangents, and no normal map.
                normal = normalize(tangent * bump.x + cross(normal, tangent) * input.tangentWS.w * bump.y + normal * bump.z);
                if (!front) normal = -normal;

                ToonSurface surface;
                surface.albedo = color;
                surface.normal = normal;
                surface.position = input.positionWS;
                surface.shade = 1;
                surface.gloss = smoothstep(0.45, 0.8, _Smoothness);
                surface.glow = 0;
                surface.warmth = _VertexColors;
                color = ToonLighting(surface) + _EmissionColor.rgb;
                return half4(MixFog(color, input.uvAndFog.z), 1);
            }
            ENDHLSL
        }

        // Marks the object for OutlineFeature. Materials without outlines have this pass switched off.
        // Holds the normal, and blue for leafy things that should only get lines around their edge.
        Pass
        {
            Tags { "LightMode" = "OutlineMask" }
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment MaskFrag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma target 4.5
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            half4 MaskFrag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                Fade(input);
                half3 normal = normalize(input.normalWS) * (front ? 1 : -1);
                return half4(PackNormalOctQuadEncode(normal) * 0.5 + 0.5, _Cull < 0.5 || _NearLines > 0.5 ? 1 : 0, 1);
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
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma target 4.5
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = Vert(input);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, _LightDirection)));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                Fade(input);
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
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma target 4.5
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            half DepthFrag(Varyings input) : SV_Target
            {
                Fade(input);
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
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma target 4.5
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                Fade(input);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}

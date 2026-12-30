// Cel shading for solid things: houses, rocks, wood, crops and tomatoes.
Shader "Valley/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Shade ("Colour of the shade", Color) = (0.50, 0.60, 0.82, 1)
        _Smoothness ("Shine", Range(0, 1)) = 0
        _Flatten ("Simplify texture", Range(0, 1)) = 0.45
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Toggle] _Meadow ("Take on the colour of the meadow", Float) = 0
        [Toggle] _VertexColors ("Coloured by the mesh, for characters", Float) = 0
        [Toggle] _NearLines ("Outline only up close", Float) = 0
        [Toggle] _Weathered ("Gets wet and snowed on", Float) = 1
        [Toggle] _SnowOnLight ("Snow only on the light parts of the texture", Float) = 0
        [Toggle] _Bends ("Bends in a rainstorm, for trees", Float) = 0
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
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor, _Shade;
            half _Smoothness, _Flatten, _Meadow, _VertexColors, _NearLines, _Cull, _Weathered, _SnowOnLight, _Bends;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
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
            float2 uv : TEXCOORD2;
            half3 color : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            if (_Bends > 0.5) output.positionWS = StormBend(output.positionWS, TransformObjectToWorld(float3(0, 0, 0)));
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.color = _VertexColors > 0.5 ? input.color.rgb : 1; // Meshes without colours are left alone.
            return output;
        }

        void Fade(Varyings input)
        {
            #if defined(LOD_FADE_CROSSFADE)
            UNITY_SETUP_INSTANCE_ID(input);
            if (unity_LODFade.x < 0.97) LODFadeCrossFade(input.positionCS);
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
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                Fade(input);
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                color = lerp(color, SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uv, 6).rgb, _Flatten) * _BaseColor.rgb * input.color;
                if (_Meadow > 0.5) color *= lerp(half3(0.80, 0.90, 0.88), half3(1.12, 1.06, 0.98), smoothstep(0.50, 0.53, Strokes(PaintPlace(input.positionWS) * 0.3, float2(0.16, 0.42), 0)));

                half3 normal = normalize(input.normalWS) * (front ? 1 : -1);
                half exposed = _Weathered * smoothstep(1.0, 1.4, distance(input.positionWS, _WorldSpaceCameraPos)); // Not the things in your hands.
                half wet = _Weather.y > 0 ? _Weather.y * exposed * Open(input.positionWS) : 0;
                half snow = _Weather.x > 0 ? SnowCover(input.positionWS, _Cull < 0.5 ? abs(normal.y) : normal.y, 0) * exposed : 0;
                if (_SnowOnLight > 0.5) snow *= smoothstep(0.10, 0.22, color.g);
                color = lerp(color * lerp(1, 0.68, wet), 1, snow);

                ToonSurface surface;
                surface.albedo = lerp(color, SnowColor(1), snow);
                surface.normal = normal;
                surface.position = input.positionWS;
                surface.shade = lerp(_Shade.rgb, SnowColor(0) / SnowColor(1), snow);
                surface.gloss = smoothstep(0.45, 0.8, _Smoothness) * (1 - snow);
                color = ToonLighting(surface) + _EmissionColor.rgb;
                half grazing = 1 - saturate(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)));
                color = lerp(color, WetSky(), wet * (1 - snow) * smoothstep(0.72, 0.95, grazing) * saturate(normal.y + 0.3) * 0.45);
                return half4(Haze(color, input.positionWS), 1);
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
                return half4(PackNormalOctQuadEncode(normal) * 0.5 + 0.5, _Cull < 0.5 || _NearLines > 0.5 ? 1 : 0, LineStrength());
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

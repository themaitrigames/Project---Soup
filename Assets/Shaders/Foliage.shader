// Leaves cut out of a texture, in flat painted greens, and wind.
// Vertex colour: red runs from 0 deep inside a crown to 1 on its sunny outside, green is how far wind moves it.
Shader "Valley/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Leaves", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _Dark ("Inner colour", Color) = (0.07, 0.2, 0.07, 1)
        _Light ("Outer colour", Color) = (0.36, 0.58, 0.16, 1)
        _Variation ("Colour variation between plants", Range(0, 1)) = 0.35
        _Wind ("Wind", Range(0, 2)) = 1
        [Toggle] _Picture ("Texture is a full-colour picture", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off

        HLSLINCLUDE
        #include "Toon.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Dark, _Light;
            half _Cutoff, _Variation, _Wind, _Picture;
        CBUFFER_END
        float _ValleyCapture; // 1 while pictures of the trees are being taken: plain colours, no lighting.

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
            float4 uvShadeTint : TEXCOORD2;
        };

        float3 Sway(float3 position, half amount)
        {
            float time = _Time.y;
            float gust = sin(time * 0.7 + position.x * 0.06 + position.z * 0.045) * 0.5 + 0.7;
            float2 bend = float2(sin(time * 1.5 + position.x * 0.3 + position.y * 0.25), cos(time * 1.2 + position.z * 0.33)) * 0.07;
            float2 flutter = float2(sin(time * 5.1 + position.z * 3.1 + position.y * 2.3), cos(time * 4.6 + position.x * 2.9)) * 0.022;
            position.xz += (bend + flutter) * gust * amount * _Wind * (1 + 1.8 * _Weather.w) * (1 - _ValleyCapture);
            return position;
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = Sway(StormBend(TransformObjectToWorld(input.position.xyz), TransformObjectToWorld(float3(0, 0, 0))), input.color.g);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float tint = frac(sin(dot(origin.xz, float2(12.99, 78.23))) * 43758.5) + input.color.b;
            output.uvShadeTint = float4(input.uv, input.color.r, frac(tint));
            return output;
        }

        half4 Leaf(Varyings input)
        {
            half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvShadeTint.xy);
            clip(leaf.a - _Cutoff);
            #if defined(LOD_FADE_CROSSFADE)
            UNITY_SETUP_INSTANCE_ID(input);
            if (unity_LODFade.x < 0.97) LODFadeCrossFade(input.positionCS);
            #endif
            return leaf;
        }

        half3 LeafColor(half4 leaf, Varyings input)
        {
            half shade = input.uvShadeTint.z, tint = input.uvShadeTint.w;
            half value = shade * 0.95 + leaf.g * 0.45 - 0.15;
            half3 painted = lerp(_Dark.rgb, _Light.rgb, smoothstep(0.40, 0.46, value) * 0.55 + smoothstep(0.72, 0.78, value) * 0.45);
            half3 color = lerp(painted, leaf.rgb, _Picture);
            half3 warm = color * half3(1.22, 1.06, 0.85), cool = color * half3(0.84, 0.95, 1.02);
            return lerp(color, lerp(cool, warm, tint), _Variation * (1 - _ValleyCapture));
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

            half4 Frag(Varyings input) : SV_Target
            {
                half4 leaf = Leaf(input);
                half3 color = LeafColor(leaf, input);
                if (_ValleyCapture > 0.5) return half4(color, 1);
                half light = _Picture > 0.5 ? sqrt(leaf.g) : saturate(input.uvShadeTint.z * 0.95 + leaf.g * 0.45 - 0.15);
                half snow = smoothstep(0, 0.07, _Weather.x * 1.42 - (1 - light) - 0.72);
                color = lerp(color * lerp(1, 0.78, _Weather.y), SnowColor(saturate(light * 1.3)), snow);
                half lit = _Picture > 0.5 ? 1 : Sunlight(input.positionWS); // Pictures already have their light and shade.
                return half4(Haze(color * lerp(half3(0.30, 0.55, 0.72), 1, lit), input.positionWS), 1);
            }
            ENDHLSL
        }

        // Marks the plant for OutlineFeature. Lines are only drawn up close.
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

            half4 MaskFrag(Varyings input) : SV_Target
            {
                Leaf(input);
                return half4(PackNormalOctQuadEncode(normalize(input.normalWS)) * 0.5 + 0.5, 1, LineStrength());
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
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, _LightDirection, _LightDirection));
                output.positionCS = ApplyShadowClamping(output.positionCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                Leaf(input);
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
                Leaf(input);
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
                Leaf(input);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}

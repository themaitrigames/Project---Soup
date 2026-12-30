// Round tree crowns and bushes in three flat greens, with leafy scalloped edges between them.
// Vertex colour: red runs from 0 at the bottom of a crown to 1 at its top, green is how far wind moves it, blue is 1 on bushes, which have smaller leaves.
Shader "Valley/Puffs"
{
    Properties
    {
        _Light ("Sunny green", Color) = (0.69, 0.87, 0.31, 1)
        _Middle ("Middle green", Color) = (0.36, 0.70, 0.31, 1)
        _Dark ("Dark green", Color) = (0.11, 0.45, 0.33, 1)
        _Scallop ("Leaves per metre", Range(0.5, 12)) = 3.2
        _Variation ("Colour variation between plants", Range(0, 1)) = 0.35
        _Wind ("Wind", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Toon.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif

        CBUFFER_START(UnityPerMaterial)
            half4 _Light, _Middle, _Dark;
            half _Scallop, _Variation, _Wind;
        CBUFFER_END
        float _ValleyCapture; // 1 while pictures of the trees are being taken: plain colours, no lighting.

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 heightTintLeaf : TEXCOORD2;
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
            output.heightTintLeaf = float3(input.color.r, frac(tint), 1 + input.color.b * 0.8);
            return output;
        }

        void Leaf(Varyings input)
        {
            #if defined(LOD_FADE_CROSSFADE)
            UNITY_SETUP_INSTANCE_ID(input);
            if (unity_LODFade.x < 0.97) LODFadeCrossFade(input.positionCS);
            #endif
        }

        // Rounded cells, like overlapping leaves.
        float Leafy(float3 p)
        {
            float3 cell = floor(p), nearest = 0;
            float best = 9;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                float3 corner = cell + float3(x, y, z);
                float2 key = corner.xy + corner.z * 37.7;
                float3 at = corner + float3(ToonHash(key), ToonHash(key + 19.1), ToonHash(key + 47.3)) - p;
                float away = dot(at, at);
                if (away < best) { best = away; nearest = at; }
            }
            return saturate(1 - sqrt(best)) + nearest.y * 0.25;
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
                Leaf(input);
                half3 normal = normalize(input.normalWS);
                bool capture = _ValleyCapture > 0.5;
                float3 sun = capture ? float3(0.5, 0.67, -0.54) : _MainLightPosition.xyz;

                // Far away, scallops would only flicker.
                float detail = capture ? 0.6 : saturate(1.25 - distance(input.positionWS, _WorldSpaceCameraPos) / 80);
                float leaf = detail > 0.01 ? (Leafy(input.positionWS * _Scallop * input.heightTintLeaf.z) - 0.42) * detail : 0;
                half height = dot(normal, normalize(sun + float3(0, 0.75, 0))) + leaf * 1.05 + (input.heightTintLeaf.x - 0.5) * 0.7;
                if (!capture) height -= (1 - Sunlight(input.positionWS + normal * 0.2)) * 0.32;
                half3 dark = _Dark.rgb * lerp(half3(0.72, 0.80, 0.90), 1, smoothstep(-0.36, -0.33, height)); // Leaves deep in the shade.
                half3 color = lerp(dark, _Middle.rgb, smoothstep(0.16, 0.19, height));
                color = lerp(color, _Light.rgb, smoothstep(0.50, 0.53, height));
                color = lerp(color, color * half3(1.12, 1.07, 0.95), smoothstep(1.12, 1.15, height)); // A few leaves right in the sun.
                if (capture) return half4(color, 1);
                color *= lerp(1, lerp(half3(0.86, 0.95, 1.02), half3(1.14, 1.04, 0.92), input.heightTintLeaf.y), _Variation);
                color *= lerp(1, 0.80, _Weather.y);
                float cap = lerp(1.5, 0.06, _Weather.x);
                color = lerp(color, SnowColor(smoothstep(0.10, 0.34, height)), _Weather.x > 0 ? smoothstep(cap, cap + 0.04, normal.y + leaf * 0.7) : 0);
                return half4(Haze(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        // Marks the crown for OutlineFeature.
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
                return half4(PackNormalOctQuadEncode(normalize(input.normalWS)) * 0.5 + 0.5, 0, LineStrength());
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

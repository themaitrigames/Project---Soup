// Houses, wood, stone, cliffs and flowers. The mesh gives the colour, the texture adds painted detail.
// Vertex alpha is the line width. The second UV holds the direction in which the line grows.
Shader "Picture/Solid"
{
    Properties
    {
        _BaseMap ("Painted detail", 2D) = "white" {}
        _Shade ("Shade tint", Color) = (0.7, 0.74, 0.95, 1)
        _Ink ("Line colour", Color) = (0.07, 0.05, 0.08, 1)
        _Width ("Line width", Range(0, 6)) = 2.6
        _Edge ("Light needed to be lit", Range(-0.5, 0.8)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Picture.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Shade, _Ink;
            half _Width, _Edge;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float3 grow : TEXCOORD1;
            float4 edge : TEXCOORD2;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half4 color : TEXCOORD3;
            float4 edge : TEXCOORD4;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.color = input.color;
            output.edge = input.edge;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = input.color.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half facing = dot(normalize(input.normalWS), _MainLightPosition.xyz);
                half lit = smoothstep(_Edge - 0.02, _Edge + 0.02, facing) * Sun(input.positionWS);
                color *= lerp(_Shade.rgb, 1, lit);

                // Half a line on each side of an edge. Together they make a full one.
                if (input.edge.z > 0)
                {
                    float2 pixel = max(fwidth(input.edge.xy), 1e-5), away = min(input.edge.xy, input.edge.zw - input.edge.xy) / pixel;
                    float reach = _Width * 0.42 * lerp(0.6, 1, saturate(9 / input.positionCS.w)) * _ScreenParams.y / 1080;
                    float small = saturate(min(input.edge.z / pixel.x, input.edge.w / pixel.y) / 12 - 0.4); // Too small to draw on.
                    color = lerp(color, _Ink.rgb, (1 - smoothstep(reach - 0.4, reach + 0.5, min(away.x, away.y))) * small * 0.9);
                }
                return half4(Haze(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex LineVert
            #pragma fragment LineFrag

            Varyings LineVert(Attributes input)
            {
                Varyings output = Vert(input);
                output.positionCS = LineVertex(output.positionWS, TransformObjectToWorldNormal(input.grow), _Width * input.color.a);
                return output;
            }

            half4 LineFrag(Varyings input) : SV_Target
            {
                clip(input.color.a - 0.02);
                return half4(Haze(_Ink.rgb, input.positionWS), 1);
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

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            half DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}

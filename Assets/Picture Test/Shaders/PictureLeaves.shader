// Tree crowns and bushes: three flat greens whose edges are cut into leafy scallops.
// Vertex alpha is the line width. The second UV holds the direction in which the line grows.
Shader "Picture/Leaves"
{
    Properties
    {
        _Light ("Sunny green", Color) = (0.69, 0.87, 0.31, 1)
        _Middle ("Middle green", Color) = (0.36, 0.70, 0.31, 1)
        _Dark ("Dark green", Color) = (0.11, 0.45, 0.33, 1)
        _Scallop ("Leaf size", Range(0.5, 12)) = 5
        _Ink ("Line colour", Color) = (0.04, 0.17, 0.15, 1)
        _Width ("Line width", Range(0, 6)) = 2.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Picture.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Light, _Middle, _Dark, _Ink;
            half _Width, _Scallop;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float3 grow : TEXCOORD1;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half4 color : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.position.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normal);
            output.uv = input.uv;
            output.color = input.color;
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

            // Rounded cells, like overlapping leaves.
            float Leafy(float3 p)
            {
                float3 cell = floor(p), nearest = 0;
                float best = 9;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                {
                    float3 corner = cell + float3(x, y, z);
                    float2 key = corner.xy + corner.z * 37.7;
                    float3 at = corner + float3(Hash(key), Hash(key + 19.1), Hash(key + 47.3)) - p;
                    float away = dot(at, at);
                    if (away < best) { best = away; nearest = at; }
                }
                return saturate(1 - sqrt(best)) + nearest.y * 0.25;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float leaf = Leafy(input.positionWS * _Scallop) - 0.42;
                half height = dot(normal, normalize(_MainLightPosition.xyz + float3(0, 0.75, 0))) + leaf * 0.55 + (input.uv.y - 0.5) * 0.7;
                height -= (1 - Sun(input.positionWS + normal * 0.2)) * 0.45;
                half3 color = lerp(_Dark.rgb, _Middle.rgb, smoothstep(0.16, 0.19, height));
                color = lerp(color, _Light.rgb, smoothstep(0.44, 0.47, height));
                return half4(Haze(color * input.color.rgb, input.positionWS), 1);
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

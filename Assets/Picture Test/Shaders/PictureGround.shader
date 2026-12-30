// Grass, dirt paths and the blades on top. Blades take the colour of the ground at their root, so they
// cut ragged edges into every patch, path and shadow.
Shader "Picture/Ground"
{
    Properties
    {
        [NoScaleOffset] _PathMap ("Paths (0.5 is the edge)", 2D) = "black" {}
        [NoScaleOffset] _HeightMap ("Ground height", 2D) = "black" {}
        _Area ("Area: corner x, corner z, size", Vector) = (-80, -30, 160, 0)
        _GrassLight ("Grass, light", Color) = (0.63, 0.83, 0.30, 1)
        _GrassMiddle ("Grass, middle", Color) = (0.44, 0.71, 0.27, 1)
        _GrassShade ("Grass, in shade", Color) = (0.10, 0.45, 0.29, 1)
        _PathLight ("Path, light", Color) = (0.97, 0.75, 0.53, 1)
        _PathDark ("Path, dark patches", Color) = (0.86, 0.62, 0.47, 1)
        _PathShade ("Path, in shade", Color) = (0.55, 0.43, 0.46, 1)
        [Toggle] _Blades ("This is grass blades", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off

        HLSLINCLUDE
        #include "Picture.hlsl"
        TEXTURE2D(_PathMap); SAMPLER(sampler_PathMap);
        TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _Area;
            half4 _GrassLight, _GrassMiddle, _GrassShade, _PathLight, _PathDark, _PathShade;
            half _Blades;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float2 uv : TEXCOORD0;      // Up the blade, and a random number.
            float2 root : TEXCOORD1;    // From the blade's root to this vertex.
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 root : TEXCOORD0;
            float2 blade : TEXCOORD1;
        };

        float Path(float2 place)
        {
            float2 uv = (place - _Area.xy) / _Area.z;
            return SAMPLE_TEXTURE2D_LOD(_PathMap, sampler_PathMap, uv, 0).r + (Noise(place * 1.7) - 0.5) * 0.16 + (Noise(place * 5) - 0.5) * 0.08;
        }

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 position = TransformObjectToWorld(input.position.xyz);
            output.root = position;
            output.blade = input.uv;
            if (_Blades > 0.5)
            {
                float3 offset = TransformObjectToWorldDir(float3(input.root.x, 0, input.root.y), false);
                float2 root = position.xz - offset.xz;
                float ground = SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_HeightMap, (root - _Area.xy) / _Area.z, 0).r;
                float path = Path(root), length = path > 0.5 ? 0 : lerp(0.75, 1.5, smoothstep(0.25, 0.48, path));
                length *= 0.55 + 0.9 * Noise(root * 0.8);
                position = float3(root.x, ground, root.y) + (float3(offset.x, position.y, offset.z)) * length;
                position.x += sin(_Time.y * 1.6 + root.x * 0.7 + root.y * 0.4) * 0.02 * input.uv.x;
                output.root = float3(root.x, ground + 0.02, root.y);
            }
            output.positionCS = TransformWorldToHClip(position);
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
                float2 place = input.root.xz;
                half lit = Sun(input.root);

                // Long flat brush strokes of lighter and darker green.
                float strokes = Noise(place * float2(0.16, 0.42)) * 0.6 + Noise(place * float2(0.6, 1.5) + 9) * 0.28 + Noise(place * float2(2, 5)) * 0.12;
                half3 grass = lerp(_GrassMiddle.rgb, _GrassLight.rgb, smoothstep(0.515, 0.53, strokes));
                grass = lerp(grass, _GrassLight.rgb * half3(1.12, 1.06, 1), smoothstep(0.655, 0.665, strokes));
                half3 shade = _GrassShade.rgb * lerp(0.86, 1.18, smoothstep(0.5, 0.52, strokes));
                grass = lerp(shade, grass, lit);
                if (_Blades > 0.5) // A few tufts are painted darker or lighter, like single brush strokes.
                    grass *= (0.97 + 0.12 * input.blade.x * step(0.55, input.blade.y)) * lerp(1, half3(0.62, 0.80, 0.80), step(input.blade.y, 0.13)) * lerp(1, half3(1.22, 1.10, 1.05), step(0.93, input.blade.y));

                float smudges = Noise(place * float2(0.8, 2.1) + 31) * 0.55 + Noise(place * float2(2.4, 6.5)) * 0.45;
                half3 path = lerp(_PathLight.rgb, _PathDark.rgb, smoothstep(0.545, 0.56, smudges));
                path = lerp(_PathShade.rgb * lerp(1, 0.86, smoothstep(0.58, 0.6, smudges)), path, lit);

                float dirt = _Blades > 0.5 ? 0 : Path(place);
                half3 color = lerp(grass, path, smoothstep(0.49, 0.51, dirt));
                color = lerp(color, color * half3(0.72, 0.66, 0.62), smoothstep(0.49, 0.51, dirt) * smoothstep(0.545, 0.53, dirt)); // Dark rim under the grass.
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
            half DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}

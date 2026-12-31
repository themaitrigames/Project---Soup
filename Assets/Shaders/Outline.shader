// Turns the outline mask into ink lines, used by OutlineFeature. A line is only drawn on the object itself,
// and only where the thing next to it is further away or faces another way, so grass in front stays clean.
Shader "Hidden/Valley/Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _OutlineColor;
            float4 _OutlineSettings; // Width, fade start, fade end.

            half4 Mask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 here = Mask(uv);
                if (here.a < 0.5) return 1;

                float raw = SampleSceneDepth(uv), depth = LinearEyeDepth(raw, _ZBufferParams);
                float reach = lerp(1, 0.4, here.b); // Thin leaves would turn into dark clumps further away.
                float strength = smoothstep(_OutlineSettings.z * reach, _OutlineSettings.y * reach, depth) * saturate((here.a - 0.6) * 2.5);
                if (strength <= 0) return 1;

                half3 normal = UnpackNormalOctQuadEncode(here.rg * 2 - 1);
                float3 position = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                half facing = abs(dot(normal, normalize(_WorldSpaceCameraPos - position)));
                float step = (0.035 + 0.012 * depth) / max(facing, 0.15); // Surfaces seen at a slant change depth quickly.

                float2 pixel = _OutlineSettings.x * _ScreenParams.y / 1080 / _ScreenParams.xy;
                const float2 around[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                half silhouette = 0, crease = 0;
                for (int i = 0; i < 4; i++)
                {
                    float2 beside = uv + around[i] * pixel;
                    half4 there = Mask(beside);
                    float behind = LinearEyeDepth(SampleSceneDepth(beside), _ZBufferParams) - depth;
                    silhouette = max(silhouette, smoothstep(step, step * 1.6, behind));
                    if (there.a > 0.5 && behind > -step)
                        crease = max(crease, smoothstep(0.75, 0.45, dot(normal, UnpackNormalOctQuadEncode(there.rg * 2 - 1))));
                }

                // Lines inside an object are lighter, and disappear sooner.
                crease *= 0.85 * smoothstep(_OutlineSettings.z * 0.5, _OutlineSettings.y * 0.4, depth) * (1 - here.b);
                return half4(lerp(1, _OutlineColor.rgb, max(silhouette, crease) * strength), 1);
            }
            ENDHLSL
        }

        // The item the player looks at, also where something is in front of it. Holds 1 / distance, the nearest wins.
        Pass
        {
            Blend One One
            BlendOp Max
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position);
            }

            float4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                return 1 / LinearEyeDepth(position.z, _ZBufferParams);
            }
            ENDHLSL
        }

        // A solid line just outside that item. Hands and held things in front of it stay clean.
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _HoverColor;
            float _HoverWidth;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                if (SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).r > 0) return 0;

                float width = _HoverWidth * _ScreenParams.y / 1080, nearest = 0, away = width + 1;
                int reach = min((int)ceil(width), 20);
                for (int y = -reach; y <= reach; y++)
                for (int x = -reach; x <= reach; x++)
                {
                    float there = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv + float2(x, y) / _ScreenParams.xy, 0).r;
                    if (there <= 0) continue;
                    nearest = max(nearest, there);
                    away = min(away, length(float2(x, y)));
                }
                if (nearest <= 0 || LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) < 1 / nearest - 0.15) return 0;
                return half4(_HoverColor.rgb, _HoverColor.a * saturate(width + 0.5 - away)); // With a soft outer edge.
            }
            ENDHLSL
        }
    }
}

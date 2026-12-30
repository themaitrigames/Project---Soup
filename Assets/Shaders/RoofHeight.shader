// Draws the height of roofs from above, so Weather.cs knows what stays dry.
Shader "Hidden/Valley/Roof Height"
{
    SubShader
    {
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _ShelterArea;

            float4 Vert(float4 position : POSITION, out float height : TEXCOORD0) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position.xyz);
                height = world.y;
                float2 clip = (world.xz - _ShelterArea.xy) * _ShelterArea.z / _ShelterArea.w * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
                #endif
                return float4(clip, 0.5, 1);
            }

            float4 Frag(float4 position : SV_POSITION, float height : TEXCOORD0) : SV_Target { return height; }
            ENDHLSL
        }
    }
}

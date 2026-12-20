Shader "KOCP/Vision/Player Distance Fog"
{
    Properties { _FogColor ("Fog", Color) = (.48, .53, .55, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define USE_FULL_PRECISION_BLIT_TEXTURE
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float3 _VisionOrigin;
            float4 _FogRange;
            half4 _FogColor;
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float depth = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord).r;
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(input.texcoord, depth, UNITY_MATRIX_I_VP);
                float distanceFromPlayer = length(world.xz - _VisionOrigin.xz);
                float amount = smoothstep(_FogRange.x, _FogRange.x + _FogRange.y, distanceFromPlayer);
                return half4(_FogColor.rgb, amount * _FogColor.a);
            }
            ENDHLSL
        }
    }
}

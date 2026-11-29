Shader "KOCP/Character Outline"
{
    Properties
    {
        _OutlineColor("Outline Color", Color) = (1,0.58,0.62,0.8)
        _WidthPixels("Width in Pixels", Range(1,4)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "VisibleCharacterMask"
            Cull Back ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes input)
            {
                Varyings output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);return output;
            }
            half4 Frag(Varyings input):SV_Target { return 1; }
            ENDHLSL
        }
        Pass
        {
            Name "SoftRedSilhouette"
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _WidthPixels;
            CBUFFER_END
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                float center=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv).r;
                float surrounding=0;
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                    surrounding=max(surrounding,SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv+float2(x,y)*_BlitTexture_TexelSize.xy*_WidthPixels).r);
                return half4(_OutlineColor.rgb,_OutlineColor.a*saturate(surrounding-center));
            }
            ENDHLSL
        }
    }
}

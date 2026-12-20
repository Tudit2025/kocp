Shader "KOCP/Map Surface"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _BaseColor("Base color", Color) = (1,1,1,1)
        _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0,2)) = .5
        _Smoothness("Smoothness", Range(0,1)) = .3
        _Metallic("Metallic", Range(0,1)) = 0
        _Variation("Surface variation", Range(0,.5)) = .08
        _DetailScale("Detail per metre", Float) = 32
        _DetailStrength("Micro normal strength", Range(0,.4)) = .04
        _Grain("Directional grain", Range(0,1)) = 0
        _Weathering("Weathering", Range(0,1)) = .18
        _SourceColor("Palette texture detail", Range(0,1)) = .5
        _Foliage("Leaf transmission", Range(0,1)) = 0
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale, _Smoothness, _Metallic, _Variation;
            float _DetailScale;
            half _DetailStrength, _Grain, _Weathering, _SourceColor, _Foliage, _Cull;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            float3 positionOS : TEXCOORD4;
            half fog : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float Hash(float3 p)
        {
            p = frac(p * .1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }
        float Noise(float3 p)
        {
            float3 cell = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(lerp(Hash(cell), Hash(cell+float3(1,0,0)), f.x),
                lerp(Hash(cell+float3(0,1,0)), Hash(cell+float3(1,1,0)), f.x), f.y),
                lerp(lerp(Hash(cell+float3(0,0,1)), Hash(cell+float3(1,0,1)), f.x),
                lerp(Hash(cell+float3(0,1,1)), Hash(cell+float3(1,1,1)), f.x), f.y), f.z);
        }
        Varyings MapVertex(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
            o.positionCS = p.positionCS; o.positionWS = p.positionWS;
            o.normalWS = n.normalWS;
            o.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
            o.positionOS = input.positionOS.xyz; o.uv = input.uv;
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }
        half3 SurfaceNormal(Varyings input)
        {
            half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap,
                input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw), _BumpScale);
            float2 q = input.uv * _DetailScale * float2(lerp(1, .15, _Grain), 1);
            float footprint = max(length(ddx(q)), length(ddy(q)));
            float fade = 1 - smoothstep(.2, 1.2, footprint);
            float a = Noise(float3(q, 5)), b = Noise(float3(q + float2(.27,.39), 9));
            normalTS.xy += (float2(a,b)-.5) * _DetailStrength * fade;
            half3 n = normalize(input.normalWS), tangent = normalize(input.tangentWS.xyz);
            half3 bitangent = cross(n, tangent) * input.tangentWS.w;
            return NormalizeNormalPerPixel(TransformTangentToWorld(normalize(normalTS), half3x3(tangent, bitangent, n)));
        }
        half4 MapFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            half3 source = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            half luminance = dot(source, half3(.2126,.7152,.0722));
            // Retain the authored palette. Source photography contributes restrained value
            // structure, never its photographic hue. Eight value bands keep broad shapes clear.
            half tone = floor(clamp(luminance / .35, .65, 1.35) * 8 + .5) / 8;
            float macro = Noise(input.positionOS * 2.1) * .65 + Noise(input.positionOS * 11.7) * .35;
            float patch = smoothstep(.56,.79,Noise(input.positionOS * 6.4));
            half grime = patch * _Weathering;
            SurfaceData surface = (SurfaceData)0;
            surface.albedo = _BaseColor.rgb * lerp(1, tone, _SourceColor) * (1 + (macro-.5) * _Variation);
            surface.albedo *= 1 - grime * .28;
            surface.metallic = _Metallic * (1 - grime * .55);
            surface.specular = half3(.04,.04,.04);
            surface.smoothness = saturate(_Smoothness + (macro-.5)*.12 - grime*.18);
            surface.normalTS = half3(0,0,1);
            surface.occlusion = 1;
            surface.alpha = 1;
            InputData data = (InputData)0;
            data.positionWS = input.positionWS;
            data.normalWS = SurfaceNormal(input);
            data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            data.fogCoord = input.fog;
            data.vertexLighting = VertexLighting(input.positionWS, data.normalWS);
            data.bakedGI = SampleSH(data.normalWS);
            data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            data.shadowMask = half4(1,1,1,1);
            Light light = GetMainLight(data.shadowCoord);
            float transmission = pow(saturate(dot(-light.direction, data.viewDirectionWS)), 3)
                * saturate(-dot(data.normalWS, light.direction)) * _Foliage;
            surface.emission = surface.albedo * light.color * transmission * .6 * light.shadowAttenuation;
            half4 color = UniversalFragmentPBR(data, surface);
            color.rgb = MixFog(color.rgb, data.fogCoord);
            return color;
        }
        half4 DepthFragment(Varyings input) : SV_Target { return 0; }
        half4 NormalsFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            half3 normal = SurfaceNormal(input);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normal);
                return half4(PackFloat2To888(saturate(oct * .5 + .5)), 0);
            #else
                return half4(normal, 0);
            #endif
        }
        float3 _LightDirection;
        float3 _LightPosition;
        Varyings ShadowVertex(Attributes input)
        {
            Varyings o = MapVertex(input);
            float3 direction = _LightDirection;
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                direction = normalize(_LightPosition-o.positionWS);
            #endif
            o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, direction));
            #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapVertex
            #pragma fragment MapFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

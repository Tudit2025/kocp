Shader "KOCP/Vegetation/DynamicGrass"
{
    Properties
    {
        [MainTexture] _BaseMap("Existing albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Existing tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Existing normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 0.4
        _Smoothness("Smoothness", Range(0,1)) = 0.15
        _Metallic("Metallic", Range(0,1)) = 0
        _GroundControl("Surface variation (linear)", 2D) = "black" {}
        _GroundControlRect("Surface origin XZ / size", Vector) = (0,0,200,200)
        _RootShade("Root occlusion", Range(0,1)) = 0
        _DryVariation("Dry grass variation", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        TEXTURE2D(_GroundControl); SAMPLER(sampler_GroundControl);

        // Keep in sync with GrassInteractionModel.Capacity.
        #define GRASS_INTERACTOR_CAPACITY 64

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale, _Smoothness, _Metallic;
            float4 _GroundControlRect;
            half _RootShade, _DryVariation;
            float4 _GrassWind;
            float4 _GrassMap; // optional period XZ and canonical origin XZ; zero keeps ordinary worlds
            float _GrassClock, _GrassGust;
            int _GrassActorCount;
            float4 _GrassActors[GRASS_INTERACTOR_CAPACITY];
            float4 _GrassActorMotion[GRASS_INTERACTOR_CAPACITY];
        CBUFFER_END
        float3 _LightDirection, _LightPosition;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float4 blade : TEXCOORD2; // normalized leaf length, flexibility, phase, height in metres
            float4 root : TEXCOORD3; // original leaf root in object space
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half4 tangentWS : TEXCOORD3;
            half fog : TEXCOORD4;
            half4 vegetation : TEXCOORD5; // leaf height and shared surface mask, sampled once per vertex
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float3 RotateGrass(float3 value, float3 axis, float angle)
        {
            float s, c; sincos(angle, s, c);
            return value * c + cross(axis, value) * s + axis * dot(axis, value) * (1 - c);
        }
        void GrassVertexWorld(Attributes input, out float3 positionWS, out float3 normalWS, out float3 tangentWS)
        {
            positionWS = TransformObjectToWorld(input.positionOS.xyz);
            normalWS = TransformObjectToWorldNormal(input.normalOS);
            tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
            float t = saturate(input.blade.x);
            float3 rootWS = TransformObjectToWorld(input.root.xyz);
            float2 sampleRoot = rootWS.xz;
            if (all(_GrassMap.xy > 0)) sampleRoot -= floor((sampleRoot - _GrassMap.zw) / _GrassMap.xy) * _GrassMap.xy;
            float spatial = dot(sampleRoot, float2(.73, .46));
            float slow = sin(_GrassClock * _GrassWind.w + spatial);
            float detail = sin(_GrassClock * _GrassWind.w * 1.73 + input.blade.z + spatial);
            float gust = 1 + _GrassGust * sin(_GrassClock * .57 - spatial * .62);
            float2 displacement = _GrassWind.xy * _GrassWind.z * gust * (.78 * slow + .22 * detail) * input.blade.y;
            // TODO(GRASS_BLOCK_INTERACTION): Consume the controller's future per-block compact
            // list here. The current upper bound skips trailing empty slots; this is not block filtering.
            // Keep a loop instead of forcing 64 copies of the interaction math into each shader variant.
            [loop] for (int i = 0; i < min(_GrassActorCount, GRASS_INTERACTOR_CAPACITY); i++)
            {
                float4 actor = _GrassActors[i], motion = _GrassActorMotion[i];
                float2 away = rootWS.xz - actor.xz;
                if (all(_GrassMap.xy > 0)) away -= floor(away / _GrassMap.xy + .5) * _GrassMap.xy;
                float distance = length(away);
                float radial = saturate(1 - distance / max(actor.w, .001));
                radial = radial * radial * (3 - 2 * radial);
                float vertical = saturate(1 - abs(rootWS.y - actor.y) / max(motion.w, .001));
                vertical = vertical * vertical * (3 - 2 * vertical);
                float speed = length(motion.xy);
                float2 travel = motion.xy / max(speed, .001);
                float2 direction = away / max(distance, .01) + travel * .4;
                float magnitude = length(direction);
                direction = magnitude > .001 ? direction / magnitude : float2(1, 0);
                displacement += direction * (.23 * radial * vertical * motion.z);
            }
            float bend = length(displacement);
            if (bend > .000001 && t > 0)
            {
                float3 axis = float3(displacement.y, 0, -displacement.x) / bend;
                float angle = min(.9, atan2(bend, max(input.blade.w, .08))) * t;
                float3 offset = RotateGrass(positionWS - rootWS, axis, angle);
                offset.y = max(offset.y, .008 * t); // Keep strongly pressed leaf tips above their ground plane.
                positionWS = rootWS + offset;
                normalWS = RotateGrass(normalWS, axis, angle);
                tangentWS = RotateGrass(tangentWS, axis, angle);
            }
        }
        Varyings GrassVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 p, n, tangent;
            GrassVertexWorld(input, p, n, tangent);
            output.positionWS = p;
            output.positionCS = TransformWorldToHClip(p);
            output.normalWS = n;
            output.tangentWS = half4(tangent, input.tangentOS.w * GetOddNegativeScale());
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(output.positionCS.z);
            float2 root = TransformObjectToWorld(input.root.xyz).xz;
            if (all(_GrassMap.xy > 0)) root -= floor((root - _GrassMap.zw) / _GrassMap.xy) * _GrassMap.xy;
            float2 controlUV = (root - _GroundControlRect.xy) / max(_GroundControlRect.zw, .01);
            output.vegetation = half4(saturate(input.blade.x), SAMPLE_TEXTURE2D_LOD(_GroundControl, sampler_GroundControl, controlUV, 0).rgb);
            output.vegetation.y = input.root.w; // authored species dry/green variation; zero preserves existing meshes
            return output;
        }
        half3 GrassNormal(Varyings input)
        {
            half3 normal = normalize(input.normalWS);
            half3 tangent = normalize(input.tangentWS.xyz);
            half3 bitangent = cross(normal, tangent) * input.tangentWS.w;
            half3 sampled = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
            return NormalizeNormalPerPixel(TransformTangentToWorld(sampled, half3x3(tangent, bitangent, normal)));
        }
        half4 GrassFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            SurfaceData surface = (SurfaceData)0;
            surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
            surface.albedo *= lerp(half3(1,1,1), half3(1.18,1.0,.72), saturate(input.vegetation.z * _DryVariation + input.vegetation.y));
            surface.albedo *= 1 - _RootShade * (1 - smoothstep(0,.65,input.vegetation.x));
            surface.alpha = 1; surface.metallic = _Metallic; surface.smoothness = _Smoothness; surface.occlusion = 1;
            surface.normalTS = half3(0,0,1);
            InputData data = (InputData)0;
            data.positionWS = input.positionWS;
            data.positionCS = input.positionCS;
            data.normalWS = GrassNormal(input);
            data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            data.bakedGI = SampleSH(data.normalWS);
            data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            data.shadowMask = half4(1,1,1,1);
            data.vertexLighting = VertexLighting(input.positionWS, data.normalWS);
            half4 color = UniversalFragmentPBR(data, surface);
            color.rgb = MixFog(color.rgb, input.fog);
            return color;
        }
        Varyings GrassShadowVertex(Attributes input)
        {
            Varyings output = GrassVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirection = normalize(_LightPosition - output.positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
            output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, lightDirection)));
            return output;
        }
        half4 GrassDepthFragment(Varyings input) : SV_Target { return 0; }
        half4 GrassNormalsFragment(Varyings input) : SV_Target
        {
            half3 n = GrassNormal(input);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5)), 0);
            #else
                return half4(n, 0);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassShadowVertex
            #pragma fragment GrassDepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassDepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassNormalsFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}

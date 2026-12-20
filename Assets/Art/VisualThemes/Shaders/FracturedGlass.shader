Shader "KOCP/Visual Themes/Fractured Glass"
{
    Properties
    {
        [NoScaleOffset] _WorldShardMap("World shard volume (linear RGBA)", 3D) = "" {}
        _ShardSize("Approximate shard size (world units)", Float) = 0.65
        _WorldOrigin("Shared world pattern origin", Vector) = (0,0,0,0)
        _WorldCrackWidth("Dark crack width (world units)", Float) = 0.012
        _WorldBoundaryWidth("Blue boundary width (world units)", Float) = 0.03
        _WorldBevelWidth("Bevel width (world units)", Float) = 0.018
        [Toggle(_MESH_UV)] _UseMeshUV("Use legacy mesh UV mapping", Float) = 0
        [NoScaleOffset] _ShardMap("Legacy UV shard data (linear RGBA)", 2D) = "gray" {}
        _Tiling("Legacy UV tiling", Vector) = (1,1,0,0)
        _FacetTilt("Facet normal tilt", Range(0,0.8)) = 0.6
        _Refraction("Refraction strength", Range(0,0.2)) = 0.16
        _MirrorFraction("Mirror shard fraction", Range(0,1)) = 0.28
        _MirrorStrength("Mirror strength", Range(0,1)) = 0.94
        _Roughness("Reflection roughness", Range(0,1)) = 0.035
        _ReflectionIntensity("Reflection intensity", Range(0,2)) = 1.15
        _CrackWidth("Legacy UV crack width", Range(0,0.2)) = 0.05
        _EdgeLight("Edge glint", Range(0,1)) = 0.4
        _BoundaryColor("Refraction boundary color", Color) = (0.5,0.78,1,1)
        _BoundaryWidth("Legacy UV boundary width", Range(0,0.3)) = 0.1
        _BoundaryStrength("Refraction boundary strength", Range(0,1)) = 0.7
        _GlassTint("Glass tint", Color) = (0.52,0.76,1,1)
        _TintStrength("Tint strength", Range(0,1)) = 0.24
        _Motion("Facet motion", Range(0,1)) = 0.28
        _Speed("Motion speed", Range(0,2)) = 0.4
        _PatternFlow("Shard volume flow (world units/sec)", Vector) = (0,0,0,0)
        _PulseStrength("Crack light pulse", Range(0,1)) = 0
        _PulseSpeed("Crack pulse speed", Range(0,4)) = 1
        _PhaseOffset("Animation phase offset (seconds)", Float) = 0
        [HideInInspector] _WorldPeriod("Periodic map width/depth", Vector) = (0,0,0,0)
        [Toggle(_DEPTH_GUARD)] _DepthGuard("Reject foreground refraction (needs depth texture)", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face culling", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "FracturedGlass"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            // The sampled opaque background already contains the transmission.
            Blend One Zero
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _DEPTH_GUARD
            #pragma shader_feature_local_fragment _MESH_UV
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_ShardMap); SAMPLER(sampler_ShardMap);
            TEXTURE3D(_WorldShardMap); SAMPLER(sampler_WorldShardMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tiling;
                float4 _WorldOrigin;
                float _ShardSize, _WorldCrackWidth, _WorldBoundaryWidth, _WorldBevelWidth;
                half _UseMeshUV;
                half4 _GlassTint;
                half4 _BoundaryColor;
                half _FacetTilt, _Refraction, _MirrorFraction, _MirrorStrength;
                half _Roughness, _ReflectionIntensity, _CrackWidth, _EdgeLight;
                half _Motion, _Speed, _DepthGuard, _Cull;
                half _TintStrength;
                half _BoundaryWidth, _BoundaryStrength;
                float4 _PatternFlow, _WorldPeriod;
                float _PhaseOffset;
                half _PulseStrength, _PulseSpeed;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz),
                    input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv * _Tiling.xy + _Tiling.zw;
                return output;
            }
            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normalWS);
                normal *= IS_FRONT_VFACE(facing, 1, -1);
                half3 facetNormal;
                half seed;
                float effectTime = _Time.y + _PhaseOffset;
                float edgeDistance, crackWidth, boundaryWidth, bevelInner, bevelOuter, aa;
                #if defined(_MESH_UV)
                half4 shard = SAMPLE_TEXTURE2D(_ShardMap, sampler_ShardMap, input.uv);
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = normalize(cross(normal, tangent)) * input.tangentWS.w;
                seed = shard.b;
                half phase = seed * 6.283185;
                half drift = sin(effectTime * _Speed + phase) * _Motion * .16;
                half2 slope = (shard.rg * 2 - 1) * _FacetTilt;
                slope += half2(drift, drift * .53);
                facetNormal = normalize(normal + tangent * slope.x + bitangent * slope.y);
                edgeDistance = shard.a;
                crackWidth = _CrackWidth;
                boundaryWidth = _BoundaryWidth;
                bevelInner = .035;
                bevelOuter = .12;
                aa = max(.012, fwidth(edgeDistance));
                #else
                float shardSize = max(.05, _ShardSize);
                // The periodic volume contains four cells along each axis. Do not frac
                // coordinates here: the repeat sampler must see continuous derivatives.
                float3 patternPosition = GetAbsolutePositionWS(input.positionWS) - _WorldOrigin.xyz;
                float3 frequency = 1 / (4 * shardSize);
                // Whole volume repeats across each map axis keep the animation identical
                // on both sides of a wrap, including translated presentation images.
                if (_WorldPeriod.x > 0) frequency.x = max(1, round(_WorldPeriod.x * frequency.x)) / _WorldPeriod.x;
                if (_WorldPeriod.y > 0) frequency.z = max(1, round(_WorldPeriod.y * frequency.z)) / _WorldPeriod.y;
                float3 worldUVW = (patternPosition + _PatternFlow.xyz * effectTime) * frequency;
                half4 shard = SAMPLE_TEXTURE3D(_WorldShardMap, sampler_WorldShardMap, worldUVW);
                seed = frac(dot(shard.rgb, half3(13.37, 7.19, 3.11)));
                half drift = sin(effectTime * _Speed + seed * 6.283185) * _Motion * .16;
                half3 grain = shard.rgb * 2 - 1;
                grain += half3(drift, drift * .53, -drift * .37);
                // World-space perturbation is independent of UVs and mesh tangents,
                // including at joins between separately scaled or rotated objects.
                half3 tangentGrain = grain - normal * dot(grain, normal);
                facetNormal = normalize(normal + tangentGrain * _FacetTilt);
                edgeDistance = shard.a * (.5 * shardSize);
                crackWidth = max(0, _WorldCrackWidth) * .5;
                boundaryWidth = max(0, _WorldBoundaryWidth) * .5;
                bevelInner = max(0, _WorldBevelWidth) * .25;
                bevelOuter = max(0, _WorldBevelWidth);
                aa = max(.0001, fwidth(edgeDistance));
                #endif
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 reflectedDirection = reflect(-view, facetNormal);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float eyeDepth = max(.01, -TransformWorldToView(input.positionWS).z);
                half3 normalVS = TransformWorldToViewDir(facetNormal);
                float2 offset = normalVS.xy / max(.35, abs(normalVS.z)) * _Refraction * min(1, 4 / eyeDepth);
                offset.x *= _ScaledScreenParams.y / _ScaledScreenParams.x;
                float border = min(min(screenUV.x, 1-screenUV.x), min(screenUV.y, 1-screenUV.y));
                offset *= smoothstep(0, .04, border);
                float2 refractedUV = saturate(screenUV + offset);
                #if defined(_DEPTH_GUARD)
                    float rawDepth = SampleSceneDepth(refractedUV);
                    float backgroundDepth = unity_OrthoParams.w == 0 ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
                    // A nearby foreground object's color must not be pulled into the glass.
                    float valid = smoothstep(0, .15, backgroundDepth - eyeDepth);
                    refractedUV = lerp(screenUV, refractedUV, valid);
                #endif
                half3 transmission = SampleSceneColor(refractedUV);
                half3 reflection = GlossyEnvironmentReflection(reflectedDirection, input.positionWS,
                    _Roughness, 1, screenUV) * _ReflectionIntensity;
                half fresnel = .04 + .96 * pow(1 - saturate(dot(facetNormal, view)), 5);
                half mirror = step(1 - _MirrorFraction, seed) * _MirrorStrength;
                half3 color = lerp(transmission, reflection, lerp(fresnel, 1, mirror));
                // A restrained cool absorption tint preserves the scene's detail and transparency.
                color *= lerp(half3(1, 1, 1), _GlassTint.rgb, _TintStrength);

                half crack = (1 - smoothstep(crackWidth, crackWidth + aa, edgeDistance)) * step(.00001, crackWidth);
                half bevel = (1 - smoothstep(crackWidth + bevelInner, crackWidth + bevelOuter + aa, edgeDistance)) * (1 - crack);
                Light light = GetMainLight();
                half glint = pow(saturate(dot(facetNormal, normalize(light.direction + view))), 48);
                color *= 1 - crack * .72;
                half3 edgeTint = lerp(half3(1, 1, 1), _GlassTint.rgb, saturate(_TintStrength * 2));
                color += bevel * _EdgeLight * (reflection * .25 + light.color * (glint + .1)) * edgeTint;
                // Reuse the same shard boundary as the refraction discontinuity.
                half boundary = (1 - smoothstep(boundaryWidth, boundaryWidth + aa, edgeDistance))
                    * step(.00001, boundaryWidth);
                color = lerp(color, _BoundaryColor.rgb, boundary * _BoundaryStrength * _BoundaryColor.a);
                half pulse = .5 + .5 * sin(effectTime * _PulseSpeed + seed * 6.283185);
                color += _BoundaryColor.rgb * boundary * _PulseStrength * pulse;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}

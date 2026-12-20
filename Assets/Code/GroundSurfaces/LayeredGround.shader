Shader "KOCP/Ground/Layered"
{
    Properties
    {
        [MainTexture] _BaseMap("Shared pixel albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Surface normal", 2D) = "bump" {}
        [Normal] _DetailNormal("Fine normal", 2D) = "bump" {}
        _SoilMap("Shared soil albedo", 2D) = "white" {}
        [Normal] _SoilNormal("Soil normal", 2D) = "bump" {}
        _MacroMap("Periodic variation (linear)", 2D) = "gray" {}
        _BasePeriod("Surface period (metres)", Float) = 3.2
        _DetailPeriod("Fine period (metres)", Float) = 0.85
        _MacroPeriod("Variation period (metres)", Float) = 17
        _BumpScale("Surface normal strength", Range(0,2)) = 0.7
        _DetailStrength("Fine normal strength", Range(0,1)) = 0.18
        _NormalFade("Fine normal fade start / end (metres)", Vector) = (12,55,0,0)
        _Variation("Color variation", Range(0,1)) = 0.22
        _SoilStrength("Bare soil coverage", Range(0,1)) = 1
        _DryStrength("Dry grass variation", Range(0,1)) = 0.35
        _DryTint("Dry tint multiplier", Color) = (1.24,1.02,0.7,1)
        _Smoothness("Dry smoothness", Range(0,1)) = 0.08
        _SoilSmoothness("Soil smoothness", Range(0,1)) = 0.12
        _Occlusion("Root and crevice occlusion", Range(0,1)) = 0.25
        [Enum(Organic,0,RunningBondPaving,1)] _Structure("Surface structure", Float) = 0
        _TileSize("Brick pitch X / Z (metres)", Vector) = (0.59,0.39,0,0)
        _TileMargins("Left / right / bottom / top gaps", Vector) = (0.012,0.016,0.012,0.016)
        _BevelWidth("Brick edge bevel width (metres)", Float) = 0.022
        _BevelDepth("Brick edge relief (metres)", Float) = 0.007
        _CrackAmount("Fraction of weathered bricks", Range(0,1)) = 0.15
        [HideInInspector] _GroundControl("Control", 2D) = "black" {}
        [HideInInspector] _GroundBounds("Bounds", Vector) = (0,0,200,200)
        [HideInInspector] _GroundBound("Bound", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
        TEXTURE2D(_SoilMap); SAMPLER(sampler_SoilMap);
        TEXTURE2D(_SoilNormal); SAMPLER(sampler_SoilNormal);
        TEXTURE2D(_MacroMap); SAMPLER(sampler_MacroMap);
        TEXTURE2D(_GroundControl); SAMPLER(sampler_GroundControl);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _DryTint, _NormalFade, _GroundBounds;
            float4x4 _GroundObjectToSurface, _GroundSurfaceToObject;
            float _BasePeriod, _DetailPeriod, _MacroPeriod, _BumpScale, _DetailStrength;
            float _Variation, _SoilStrength, _DryStrength, _Smoothness, _SoilSmoothness, _Occlusion, _GroundBound;
            float4 _TileSize, _TileMargins;
            float _Structure, _BevelWidth, _BevelDepth, _CrackAmount;
        CBUFFER_END
        float3 _LightDirection, _LightPosition;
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
            float2 metres : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half4 tangentWS : TEXCOORD3;
            half fog : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float2 Frequency(float period)
        {
            float2 size = max(_GroundBounds.zw, .01);
            return lerp(1 / max(period, .01), max(1, round(size / max(period, .01))) / size, _GroundBound);
        }
        Varyings GroundVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.metres = lerp(input.uv, mul(_GroundObjectToSurface, input.positionOS).xz - _GroundBounds.xy, _GroundBound);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            float3 tangent = TransformObjectToWorldDir(input.tangentOS.xyz);
            float sign = input.tangentOS.w * GetOddNegativeScale();
            if (_GroundBound > .5)
            {
                tangent = TransformObjectToWorldDir(mul((float3x3)_GroundSurfaceToObject, float3(1,0,0)));
                float3 z = TransformObjectToWorldDir(mul((float3x3)_GroundSurfaceToObject, float3(0,0,1)));
                sign = dot(cross(output.normalWS, tangent), z) < 0 ? -1 : 1;
            }
            output.tangentWS = half4(tangent, sign);
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        half3 Control(Varyings input)
        {
            return SAMPLE_TEXTURE2D(_GroundControl, sampler_GroundControl, input.metres / max(_GroundBounds.zw, .01)).rgb * _GroundBound;
        }
        // The park already has individual brick tops. Match their authored running bond
        // exactly instead of drawing a second, unrelated grid over the geometry.
        void Structure(Varyings input, out half3 normal, out half crevice, out half variation)
        {
            normal = half3(0,0,1); crevice = 0; variation = 1;
            if (_Structure < .5) return;
            float2 pitch = max(_TileSize.xy, .02);
            float2 p = input.metres + _GroundBounds.xy * _GroundBound;
            float row = floor(p.y / pitch.y);
            p.x -= frac(row * .5) * pitch.x;
            float2 cell = floor(p / pitch), local = p - cell * pitch;
            float4 distance = float4(local.x - _TileMargins.x, pitch.x - _TileMargins.y - local.x,
                local.y - _TileMargins.z, pitch.y - _TileMargins.w - local.y);
            float nearest = min(min(distance.x,distance.y),min(distance.z,distance.w));
            float2 direction = distance.x == nearest ? float2(1,0) : distance.y == nearest ? float2(-1,0) :
                distance.z == nearest ? float2(0,1) : float2(0,-1);
            float seed = frac(sin(dot(cell,float2(127.1,311.7))) * 43758.5453);
            float width = max(.001,_BevelWidth * lerp(.75,1.25,seed));
            float t = saturate(nearest / width);
            float2 gradient = direction * (_BevelDepth * 6 * t * (1-t) / width);
            crevice = (1 - smoothstep(0,width,nearest)) * .42;
            if (seed > 1 - _CrackAmount)
            {
                float2 crackDirection = normalize(float2(1,lerp(-1.6,1.6,frac(seed*19))));
                float crackDistance = dot(local-pitch*.5,crackDirection) + (frac(seed*43)-.5)*pitch.x*.5;
                float2 along = float2(-crackDirection.y,crackDirection.x);
                float s = dot(local,along), phase = seed * 57;
                crackDistance += sin(s*28+phase)*.012 + sin(s*73+phase)*.004;
                float2 crackGradient = crackDirection + along*(cos(s*28+phase)*.336 + cos(s*73+phase)*.292);
                float crackWidth = max(.004, fwidth(crackDistance));
                float c = saturate(abs(crackDistance)/crackWidth);
                float inside = smoothstep(.012,.035,nearest);
                gradient += crackGradient * sign(crackDistance) * (.0025 * 6*c*(1-c)/crackWidth) * inside;
                crevice += (1-smoothstep(0,crackWidth,abs(crackDistance))) * .38 * inside;
            }
            normal = normalize(half3(-gradient,1));
            variation = lerp(.91,1.07,seed);
        }
        half3 GroundNormal(Varyings input, half soil, half3 structure)
        {
            float2 uv = input.metres * Frequency(_BasePeriod);
            half3 baseN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
            half3 soilN = UnpackNormalScale(SAMPLE_TEXTURE2D(_SoilNormal, sampler_SoilNormal, uv), _BumpScale);
            baseN = normalize(lerp(baseN, soilN, soil));
            // RNM preserves the base slope. Gradients stay unwrapped for mip/anisotropic filtering at seams.
            float fade = 1 - smoothstep(_NormalFade.x, max(_NormalFade.x + .01, _NormalFade.y), distance(_WorldSpaceCameraPos, input.positionWS));
            half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal,
                input.metres * Frequency(_DetailPeriod)), _DetailStrength * fade);
            half3 t = baseN + half3(0,0,1), u = detail * half3(-1,-1,1);
            half3 mapped = normalize(t * dot(t,u) / max(t.z, .001) - u);
            t = structure + half3(0,0,1); u = mapped * half3(-1,-1,1);
            mapped = normalize(t * dot(t,u) / max(t.z,.001) - u);
            half3 n = normalize(input.normalWS);
            half3 tangent = normalize(input.tangentWS.xyz - n * dot(input.tangentWS.xyz,n));
            half3 bitangent = cross(n, tangent) * input.tangentWS.w;
            return normalize(mapped.x * tangent + mapped.y * bitangent + mapped.z * n);
        }
        half4 GroundFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half3 control = Control(input);
            float2 uv = input.metres * Frequency(_BasePeriod);
            half macro = SAMPLE_TEXTURE2D(_MacroMap, sampler_MacroMap, input.metres * Frequency(_MacroPeriod)).r;
            half soil = saturate(control.r * _SoilStrength);
            half3 structure; half crevice, brickVariation;
            Structure(input, structure, crevice, brickVariation);
            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
            albedo *= lerp(half3(1,1,1), _DryTint.rgb, saturate(control.g * _DryStrength));
            albedo = lerp(albedo, SAMPLE_TEXTURE2D(_SoilMap, sampler_SoilMap, uv).rgb, soil);
            albedo *= 1 + (macro * 2 - 1) * _Variation;
            albedo *= brickVariation * (1 - crevice);
            SurfaceData surface = (SurfaceData)0;
            surface.albedo = albedo;
            surface.alpha = 1;
            surface.smoothness = lerp(_Smoothness, _SoilSmoothness, soil);
            surface.occlusion = (1 - control.b * _Occlusion) * (1 - crevice * .45);
            surface.normalTS = half3(0,0,1);
            InputData data = (InputData)0;
            data.positionWS = input.positionWS;
            data.positionCS = input.positionCS;
            data.normalWS = GroundNormal(input, soil, structure);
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
        Varyings GroundShadowVertex(Attributes input)
        {
            Varyings output = GroundVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - output.positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
            output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, direction)));
            return output;
        }
        half4 GroundDepthFragment(Varyings input) : SV_Target { return 0; }
        half4 GroundNormalsFragment(Varyings input) : SV_Target
        {
            half3 structure; half crevice, variation;
            Structure(input, structure, crevice, variation);
            half3 n = GroundNormal(input, saturate(Control(input).r * _SoilStrength), structure);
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
            #pragma vertex GroundVertex
            #pragma fragment GroundFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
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
            #pragma vertex GroundShadowVertex
            #pragma fragment GroundDepthFragment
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
            #pragma vertex GroundVertex
            #pragma fragment GroundDepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroundVertex
            #pragma fragment GroundNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}

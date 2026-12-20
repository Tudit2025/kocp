Shader "KOCP/Character Pixel Surface"
{
    Properties
    {
        [MainColor] _BaseColor("Diffuse Tint", Color) = (1,1,1,1)
        _PatternAtlas("Neutral Surface Patterns", 2D) = "gray" {}
        _NormalAtlas("Independent Surface Normals", 2D) = "bump" {}
        _ResponseAtlas("Roughness / Metal / Specular Masks", 2D) = "white" {}
        _ProfileData("Surface Parameters", 2D) = "white" {}
        _Palette("Diffuse Color Palette", 2D) = "white" {}
        _AnatomyMap("Body05 Neutral Pixel Anatomy", 2D) = "white" {}
        _SurfaceIndex("Surface Profile", Float) = 0
        _ColorIndex("Palette Entry", Float) = 0
        [Toggle] _UseVertexSurface("Batched Surface IDs", Float) = 0
        _ShadowTint("Shadow Hue", Color) = (.48,.52,.62,1)
        _LightSteps("Light Bands", Float) = 6
        _ColorSteps("Color Bands", Float) = 32
        _Dither("Pixel Dither", Range(0,1)) = .16
        [HideInInspector] _BaseMap("Profile Pattern Reference", 2D) = "gray" {}
        [HideInInspector] _BumpMap("Profile Normal Reference", 2D) = "bump" {}
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Cutoff("Cutoff", Float) = 0
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "PixelSurface"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_PatternAtlas); SAMPLER(sampler_PatternAtlas);
            TEXTURE2D(_NormalAtlas); SAMPLER(sampler_NormalAtlas);
            TEXTURE2D(_ResponseAtlas); SAMPLER(sampler_ResponseAtlas);
            TEXTURE2D(_ProfileData); SAMPLER(sampler_ProfileData);
            TEXTURE2D(_Palette); SAMPLER(sampler_Palette);
            TEXTURE2D(_AnatomyMap); SAMPLER(sampler_AnatomyMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _ShadowTint;
                float4 _BaseMap_ST;
                float _SurfaceIndex, _ColorIndex, _UseVertexSurface, _LightSteps, _ColorSteps, _Dither;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS:POSITION; float3 normalOS:NORMAL;
                float3 restPosition:TEXCOORD1; float3 restNormal:TEXCOORD2; float2 surface:TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1;
                float3 restPosition:TEXCOORD2; half3 restNormal:TEXCOORD3; float2 surface:TEXCOORD4; half fog:TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output; UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions=GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS=positions.positionCS; output.positionWS=positions.positionWS;
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                bool authored=dot(input.restNormal,input.restNormal)>.1;
                output.restPosition=authored?input.restPosition:input.positionOS.xyz;
                output.restNormal=authored?input.restNormal:input.normalOS;
                output.surface=lerp(float2(_SurfaceIndex,_ColorIndex),input.surface,_UseVertexSurface);
                output.fog=ComputeFogFactor(output.positionCS.z); return output;
            }
            float2 Tile(float2 uv,float layer)
            {
                float2 pixel=floor(frac(uv)*32)+.5;
                return float2(pixel.x/32,(pixel.y+layer*32)/512);
            }
            half3 Perturb(half3 n,float3 p,float2 uv,half3 normalTS)
            {
                float3 a=cross(ddy(p),n),b=cross(n,ddx(p));
                float2 dx=ddx(uv),dy=ddy(uv);
                float3 t=a*dx.x+b*dy.x,bt=a*dx.y+b*dy.y;
                float inverse=rsqrt(max(max(dot(t,t),dot(bt,bt)),1e-12));
                return normalize(n*normalTS.z+(t*normalTS.x+bt*normalTS.y)*inverse);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float layer=floor(input.surface.x+.5),color=floor(input.surface.y+.5);
                float4 a=SAMPLE_TEXTURE2D_LOD(_ProfileData,sampler_ProfileData,float2(.125,(layer+.5)/16),0);
                float4 b=SAMPLE_TEXTURE2D_LOD(_ProfileData,sampler_ProfileData,float2(.375,(layer+.5)/16),0);
                float3 p=input.restPosition/a.x;
                half3 blend=pow(abs(normalize(input.restNormal)),4); blend/=max(dot(blend,1),.0001);
                float2 tx=Tile(p.zy,layer),ty=Tile(p.xz,layer),tz=Tile(p.xy,layer);
                half pattern=SAMPLE_TEXTURE2D(_PatternAtlas,sampler_PatternAtlas,tx).r*blend.x+
                    SAMPLE_TEXTURE2D(_PatternAtlas,sampler_PatternAtlas,ty).r*blend.y+SAMPLE_TEXTURE2D(_PatternAtlas,sampler_PatternAtlas,tz).r*blend.z;
                half3 response=SAMPLE_TEXTURE2D(_ResponseAtlas,sampler_ResponseAtlas,tx).rgb*blend.x+
                    SAMPLE_TEXTURE2D(_ResponseAtlas,sampler_ResponseAtlas,ty).rgb*blend.y+SAMPLE_TEXTURE2D(_ResponseAtlas,sampler_ResponseAtlas,tz).rgb*blend.z;
                half3 nx=SAMPLE_TEXTURE2D(_NormalAtlas,sampler_NormalAtlas,tx).xyz*2-1;
                half3 ny=SAMPLE_TEXTURE2D(_NormalAtlas,sampler_NormalAtlas,ty).xyz*2-1;
                half3 nz=SAMPLE_TEXTURE2D(_NormalAtlas,sampler_NormalAtlas,tz).xyz*2-1;
                nx.xy*=a.y; ny.xy*=a.y; nz.xy*=a.y;
                half3 n=normalize(input.normalWS);
                n=normalize(Perturb(n,input.positionWS,p.zy,nx)*blend.x+Perturb(n,input.positionWS,p.xz,ny)*blend.y+Perturb(n,input.positionWS,p.xy,nz)*blend.z);
                half3 tint=_UseVertexSurface>.5?SAMPLE_TEXTURE2D_LOD(_Palette,sampler_Palette,float2((color+.5)/32,.5),0).rgb:_BaseColor.rgb;
                half anatomy=1;
                if(b.w>.5)
                {
                    float2 uv=float2((input.restPosition.x+1)/2,input.restPosition.y/4+(input.restNormal.z<0?.5:0));
                    half painted=SAMPLE_TEXTURE2D_LOD(_AnatomyMap,sampler_AnatomyMap,uv,0).r;
                    anatomy=lerp(1,painted*1.16,saturate(abs(input.restNormal.z)*2));
                }
                half3 albedo=tint*lerp(1,pattern*2,a.z)*anatomy;
                Light light=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse=saturate(dot(n,light.direction));
                float2 cell=floor(input.restPosition.xy*128);
                float dither=frac(dot(fmod(cell,4),float2(.25,.6875)))-.5;
                diffuse=floor(saturate(diffuse+dither*_Dither/_LightSteps)*_LightSteps)/_LightSteps;
                half visibility=lerp(.48,1,light.shadowAttenuation);
                half3 ambient=max(SampleSH(n),half3(.16,.17,.20));
                half3 illumination=ambient*.7+light.color*(.18+diffuse*.82)*visibility;
                half3 shade=lerp(_ShadowTint.rgb,half3(1,1,1),diffuse);
                half roughness=clamp(a.w+(response.r-.5)*b.z,.12,1),metal=saturate(b.x*response.g);
                half3 view=GetWorldSpaceNormalizeViewDir(input.positionWS),h=normalize(view+light.direction);
                half spec=pow(saturate(dot(n,h)),lerp(96,7,roughness))*b.y*response.b*light.shadowAttenuation;
                spec=floor(spec*8+dither*.25)/8; spec=max(spec,0);
                half3 result=albedo*illumination*shade*(1-metal*.55)+spec*lerp(half3(.65,.67,.7),albedo,metal)*light.color;
                result=MixFog(result,InitializeInputDataFog(float4(input.positionWS,1),input.fog));
                half3 gamma=LinearToSRGB(max(result,0)); gamma=floor(gamma*_ColorSteps+dither*_Dither+.5)/_ColorSteps;
                return half4(SRGBToLinear(max(gamma,0)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}

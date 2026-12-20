Shader "KOCP/UI/Player Vision Hatch"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _VisibilityTex ("Vision distances", 2D) = "white" {}
        _HatchColor ("Hatch", Color) = (.8, .8, .8, .16)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            sampler2D _VisibilityTex;
            float4 _Vision, _Player, _Hatch, _HatchColor, _ViewportPixels;
            float3 _Origin00, _Origin10, _Origin01, _Origin11;
            float3 _Direction00, _Direction10, _Direction01, _Direction11;
            v2f vert(appdata v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o;
            }
            float Visible(float2 uv)
            {
                float3 origin = lerp(lerp(_Origin00, _Origin10, uv.x), lerp(_Origin01, _Origin11, uv.x), uv.y);
                float3 direction = lerp(lerp(_Direction00, _Direction10, uv.x), lerp(_Direction01, _Direction11, uv.x), uv.y);
                if (abs(direction.y) < .00001) return 0;
                float t = (_Vision.w - origin.y) / direction.y;
                if (t < 0) return 0;
                float2 delta = (origin + direction * t).xz - _Player.xy;
                float angle = atan2(dot(delta, float2(_Player.w, -_Player.z)), dot(delta, _Player.zw));
                // The full-circle texture already contains the rounded front/side/rear shape and wall limits.
                float sampleIndex = saturate(angle / _Vision.x + .5) * (_Vision.z - 1);
                float lower = floor(sampleIndex), upper = min(lower + 1, _Vision.z - 1);
                float near0 = tex2D(_VisibilityTex, float2((lower + .5) / _Vision.z, .5)).r;
                float near1 = tex2D(_VisibilityTex, float2((upper + .5) / _Vision.z, .5)).r;
                float reach = min(near0, near1) * _Vision.y;
                return reach > 0 && length(delta) <= reach;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // Explicit bottom-left screen pixels also handle split viewports and graphics API Y conventions.
                float2 pixel = _ViewportPixels.xy + i.uv * _ViewportPixels.zw;
                float phase = frac((pixel.x - pixel.y) * .70710678 / _Hatch.x) * _Hatch.x;
                float edge = min(phase, _Hatch.x - phase);
                float stripe = 1 - smoothstep(_Hatch.y * .5 - .6, _Hatch.y * .5 + .6, edge);
                // Only the stripes tint the scene; the gaps are fully transparent.
                float alpha = _HatchColor.a * stripe * (1 - Visible(i.uv));
                return fixed4(_HatchColor.rgb, alpha);
            }
            ENDCG
        }
    }
}

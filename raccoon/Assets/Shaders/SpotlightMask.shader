Shader "Raccoon/SpotlightMask"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _DarkColor ("Dark Color", Color) = (0, 0, 0, 1)
        _RingColor ("Ring Color", Color) = (1, 1, 1, 1)
        _Center ("Light Center (UV)", Vector) = (0.5, 0.5, 0, 0)
        _Resolution ("Canvas Size (px)", Vector) = (960, 540, 0, 0)
        _Radius ("Light Radius (px)", Float) = 100
        _Softness ("Edge Softness (px)", Float) = 6
        _RingWidth ("Ring Width (px)", Float) = 3
        _GlowWidth ("Glow Width (px)", Float) = 24
        _GlowStrength ("Glow Strength", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _DarkColor;
            fixed4 _RingColor;
            float4 _Center;
            float4 _Resolution;
            float _Radius;
            float _Softness;
            float _RingWidth;
            float _GlowWidth;
            float _GlowStrength;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Work in pixel units so the hole stays circular on a 16:9 canvas.
                float2 px = (i.uv - _Center.xy) * _Resolution.xy;
                float dist = length(px);

                // 0 inside the hole (transparent), 1 outside (fully dark).
                float soft = max(0.001, _Softness);
                float hole = smoothstep(_Radius - soft, _Radius + soft, dist);

                // Bright thin core right at the hole edge.
                float ring = 1.0 - smoothstep(0.0, max(0.001, _RingWidth), abs(dist - _Radius));

                // Soft halo spreading outward from the edge, squared for a gentle falloff.
                float glow = 0.0;
                if (_GlowWidth > 0.0)
                {
                    float g = 1.0 - smoothstep(0.0, _GlowWidth, abs(dist - _Radius));
                    glow = g * g * _GlowStrength;
                }

                fixed4 tex = tex2D(_MainTex, i.uv);
                // The halo is visible over both the dark area and the clear hole.
                float alpha = max(hole, glow) * _DarkColor.a * tex.a * i.color.a;
                float bright = saturate(ring + glow * 0.85);
                fixed3 rgb = lerp(_DarkColor.rgb, _RingColor.rgb, bright);
                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}

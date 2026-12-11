// Kaiju Ekibi — PSX / Lethal Company havası: düşük çözünürlüklü kamera görüntüsünü
// renk seviyesi kısma (posterize) + 4x4 Bayer dither ile ekrana basar. RawImage üstünde kullanılır.
Shader "KaijuEkip/PSXScreen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Levels ("Renk Seviyesi", Float) = 20
        _Dither ("Dither", Float) = 1
        _Contrast ("Kontrast", Float) = 1.08
        _Saturation ("Doygunluk", Float) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Levels, _Dither, _Contrast, _Saturation;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }

            static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            fixed4 frag (v2f i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
            #endif
                float l = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(float3(l, l, l), c, _Saturation);
                c = (c - 0.5) * _Contrast + 0.5;
                float2 px = floor(i.uv * _MainTex_TexelSize.zw);
                int idx = (int)(fmod(px.y, 4.0) * 4.0 + fmod(px.x, 4.0));
                float d = (bayer[idx] / 16.0 - 0.5) * _Dither / max(1.0, _Levels);
                c = floor(saturate(c + d) * _Levels + 0.5) / _Levels;
            #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
            #endif
                return fixed4(c, 1) * fixed4(1, 1, 1, i.color.a);
            }
            ENDCG
        }
    }
}

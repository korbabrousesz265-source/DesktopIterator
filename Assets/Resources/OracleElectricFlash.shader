Shader "DesktopIterator/OracleElectricFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0,1,0,1)
        _FlashType ("Flash layer", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _FlashType;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = input.color * _Color;
                output.uv = input.uv;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 p = (input.uv - 0.5) * 2.0;
                float radius = length(p);
                float textureAlpha = tex2D(_MainTex, input.uv).a;
                float shape = textureAlpha;
                if (_FlashType < 0.5)
                {
                    shape = pow(saturate(textureAlpha), 0.55);
                }
                else if (_FlashType < 1.5)
                {
                    // Futile/FlatLight uses (1 - radius^2)^3.5; LightSpot stores that profile.
                    shape = textureAlpha;
                }
                else
                {
                    float taperX = 1.0 - smoothstep(0.12, 1.0, abs(p.x));
                    float taperY = 1.0 - smoothstep(0.12, 1.0, abs(p.y));
                    float horizontal = exp(-abs(p.y) * 30.0) * taperX * 0.3;
                    float vertical = exp(-abs(p.x) * 30.0) * taperY * 0.3;
                    shape = max(textureAlpha, max(horizontal, vertical));
                    shape *= 1.0 - smoothstep(1.0, 1.45, radius);
                }
                fixed4 color = input.color;
                color.a *= shape;
                return color;
            }
            ENDCG
        }
    }
}

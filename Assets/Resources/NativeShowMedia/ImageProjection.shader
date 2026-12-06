Shader "DesktopIterator/NativeImageProjection"
{
    Properties
    {
        _MainTex ("Illustration", 2D) = "white" {}
        _LevelTex ("Room depth", 2D) = "white" {}
        _RoomSize ("Room size in pixels", Vector) = (960, 720, 0, 0)
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Premultiplied ("Premultiplied source", Float) = 0
        [HideInInspector] _ShowMediaScene ("Foreground input", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        CGINCLUDE
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _LevelTex;
            sampler2D _ShowMediaScene;
            float4 _MainTex_TexelSize;
            float4 _LevelTex_TexelSize;
            float4 _RoomSize;
            float _Opacity;
            float _Premultiplied;
            float4 _PointerViewport;

            // SS_AI light direction in sprite and room texture coordinates.
            static const float2 LightOffset = float2(-0.4540, 0.8910);
            static const float2 LevelOrigin = float2(-209.5, -30.5);

            struct Fragment
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };

            Fragment vert(appdata_base input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                output.screen = ComputeScreenPos(output.position);
                return output;
            }

            float DecodeDepth(float red)
            {
                return fmod(round(red * 255.0) - 1.0, 30.0);
            }

            float SceneCoverage(float2 viewport)
            {
                return tex2D(_ShowMediaScene, viewport).a;
            }

            bool Project(float2 viewport, out float2 offset)
            {
                offset = 0.0;
                float2 levelUV = (floor(viewport * _RoomSize.xy) - LevelOrigin) * _LevelTex_TexelSize.xy;
                float3 level = tex2D(_LevelTex, levelUV).rgb;
                float depth = DecodeDepth(level.r);
                if (depth < 1.0)
                    return false;

                offset = LightOffset * (depth - 5.0);
                // The desktop camera contains composited sprites. Its alpha separates
                // solid silhouettes from the transparent room and faint Halo pass.
                if (SceneCoverage(viewport) < 0.5 || depth < 5.0)
                {
                    if (all(level == 1.0) || level.r * 255.0 <= 90.0)
                        return false;

                    float2 shifted = viewport + offset / _RoomSize.xy;
                    shifted = (shifted - float2(0.5, 0.3)) * (1.0 + (depth - 5.0) / 460.0) +
                        float2(0.5, 0.3);
                    if (depth > 5.0 && all(shifted >= 0.0) && all(shifted <= 1.0) && SceneCoverage(shifted) >= 0.5)
                        return false;
                }
                else
                {
                    level = tex2D(_LevelTex, levelUV + offset * _LevelTex_TexelSize.xy).rgb;
                    if (!all(level == 1.0))
                    {
                        if (DecodeDepth(level.r) < 6.0)
                            return false;
                        offset = 0.0;
                    }
                }

                return true;
            }
        ENDCG

        Pass
        {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(Fragment input) : SV_Target
            {
                float2 offset;
                if (!Project(input.screen.xy / input.screen.w, offset))
                    return 0.0;
                float4 image = tex2D(_MainTex, input.uv + offset * _MainTex_TexelSize.xy);
                image.rgb *= lerp(image.a, 1.0, _Premultiplied);
                return image * _Opacity;
            }
            ENDCG
        }

        Pass
        {
            ZTest Always
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment pointer
            float4 pointer(v2f_img input) : SV_Target
            {
                float2 offset;
                bool visible = Project(_PointerViewport.xy, offset);
                return float4(offset, visible ? 1.0 : 0.0, 1.0);
            }
            ENDCG
        }
    }
}

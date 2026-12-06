Shader "DesktopIterator/HaloProjection"
{
    Properties
    {
        _MainTex ("Coverage", 2D) = "black" {}
        _WallLight ("Wall in light (sRGB)", Vector) = (1, 1, 1, 1)
        _WallShade ("Wall in shade (sRGB)", Vector) = (0, 0, 0, 1)
    }
    SubShader
    {
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Coverage"
            // A pixel is covered by its strongest mark. Intersections cannot
            // make a pulse or a ring shine brighter than that mark by itself.
            Blend One One
            BlendOp Max
            ColorMask R

            CGPROGRAM
            #pragma vertex vertCoverage
            #pragma fragment fragCoverage
            #include "UnityCG.cginc"

            float4x4 _CoverageWorldToClip;

            struct CoverageVertex
            {
                float4 world : POSITION;
                fixed4 color : COLOR;
            };

            struct CoverageFragment
            {
                float4 clip : SV_POSITION;
                half coverage : TEXCOORD0;
            };

            CoverageFragment vertCoverage(CoverageVertex input)
            {
                CoverageFragment output;
                output.clip = mul(_CoverageWorldToClip, input.world);
                output.coverage = input.color.a;
                return output;
            }

            half4 fragCoverage(CoverageFragment input) : SV_Target
            {
                return half4(input.coverage, 0, 0, 0);
            }
            ENDCG
        }

        Pass
        {
            Name "Receiver"
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragReceiver
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _WallLight;
            half4 _WallShade;

            half4 fragReceiver(v2f_img input) : SV_Target
            {
                half coverage = tex2D(_MainTex, input.uv).r;

                // The surface is fixed in viewport space. Its shallow seams
                // affect lit marks only, leaving the desktop clear elsewhere.
                float2 cell = frac(input.uv * float2(28, 16));
                float2 edge = min(cell, 1 - cell);
                half panel = smoothstep(0.0, 0.045, min(edge.x, edge.y));
                half wallLighting = lerp(0.82, 1.0, panel);
                half3 wallColor = lerp(_WallShade.rgb, _WallLight.rgb, wallLighting);
                half alpha = coverage * 0.74;

                // The transparent Windows surface consumes premultiplied
                // channels in display space. Encode the tint accordingly.
                half3 premultiplied = wallColor * alpha;
                #ifndef UNITY_COLORSPACE_GAMMA
                    premultiplied = GammaToLinearSpace(premultiplied);
                #endif
                return half4(premultiplied, alpha);
            }
            ENDCG
        }
    }
}

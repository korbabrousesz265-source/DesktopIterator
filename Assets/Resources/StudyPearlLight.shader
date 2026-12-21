Shader "DesktopIterator/StudyPearlLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Inscription", 2D) = "black" {}
        _Geometry ("Width, height, inscription y, radius", Vector) = (650,650,66,118)
        _Phase ("Intensity, calibration, settled", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Geometry;
            float4 _Phase;

            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Vertex vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float hash(float2 p)
            {
                float3 a = frac(p.xyx * float3(.1011, .1137, .0991));
                a += dot(a, a.yzx + 19.19);
                return frac((a.x + a.y) * a.z);
            }

            float wave(float r, float t)
            {
                float x = saturate(t);
                float d = abs(r - (.04 + .81 * x * (2.0 - x)));
                return (1.0 - smoothstep(.001, .011, d)) * (1.0 - x) * smoothstep(0, .08, x);
            }

            half4 frag(Vertex v) : SV_Target
            {
                float2 xy = v.uv - .5;
                float r = length(xy) * 2.0;
                clip(1.0 - r);
                float2 p = xy * _Geometry.xy;
                float t = _Time.y;
                float row = floor(p.y * .72);
                float grain = hash(float2(floor(p.x * .36), row));
                float2 cell = float2(floor(p.x * .087 + row * .31), row + floor(t * 4.0));
                float band = lerp(hash(cell), hash(cell + float2(0, 1)), smoothstep(.1, .9, frac(t * 4.0)));
                float scan = .5 + .5 * sin(p.y * 2.15 - t * 5.0);
                float edge = smoothstep(.38, .93, r);
                float tear = (hash(float2(row, floor(t * 9.0))) - .5) * (1.1 + 5.0 * edge);
                float2 q = p + float2(tear, 0) + xy * edge * (2.0 + 9.0 * (1.0 - _Phase.z));
                q.y -= _Geometry.z * _Phase.z;
                float2 uv = .5 + q / (2.0 * _Geometry.w);
                half4 ink = tex2D(_MainTex, uv);
                // Keep opaque edge texels from stretching across the halo.
                ink.a *= 1.0 - smoothstep(.495, .5, max(abs(uv.x - .5), abs(uv.y - .5)));
                half3 halo = tex2Dlod(_MainTex, float4(uv, 0, 3)).rgb * .38
                           + tex2Dlod(_MainTex, float4(uv, 0, 5)).rgb * .24;
                float visibility = 1.0 - smoothstep(.48, .98, r);
                float corona = exp(-5.0 * dot(q, q) / (_Geometry.w * _Geometry.w));
                float quiet = smoothstep(.24, .72, r);
                float flecks = smoothstep(.73, .93, .49 * grain + .51 * band + .06 * scan);
                float shine = flecks * (.042 + .23 * quiet + .16 * corona) * visibility;
                // The wide pages and the review viewport need a quieter centre than the count dial.
                float reading = _Phase.w * (1.0 - smoothstep(.60, .82, r));
                shine *= 1.0 - .87 * reading;
                float phase = _Phase.y * 1.55;
                float rings = wave(r, phase) + wave(r, phase - .22) + wave(r, phase - .44);
                float stroke = ink.a * smoothstep(.035, .14, .65 * grain + .35 * band)
                             * (.88 + .12 * scan) * smoothstep(0, .35, _Phase.y);
                // Soft darkening gives the foreground ink contrast on light desktops.
                float shade = (1.0 - smoothstep(.48, .98, r)) * .71;
                float mist = (.013 + .055 * corona) * visibility * visibility;
                half3 gold = half3(1.0, .62, .24);
                half3 rgb = half3(.009, .006, .006) * shade * shade + gold * (shine + mist + rings * .7);
                // The coarsest mip includes lit texels near the border, even with clamp sampling.
                float inkMask = 1.0 - smoothstep(.45, .60, max(abs(uv.x - .5), abs(uv.y - .5)));
                rgb += halo * _Phase.z * inkMask;
                rgb = lerp(rgb, ink.rgb, stroke);
                half alpha = saturate(shade + sqrt(shine + mist) * .68 + stroke + rings);
                return half4(rgb, alpha) * _Phase.x;
            }
            ENDCG
        }
    }
}

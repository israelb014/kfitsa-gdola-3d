// Bright toon skybox: three-colour gradient, soft sun with halo, drifting stylised clouds.
Shader "Kfitsa3D/ToonSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.26,0.58,0.98,1)
        _Horizon ("Horizon", Color) = (0.72,0.9,1,1)
        _Bottom ("Bottom", Color) = (0.55,0.75,0.95,1)
        _SunColor ("Sun", Color) = (1,0.96,0.82,1)
        _SunSize ("Sun Size", Range(0.001,0.2)) = 0.04
        _CloudColor ("Cloud", Color) = (1,1,1,1)
        _CloudShade ("Cloud Shade", Color) = (0.78,0.86,0.98,1)
        _CloudCover ("Cloud Cover", Range(0,1)) = 0.48
        _CloudSpeed ("Cloud Speed", Float) = 0.006
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Horizon, _Bottom, _SunColor, _CloudColor, _CloudShade; float _SunSize, _CloudCover, _CloudSpeed;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.dir = i.positionOS.xyz; return o; }

            float hash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 15731.743); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += noise(p) * a; p *= 2.03; a *= 0.5; } return s; }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 col = y > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(y), 0.55)) : lerp(_Horizon.rgb, _Bottom.rgb, saturate(-y * 3));
                Light main = GetMainLight();
                float sd = dot(d, main.direction);
                col += _SunColor.rgb * (smoothstep(1 - _SunSize, 1 - _SunSize * 0.8, sd) * 1.5 + pow(saturate(sd), 64) * 0.35 + pow(saturate(sd), 6) * 0.12);
                if (y > 0.0)
                {
                    float2 uv = d.xz / (y + 0.18) * 1.2 + _Time.y * _CloudSpeed * float2(1, 0.3);
                    float c = fbm(uv * 1.3);
                    float cl = smoothstep(1 - _CloudCover, 1 - _CloudCover + 0.08, c);
                    float shade = smoothstep(1 - _CloudCover + 0.05, 1 - _CloudCover + 0.25, fbm(uv * 1.3 + 0.08));
                    half3 cc = lerp(_CloudShade.rgb, _CloudColor.rgb, shade);
                    col = lerp(col, cc, cl * smoothstep(0.0, 0.18, y));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}

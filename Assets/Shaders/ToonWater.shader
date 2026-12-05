// Stylised animated water for URP: vertex waves, depth tint, shoreline foam, toon sparkles, fresnel sky tint.
Shader "Kfitsa3D/ToonWater"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.35,0.9,0.95,0.75)
        _Deep ("Deep", Color) = (0.1,0.45,0.85,0.92)
        _Foam ("Foam", Color) = (1,1,1,1)
        _DepthRange ("Depth Range", Float) = 3
        _FoamWidth ("Foam Width", Float) = 0.6
        _WaveHeight ("Wave Height", Float) = 0.12
        _WaveScale ("Wave Scale", Float) = 0.35
        _Speed ("Speed", Float) = 0.8
        _SparkleScale ("Sparkle Scale", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Foam; float _DepthRange, _FoamWidth, _WaveHeight, _WaveScale, _Speed, _SparkleScale;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; half fog : TEXCOORD2; float3 normalWS : TEXCOORD3; };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float wave(float2 p, float t) { return sin(p.x * _WaveScale + t) * 0.5 + sin(p.y * _WaveScale * 1.3 + t * 1.27) * 0.35 + sin((p.x + p.y) * _WaveScale * 0.7 + t * 0.8) * 0.3; }

            V vert(A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float t = _Time.y * _Speed;
                float h = wave(ws.xz, t);
                ws.y += h * _WaveHeight;
                float e = 0.5;
                float hx = wave(ws.xz + float2(e, 0), t), hz = wave(ws.xz + float2(0, e), t);
                o.normalWS = normalize(float3(-(hx - h) * _WaveHeight / e, 1, -(hz - h) * _WaveHeight / e));
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 suv = i.screen.xy / i.screen.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float surfDepth = i.screen.w;
                float depth = max(0, sceneDepth - surfDepth);
                float d = saturate(depth / _DepthRange);
                half4 col = lerp(_Shallow, _Deep, d);
                float t = _Time.y * _Speed;
                // shoreline foam with a moving broken edge
                float n = noise(i.positionWS.xz * 1.6 + float2(t * 0.6, t * 0.4));
                float foamLine = step(depth, _FoamWidth * (0.55 + n * 0.7));
                float foamBand = step(0.82, frac(depth / (_FoamWidth * 2.2) - t * 0.25 + n * 0.3)) * step(depth, _FoamWidth * 2.5) * 0.6;
                // sparkles where the sun reflects
                Light main = GetMainLight();
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 n2 = normalize(i.normalWS + float3(noise(i.positionWS.xz * _SparkleScale + t) - 0.5, 0, noise(i.positionWS.zx * _SparkleScale - t) - 0.5) * 0.6);
                float spec = step(0.985, dot(reflect(-main.direction, n2), v));
                float fres = pow(1 - saturate(dot(i.normalWS, v)), 4);
                col.rgb = lerp(col.rgb, half3(0.8, 0.93, 1.0), fres * 0.45);
                col.rgb *= lerp(0.75, 1.05, saturate(dot(i.normalWS, main.direction)));
                col.rgb = lerp(col.rgb, _Foam.rgb, saturate(foamLine + foamBand));
                col.a = saturate(col.a + foamLine + foamBand * 0.5 + fres * 0.2);
                col.rgb += spec * main.color;
                col.rgb = MixFog(col.rgb, i.fog);
                return col;
            }
            ENDHLSL
        }
    }
}

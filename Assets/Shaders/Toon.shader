// Kfitsa3D toon shader for URP: stepped diffuse with soft shadows, tinted shade, rim light, toon specular,
// inverted-hull outline (smoothed normals baked into tangents by the model postprocessor), optional wind and alpha clip.
Shader "Kfitsa3D/Toon"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade Tint", Color) = (0.62,0.66,0.86,1)
        _RampThreshold ("Ramp Threshold", Range(-1,1)) = 0.05
        _RampSmooth ("Ramp Smoothness", Range(0.001,1)) = 0.08
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.85
        _RimColor ("Rim Color", Color) = (1,1,1,1)
        _RimStrength ("Rim Strength", Range(0,2)) = 0.35
        _RimPower ("Rim Power", Range(0.5,8)) = 3.5
        _SpecStrength ("Spec Strength", Range(0,1)) = 0
        _SpecSize ("Spec Size", Range(0,1)) = 0.12
        _Emission ("Emission", Color) = (0,0,0,0)
        _OutlineColor ("Outline Color", Color) = (0.2,0.22,0.3,1)
        _OutlineWidth ("Outline Width", Range(0,0.05)) = 0.006
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        [Toggle(_WIND)] _Wind ("Wind", Float) = 0
        _WindStrength ("Wind Strength", Range(0,1)) = 0.15
        _WindHeight ("Wind Height Scale", Float) = 1
        _WindSpeed ("Wind Speed", Float) = 1.6
        _NearFade ("Near Camera Fade (m)", Float) = 0.9
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadeColor, _RimColor, _Emission, _OutlineColor;
            half _RampThreshold, _RampSmooth, _AmbientStrength, _RimStrength, _RimPower, _SpecStrength, _SpecSize;
            half _OutlineWidth, _Cutoff, _WindStrength, _WindHeight, _WindSpeed, _NearFade;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        float4 _KfWindDir;   // global: xyz direction, w gust multiplier

        // dithered fade of anything very close to the camera (foliage, walls) so the view never gets blocked
        void NearFade(float4 positionCS, float3 positionWS)
        {
            float d = distance(_WorldSpaceCameraPos.xyz, positionWS);
            float f = saturate((d - _NearFade * 0.35) / max(_NearFade * 0.65, 1e-3));
            if (f >= 1) return;
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 px = uint2(positionCS.xy) % 4;
            clip(f - (bayer[px.y * 4 + px.x] + 0.5) / 16.0);
        }

        float3 ApplyWind(float3 positionWS, float3 positionOS)
        {
            #if defined(_WIND)
                float h = saturate(positionOS.y * _WindHeight);
                h *= h;
                float3 dir = _KfWindDir.w > 0 ? normalize(_KfWindDir.xyz) : float3(1, 0, 0.35);
                float gust = _KfWindDir.w > 0 ? _KfWindDir.w : 1;
                float t = _Time.y * _WindSpeed;
                float phase = dot(positionWS.xz, float2(0.35, 0.21));
                float sway = sin(t + phase) * 0.65 + sin(t * 2.3 + phase * 1.7) * 0.25 + sin(t * 5.1 + positionWS.x * 2.0) * 0.1;
                positionWS += dir * (sway * _WindStrength * h * gust);
                positionWS.y -= abs(sway) * _WindStrength * h * 0.15;
            #endif
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _WIND
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2;
                half4 fogAndVertexLight : TEXCOORD3; float4 color : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 ws = ApplyWind(TransformObjectToWorld(i.positionOS.xyz), i.positionOS.xyz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.color = i.color;
                half3 vl = 0;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    vl = VertexLighting(ws, o.normalWS);
                #endif
                o.fogAndVertexLight = half4(ComputeFogFactor(o.positionCS.z), vl);
                return o;
            }

            half Ramp(half x) { return smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, x); }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                NearFade(i.positionCS, i.positionWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 albedo = tex * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(albedo.a - _Cutoff);
                #endif
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light main = GetMainLight(shadowCoord);
                half shadow = main.shadowAttenuation;
                half ndl = dot(n, main.direction);
                half lit = Ramp(ndl) * lerp(1, shadow, 0.92);
                half3 ambient = SampleSH(n) * _AmbientStrength;
                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(suv);
                    ao = aof.indirectAmbientOcclusion;
                    lit *= lerp(1, aof.directAmbientOcclusion, 0.5);
                #endif
                half3 shade = albedo.rgb * _ShadeColor.rgb;
                half3 col = lerp(shade * (ambient * 0.9 + main.color * 0.18), albedo.rgb * (ambient * 0.55 + main.color), lit) * ao;
                // toon specular
                half3 hv = normalize(main.direction + v);
                half spec = smoothstep(1 - _SpecSize - 0.01, 1 - _SpecSize + 0.01, dot(n, hv)) * _SpecStrength * lit;
                col += spec * main.color;
                // rim (stronger on the lit side)
                half rim = pow(saturate(1 - dot(n, v)), _RimPower) * _RimStrength * (0.35 + 0.65 * lit);
                col += rim * _RimColor.rgb * main.color * 0.6;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint li = 0u; li < count; ++li)
                    {
                        Light l = GetAdditionalLight(li, i.positionWS, half4(1,1,1,1));
                        half a = Ramp(dot(n, l.direction)) * l.distanceAttenuation * l.shadowAttenuation;
                        col += albedo.rgb * l.color * a;
                    }
                #endif
                col += albedo.rgb * i.fogAndVertexLight.yzw;
                col += _Emission.rgb;
                col = MixFog(col, i.fogAndVertexLight.x);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _WIND
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; float3 positionWS : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                // smoothed normal from the tangent channel when present (hard-edged models), else the normal
                float3 nOS = dot(i.tangentOS.xyz, i.tangentOS.xyz) > 0.25 ? i.tangentOS.xyz : i.normalOS;
                float3 ws = ApplyWind(TransformObjectToWorld(i.positionOS.xyz), i.positionOS.xyz);
                float4 cs = TransformWorldToHClip(ws);
                float3 nWS = TransformObjectToWorldNormal(nOS);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS);
                float2 off = normalize(nCS.xy + 1e-5);
                float aspect = _ScreenParams.y / _ScreenParams.x;
                off.x *= aspect;
                // roughly constant on screen, thinner far away
                float w = _OutlineWidth * clamp(cs.w, 0.5, 18.0) / max(cs.w, 0.001) * 2.2;
                cs.xy += off * w * cs.w;
                o.positionCS = cs;
                o.positionWS = ws;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                NearFade(i.positionCS, i.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _WIND
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = ApplyWind(TransformObjectToWorld(i.positionOS.xyz), i.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(i.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 ld = normalize(_LightPosition - ws);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs; o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _WIND
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = ApplyWind(TransformObjectToWorld(i.positionOS.xyz), i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                NearFade(i.positionCS, i.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _WIND
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = ApplyWind(TransformObjectToWorld(i.positionOS.xyz), i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                NearFade(i.positionCS, i.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                return half4(n, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

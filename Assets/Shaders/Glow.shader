// Glowing magic surfaces and sparkles: emissive colour with a fresnel edge, additive-ish transparency, pulsing.
Shader "Kfitsa3D/Glow"
{
    Properties
    {
        _Color ("Color", Color) = (0.4,1,1,0.6)
        _EdgeColor ("Edge Color", Color) = (1,0.6,1,1)
        _Intensity ("Intensity", Float) = 2
        _Pulse ("Pulse speed", Float) = 3
        _Alpha ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Back Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color, _EdgeColor; half _Intensity, _Pulse, _Alpha; CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 v = GetWorldSpaceNormalizeViewDir(i.w);
                half f = pow(1 - saturate(dot(normalize(i.n), v)), 2);
                half pulse = 0.8 + 0.2 * sin(_Time.y * _Pulse + i.w.x * 0.7);
                half3 c = lerp(_Color.rgb, _EdgeColor.rgb, f) * _Intensity * pulse;
                return half4(c, saturate(_Color.a + f * 0.6) * _Alpha);
            }
            ENDHLSL
        }
    }
}

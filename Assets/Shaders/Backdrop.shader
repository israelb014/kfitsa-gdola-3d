// Painted parallax layer: unlit texture scrolled horizontally (wrap), optional second texture to cross-fade to
// (the magic sky), tint and alpha. Drawn without depth, in the order of the render queue.
Shader "Kfitsa3D/Backdrop"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _AltTex ("Alt Texture", 2D) = "black" {}
        _Blend ("Alt Blend", Range(0,1)) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Scroll ("Scroll (x,y offset; z,w scale)", Vector) = (0,0,1,1)
        _Fade ("Bottom/top fade", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_AltTex); SAMPLER(sampler_AltTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _AltTex_ST, _Scroll, _Fade; half4 _Tint; half _Blend;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float2 raw : TEXCOORD1; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv * _Scroll.zw + _Scroll.xy; o.raw = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 b = SAMPLE_TEXTURE2D(_AltTex, sampler_AltTex, i.uv);
                half4 c = lerp(a, b, _Blend) * _Tint;
                if (_Fade.x > 0) c.a *= saturate(i.raw.y / _Fade.x);
                if (_Fade.y > 0) c.a *= saturate((1 - i.raw.y) / _Fade.y);
                return c;
            }
            ENDHLSL
        }
    }
}

// 효과용 무광 재질: 정점 색 × 색. 섞는 방식(알파/더하기)과 깊이 검사를 재질마다 바꿀 수 있음.
Shader "Ptc/Fx"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 10
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        _ZWrite ("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Src; float _Dst; float _ZTest; float _ZWrite;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; half4 col : COLOR; };
            V vert (A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.col = i.col; return o; }
            half4 frag (V i) : SV_Target { return i.col * _BaseColor; }
            ENDHLSL
        }
    }
}

// 적 머리 위 체력 막대: 항상 카메라를 바라봄. fill = 현재 체력, trail = 방금 잃은 체력(흰 줄) 끝.
Shader "Ptc/HpBar"
{
    Properties
    {
        _Fill ("Fill", Range(0,1)) = 1
        _Trail ("Trail", Range(0,1)) = 1
        _FillCol ("Fill Color", Color) = (1,0.36,0.45,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Fill;
                float _Trail;
                half4 _FillCol;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i)
            {
                V o;
                float3 c = TransformObjectToWorld(float3(0, 0, 0));
                float3 r = float3(UNITY_MATRIX_I_V[0][0], UNITY_MATRIX_I_V[1][0], UNITY_MATRIX_I_V[2][0]);
                float3 u = float3(UNITY_MATRIX_I_V[0][1], UNITY_MATRIX_I_V[1][1], UNITY_MATRIX_I_V[2][1]);
                o.cs = TransformWorldToHClip(c + r * i.pos.x + u * i.pos.y);
                o.uv = i.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float2 uv = float2(i.uv.x, 1 - i.uv.y);
                bool edge = uv.x < 0.035 || uv.x > 0.965 || uv.y < 0.2 || uv.y > 0.8;
                half3 c = half3(0.16, 0.12, 0.22);
                if (uv.x < _Fill) c = _FillCol.rgb;
                else if (uv.x < _Trail) c = half3(0.98, 0.96, 1.0);
                return half4(edge ? half3(0.08, 0.06, 0.12) : c, 1);
            }
            ENDHLSL
        }
    }
}

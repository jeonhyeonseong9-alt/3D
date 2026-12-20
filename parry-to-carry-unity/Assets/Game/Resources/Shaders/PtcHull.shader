// 슈퍼아머 주황 테두리: 몸 위에 조금 크게 겹쳐 그리는 뒤집힌 껍질(Godot material_overlay)
Shader "Ptc/Hull"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,0.55,0.1,1)
        _Grow ("Grow", Float) = 0.09
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Grow;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            float4 vert (A i) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                ws += normalize(TransformObjectToWorldNormal(i.n)) * _Grow;
                return TransformWorldToHClip(ws);
            }
            half4 frag () : SV_Target { return half4(_BaseColor.rgb, 1); }
            ENDHLSL
        }
    }
}

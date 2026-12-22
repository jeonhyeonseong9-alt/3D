// 회피 뒤를 쫓아오는 반투명 몸 잔상(삼원색). 스텐실로 잔상마다 한 픽셀을 한 번만 칠해, 겹친 부품이 진해지지 않음.
Shader "Ptc/DashGhost"
{
    Properties { _Col ("Color", Color) = (1,0.2,0.3,0.45) _Ref ("Stencil", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Stencil { Ref [_Ref] Comp NotEqual Pass Replace }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Col; float _Ref;
            CBUFFER_END
            float4 vert (float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag () : SV_Target { return _Col; }
            ENDHLSL
        }
    }
}

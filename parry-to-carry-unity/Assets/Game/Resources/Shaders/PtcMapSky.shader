// 패투캐 하늘 = 돔 궁전 안쪽(PtcDome.hlsl), 2스테이지는 피라미드 안쪽(PtcTomb.hlsl). 카메라를 감싼 공에 그리되, 시선이 돔 벽에 닿는 곳을 구해 그리므로 걸으면 시차가 생김
Shader "Ptc/MapSky"
{
    SubShader
    {
        Tags { "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PtcTomb.hlsl"
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert (float4 p : POSITION) { V o; o.d = p.xyz; o.cs = TransformWorldToHClip(_WorldSpaceCameraPos + p.xyz); return o; }   // 어느 카메라에서든 그 카메라를 감쌈
            half4 frag (V i) : SV_Target { float3 d = normalize(i.d); if (_PtcWarm > 0.5) return half4(Focus(TombColor(_WorldSpaceCameraPos, d), 40.0), 1); return half4(Focus(DomeColor(_WorldSpaceCameraPos, d), 40.0), 1); }
            ENDHLSL
        }
    }
}

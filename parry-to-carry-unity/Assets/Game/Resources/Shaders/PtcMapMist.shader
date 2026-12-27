// 패투캐 안개 바다: 섬 아래 낭떠러지에 깔린 안개. 바닥 층은 불투명해서 빈 곳이 보이지 않고, 그 위로 반투명 뭉게 안개가 천천히 흐름(걸으면 층끼리 어긋나 깊어 보임)
Shader "Ptc/MapMist"
{
    Properties
    {
        _Layer ("층 (0 바닥, 1~ 위층)", Float) = 0
        _Alpha ("위층 짙기", Float) = 0.5
        _Src ("Src", Float) = 1
        _Dst ("Dst", Float) = 0
        _ZW ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst] ZWrite [_ZW] Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "PtcTomb.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Layer, _Alpha, _Src, _Dst, _ZW;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float eye : TEXCOORD1; };
            V vert (float4 p : POSITION) { V o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.eye = -TransformWorldToView(o.ws).z; return o; }
            half4 frag (V i) : SV_Target
            {
                float fd = length(i.ws.xz - _PtcFocus.xz); half hz = HazeAt(length(i.ws - _WorldSpaceCameraPos), i.ws.y);
                if (_PtcWarm > 0.5)   // 2스테이지: 피라미드 바닥을 덮은 모래 바다
                {
                    float2 q = abs(i.ws.xz - _PtcDome.xy); clip(_PtcDome.z - max(q.x, q.y)); return half4(Focus(lerp(SandSea(i.ws.xz) * lerp(1.0h, 0.45h, _PtcMood), HazeCol(i.ws.y), hz), fd), 1);
                }
                clip(_PtcDome.z - length(i.ws.xz - _PtcDome.xy));   // 돔 벽 바깥은 그리지 않음
                if (_Layer < 0.5) return half4(Focus(lerp(MistCol(i.ws.xz), HazeCol(i.ws.y), hz), fd), 1);
                float n = MistN(i.ws.xz * (0.9 + _Layer * 0.25) + _Layer * 37.0);
                half a = (half)smoothstep(0.47, 0.525, n) * 0.5h + (half)smoothstep(0.59, 0.645, n) * 0.5h;
                float back = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)), _ZBufferParams);
                a *= (half)saturate((back - i.eye) / 1.3);   // 돌에 닿는 곳은 스며들듯 옅게
                return half4(Focus(lerp(unity_FogColor.rgb * 1.44h, HazeCol(i.ws.y), hz), fd), a * _Alpha);
            }
            ENDHLSL
        }
    }
}

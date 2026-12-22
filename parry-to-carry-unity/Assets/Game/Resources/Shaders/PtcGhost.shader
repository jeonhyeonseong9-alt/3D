// 몸 모양 잔상(녹타 · 쌍칼 고블린): 납작한 두 색 실루엣이 점무늬로 걷힘.
Shader "Ptc/Ghost"
{
    Properties
    {
        _Main ("Main", Color) = (0.6,0.36,1,1)
        _Deep ("Deep", Color) = (0.3,0.12,0.63,1)
        _T ("Progress", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+380" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Main, _Deep; float _T;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
        V vert (A i)
        {
            V o;
            o.n = TransformObjectToWorldNormal(i.n);
            o.ws = TransformObjectToWorld(i.pos.xyz);
            o.cs = TransformWorldToHClip(o.ws);
            return o;
        }
        void Gone(V i)
        {
            float2 q = i.cs.xy * (720.0 / _ScreenParams.y) / 6; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
            clip(length(frac(q) - 0.5) * 1.4142 + 0.12 - _T * 1.15);
        }
        ENDHLSL
        Pass   // 앞면만 보이게 깊이를 먼저 씀
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0 ZWrite On ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (V i) : SV_Target { Gone(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (V i) : SV_Target
            {
                Gone(i);
                float rim = 1 - saturate(dot(normalize(i.n), normalize(GetCameraPositionWS() - i.ws)));
                return half4(lerp(_Main.rgb, _Deep.rgb, step(0.62, rim)), 0.8);
            }
            ENDHLSL
        }
    }
}

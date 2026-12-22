// 회피 궤적 판(가로 x · 길이 z, z +1 = 몸 쪽). _Kind 0 = 색 줄(꼬리 쪽은 바코드처럼 끊김), 1 = 주황 · 하늘이 번갈아 번지는 빛.
Shader "Ptc/DashStreak"
{
    Properties
    {
        _C1 ("Color 1", Color) = (1,0.5,0.1,1)
        _C2 ("Color 2", Color) = (0.3,0.8,1,1)
        _Kind ("Kind", Float) = 0
        _Len ("Length (m)", Float) = 1
        _Off ("꼬리가 출발점에서 옮겨 간 거리(m)", Float) = 0
        _W ("Half width (m)", Float) = 0.1
        _A ("Strength", Float) = 1
        _Seed ("Seed", Float) = 0
        _Dst ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Dst]
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _C1, _C2; float _Kind, _Len, _Off, _W, _A, _Seed, _Dst;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };
            V vert (A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.p = i.pos.xz; return o; }
            float H(float n) { return frac(sin(n * 127.1 + _Seed * 3.17) * 43758.547); }
            half4 frag (V i) : SV_Target
            {
                float s = i.p.y * 0.5 + 0.5, x = abs(i.p.x), m = _Off + s * _Len;   // m = 출발점부터의 거리(월드에 박힌 무늬)
                if (_Kind > 0.5)
                {
                    float k = smoothstep(-0.35, 0.35, sin(m * 6.2831853 / 1.1));       // 1.1m마다 주황 → 하늘 → 주황
                    half3 c = lerp(_C1.rgb, _C2.rgb, k);
                    float ends = smoothstep(0, 0.22, s) * smoothstep(1, 0.86, s);
                    float side = saturate(1 - x);
                    float a = (exp(-x * x * 6) * 0.75 + exp(-x * x * 70) * 0.6) * side * ends * _A;
                    return half4(c * 2.8 + exp(-x * x * 110) * 0.35, a);
                }
                float aaX = max(fwidth(i.p.x), 1e-4), aaM = max(fwidth(m), 1e-4);
                float w = lerp(0.62, 1, smoothstep(0, 0.6, s)) * smoothstep(1.0, 0.9, s);        // 몸에 닿는 끝은 뾰족하게
                float cover = smoothstep(w + aaX, w - aaX, x);
                half3 c = lerp(_C1.rgb, half3(1, 1, 1), smoothstep(0.3 + aaX, 0.3 - aaX, x) * 0.75);   // 흰 심
                float tail = 0.55;
                if (s < tail)
                {
                    // 바코드: 막대 폭이 제각각, 꼬리로 갈수록 가늘고 듬성듬성
                    float u = m / 0.085, id = floor(u), f = frac(u), k = s / tail;
                    float bw = lerp(0.12, 1.08, saturate(k * 0.8 + (H(id) - 0.5) * 0.75));
                    float a2 = aaM / 0.085;
                    cover *= smoothstep(bw + a2, bw - a2, f);
                    if (H(id + 9.3) > 0.62) c = _C2.rgb;                                          // 막대 일부는 두 번째 색
                }
                return half4(c, cover * _A);
            }
            ENDHLSL
        }
    }
}

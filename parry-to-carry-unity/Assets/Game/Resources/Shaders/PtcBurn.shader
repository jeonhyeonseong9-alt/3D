// 패투캐 바닥 불(화염구 룬): 안은 비쳐 보이고 둘레에만 불꽃 혀가 천천히 일렁임. 던전 횃불 색(사용자가 고름 2026-12-28)
Shader "Ptc/Burn"
{
    Properties
    {
        _R ("반지름(m)", Float) = 2
        _Life ("0 꺼짐 ~ 1 타오름", Float) = 1
        _Seed ("씨앗", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _R, _Life, _Seed;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };
            V vert (float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.p = p.xz; return o; }

            half stepAA (float e, float x) { float w = max(fwidth(x), 1e-4); return (half)smoothstep(e - w, e + w, x); }

            // 둘레를 도는 불꽃 혀: 끝이 뾰족한 바깥선의 반지름(m)
            float Tongue (float ang, float n, float off, float r0, float h, float t)
            {
                float x = (ang / 6.2831853 + 0.5) * n + off, id = floor(x); id -= n * floor(id / n); float u = abs(frac(x) * 2.0 - 1.0);
                float k = 0.62 + 0.38 * sin(t * 2.2 + id * 2.4 + off * 5.0);
                return r0 + h * k * pow(saturate(1.0 - u), 1.5);
            }

            half4 frag (V i) : SV_Target
            {
                float2 m = i.p * _R; float r = length(m), ang = atan2(m.y, m.x + 1e-5), t = _Time.y + _Seed, grow = lerp(0.4, 1.0, _Life), R = _R * grow;
                float n = max(8.0, round(_R * 5.0)); half a = (half)saturate(_Life * 3.0);
                // 던전 횃불 색(선형): 진분홍 d13a6a · 산호 ff7a5c
                half3 ROSE = half3(0.638, 0.042, 0.144), CORAL = half3(1.0, 0.195, 0.107);
                float outer = Tongue(ang, n, 0.0, R * 0.80, R * 0.2, t); clip(outer - r);
                half ink = 1.0h - stepAA(0.05, outer - r);
                float rim = stepAA(R * 0.76, r), mid = stepAA(0.0, Tongue(ang, n, 0.0, R * 0.79, R * 0.12, t) - r);
                half3 c = lerp(ROSE, lerp(ROSE, CORAL, mid), rim); half al = lerp(0.30h, 0.95h, rim);
                return half4(lerp(c, half3(0.030, 0.006, 0.040), ink), max(al, ink * 0.95h) * a);
            }
            ENDHLSL
        }
    }
}

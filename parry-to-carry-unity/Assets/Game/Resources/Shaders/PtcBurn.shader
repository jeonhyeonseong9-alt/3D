// 패투캐 바닥 불(화염구 룬): 납작한 장판 안에서 불길 무늬가 가운데에서 바깥으로 천천히 번짐. 가장자리는 불꽃 혀 모양, 3단 색 + 얇은 잉크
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

            float h3 (float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3 (float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half stepAA (float e, float x) { float w = max(fwidth(x), 1e-4); return (half)smoothstep(e - w, e + w, x); }

            half4 frag (V i) : SV_Target
            {
                float rad = length(i.p); float2 d = i.p / max(rad, 1e-4); float t = _Time.y, s = _Seed;
                // 가장자리: 끝이 뾰족한 불꽃 혀
                float lick = n3(float3(d * _R * 1.7 + s, t * 0.8)); lick = 1.0 - abs(lick * 2.0 - 1.0);
                float edge = (0.76 + 0.24 * lick * lick) * lerp(0.35, 1.0, _Life);
                float e = edge - rad; clip(e);
                // 안쪽: 바깥으로 번지는 불길. 무늬를 한 번 비틀어(q) 혀처럼 휘게 함
                float2 q = i.p * _R + 0.55 * (float2(n3(float3(i.p * _R * 1.3 + s, t * 0.5)), n3(float3(i.p * _R * 1.3 - s - 9.0, t * 0.5))) - 0.5);
                float rq = length(q); float2 dq = q / max(rq, 1e-4);
                float a = n3(float3(dq * _R * 2.6 + s, rq * 1.1 - t * 0.9)), b = n3(float3(q * 1.8 + s, t * 0.6));
                float v = lerp(b, a, smoothstep(0.15, 0.5, rad)); float vein = 1.0 - abs(v * 2.0 - 1.0);   // 가는 불길 줄기
                float heat = vein * 0.75 + 0.35 * n3(float3(q * 3.2 - s, t * 0.8)) - smoothstep(0.35, 0.95, rad / edge) * 0.38 - (1.0 - _Life) * 0.6;
                // 색은 선형 값(화면색으로는 3a1020 · a8321a · ff7a1a · ffc23a · fff0b0)
                half3 c = half3(0.392, 0.032, 0.010);
                c = lerp(c, half3(1.0, 0.195, 0.010), stepAA(0.36, heat));
                c = lerp(c, half3(1.0, 0.539, 0.042), stepAA(0.62, heat));
                c = lerp(c, half3(1.0, 0.871, 0.434), stepAA(0.86, heat));
                half ink = 1.0h - stepAA(0.09 / _R, e);
                return half4(lerp(c, half3(0.042, 0.005, 0.014), ink), 0.95h * (half)saturate(_Life * 3.0));
            }
            ENDHLSL
        }
    }
}

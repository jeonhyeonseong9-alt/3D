// 로비 마을의 해 질 녘 하늘: 보라 → 분홍 → 살굿빛으로 단이 지고, 납작한 만화 구름이 천천히 흐름. 위쪽에는 별과 초승달
Shader "Ptc/TownSky"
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
            #include "PtcFog.hlsl"
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert (float4 p : POSITION) { V o; o.d = p.xyz; o.cs = TransformWorldToHClip(_WorldSpaceCameraPos + p.xyz); return o; }
            float CN(float2 p) { return FgN(p) * 0.6 + FgN(p * 2.3 + 7.0) * 0.28 + FgN(p * 5.1 + 3.0) * 0.12; }
            // 뒤쪽(방위각 ±180도)에서 무늬가 끊기지 않게 한 바퀴 앞의 무늬로 이어 감
            half Cloud(float2 p, float az, float cut) { float n = lerp(CN(p), CN(p - float2(6.2831853 * 2.6, 0)), smoothstep(2.3, 3.1415, az)), a = min(fwidth(n), 0.03) + 0.004; return (half)smoothstep(cut - a, cut + a, n); }
            half4 frag (V i) : SV_Target
            {
                float3 d = normalize(i.d); float h = d.y, az = atan2(d.x, d.z);
                half3 lo = half3(1.0, 0.50, 0.27), mid = half3(0.80, 0.27, 0.36), hi = half3(0.27, 0.15, 0.45), top = half3(0.085, 0.07, 0.27);
                half3 c = lerp(lo, mid, (half)smoothstep(0.0, 0.17, h)); c = lerp(c, hi, (half)smoothstep(0.13, 0.42, h)); c = lerp(c, top, (half)smoothstep(0.38, 0.9, h));
                float2 q = float2(az * 2.6 + _Time.y * 0.006, h * 9.0); float band = smoothstep(0.05, 0.13, h) * (1.0 - smoothstep(0.30, 0.46, h));
                half cl = Cloud(q, az, 0.60 + 0.35 * (1.0 - band)), cu = Cloud(q + float2(0.05, -0.22), az, 0.60 + 0.35 * (1.0 - band));
                c = lerp(c, lerp(half3(0.62, 0.24, 0.42), half3(1.05, 0.52, 0.42), 1.0h - cu * 0.75h), cl * 0.8h);
                float2 g = float2(az * 14.0, h * 22.0), id = floor(g), f = frac(g) - 0.5; float r = FgH(id + 3.0);
                f -= (float2(FgH(id + 11.0), FgH(id + 29.0)) - 0.5) * 0.6; float s = abs(f.x) + abs(f.y);
                c += step(0.80, r) * (half)smoothstep(0.075, 0.03, s) * (half)smoothstep(0.34, 0.5, h) * half3(0.95, 0.85, 1.0) * (0.65h + 0.35h * (half)sin(_Time.y * 1.6 + r * 60.0));
                float3 m = normalize(float3(0.42, 0.52, 0.74)); float a1 = length(d - m), a2 = length(d - normalize(m + float3(0.035, 0.022, 0)));
                c = lerp(c, half3(1.25, 1.12, 0.92), (half)(smoothstep(0.064, 0.061, a1) * smoothstep(0.052, 0.055, a2)));
                return half4(Focus(c, 40.0), 1);
            }
            ENDHLSL
        }
    }
}

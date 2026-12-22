// 플레이어 공격 뒤에 남는 안개 잔상. _Kind 0 = 베기 호(칼이 지나간 띠), 1 = 곧은 띠(찌르기 · 물기).
Shader "Ptc/Mist"
{
    Properties
    {
        _Col ("Light", Color) = (1,1,1,1)
        _Deep ("Shade", Color) = (0.7,0.6,1,1)
        _Arc ("폭 · 길이 · 머리 각", Vector) = (0.4,2.5,0,0)
        _Kind ("Kind", Float) = 0
        _T ("Progress", Float) = 0
        _A ("Strength", Float) = 0.5
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+390" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Col, _Deep; float4 _Arc; float _Kind, _T, _A, _Seed;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };
            V vert (A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.p = i.pos.xz; return o; }
            float H(float2 n) { return frac(sin(dot(n, float2(127.1, 269.5)) + _Seed * 9.1) * 43758.547); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + float2(1,1)), f.x), f.y); }
            float F(float2 p) { return N(p) * 0.55 + N(p * 2.1 + 3.7) * 0.3 + N(p * 4.3 + 9.2) * 0.15; }
            half4 frag (V i) : SV_Target
            {
                float across, along; float2 q;   // across 0 = 띠 가운데, 1 = 가장자리. along 0 = 꼬리, 1 = 머리
                if (_Kind < 0.5)
                {
                    float r = length(i.p), a = _Arc.z - atan2(i.p.x, i.p.y); a -= 6.2831853 * floor(a / 6.2831853);
                    along = 1 - a / _Arc.y;
                    float mid = 0.86 - _Arc.x * 0.5 + 0.05 * _T, w = _Arc.x * (0.75 + 0.35 * _T);
                    across = abs(r - mid) / w;
                    q = float2(r * 4 - _T * 0.7, a * 2.4 + _T * 0.4);
                    if (r > 0.99) across = 1;
                }
                else { along = i.p.y * 0.5 + 0.5; across = abs(i.p.x); q = float2(i.p.x * 1.6, i.p.y * 3.5 - _T * 0.5); }
                if (along <= 0 || along >= 1) discard;
                float n = F(q + _Seed * 17);
                float body = smoothstep(1, 0.25, across + (n - 0.5) * 0.9) * smoothstep(0, 0.3, along) * smoothstep(1, 0.85, along);
                float gone = smoothstep(_T * 1.15 - 0.3, _T * 1.15 + 0.12, n * 0.85 + 0.12);        // 구멍이 나며 걷힘
                float a2 = body * gone * _A * (1 - _T * 0.5) * smoothstep(0, 0.06, _T);
                half3 c = lerp(_Deep.rgb, _Col.rgb, smoothstep(0.35, 0.65, n));
                return half4(c, saturate(a2));
            }
            ENDHLSL
        }
    }
}

// 메아리 공명파의 충격파 돔: 반구 껍질이 순식간에 퍼짐. 메시 = 반지름 1 반구(y = 높이).
// 땅에 닿는 앞선(흰 심 + 하늘 + 잉크 선)이 또렷하고, 돔은 터지는 순간에만 보였다가 납작해지며 사라짐(오래 보이면 보호막 같음). 물결처럼 보이는 톱니 · 넘어가는 마루는 쓰지 않음.
Shader "Ptc/EchoWall"
{
    Properties
    {
        _C0 ("Core", Color) = (1,1,1,1)
        _C1 ("Main", Color) = (0.42,0.82,1,1)
        _C2 ("Deep", Color) = (0.29,0.2,0.9,1)
        _Ink ("Ink", Color) = (0.1,0.06,0.25,1)
        _R ("Radius (m)", Float) = 1
        _H ("Height (m)", Float) = 3
        _K ("앞선 굵기", Float) = 1
        _Air ("돔(공기막) 진하기", Float) = 1
        _Fade ("남은 진하기", Float) = 1
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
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
                half4 _C0, _C1, _C2, _Ink; float _R, _H, _K, _Air, _Fade, _Seed;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; float3 ws : TEXCOORD1; };
            float H1(float n) { return frac(sin(n * 91.7 + _Seed * 7.3) * 43758.547); }
            V vert (A i)
            {
                V o; o.d = i.pos.xyz;
                o.ws = TransformObjectToWorld(i.pos.xyz * float3(_R, _H, _R)); o.cs = TransformWorldToHClip(o.ws); return o;
            }
            float Band(float x, float a, float b, float aa) { return smoothstep(a - aa, a + aa, x) * smoothstep(b + aa, b - aa, x); }
            half4 frag (V i) : SV_Target
            {
                float3 v = _WorldSpaceCameraPos - i.ws; float dist = length(v); v /= max(dist, 1e-3);
                float m = i.d.y * _H, aa = max(fwidth(m), 1e-4);                 // 땅에서부터의 높이(m)
                float3 n = normalize(i.d / float3(_R, _H, _R));
                float rim = smoothstep(0.72, 0.8, 1 - abs(dot(n, v)));            // 돔의 둥근 가장자리
                // 압력막: 아래가 조금 진하고 위로 갈수록 사라짐
                float a = 0.26 * smoothstep(0.95, 0.1, i.d.y); half3 c = _C1.rgb;
                a = max(a, rim * 0.85) * _Air; c = lerp(c, _C0.rgb, rim);
                // 앞선: 잉크 | 흰 심 | 하늘 | 보라 | 잉크
                float t = 0.95 * _K, ink = 0.06 * _K + aa;
                float front = smoothstep(t + ink + aa, t + ink - aa, m);
                half3 fc = lerp(_C0.rgb, _C1.rgb, smoothstep(t * 0.45 - aa, t * 0.45 + aa, m));
                fc = lerp(fc, _C2.rgb, smoothstep(t * 0.8 - aa, t * 0.8 + aa, m));
                fc = lerp(fc, _Ink.rgb, smoothstep(t - aa, t + aa, m));
                c = lerp(c, fc, front); a = max(a, front * 0.97);
                return half4(c, a * _Fade * saturate(dist / 3 - 0.35));
            }
            ENDHLSL
        }
    }
}

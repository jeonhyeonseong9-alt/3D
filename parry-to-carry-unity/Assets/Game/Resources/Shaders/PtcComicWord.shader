// 만화 의성어 글자: 가로로 두 색이 점무늬로 이어짐 + 잉크 테두리 + (큰 효과만) 보라 입체 그림자.
// 정점: uv0 = 글꼴 거리장 좌표, uv1 = (가로 0~1, 글자판 x, 글자판 y, 겹: 0 그림자 잉크 / 1 그림자 색 / 2 앞면), uv2 = (잘린 선까지 거리, 글자 중심 x, y, 순서)
Shader "Ptc/ComicWord"
{
    Properties
    {
        _MainTex ("SDF", 2D) = "black" {}
        _A ("Left", Color) = (1,0.5,0.1,1)
        _B ("Right", Color) = (0.5,0.2,0.9,1)
        _Sh ("Shadow", Color) = (0.35,0.15,0.75,1)
        _Ink ("Ink", Color) = (0.024,0.016,0.04,1)
        _Age ("Age", Float) = 1
        _T ("Dissolve", Float) = 0
        _Out ("Ink Width", Float) = 0.26
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1090" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _A, _B, _Sh, _Ink; float _Age, _T, _Out;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 w : TEXCOORD1; float4 l : TEXCOORD2; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float4 w : TEXCOORD1; float c : TEXCOORD2; };

            V vert (A i)
            {
                V o;
                // 글자마다 조금씩 늦게 튀어나옴(살짝 컸다가 제 크기로)
                float k = saturate((_Age - i.l.w * 0.018) / 0.1);
                float s = k < 0.6 ? lerp(0.0, 1.28, k / 0.6) : lerp(1.28, 1, (k - 0.6) / 0.4);
                float3 p = i.pos.xyz; p.xy = i.l.yz + (p.xy - i.l.yz) * s;
                o.cs = TransformObjectToHClip(p);
                o.uv = i.uv; o.w = i.w; o.c = i.l.x;
                return o;
            }
            float H2(float2 n) { return frac(sin(dot(n, float2(127.1, 269.5))) * 43758.547); }
            float N2(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H2(i), H2(i + float2(1,0)), f.x), lerp(H2(i + float2(0,1)), H2(i + float2(1,1)), f.x), f.y);
            }
            half4 frag (V i) : SV_Target
            {
                clip(i.c);                                                          // 잘린 글자(SLASH)의 틈
                float sd = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - 0.5;
                float aa = max(fwidth(sd), 1e-4) * 0.7;
                sd -= _T * (0.25 + 0.9 * N2(float2(i.w.y * 5, i.w.z * 16)));         // 사라질 때 가로 결로 파먹힘
                float lay = i.w.w;
                if (lay < 0.5) { float a = smoothstep(-aa, aa, sd + _Out); clip(a - 0.01); return half4(_Ink.rgb, a); }
                if (lay < 1.5) { float a = smoothstep(-aa, aa, sd + 0.03); clip(a - 0.01); return half4(_Sh.rgb, a); }
                float cov = smoothstep(-aa, aa, sd + _Out); clip(cov - 0.01);
                // 가로 그라데이션: 경계 구간에서 오른쪽 색 점이 점점 커져 이어 붙음
                float2 q = i.w.yz / 0.075; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
                float dv = length(frac(q) - 0.5) * 1.4142;
                float da = max(fwidth(q.x) + fwidth(q.y), 0.02);
                float t = saturate((i.w.x - 0.26) / 0.48);
                half3 c = lerp(_A.rgb, _B.rgb, smoothstep(-da, da, t * (1 + 2 * da) - da - dv));
                c *= 1.3;   // 화면 색 보정에서 탁해지는 만큼 밝게
                c = lerp(_Ink.rgb, c, smoothstep(-aa, aa, sd));
                return half4(c, cov);
            }
            ENDHLSL
        }
    }
}

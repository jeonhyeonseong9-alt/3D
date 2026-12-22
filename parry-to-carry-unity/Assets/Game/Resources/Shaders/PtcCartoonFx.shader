// 손그림 카툰 이펙트: 납작한 색면 3단(흰 심 → 메인 → 짙은 색) + 얇은 잉크 테두리.
// 투명해지며 사라지지 않고, 모양이 파먹히며 뾰족한 조각으로 갈라져 없어짐. 전부 식으로 그림(텍스처 없음).
Shader "Ptc/CartoonFx"
{
    Properties
    {
        _C0 ("Core", Color) = (1,1,1,1)
        _C1 ("Main", Color) = (1,0.8,0.3,1)
        _C2 ("Deep", Color) = (1,0.3,0.4,1)
        _Ink ("Ink", Color) = (0.1,0.07,0.16,1)
        _Shape ("0 Impact 1 Ring 2 Glint 3 Cut 4 Slash", Float) = 0
        _T ("Progress", Float) = 0
        _Seed ("Seed", Float) = 0
        _P ("Param (impact: 가시 수, slash: 몸통 폭 / 길이 / 도는 각)", Vector) = (9,0,0,0)
        _InkW ("Ink Width", Float) = 0.022
        _DotPx ("망점 한 칸(720p 픽셀)", Float) = 5
        _Bill ("Billboard", Float) = 1
        _ZT ("ZTest", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest [_ZT] Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _C0, _C1, _C2, _Ink; float4 _P;
                float _Shape, _T, _Seed, _InkW, _DotPx, _Bill, _ZT;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };

            V vert (A i)
            {
                V o;
                float3 ws;
                if (_Bill > 0.5)
                {
                    float s = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                    ws = TransformObjectToWorld(float3(0,0,0)) + (UNITY_MATRIX_I_V._m00_m10_m20 * i.pos.x + UNITY_MATRIX_I_V._m01_m11_m21 * i.pos.z) * s;
                }
                else ws = TransformObjectToWorld(i.pos.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.p = i.pos.xz;
                return o;
            }

            float H(float n) { return frac(sin(n * 127.1 + _Seed * 311.7) * 43758.547); }
            float H2(float2 n) { return frac(sin(dot(n, float2(127.1, 269.5)) + _Seed * 91.7) * 43758.547); }
            float N2(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H2(i), H2(i + float2(1,0)), f.x), lerp(H2(i + float2(0,1)), H2(i + float2(1,1)), f.x), f.y);
            }
            float2 Rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            // 각 모양은 d(모양 안이면 +, 밖이면 -)와 tone(0 = 가장자리 짙은 색 ~ 1 = 흰 심)을 냄
            void Impact(float2 p, out float d, out float tone)
            {
                float n = _P.x, r = length(p);
                float a = (atan2(p.y, p.x) / 6.2831853 + 0.5) * n + 0.35 * sin(atan2(p.y, p.x) * 2 + _Seed * 6);
                float id = floor(a), f = abs(frac(a) - 0.5) * 2;
                id = id - n * floor(id / n);
                float len = lerp(0.5, 0.97, H(id));                       // 가시마다 길이가 다름
                float grow = 1 - pow(1 - saturate(_T / 0.3), 3);
                float spike = pow(saturate(1 - f), 1.5);
                float R = (0.3 + (len - 0.3) * spike) * lerp(0.45, 1, grow);
                float hole = pow(saturate((_T - 0.22) / 0.78), 0.8);      // 가운데부터 파먹힘 → 가시만 남아 날아감
                float Hh = hole * len * 1.02 * lerp(0.86, 1, 1 - spike);
                d = min(R - r, r - Hh);
                tone = saturate(1 - r / max(R, 1e-3)) * 1.25 * (1 - hole * 0.6) + hole * 0.25 * spike;
            }
            void RingS(float2 p, out float d, out float tone)
            {
                float r = length(p), a = atan2(p.y, p.x) + _T * 0.8;
                float e = 1 - pow(1 - _T, 3);
                float R = lerp(0.3, 0.9, e);
                float w = 0.5 + 0.28 * sin(a * 2 + _Seed * 6) + 0.22 * sin(a * 3 - _Seed * 9) + 0.16 * sin(a * 7 + _Seed * 4);
                float th = 0.085 * (1 - _T * 0.55) * (w + 0.35 - _T * 1.35);   // 두께가 들쭉날쭉, 얇은 곳부터 뾰족하게 끊김
                d = th - abs(r - R);
                tone = saturate(d / 0.07) * 0.9 + saturate((r - R) * 5) * 0.2;
            }
            void Glint(float2 p, out float d, out float tone)
            {
                p = abs(Rot(p, _P.y + _T * 0.35));
                float s = sin(saturate(_T * 1.05 + 0.12) * 3.14159);
                float k = pow(pow(p.x, 0.4) + pow(p.y * 1.25, 0.4), 2.5);
                d = (0.95 * s - k) * 0.5;
                tone = saturate(1.2 - k / max(0.7 * s, 1e-3));
            }
            void Cut(float2 p, out float d, out float tone)
            {
                p = Rot(p, _P.y);
                float x1 = lerp(-0.6, 0.97, 1 - pow(1 - saturate(_T / 0.25), 3));
                float x0 = lerp(-0.97, 0.9, pow(saturate((_T - 0.15) / 0.85), 1.6));
                float u = saturate((p.x - x0) / max(x1 - x0, 1e-3));
                float w = 0.085 * pow(u, 0.8) * pow(1 - u, 0.45) * 1.9 * (1 - _T * 0.5);
                d = w - abs(p.y + 0.05 * (p.x * p.x - 0.4));
                if (p.x < x0 || p.x > x1) d = -1;
                tone = saturate(d / max(w, 1e-3)) * 1.3;
            }
            // 베기: 머리는 뾰족하고 꼬리는 결을 따라 여러 갈래로 갈라지는 초승달
            void Slash(float2 p, out float d, out float tone)
            {
                float r = length(p), th = atan2(p.x, p.y);
                float head = _P.z;                                         // 실제 칼끝 각도(C#이 매 프레임 넣음)
                float L = max(_P.y, 0.05) * (1 - 0.55 * _T);
                float a = head - th; a -= 6.2831853 * floor(a / 6.2831853);
                float s = 1 - a / L;
                float w = _P.x * min(1, 0.25 + L * 0.5) * pow(saturate(s), 0.32) * pow(saturate(a / min(0.7, L * 0.6)), 0.65);   // 머리는 뾰족하게, 막 시작했을 때는 가늘게
                float outR = 0.95 - 0.03 * (1 - s);
                float inR = outR - w;
                float n = N2(float2(r * 17, a * 1.5)) * 0.65 + N2(float2(r * 41 + 7, a * 2.6)) * 0.35;
                float er = _P.x * (0.75 * smoothstep(0.75, 0.05, s) + 1.15 * _T);
                d = min(r - inR, (outR - r) * 1.6) - er * n;
                // 꼬리: 결마다 끝나는 지점이 달라 손가락처럼 여러 갈래로 뾰족하게
                float ln = smoothstep(0.22, 0.78, N2(float2(r * 24 + 3, a * 0.7)));
                d = min(d, (s - 0.06 - ln * (0.5 + 0.4 * _T)) * _P.x * 0.9);
                if (s <= 0 || s >= 1) d = -1;
                tone = saturate((r - inR) / max(w, 1e-3)) * (0.55 + 0.6 * saturate(s)) - 0.12 * n;
            }

            half4 frag (V i) : SV_Target
            {
                float2 p = i.p; float d, tone;
                float px = max(fwidth(p.x) , fwidth(p.y));
                if (_Shape < 0.5) Impact(p, d, tone);
                else if (_Shape < 1.5) RingS(p, d, tone);
                else if (_Shape < 2.5) Glint(p, d, tone);
                else if (_Shape < 3.5) Cut(p, d, tone);
                else Slash(p, d, tone);
                // 잉크 두께가 뾰족한 곳에서도 고르게: 기울기로 나눠 실제 거리에 가깝게
                float g = clamp(length(float2(ddx(d), ddy(d))) / max(px, 1e-5), 0.06, 5.0);
                float sd = d / g, aa = px * 0.9;
                float cover = smoothstep(-_InkW - aa, -_InkW + aa, sd);
                if (length(p) > 0.995) cover = 0;
                clip(cover - 0.01);
                float fill = smoothstep(-aa, aa, sd);
                // 색면 경계 둘 다 점무늬(망점): 경계에 가까울수록 윗색 점이 커져 이어 붙음
                float2 q = i.cs.xy * (720.0 / _ScreenParams.y) / _DotPx; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
                float dv = length(frac(q) - 0.5) * 1.4142;
                float da = 0.12;
                float k1 = saturate((tone - 0.18) / 0.26), k2 = saturate((tone - 0.58) / 0.24);
                half3 c = lerp(_C2.rgb, _C1.rgb, smoothstep(-da, da, k1 * 1.24 - 0.12 - dv));
                c = lerp(c, _C0.rgb, smoothstep(-da, da, k2 * 1.24 - 0.12 - dv));
                c = lerp(_Ink.rgb, c, fill);
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
}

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
        _Shape ("0 Impact 1 Ring 2 Glint 3 Cut 4 Slash 5 Focus 6 Moon 7 Splat 8 Streak 9 Gather 10 Crack 11 Vortex 12 Puff 13 Gust 14 Shock 15 Sonic 16 Wave 17 Splash", Float) = 0
        _T ("Progress", Float) = 0
        _Seed ("Seed", Float) = 0
        _P ("Param (impact: 가시 수, slash: 몸통 폭 / 길이 / 도는 각)", Vector) = (9,0,0,0)
        _InkW ("Ink Width", Float) = 0.022
        _DotPx ("망점 한 칸(720p 픽셀)", Float) = 5
        _Bill ("Billboard", Float) = 1
        _ZT ("ZTest", Float) = 8
        _ZW ("ZWrite", Float) = 0
        _Ste ("Stencil (연기 = 64)", Float) = 0
        _Q ("Param 2 (gust: 반지름, 반폭, 높이, 덩이 수)", Vector) = (3,0.4,0.5,12)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZW] ZTest [_ZT] Cull Off
            Stencil { Ref [_Ste] WriteMask 64 Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _C0, _C1, _C2, _Ink; float4 _P, _Q;
                float _Shape, _T, _Seed, _InkW, _DotPx, _Bill, _ZT, _ZW, _Ste;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };

            float H(float n) { return frac(sin(n * 127.1 + _Seed * 311.7) * 43758.547); }
            float H2(float2 n) { return frac(sin(dot(n, float2(127.1, 269.5)) + _Seed * 91.7) * 43758.547); }
            float N2(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H2(i), H2(i + float2(1,0)), f.x), lerp(H2(i + float2(0,1)), H2(i + float2(1,1)), f.x), f.y);
            }
            float2 Rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            // ── 풍압 연기(사용자 2026-12-23, 영상 프레임 분석): 바닥을 쓸고 가는 통통한 물결. 판의 (x, z) = (u 꼬리 0 → 머리 1, v 안쪽 발 0 → 꼭대기 0.5 → 바깥 발 1)
            // _P = (세기 0~2, 길이, 머리 각, 1이면 곧은 연기), _Q = (반지름, 반폭, 높이, 덩이 수)
            // 가장 가까운 칸 중심까지의 벡터(칸 = 연기 덩이 · 구멍)
            float2 Cell(float2 p)
            {
                float2 i = floor(p), f = p - i, b = 9; 
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y), g = o + 0.15 + 0.7 * float2(H2(i + o), H2(i + o + 37.3)) - f;
                    if (dot(g, g) < dot(b, b)) b = g;
                }
                return b;
            }
            float2 LumpUV(float2 uv) { return float2(pow(uv.x, 1.35) * _Q.w, uv.y * 3.2); }   // 꼬리 쪽은 길쭉, 머리 쪽은 동글
            // u 자리의 굵기: 꼬리는 가늘고, 휘두르는 동안은 앞이 뾰족 → 놓으면 머리로 몰려 둥글어짐
            float Body(float u, float k)
            {
                float pk = lerp(0.5, 0.86, k), x = saturate((u - pk) / (1 - pk));
                float s = u < pk ? pow(u / pk, 0.85) : pow(saturate(1 - x * x), lerp(1.2, 0.5, k));
                return s * (_P.w > 0.5 ? 0.35 + 0.65 * saturate(_T / 0.18) : saturate(0.2 + 0.4 * _P.y));
            }
            float Swell() { return 1 - pow(1 - saturate(_T / 0.35), 2); }
            float3 WavePos(float2 uv)
            {
                float u = uv.x, ph = uv.y * 3.14159265, eo = 1 - (1 - _T) * (1 - _T), k = Swell(), s = Body(u, k);
                float2 c = Cell(LumpUV(uv));
                float lump = sqrt(saturate(1 - dot(c, c) * 1.5)) - 0.62;             // 둥근 혹, 사이는 깊은 골
                float b = 1 + (0.5 + 0.45 * k) * lump * smoothstep(0.05, 0.5, u);
                float up = sin(ph), W = _Q.y * s, Hh = _Q.z * s * (1 + 0.15 * eo - 0.45 * _T * _T);
                float a = -cos(ph) * W * b + 0.3 * Hh * up, y = up * Hh * b;           // 위쪽은 바깥으로 쏠림
                if (_P.w > 0.5) return float3(-a, y, u * _P.y * (1 - pow(1 - saturate(_T / 0.22), 3)) + 0.5 * eo);
                float th = _P.z - _P.y * (1 - u) + 0.25 * eo, r = _Q.x * (1 + 0.12 * eo) + a;
                return float3(sin(th) * r, y, cos(th) * r);
            }
            half4 WaveCol(float2 uv, bool front)
            {
                // 흐려지지 않고, 움직인 쪽으로 길쭉한 구멍이 뚫려 커지며 끝이 뾰족한 갈래로 끊김
                float t0 = _P.w > 0.5 ? 0.42 : 0.25, e = saturate((_T - t0) / (1 - t0));
                float hole = pow(e, 0.75) * 1.2, f = length(Cell(float2(uv.x * _Q.w * 0.5 + 5, uv.y * 3.4 + 3)));
                clip(Body(uv.x, Swell()) - 0.04 - 0.14 * abs(uv.y * 2 - 1));         // 꼬리 끝은 발치부터 잘라 뾰족하게
                clip(e > 0 ? f - hole * (0.85 + 0.3 * abs(uv.y * 2 - 1)) : 1);
                // 흰색 + 옅은 그늘 두 색: 덩이마다 아래쪽 초승달과 발치, 뚫린 구멍 속(안쪽 면)이 그늘
                float2 c = Cell(LumpUV(uv));
                float up = sin(uv.y * 3.14159265), low = (uv.y > 0.5 ? -c.y : c.y);
                bool lit = front && low * 0.9 + (0.42 - up) * 1.1 + length(c) * 0.25 < 0.04;
                return half4(lit ? _C1.rgb : _C2.rgb, 1);
            }

            V vert (A i)
            {
                V o;
                float3 ws;
                if (_Shape > 12.5 && _Shape < 13.5) ws = TransformObjectToWorld(WavePos(i.pos.xz));
                else if (_Bill > 0.5)
                {
                    float s = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                    ws = TransformObjectToWorld(float3(0,0,0)) + (UNITY_MATRIX_I_V._m00_m10_m20 * i.pos.x + UNITY_MATRIX_I_V._m01_m11_m21 * i.pos.z) * s;
                }
                else ws = TransformObjectToWorld(i.pos.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.p = i.pos.xz;
                return o;
            }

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
                float w = 0.085 * (_P.x > 0 ? _P.x : 1) * pow(u, 0.8) * pow(1 - u, 0.45) * 1.9 * (1 - _T * 0.5);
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

            // 집중선: 바깥이 굵고 가운데로 뾰족한 선 40개. 10개마다 3개가 _C2(노랑), 나머지 7개가 _C1(파랑)
            void Focus(float2 p, out float d, out float tone, out float yel)
            {
                const float n = 40;
                float r = length(p), u = (atan2(p.y, p.x) / 6.2831853 + 0.5) * n;
                float id = floor(u), f = u - id - 0.5;
                float q = fmod(id, 10);
                yel = (q == 0 || q == 4 || q == 7) ? 1 : 0;
                f += (H(id + 0.7) - 0.5) * 0.6;
                float r1 = lerp(0.6, 0.8 + 0.18 * H(id + 0.3), 1 - pow(1 - saturate(_T / 0.22), 3));
                float r0 = lerp(0.36 + 0.34 * H(id + 7.1), r1, pow(saturate((_T - 0.3) / 0.7), 1.4));   // 안쪽 끝이 바깥으로 물러나며 사라짐
                float k = saturate((r - r0) / max(r1 - r0, 1e-3));
                float w = (0.007 + 0.02 * H(id + 3.3) * H(id + 5.1)) * pow(k, 0.7) * pow(saturate((1 - k) / 0.4), 0.8) * 1.5;   // 양 끝이 뾰족
                d = w - abs(f) * 6.2831853 / n * r;
                if (r < r0 || r > r1) d = -1;
                tone = 0.45 + 0.5 * (1 - k);                                // 뾰족한 안쪽 끝이 흼
            }
            // 날아가는 초승달(검기 · 가로 참격): 앞 날은 매끈, 뒤는 결을 따라 갈기갈기. _P = (앞으로 불룩한 정도, 두께)
            void Moon(float2 p, out float d, out float tone)
            {
                float x = p.x / 0.95, q = saturate(1 - x * x);
                float dd = _P.x * (q - 0.5) + _P.y * 0.3 - p.y;             // 앞 날에서 뒤로 들어온 거리
                float w = _P.y * pow(q, 0.6);
                float n = N2(float2(p.x * 15, dd * 1.6)) * 0.6 + N2(float2(p.x * 36 + 5, dd * 2.6)) * 0.4;
                d = min(dd, w * (0.35 + 1.25 * n) * (1 - 0.6 * _T) - dd) - _P.y * 1.25 * _T * n;
                if (q <= 0.001) d = -1;
                tone = saturate(1 - dd / max(w * 1.15, 1e-3)) * 1.1 - 0.1 * n;
            }
            // 바닥 핏자국: 울퉁불퉁한 웅덩이 + 둘레 방울. 마를 때 구멍이 나며 사라짐
            void Splat(float2 p, out float d, out float tone)
            {
                p /= lerp(0.35, 1, 1 - pow(1 - saturate(_T / 0.09), 3));
                float r = length(p), a = atan2(p.y, p.x), s = _Seed * 6.2831853;
                float R = 0.5 + 0.08 * sin(a * 3 + s) + 0.06 * sin(a * 5 - s * 3) + 0.1 * pow(saturate(0.5 + 0.5 * sin(a * 4 + s * 5)), 6);
                d = (R - r) * 0.8;
                for (int j = 0; j < 6; j++)
                {
                    float t = (j + H(j + 0.2) * 0.7) / 6 * 6.2831853;
                    d = max(d, 0.03 + 0.07 * H(j + 4.4) - length(p - float2(cos(t), sin(t)) * (0.7 + 0.17 * H(j + 9.1))));
                }
                tone = 0.12 + saturate(d / 0.2) * 0.42;
                tone += 0.6 * smoothstep(0.03, -0.02, length((p - float2(-0.17, 0.19)) * float2(1, 1.5)) - 0.09);   // 반짝임
                d -= smoothstep(0.5, 1, _T) * (0.15 + 0.6 * N2(p * 7));
            }

            // 곧은 궤적: 머리(위)는 뾰족, 꼬리는 결마다 다르게 끝남. 양옆에 가는 속도선. p.y는 이미 가로 폭 기준 길이로 늘려 둠
            void Streak(float2 p, float s, out float d, out float tone)
            {
                float s0 = pow(_T, 0.8), x = abs(p.x), k = saturate((s - s0) / max(1 - s0, 1e-3));
                float w = 0.5 * pow(saturate((1 - s) / 0.3), 0.6) * pow(k, 0.55);
                float ln = smoothstep(0.2, 0.8, N2(float2(p.x * 7 + 11, 1.5)));
                d = min(w - x, (s - s0 - ln * 0.28 * (1 - s0)) * 0.7);
                tone = saturate(1 - x / max(w, 1e-3)) * (0.35 + 0.85 * s);
                for (int j = 0; j < 2; j++)
                {
                    float sx = j == 0 ? 0.68 : -0.74, b = 0.12 + 0.3 * H(j + 2.3) + s0 * 0.8, e = 0.62 + 0.25 * H(j + 6.1);
                    float u = saturate((s - b) / max(e - b, 1e-3));
                    float l = 0.1 * pow(u, 0.7) * pow(1 - u, 0.4) - abs(p.x - sx);
                    if (s < b || s > e || e <= b) l = -1;
                    if (l > d) { d = l; tone = 0.45; }
                }
            }
            // 모으기: 14개의 물방울 선이 바깥에서 가운데로
            void Gather(float2 p, out float d, out float tone)
            {
                const float n = 14;
                float r = length(p), u = (atan2(p.y, p.x) / 6.2831853 + 0.5) * n, id = floor(u), f = u - id - 0.5 + (H(id + 0.7) - 0.5) * 0.5;
                float t = saturate(_T * 1.25 - 0.25 * H(id + 2.2)), e = t * t;
                float r0 = lerp(0.75, 0.1, e), r1 = r0 + 0.3 * sin(saturate(t) * 3.14159) + 0.02;   // r0 = 안쪽 머리
                float k = saturate((r - r0) / (r1 - r0));
                d = 0.05 * pow(k, 0.4) * pow(1 - k, 0.9) * 1.8 - abs(f) * 6.2831853 / n * r;
                if (r < r0 || r > r1) d = -1;
                tone = 0.35 + 0.7 * (1 - k);
            }
            float Zig(float x, float id) { float i = floor(x), f = x - i; return lerp(H(i + id * 17.3), H(i + 1 + id * 17.3), f) - 0.5; }
            // 바닥 금: 가운데에서 뻗는 지그재그 다섯 갈래, 나중에는 가늘어져 닫힘
            void CrackS(float2 p, out float d, out float tone)
            {
                const float n = 5;
                float r = length(p), th = atan2(p.y, p.x);
                float grow = 1 - pow(1 - saturate(_T / 0.16), 3), shut = 1 - pow(saturate((_T - 0.35) / 0.65), 1.3);
                d = -1; tone = 0;
                for (int j = 0; j < 5; j++)
                {
                    float a0 = (j + 0.6 * H(j + 0.4)) / n * 6.2831853 - 3.14159;
                    float dl = th - a0 - Zig(r * 6.5, j) * 0.75 * saturate(r * 4); dl -= 6.2831853 * round(dl / 6.2831853);
                    float R = lerp(0.6, 0.95, H(j + 5.5)) * grow;
                    float w = 0.085 * pow(saturate(1 - r / max(R, 1e-3)), 0.7) * shut;
                    float e = r < R && w > 0.002 ? w - abs(dl) * r * 0.8 : -1;
                    d = max(d, e);
                }
                d = max(d, (0.12 * grow * shut - r) * (shut > 0.02 ? 1 : 0) - (shut > 0.02 ? 0 : 1));
                tone = saturate(d / 0.055) * 1.05;
            }
            // 소용돌이: 굵고 가는 나선 팔이 돌며 안으로 흘러 듦. _P.x = 시간
            void VortexS(float2 p, out float d, out float tone)
            {
                const float n = 6; const float K = 1.5;
                float r = max(length(p), 0.02), lr = log(r), t = _P.x;
                float u = (atan2(p.y, p.x) + K * lr + t * 3.2) / 6.2831853 * n;
                float id = floor(u), f = u - id - 0.5; id = id - n * floor(id / n);
                float big = fmod(id, 2) < 0.5 ? 1 : 0.45;
                float R = lerp(0.72, 0.98, H(id + 1.1)) * (1 - 0.7 * _T);
                float w = 0.075 * big * pow(saturate((r - 0.1) / 0.35), 0.8) * pow(saturate((R - r) / 0.4), 0.7);
                d = r < R ? w - abs(f) * 6.2831853 / n * r * 0.55 : -1;
                float gap = abs(frac(lr * 0.9 + t * 1.5 + H(id + 3.3)) - 0.5) * 2;   // 안으로 흘러가는 끊김
                d = min(d, (gap - 0.16) * 0.16 * r * 2 + 0.002) - 0.08 * _T;
                tone = saturate(d / max(w, 1e-3)) * 1.05;
            }

            // 연기 덩어리: 둥근 혹 여섯 개, 나중에는 구멍이 나며 사라짐
            void Puff(float2 p, out float d, out float tone)
            {
                float g = lerp(0.55, 1, 1 - pow(1 - saturate(_T / 0.35), 3));
                d = 0.5 * g - length(p);
                for (int j = 0; j < 6; j++)
                {
                    float a = (j + 0.5 * H(j + 0.3)) / 6 * 6.2831853;
                    d = max(d, (0.26 + 0.12 * H(j + 2.7)) * g - length(p - float2(cos(a), sin(a)) * 0.5 * g));
                }
                tone = saturate(0.42 + dot(p, float2(-0.35, 0.7)) * 0.75);
                float e = saturate((_T - 0.3) / 0.7);
                d = min(d, length(p - float2(0.25, -0.2)) - e * 1.25) - e * 0.22 * N2(p * 6);
            }

            // 바닥 충격 고리: 바깥은 매끈(= 범위), 안쪽은 결을 따라 찢긴 띠. 다른 베기 이펙트와 같은 색면 3단 + 잉크
            void Shock(float2 p, out float d, out float tone)
            {
                float r = length(p); float2 v = p / max(r, 1e-3);
                float R = lerp(0.25, 0.95, 1 - pow(1 - saturate(_T / 0.75), 3));
                float n = N2(v * 6 + 11) * 0.45 + N2(v * 17 + 5) * 0.55;
                float w = 0.24 * (0.25 + 1.1 * n) * (1 - 0.55 * _T) * min(1, R * 1.6);
                float gone = pow(saturate((_T - 0.35) / 0.65), 1.4);
                d = min(R - r, r - (R - w)) - gone * 0.2 * (0.35 + N2(v * 4 + 23));
                tone = saturate(1 - (R - r) / max(w, 1e-3)) * 1.05;
            }
            // 소닉 링: 접시처럼 뒤로 휜 판에 그리는 또렷한 고리 하나. 퍼지며 가늘어지다 끊김
            void Sonic(float2 p, out float d, out float tone)
            {
                float r = length(p), a = atan2(p.y, p.x);
                float R = lerp(0.5, 0.88, 1 - pow(1 - _T, 3));
                float th = 0.075 * (1 - 0.6 * _T) * (1 + 0.25 * sin(a * 2 + _Seed * 6)) - pow(saturate((_T - 0.45) / 0.55), 1.3) * 0.09 * (0.6 + 0.6 * sin(a * 3 + _Seed * 9) + 0.3 * sin(a * 8));
                d = th - abs(r - R);
                tone = saturate((r - R + th) / max(2 * th, 1e-3)) * 1.1;
            }

            // 물결 베기(유수검): 바깥은 말려 오르는 물마루와 흰 거품, 안은 흐르는 물살 줄. 꼬리와 끝은 찢어지지 않고 둥근 구멍이 뚫리며 방울로 흩어짐
            void WaveCut(float2 p, out float d, out float tone)
            {
                float r = length(p), th = atan2(p.x, p.y), L = max(_P.y, 0.05) * (1 - 0.35 * _T);
                float a = _P.z - th; a -= 6.2831853 * floor(a / 6.2831853);
                float s = 1 - a / L, on = step(0.001, s) * step(s, 0.999);
                float w = _P.x * min(1, 0.25 + L * 0.5) * pow(saturate(s), 0.75) * pow(saturate(a / min(0.6, L * 0.5)), 0.6);
                float c = frac(a * 2.1 - _T * 0.6 + _Seed), crest = pow(c, 2.2) * saturate(1 - pow(c, 9));   // 한쪽으로 기운 물마루
                float outR = 0.8 + 0.085 * crest * saturate(w * 6) + 0.05 * _T;
                float inR = 0.8 - w * (0.9 + 0.2 * sin(a * 5 + _Seed * 6)) + 0.12 * _T;
                d = min(r - inR, outR - r);
                float hole = 0.62 * smoothstep(0.55, 0.05, s) + 0.95 * smoothstep(0.1, 1, _T);
                d = min(d, (length(Cell(float2(r * 8, a * 2.4 + 3))) - hole) * 0.11);
                float foam = 0.045 + 0.03 * sin(a * 9 + _Seed * 9) + 0.05 * crest;
                float flow = abs(N2(float2(r * 13, a * 1.6 + _T * 2)) - 0.5);          // 물살: 결을 따라 가는 흰 줄
                tone = outR - r < foam ? 1 : (flow < 0.035 ? 0.7 : (r - inR < w * 0.38 ? 0.1 : 0.4));
                // 바깥으로 떨어져 나간 방울
                float2 q = float2(a * 5, r * 6), g = Cell(q);
                float id = H2(floor(q + g) + 7), dr = (0.1 + 0.16 * id) * (1 - 0.6 * _T) - length(g);
                dr = (dr - 0.3 * smoothstep(0.35, 0.14, s) - 0.3 * smoothstep(0.3, 0.05, a)) * 0.17;   // 양 끝에서는 방울이 작아져 잘린 면이 안 보이게
                if (r > outR + 0.015 && r < 0.97 && id > 0.35 && s > 0.12 && dr > d) { d = dr; tone = g.y < -0.02 ? 0.7 : 0.4; }
                if (on < 0.5) d = -1;
            }
            // 물보라(유수검 타격): 가운데 물덩이에서 뻗는 통통한 물줄기, 끝은 둥근 방울. 가운데부터 비며 방울만 남아 날아감. _P.x = 줄기 수
            void SplashS(float2 p, out float d, out float tone)
            {
                float n = max(_P.x, 6), r = length(p), u = (atan2(p.y, p.x) / 6.2831853 + 0.5) * n + _Seed;
                float grow = 1 - pow(1 - saturate(_T / 0.35), 3), gone = saturate((_T - 0.25) / 0.75), shrink = 1 - gone * gone;
                d = min(0.36 * grow + 0.03 * sin(u * 6.2831853) - r, r - gone * 0.55);
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float id = floor(u) + j, dl = (u - id - 0.5) / n * 6.2831853; id = id - n * floor(id / n);
                    float len = lerp(0.42, 0.8, H(id)) * lerp(0.35, 1, grow), x = r * cos(dl), y = abs(r * sin(dl));
                    float neck = x > gone * len * 1.05 && x < len ? (0.105 * (1 - x / len) + 0.028) * shrink - y : -1;
                    float bulb = (0.05 + 0.04 * H(id + 3.1)) * shrink - length(float2(x - len, y));
                    float drop = (0.018 + 0.03 * H(id + 5.7)) * shrink - length(float2(x - len - 0.09 - 0.07 * grow, y));
                    d = max(d, max(neck, max(bulb, drop)));
                }
                tone = d > 0.05 && p.y > -0.05 ? 0.7 : (d > 0.022 ? 0.4 : 0.1);
            }

            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_Shape > 12.5 && _Shape < 13.5) return WaveCol(i.p, front);
                float2 p = i.p; float d, tone; bool str = _Shape > 7.5 && _Shape < 8.5;
                if (str) p.y *= _P.x;   // 궤적: 폭과 길이의 비율을 되돌려 잉크 두께를 고르게
                half3 c1 = _C1.rgb, c2 = _C2.rgb;
                float px = max(fwidth(p.x) , fwidth(p.y));
                if (_Shape < 0.5) Impact(p, d, tone);
                else if (_Shape < 1.5) RingS(p, d, tone);
                else if (_Shape < 2.5) Glint(p, d, tone);
                else if (_Shape < 3.5) Cut(p, d, tone);
                else if (_Shape < 4.5) Slash(p, d, tone);
                else if (_Shape < 5.5) { float y; Focus(p, d, tone, y); c1 = c2 = y > 0.5 ? _C2.rgb : _C1.rgb; }
                else if (_Shape < 6.5) Moon(p, d, tone);
                else if (_Shape < 7.5) Splat(p, d, tone);
                else if (_Shape < 8.5) Streak(p, i.p.y * 0.5 + 0.5, d, tone);
                else if (_Shape < 9.5) Gather(p, d, tone);
                else if (_Shape < 10.5) CrackS(p, d, tone);
                else if (_Shape < 11.5) VortexS(p, d, tone);
                else if (_Shape < 12.5) Puff(p, d, tone);
                else if (_Shape < 14.5) Shock(p, d, tone);
                else if (_Shape < 15.5) Sonic(p, d, tone);
                else if (_Shape < 16.5) WaveCut(p, d, tone);
                else SplashS(p, d, tone);
                bool noInk = _InkW < 0.001, hard = noInk || _Shape > 14.5;   // 연기는 잉크 · 망점 없이 딱 끊긴 색면
                // 잉크 두께가 뾰족한 곳에서도 고르게: 기울기로 나눠 실제 거리에 가깝게
                float g = clamp(length(float2(ddx(d), ddy(d))) / max(px, 1e-5), 0.06, 5.0);
                if (_Shape > 4.5 && _Shape < 5.5) g = 1;   // 집중선은 d가 이미 실제 거리(칸 경계에서 튀는 값 방지)
                float sd = d / g, aa = px * 0.9;
                float ink = _Shape > 4.5 && _Shape < 5.5 ? _InkW * 0.5 : _InkW;   // 집중선은 테두리도 가늘게
                float cover = smoothstep(-ink - aa, -ink + aa, sd);
                if (!str && length(p) > 0.995) cover = 0;
                clip(cover - 0.01);
                float fill = noInk ? 1 : smoothstep(-aa, aa, sd);
                // 색면 경계 둘 다 점무늬(망점): 경계에 가까울수록 윗색 점이 커져 이어 붙음
                float2 q = i.cs.xy * (720.0 / _ScreenParams.y) / _DotPx; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
                float dv = length(frac(q) - 0.5) * 1.4142;
                float da = 0.12;
                float k1 = saturate((tone - 0.18) / 0.26), k2 = saturate((tone - 0.58) / 0.24);
                half3 c = lerp(c2, c1, smoothstep(-da, da, k1 * 1.24 - 0.12 - dv));
                c = lerp(c, _C0.rgb, smoothstep(-da, da, k2 * 1.24 - 0.12 - dv));
                if (hard) c = lerp(lerp(c2, c1, step(0.24, tone)), _C0.rgb, step(0.56, tone));
                c = lerp(_Ink.rgb, c, fill);
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
}

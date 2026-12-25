// 패투캐 맵 재질: 조형물(정점 색) · 바닥 판석 · 스크래치 벽돌 · 널다리를 한 셰이더로. 빛 계산은 Ptc/Toon 배경과 같음(망점은 빛 경계의 좁은 띠에만).
// 정점: 색(rgb, a = 빛남), uv0 = 무늬 자리(m), uv1 = (잉크 굵기, 흔들림 m, 위상, 방식 0 천 · 1 불꽃 · 2 둥실 · 3 가까우면 사라짐), 벽은 (벽을 따라간 길이, 0, 가운데 선까지 거리, 0). 조형물의 uv0 = 테두리용 법선(+2, 없으면 0)
Shader "Ptc/Map"
{
    Properties
    {
        _Kind ("0 조형물, 1 바닥, 2 벽, 3 널다리", Float) = 0
        _A ("밝은 돌", Color) = (1,1,1,1)
        _B ("중간 돌", Color) = (1,1,1,1)
        _C ("짙은 돌", Color) = (1,1,1,1)
        _Line ("줄눈 잉크", Color) = (0.2,0.15,0.3,1)
        _Moss ("이끼 (a = 양)", Color) = (0.4,0.8,0.5,0)
        _Turn ("무늬 (cos, sin, 줄 높이, 너비)", Vector) = (1,0,1.5,1.9)
        _Ctl ("경계까지 거리 (r 안쪽, g 바깥, 0~1 = 0~4m)", 2D) = "white" {}
        _CtlRect ("지도 자리 (x, z, 1/너비, 1/높이)", Vector) = (0,0,1,1)
        _Band ("테두리 타일 (a = 세기)", Color) = (0.6,0.5,0.8,0)
        _BandHi ("테두리 마름모", Color) = (0.9,0.8,0.9,1)
        _Dot ("망점 (0 없음)", Float) = 1
        _OutlineColor ("Outline", Color) = (0.165,0.129,0.22,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PtcFog.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _A, _B, _C, _Line, _Moss, _OutlineColor, _Band, _BandHi;
            float4 _Turn, _CtlRect;
            float _Kind, _Dot;
        CBUFFER_END
        float4 _PtcTone;   // x 짙기(1 = 그대로), y 밝기: 지도 바탕색을 한꺼번에 깊게
        float4 _PtcPool[16], _PtcPoolD[16]; float _PtcPoolN;   // 빛이 모이는 자리: x, z, 반지름, 종류(1 방 한가운데, 2 창빛) / 창빛이 누운 방향 xz, 너비 절반, 길이 절반
        float4 _PtcLit;    // 햇빛: x 그늘진 구석, y 빛이 모인 곳, z ~ w 벽에서부터 밝아지는 거리(m)
        float4 _PtcLamp;   // 등불: x 횃불이 닿는 거리(range의 비율), y 세기, z 색으로 물들이는 정도, w 푸른 등불이 닿는 거리
        float4 _PtcInk;    // 바닥 선: x 짙기, y 굵기, z 금 간 돌의 비율, w 창빛의 세기
        half3 Tone(half3 c) { return _PtcTone.x > 0.01 ? pow(abs(c), _PtcTone.x) * _PtcTone.y : c; }
        TEXTURE2D(_Ctl); SAMPLER(sampler_linear_clamp);

        struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; float4 x : TEXCOORD1; float2 an : TEXCOORD2; };

        // 흔들림: 천 · 덩굴은 천천히 너울, 불꽃은 빠르게 날름, 둥실은 위아래
        float3 Sway(float3 ws, float4 x)
        {
            float w = x.y, t = _Time.y;
            if (w <= 0.0) return ws;
            if (x.w < 0.5) { ws.x += w * sin(t * 1.7 + x.z + ws.y * 1.4); ws.z += w * 0.8 * cos(t * 1.35 + x.z * 1.7 + ws.y); }
            else if (x.w < 1.5) { float f = sin(t * 9.0 + x.z + ws.y * 8.0) + 0.6 * sin(t * 15.0 + x.z * 2.1); ws.x += w * f * 0.3; ws.z += w * 0.3 * cos(t * 11.0 + x.z); ws.y += w * (0.35 + 0.35 * sin(t * 12.0 + x.z)); }
            else if (x.w < 2.5) ws.y += w * sin(t * 1.4 + x.z);
            return ws;
        }
        // 카메라와 플레이어 사이를 막는 구조물은 윗부분을 걷어 냄(점 없이 딱 끊긴 단면). 물건은 선 자리를 기준으로 한 높이로, 벽은 벽돌 한 장씩 계단 모양으로
        float4 _PtcCut, _PtcCutDir;   // xz 플레이어, w 세기(0이면 자르는 자리가 카메라 뒤로 물러남) / xy 카메라가 보는 방향, z 가려진 적까지 더 걷는 거리(m), w 그 옆 너비
        float CutAt(float2 at)
        {
            float2 r = at - _PtcCut.xz; float d = dot(r, _PtcCutDir.xy), l = abs(dot(r, float2(-_PtcCutDir.y, _PtcCutDir.x)));
            return lerp(0.4, 0.86, smoothstep(0.9, 3.0, l)) + max(0.0, d - lerp(-11.0, -0.5 + _PtcCutDir.z * (1.0 - smoothstep(_PtcCutDir.w, _PtcCutDir.w + 1.6, l)), _PtcCut.w)) * 2.6;
        }
        float3 Anchor(float2 a) { return _Kind < 0.5 ? TransformObjectToWorld(float3(a.x, 0, a.y)) : float3(a.x, 0, a.y); }
        float RowTop(float t) { return max(floor(t / 0.44 + 0.5), 1.0) * 0.44; }   // 벽돌 줄 단위의 높이
        float PierTop(float2 an) { float t = RowTop(CutAt(an)); return t > 3.4 ? 99.0 : t + 0.12; }   // 돌기둥은 곁의 벽보다 조금 높게 남음
        // 벽: 벽돌 한 장 너비마다 한 높이. k = 칸 번호, side = 옆 칸(-1, 1)
        float ColTop(float3 ws, float2 an, float2 cw, float k) { return RowTop(CutAt(ws.xz + float2(-an.y, an.x) * cw.y + an * ((k + 0.5) * 0.92 - cw.x))); }   // 벽 가운데 선 위의 칸 중심에서 잼
        float WallTop(float3 ws, float2 an, float2 cw, float side) { return ColTop(ws, an, cw, floor(cw.x / 0.92) + side); }
        // 단면 덮개(벽 윗면 · 칸 사이 옆면 · 기둥 속)를 걷힌 높이로 옮김
        void Section(inout float3 ws, float4 x, float2 an, float2 uv)
        {
            if (_PtcCut.w < 0.004) return;
            if (_Kind < 0.5) { if (x.w > 5.5 && x.w < 6.5) ws.y = min(PierTop(an), uv.y); return; }
            if (_Kind < 1.5 || _Kind > 2.5 || x.w < 0.5) return;
            float t = ColTop(ws, an, x.xz, uv.x);
            if (x.w < 1.5) { ws.y = min(ws.y, t); return; }
            float t2 = ColTop(ws, an, x.xz, uv.x - 1.0); ws.y = min(x.w < 2.5 ? min(t, t2) : max(t, t2), uv.y);
        }
        // 계단처럼 잘린 벽의 세로 잉크 선(1 = 선 없음)
        half StepInk(float3 ws, float2 an, float3 n, float2 cw)
        {
            if (_PtcCut.w < 0.004 || abs(dot(n.xz, an)) > 0.5) return 1.0h;   // 창 속 · 옆면에는 긋지 않음
            float u = frac(cw.x / 0.92) * 0.92;
            half a = u < 0.05 ? step(ws.y, WallTop(ws, an, cw, -1.0) + 0.01) : 1.0h, b = u > 0.87 ? step(ws.y, WallTop(ws, an, cw, 1.0) + 0.01) : 1.0h;
            return min(a, b);
        }
        float CutLeft(float3 ws, float2 an, float3 cw)
        {
            if (_PtcCut.w >= 0.004 && _Kind < 0.5 && cw.z > 6.5) return CutAt(an) > 2.3 ? 9.0 : -1.0;   // 벽에 걸린 횃불: 반쯤 썰리지 않고 통째로 남거나 통째로 사라짐
            if (_PtcCut.w < 0.004 || abs(_Kind - 1.0) < 0.5 || _Kind > 2.5 || (_Kind < 0.5 ? cw.z > 5.5 : cw.z > 0.5)) return 9.0;
            if (_Kind < 0.5 && cw.z > 4.5) return PierTop(an) - ws.y;
            if (_Kind < 0.5 && cw.z > 0.5 && cw.z < 1.5) { float tf = CutAt(an); return (tf < 3.6 ? min(tf, 2.86) : tf) + cw.x > 0.0 ? 9.0 : -1.0; }   // 불꽃: 받침이 걷힐 때만 함께 사라짐
            if (_Kind < 0.5) { float top = CutAt(an); return (top < 3.6 ? min(top, 2.86) : top) - ws.y; }   // 벽 위 갓돌은 얇게 썰리지 않고 한 번에 걷힘
            return WallTop(ws, an, cw.xy, 0.0) - ws.y;
        }
        // 머리 위 구조물(아치 · 등): 카메라가 닿을 만큼 가까우면 점점이 사라져 화면을 가리지 않음
        void NearFade(float2 cs, float3 ws, float on)
        {
            float d = length(ws - _WorldSpaceCameraPos), k = on > 0.5 ? saturate((d - 1.6) / 2.2) : saturate((d - 0.75) / 0.9);   // 벽 횃불 · 가구도 카메라가 거의 닿으면 사라짐
            if (k < 0.999) clip(k * 1.04 - 0.03 - length(frac(cs / 5.0) - 0.5) * 1.4142);
        }
        float3 OutN(float3 n, float2 u)
        {
            if (u.x < 0.5) return n;
            u -= 2.0; float3 d = float3(u, 1.0 - abs(u.x) - abs(u.y));
            if (d.z < 0) d.xy = (1.0 - abs(d.yx)) * float2(d.x >= 0 ? 1 : -1, d.y >= 0 ? 1 : -1);
            return normalize(d);
        }

        half Halftone(float4 cs, half tone, float shift)
        {
            float2 sp = cs.xy * (720.0 / _ScreenParams.y);
            float2 r = float2(sp.x + sp.y, sp.y - sp.x) * (0.70710678 / 7.0) + shift;
            float d = length(frac(r) - 0.5) * 2.0, rad = tone * 1.45, aa = max(fwidth(d), 1e-4);
            return (half)(1.0 - smoothstep(rad - aa, rad + aa, d)) * step(0.001, tone);
        }

        float H21(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }   // 반올림 오차가 커지지 않는 난수(이음매 방지)
        float VN(float2 p)
        {
            float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f);
            return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + 1), f.x), f.y);
        }
        half Over(float x, float at, float aa) { return (half)smoothstep(at - aa, at + aa, x); }   // 딱 끊긴 경계(가장자리만 매끈)
        // 방의 큰 명암(0 그늘진 구석 ~ 1 빛이 모인 한가운데): 벽에서 멀수록, 방 가운데일수록 밝음. 붓으로 나눈 듯 부드러운 세 단
        half LightMap(float2 p)
        {
            float2 q = p + (float2(VN(p * 0.55 + 4.0), VN(p * 0.55 + 44.0)) - 0.5) * 1.5; float e = SAMPLE_TEXTURE2D_LOD(_Ctl, sampler_linear_clamp, (q - _CtlRect.xy) * _CtlRect.zw, 0).r * 4.0, k = smoothstep(_PtcLit.z, _PtcLit.w, e) * 0.42; int n = (int)_PtcPoolN;
            for (int j = 0; j < n; j++) if (_PtcPool[j].w < 1.5) k = max(k, (1.0 - smoothstep(_PtcPool[j].z * 0.30, _PtcPool[j].z * 1.40, length(q - _PtcPool[j].xy))) * smoothstep(0.0, 1.4, e));
            k *= 3.0; float i = floor(k); return (half)(lerp(i + smoothstep(0.25, 0.75, k - i), k, 0.45) / 3.0);
        }
        // 돔의 높은 창에서 비스듬히 들어와 바닥에 길게 누운 창문 모양의 빛(살 · 뾰족한 머리). tint = 색유리의 옅은 물
        half WinLight(float2 p, out half3 tint)
        {
            float aa = 0.07 + length(fwidth(p)) * 0.7; half k = 0; tint = 1; int n = (int)_PtcPoolN;
            for (int j = 0; j < n; j++)
            {
                if (_PtcPool[j].w < 1.5) continue;
                float2 r = p - _PtcPool[j].xy, d = _PtcPoolD[j].xy; float hw = _PtcPoolD[j].z, hl = _PtcPoolD[j].w, v = dot(r, d) / hl, u = dot(r, float2(-d.y, d.x)) / (hw * (1.0 + 0.10 * v)); if (abs(v) > 1.1 || abs(u) > 1.2) continue;
                float t = saturate((v - 0.15) / 0.85), wd = 1.0 - t * sqrt(t); half in1 = (1.0h - Over(abs(u) - wd, 0.0, aa / hw)) * Over(v, -1.0, aa / hl);
                float bar = min(abs(abs(u) - 0.36) * hw, min(abs(v - 0.15), abs(v + 0.42)) * hl); in1 *= lerp(0.25h, 1.0h, Over(bar, 0.10, aa));
                if (in1 > k) { k = in1; bool od = frac((floor(u / 0.72 + 0.5) + floor((v + 0.42) / 0.57)) * 0.5) > 0.25; tint = lerp(od ? half3(1.10h, 0.96h, 1.16h) : half3(0.94h, 1.04h, 1.14h), od ? half3(1.14h, 1.03h, 0.84h) : half3(0.95h, 1.10h, 1.06h), (half)_PtcWarm); }
            }
            return k;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardMap"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; half4 col : COLOR; float2 uvf : TEXCOORD2; nointerpolation float2 an : TEXCOORD3; float3 cw : TEXCOORD4; };

            V vert (A i)
            {
                V o;
                o.ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x); Section(o.ws, i.x, Anchor(i.an).xz, i.uv);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.col = half4(Warm(SRGBToLinear(i.col.rgb)), i.col.a); o.an = Anchor(i.an).xz; o.cw = i.x.xzw;
                o.uvf = _Kind < 0.5 ? float2(step(2.5, i.x.w) * step(i.x.w, 3.5), 0) : i.uv;
                return o;
            }

            // ── 삐뚤한 돌 배열: 줄마다 높이가, 돌마다 너비가 다르고 가끔 두 장으로 쪼개짐
            struct Stone { float d; float2 id, q, hs; };
            float RowY(float r, float H) { return r * H + (H21(float2(r, 3.7)) - 0.5) * H * 0.24; }
            float ColX(float k, float r, float W) { return k * W + (H21(float2(k + 0.5, r)) - 0.5) * W * 0.5; }
            Stone Stones(float2 p, float H, float W, float rnd, float split)
            {
                float r = floor(p.y / H);
                if (p.y < RowY(r, H)) r -= 1; else if (p.y >= RowY(r + 1, H)) r += 1;
                float y0 = RowY(r, H), y1 = RowY(r + 1, H), s = p.x + H21(float2(r, 9.1)) * W * 3.0, k = floor(s / W);
                if (s < ColX(k, r, W)) k -= 1; else if (s >= ColX(k + 1, r, W)) k += 1;
                float x0 = ColX(k, r, W), x1 = ColX(k + 1, r, W);
                Stone o; o.id = float2(k, r) + 0.13;
                if (H21(o.id * 1.31 + 4.0) < split)
                {
                    float ym = lerp(y0, y1, 0.4 + 0.2 * H21(o.id + 5.1));
                    if (p.y < ym) { y1 = ym; o.id.y += 0.31; } else { y0 = ym; o.id.y += 0.57; }
                }
                o.hs = float2(x1 - x0, y1 - y0) * 0.5;
                o.q = float2(s, p.y) - float2(x0 + x1, y0 + y1) * 0.5;
                float2 a = abs(o.q) - o.hs + rnd;
                o.d = rnd - length(max(a, 0)) - min(max(a.x, a.y), 0);
                return o;
            }

            // 잉크 줄눈: 굵기가 들쭉날쭉하고 군데군데 끊긴 손그림 선
            half Ink(float d, float2 p, float w, float aa)
            {
                float g = w * (0.45 + 1.0 * VN(p * 1.6 + 2.0));
                g *= lerp(1.0, 0.25, (float)Over(VN(p * 0.8 + 40.0), 0.66, 0.03));
                return (1.0h - Over(d, g, aa)) * (half)saturate(g / aa * 1.4 + 0.35);
            }

            half3 FloorCol(float3 ws)
            {
                float2 p0 = ws.xz; float aa = max(length(fwidth(p0)) * 0.7, 1e-4); half far = (half)saturate(1.6 - aa * 22.0);
                half2 k = SAMPLE_TEXTURE2D(_Ctl, sampler_linear_clamp, (p0 - _CtlRect.xy) * _CtlRect.zw).rg;
                float edge = k.x * 4.0;
                float2 p = p0 + (float2(VN(p0 * 0.5 + 7.3), VN(p0 * 0.5 + 31.1)) - 0.5) * 0.5;   // 손으로 그은 듯 휘게
                float2 q = float2(p.x * _Turn.x - p.y * _Turn.y, p.x * _Turn.y + p.y * _Turn.x);
                Stone s = Stones(q, _Turn.z, _Turn.w, 0.17, 0.32);
                float h = H21(s.id);
                half3 c = h < 0.42 ? _A.rgb : (h < 0.82 ? _B.rgb : _C.rgb);
                c *= 1.0h - 0.055h * Over(VN(p0 * 0.31 + 11.0), 0.56, 0.02 + aa * 0.3);   // 큰 얼룩(옅은 색면)
                // 돌 두께: 위 · 왼쪽 안쪽에 밝은 획, 아래 · 오른쪽에 짙은 띠
                float hi = min(s.hs.y - s.q.y, s.hs.x + s.q.x), lo = min(s.hs.y + s.q.y, s.hs.x - s.q.x);
                c *= 1.0h - 0.10h * (1.0h - Over(lo, 0.13, aa)) * far;
                half st = Over(hi, 0.075, aa) * (1.0h - Over(hi, 0.118, aa)) * Over(VN(p0 * 1.3 + 80.0), 0.42, 0.04) * Over(s.d, 0.07, aa);
                c = lerp(c, c * 1.22h + 0.03h, st * far);
                // 금: 몇 장에만, 위에서 안쪽으로 번개 모양
                float hc = H21(s.id + 2.2);
                if (hc < _PtcInk.z)
                {
                    float y = s.hs.y - s.q.y, len = s.hs.y * (0.7 + 0.8 * h), z = (VN(float2(y * 3.4, h * 40.0)) - 0.5) * 0.5 + (hc * 9.0 - 0.45) * s.hs.x;
                    float w = 0.02 * saturate(1.0 - y / len);
                    c = lerp(c, _Line.rgb, (1.0h - Over(abs(s.q.x - z), w, aa)) * step(0.001, w) * 0.7h * far);
                }
                // 자잘한 흠
                float2 cp = p0 * 1.15; float2 ci = floor(cp); float hp = H21(ci + 60.0);
                float cd = length((frac(cp) - 0.5 - (float2(H21(ci + 1.0), H21(ci + 2.0)) - 0.5) * 0.5) * float2(1.0, 1.7));
                c *= 1.0h - 0.16h * (1.0h - Over(cd, 0.05 + 0.05 * hp, aa)) * step(hp, 0.2) * far;
                half ink = Ink(s.d, p0, 0.05 * _PtcInk.y, aa) * (half)_PtcInk.x;
                c = lerp(c, _Line.rgb, ink);
                // 벽을 따라 도는 테두리 타일: 두 줄 금 사이에 마름모
                float eb = (edge - 1.12) / 0.46;
                if (_Band.a > 0.01h && eb > -0.3 && eb < 1.3)
                {
                    float2 ct = (p0 - _CtlRect.xy) * _CtlRect.zw, px = 0.3 * _CtlRect.zw;
                    float2 g = float2(SAMPLE_TEXTURE2D_LOD(_Ctl, sampler_linear_clamp, ct + float2(px.x, 0), 0).r - SAMPLE_TEXTURE2D_LOD(_Ctl, sampler_linear_clamp, ct - float2(px.x, 0), 0).r, SAMPLE_TEXTURE2D_LOD(_Ctl, sampler_linear_clamp, ct + float2(0, px.y), 0).r - SAMPLE_TEXTURE2D_LOD(_Ctl, sampler_linear_clamp, ct - float2(0, px.y), 0).r);
                    g = normalize(g + 1e-5); float t = dot(p0, float2(-g.y, g.x)) / 0.92, ti = floor(t), u = frac(t) - 0.5, v = eb - 0.5, wob = (VN(p0 * 2.3 + 5.0) - 0.5) * 0.05;
                    half3 bc = _Band.rgb * (0.95h + 0.1h * (half)H21(float2(ti, 4.0)));
                    float dm = abs(u) * 1.5 + abs(v) * 1.25 - 0.36 + wob, ab = aa / 0.46;
                    bc = lerp(bc, _BandHi.rgb, 1.0h - Over(dm, 0.0, ab)); bc = lerp(bc, _Line.rgb, (1.0h - Over(abs(dm), 0.035, ab)) * 0.75h * far);
                    bc = lerp(bc, _Line.rgb, (1.0h - Over(0.5 - abs(u), 0.018, ab * 0.5)) * 0.8h * far);
                    half wear = Over(VN(p0 * 0.9 + 70.0), 0.72, 0.03);   // 군데군데 닳아 없어짐
                    half2 ag = (half2)abs(g); half straight = max(step(min(ag.x, ag.y), 0.07h), step(abs(ag.x - ag.y), 0.07h));   // 모서리를 도는 곳은 무늬 없이 띠만
                    bc = lerp(_Band.rgb, bc, straight);
                    half in1 = Over(eb + wob, 0.0, ab) * (1.0h - Over(eb + wob, 1.0, ab)) * (1.0h - wear);
                    c = lerp(c, bc, in1 * _Band.a);
                    c = lerp(c, _Line.rgb, (1.0h - Over(min(abs(eb + wob), abs(eb + wob - 1.0)), 0.055, ab)) * (1.0h - wear) * _Band.a);
                }
                // 이끼: 벽 가까이 · 줄눈을 따라 몽글한 덩어리
                if (_Moss.a > 0.01h)
                {
                    float mm = VN(p0 * 0.75 + 3.0) * 0.62 + VN(p0 * 2.9) * 0.3 + saturate(1.0 - edge / 1.9) * 0.34 + saturate(1.0 - s.d / 0.2) * 0.1, at = 1.02 - 0.42 * _Moss.a;
                    c = lerp(c, _Moss.rgb * (Over(mm, at + 0.06, 0.015 + aa * 0.4) * 0.26h + 0.74h), Over(mm, at, 0.012 + aa * 0.4));
                }
                // 벽 발치: 붓으로 칠한 듯한 두 겹 그늘
                float e = edge + (VN(p0 * 2.1 + 20.0) - 0.5) * 0.3;
                c *= 1.0h - 0.20h * (1.0h - Over(e, 0.4, aa + 0.01)) - 0.09h * (1.0h - Over(e, 0.78, aa + 0.01));
                return c;
            }

            half3 PlankCol(float2 uv, float3 ws)
            {
                float aa = max(length(fwidth(ws.xz)) * 0.7, 1e-4); half far = (half)saturate(1.6 - aa * 22.0);
                float2 p = uv + (float2(VN(uv * 0.6 + 3.0), VN(uv * 0.6 + 13.0)) - 0.5) * float2(0.1, 0.16);
                Stone s = Stones(p, 0.62, 3.4, 0.05, 0.0);
                float h = H21(s.id);
                half3 c = h < 0.4 ? _A.rgb : (h < 0.8 ? _B.rgb : _C.rgb);
                float gr = VN(float2(p.x * 0.55 + h * 30.0, p.y * 11.0 + h * 9.0));   // 나뭇결
                c *= 1.0h - 0.16h * Over(gr, 0.62, 0.05 + aa) * far;
                c = lerp(c, c * 1.2h, Over(s.hs.y - s.q.y, 0.05, aa) * (1.0h - Over(s.hs.y - s.q.y, 0.085, aa)) * far);
                float2 nl = float2(s.hs.x - abs(s.q.x) - 0.16, abs(s.q.y) - 0.12);
                c = lerp(c, _Line.rgb, (1.0h - Over(length(nl), 0.028, aa)) * far);
                return lerp(c, _Line.rgb, Ink(s.d, uv, 0.045, aa));
            }

            // 벽돌: 색이 조금씩 다른 돌 + 위쪽 밝은 획. 스크래치는 빛을 받은 뒤에 긁음
            half3 WallCol(float2 uv, float3 ws, out Stone s, out half ink, out float h)
            {
                float aa = max(length(fwidth(uv)) * 0.7, 1e-4);
                float2 p = uv + (float2(VN(uv * 0.7 + 5.0), VN(uv * 0.7 + 25.0)) - 0.5) * 0.2;
                s = Stones(p, _Turn.z, _Turn.w, 0.08, 0.0); h = H21(s.id);
                half3 c = h < 0.36 ? _A.rgb : (h < 0.76 ? _B.rgb : _C.rgb);
                float up = s.hs.y - s.q.y;
                c = lerp(c, c * 1.18h + 0.02h, Over(up, 0.05, aa) * (1.0h - Over(up, 0.085, aa)) * Over(VN(uv * 1.7 + 9.0), 0.4, 0.05));
                c *= 1.0h - 0.10h * (1.0h - Over(s.hs.y + s.q.y, 0.09, aa));
                if (H21(s.id + 7.7) < 0.035) c = lerp(_Line.rgb * 1.25h, _Line.rgb, 1.0h - Over(up, 0.14, aa));   // 빠진 벽돌
                c *= lerp(0.84h, 1.05h, (half)saturate(ws.y / 2.8));   // 위로 갈수록 밝게
                float e = ws.y + (VN(uv * 2.0 + 50.0) - 0.5) * 0.34;
                c *= 1.0h - 0.16h * (1.0h - Over(e, 0.32, aa + 0.01));
                if (_Moss.a > 0.01h)
                {
                    float mm = VN(uv * 0.8 + 3.0) * 0.6 + VN(uv * 3.1) * 0.3 + saturate(1.0 - ws.y / 1.5) * 0.34, at = 1.0 - 0.36 * _Moss.a;
                    c = lerp(c, _Moss.rgb * (Over(mm, at + 0.06, 0.015) * 0.26h + 0.74h), Over(mm, at, 0.012 + aa * 0.4));
                }
                ink = Ink(s.d, uv, 0.042, aa);
                // 궁전 띠장식: 벽돌 여섯째 줄(2.2~2.64m)을 따라 도는 마름모
                float fy = (uv.y - 2.2) / 0.44; if (_Band.a > 0.01h && fy > -0.2 && fy < 1.2)
                {
                    float ab = aa / 0.44, wb = (VN(uv * 2.1 + 90.0) - 0.5) * 0.08, u = frac(uv.x / 0.46) - 0.5, v = fy - 0.5 + wb, dm = abs(u) * 2.1 + abs(v) * 2.5 - 0.82;
                    half3 bc = lerp(_BandHi.rgb, _Band.rgb, Over(dm, 0.0, ab)); bc = lerp(bc, _Line.rgb, (1.0h - Over(abs(dm), 0.07, ab)) * 0.8h); bc = lerp(_Band.rgb * 0.8h, bc, Over(length(float2(u, v)), 0.11, ab));
                    if (_PtcWarm > 0.5)   // 이집트 띠장식: 색을 번갈아 칠한 연꽃잎
                    {
                        float pt = abs(u) - 0.45 * sqrt(saturate(1.0 - fy * fy * 0.98)); bc = lerp(frac(floor(uv.x / 0.46) * 0.5) < 0.25 ? _Band.rgb : half3(0.48h, 0.105h, 0.035h), _BandHi.rgb, Over(pt, 0.0, ab)); bc = lerp(bc, _Line.rgb, (1.0h - Over(abs(pt), 0.045, ab)) * 0.8h);
                    }
                    half in1 = Over(v, -0.5, ab) * (1.0h - Over(v, 0.5, ab)), ln = 1.0h - Over(min(abs(v + 0.5), abs(v - 0.5)), 0.05, ab);
                    c = lerp(c, bc, in1); ink = max(ink * (1.0h - in1), ln);
                }
                return c;
            }

            // 스크래치 기법(사용자 지정): 돌마다 방향이 다른 짧은 획을 긁어냄. 빛을 많이 받을수록 촘촘
            half3 Scratch(half3 c, half3 baseC, float2 uv, Stone s, float h, half ink)
            {
                half lum = saturate(Luminance(c) / max(Luminance(baseC), 0.04h) * 0.8h);
                float ang = (h > 0.5 ? 0.62 : -0.62) + (h - 0.5) * 0.5; float2 d = float2(cos(ang), sin(ang)), q = float2(dot(uv, d), dot(uv, float2(-d.y, d.x)));
                const float SP = 0.062, SEG = 0.26;
                float lid = floor(q.y / SP), lf = frac(q.y / SP), sx = q.x / SEG + H21(float2(lid, h * 17.0)) * 7.0, sid = floor(sx), sf = frac(sx);
                float hs = H21(float2(lid, sid) + s.id * 3.17), w = 0.24 * sin(sf * 3.14159), dl = abs(lf - 0.5) * 2.0, aa = max(fwidth(q.y / SP) * 2.0, 1e-4);
                half fade = (half)saturate(1.5 - aa * 1.1);
                half k = (half)((1.0 - smoothstep(w - aa, w + aa, dl)) * step(hs, saturate(lum * 0.95 - 0.28)) * step(0.1, sf) * step(sf, 0.9)) * Over(s.d, 0.09, 0.01) * fade;
                c = lerp(c, c * 1.32h + baseC * 0.1h, k * 0.85h);
                return lerp(c, _Line.rgb, ink);
            }

            // 밝은 면 / 어두운 면 두 톤. 점은 둥근 물건의 경계 좁은 띠에만, 평평한 바닥 · 벽 · 상자와 그림자는 딱 끊긴 선
            half Shade(float4 cs, half x, half sh)
            {
                half round = step(0.0006h, (half)fwidth(x)) * step(_Kind, 0.5) * _Dot;
                half t = x < 0.02h ? 0.5h : (x < 0.28h ? 0.74h : 1.0h - 0.26h * Halftone(cs, saturate((0.32h - x) / 0.04h), 0.0) * round);
                return lerp(0.5h, t, smoothstep(0.44h, 0.56h, sh));
            }

            half4 frag (V i, bool face : SV_IsFrontFace) : SV_Target
            {
                if (_Kind < 0.5) NearFade(i.cs.xy, i.ws, i.uvf.x);
                float left = CutLeft(i.ws, i.an, i.cw); clip(left);
                bool sec = _Kind < 0.5 ? i.cw.z > 5.5 && i.cw.z < 6.5 : i.cw.z > 0.5;   // 단면 덮개: 한 색 + 가장자리 잉크
                if (sec)
                {
                    half3 sb = _Kind < 0.5 ? i.col.rgb * 0.9h : _A.rgb * (i.cw.z > 1.5 ? 0.86h : 1.0h); sb = Tone(sb) * (SampleSH(half3(0, 1, 0)) + 0.30h);   // 잘린 단면은 주변보다 튀지 않게 어둡게
                    if (_Kind > 0.5) sb = lerp(sb, _OutlineColor.rgb, max(Over(abs(i.cw.y), 0.412, 0.008), 1.0h - StepInk(i.ws, i.an, normalize(i.n), i.cw.xy)));
                    return half4(Haze(sb, i.ws, 0), 1);
                }
                if (!face)   // 잘린 속 · 뒷면은 한 색으로 채워 속이 꽉 찬 단면처럼
                {
                    half3 fb = _Kind > 0.5 ? _A.rgb : (left + i.ws.y < 3.6 ? lerp(lerp(half3(0.40, 0.31, 0.60), half3(0.50, 0.35, 0.20), (half)_PtcWarm), i.col.rgb, 0.2h) : i.col.rgb * 0.86h);   // 잘린 물건의 속은 줄무늬 없이 나무 속살 같은 한 색, 잘리지 않은 천의 뒷면은 제 색
                    fb = Tone(fb) * (SampleSH(half3(0, 1, 0)) + 0.34h);
                    if (_Kind > 1.5 && _Kind < 2.5) fb = lerp(_OutlineColor.rgb, fb, min(Over(left, 0.05, 0.008), StepInk(i.ws, i.an, normalize(i.n), i.cw.xy)));
                    return half4(Haze(fb, i.ws, 0), 1);
                }
                float3 n = normalize(i.n), vdir = normalize(GetWorldSpaceViewDir(i.ws));
                if (_Kind < 0.5 && i.cw.z > 0.5 && i.cw.z < 1.5)   // 불꽃: 겉은 붉고, 아래 가운데에 밝은 심이 두 겹(정점 색 r = 높이)
                {
                    float y = pow(abs(i.col.r), 0.4545), q = saturate(dot(n, vdir)) - y * 0.85, fa = max(fwidth(q), 0.01);
                    half wm = (half)_PtcWarm; half3 f = lerp(lerp(half3(1.7, 0.025, 0.055), half3(2.0, 0.42, 0.05), wm), lerp(half3(2.3, 0.36, 0.09), half3(2.4, 1.15, 0.20), wm), Over(q, 0.40, fa)); f = lerp(f, lerp(half3(2.3, 1.15, 0.5), half3(2.4, 2.0, 1.1), wm), Over(q, 0.70, fa));
                    return half4(Haze(f, i.ws, 0.25h), 1);
                }
                half3 b; Stone s = (Stone)0; half ink = 0; float h = 0;
                if (_Kind < 0.5)
                {
                    b = i.col.rgb;
                }
                else if (_Kind < 1.5) b = FloorCol(i.ws) * i.col.rgb;
                else if (_Kind < 2.5) b = WallCol(i.uvf.xy, i.ws, s, ink, h) * i.col.rgb;
                else b = PlankCol(i.uvf.xy, i.ws) * i.col.rgb;
                b = Tone(b);
                // 자리마다 다른 햇빛: 구석은 가라앉고 방 가운데와 창빛 아래로 모임. 벽 · 물건은 위로 갈수록 빛을 더 받아 윤곽이 섬
                bool wal = _Kind > 1.5 && _Kind < 2.5, flr = abs(_Kind - 1.0) < 0.5; half3 tint; half win = WinLight(i.ws.xz, tint) * ((flr || (n.y > 0.6 && i.ws.y < 2.0)) ? 1.0h : 0.0h);
                half sunK = lerp((half)_PtcLit.x, (half)_PtcLit.y, LightMap(i.ws.xz + (wal ? n.xz * 1.3 : 0.0)) * (wal ? 0.6h : 1.0h));
                if (!flr) sunK += 0.15h * (half)saturate(i.ws.y / 3.0) + 0.20h * (half)smoothstep(0.55, 0.75, n.y);
                sunK += win * (half)_PtcInk.w; b *= lerp(half3(1, 1, 1), tint, win);

                Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half lit = Shade(i.cs, saturate(dot(n, ml.direction)), ml.shadowAttenuation);
                if (_Kind < 0.5) b *= 1.0h + 0.09h * step(0.72h, (half)n.y);   // 조형물 윗면은 조금 밝게
                half3 c = SampleSH(n) * b + b * ml.color * (lit * sunK);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                float wob = VN(i.ws.xz * 0.9 + i.ws.y * 0.7 + 60.0);
                uint cnt = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(cnt)
                    Light l = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
                    // 등불 빛: 실제 감쇠(1/거리²)는 2m만 떨어져도 사라져서, 닿는 거리 안에서 고르게 옅어지는 두 겹으로 다시 계산. 바닥은 벽 가까이만(싸우는 자리가 붉으면 붉은 예고와 헷갈림)
                    float rel = length(_AdditionalLightsPosition[lightIndex].xyz - i.ws) * sqrt(abs(_AdditionalLightsAttenuation[lightIndex].x)); half mx = max(max(l.color.r, max(l.color.g, l.color.b)), 0.001h); half3 hue = l.color / mx; bool red = hue.r > hue.b * 1.5h;
                    float u = 1.0 - rel / max((red ? _PtcLamp.x : _PtcLamp.w) * (flr ? 0.55 : 1.0), 0.05) + (wob - 0.5) * 0.16; half nl = (half)saturate(dot(n, l.direction) * 0.75 + 0.25);
                    half on = (half)(0.55 * smoothstep(0.0, 0.62, u) + 0.20 * smoothstep(0.26, 0.36, u) + 0.25 * smoothstep(0.56, 0.68, u)) * smoothstep(0.05h, 0.5h, nl) * l.shadowAttenuation;
                    c = c * lerp(1.0h, lerp(1.0h, hue, (half)_PtcLamp.z), on) + (b * 0.55h + Luminance(b) * 0.6h) * hue * (mx * on * (half)_PtcLamp.y);   // 색 있는 빛은 바탕을 그 색 쪽으로 물들임(붉은 횃불빛이 분홍으로 뜨지 않게)
                LIGHT_LOOP_END
                #endif
                if (_Kind > 1.5 && _Kind < 2.5) c = Scratch(c, b, i.uvf.xy, s, h, ink);
                half fres = 1.0h - saturate(dot(n, vdir));
                if (_Kind < 0.5) c += b * smoothstep(0.62h, 0.68h, fres) * 0.22h * lit;   // 조형물: 딱 끊긴 얇은 테 빛
                c = lerp(c, i.col.rgb * 2.1h, i.col.a);
                c = lerp(_OutlineColor.rgb, c, max(Over(left, 0.045, 0.008), (half)step(0.5, abs(n.y))));
                if (_Kind > 1.5 && _Kind < 2.5) c = lerp(_OutlineColor.rgb, c, StepInk(i.ws, i.an, n, i.cw.xy));   // 잘린 자리의 잉크 선(옆면에만)
                return half4(Haze(c, i.ws, i.col.a * 0.3h), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float2 f : TEXCOORD0; float3 ws : TEXCOORD1; nointerpolation float3 an : TEXCOORD2; };
            V vert (A i)
            {
                V o; o.f = float2(1, step(2.5, i.x.w) * step(i.x.w, 3.5)); o.ws = 0; o.an = float3(Anchor(i.an).xz, i.x.w);
                if (_Kind > 0.5 || i.x.x <= 0.0) { o.cs = float4(0, 0, -2, 1); return o; }   // 테두리 없는 면은 한 점으로 접어 버림
                float3 ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x);
                ws += normalize(TransformObjectToWorldNormal(OutN(i.n, i.uv))) * i.x.x * 1.2 * clamp(length(_WorldSpaceCameraPos - ws) / 6.0, 0.75, 2.4);
                o.cs = TransformWorldToHClip(ws);
                o.ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x);   // 부풀리기 전 자리로 잘라야 걷힌 물건의 테두리만 남지 않음
                return o;
            }
            half4 frag (V i) : SV_Target { NearFade(i.cs.xy, i.ws, i.f.y); clip(CutLeft(i.ws, i.an.xy, float3(0, 0, i.an.z)) - 0.01); return half4(Haze(_OutlineColor.rgb, i.ws, 0), 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert (A i) : SV_POSITION
            {
                float3 ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x), nw = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
                #else
                float3 ld = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nw, ld)));
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 cw : TEXCOORD2; nointerpolation float2 an : TEXCOORD3; };
            V vert (A i) { V o; o.ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x); Section(o.ws, i.x, Anchor(i.an).xz, i.uv); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.cw = i.x.xzw; o.an = Anchor(i.an).xz; return o; }
            half4 frag (V i) : SV_Target { clip(CutLeft(i.ws, i.an, i.cw)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float3 cw : TEXCOORD2; nointerpolation float2 an : TEXCOORD3; };
            V vert (A i) { V o; o.ws = Sway(TransformObjectToWorld(i.pos.xyz), i.x); Section(o.ws, i.x, Anchor(i.an).xz, i.uv); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.cw = i.x.xzw; o.an = Anchor(i.an).xz; return o; }
            half4 frag (V i) : SV_Target { clip(CutLeft(i.ws, i.an, i.cw)); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

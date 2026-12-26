// 패투캐 2스테이지 뒷배경: 태양신의 피라미드 안쪽(카메라 시선으로 그림).
// 네모난 큰 벽에 뚫린 사다리꼴 문 너머로 황금빛 하늘 · 해 · 피라미드 · 모래 언덕이 보이고, 벽 위로는 돌벽이 비스듬히 모여 꼭대기의 천창에 닿음.
// 시선이 벽에 닿는 곳을 식으로 구해서 그리므로 걸으면 진짜 건물처럼 시차가 생김. 바깥 풍경은 방향만으로 그려 아무리 걸어도 다가오지 않음.
#ifndef PTC_TOMB_INCLUDED
#define PTC_TOMB_INCLUDED

#include "PtcDome.hlsl"
float _PtcEcl;       // 일식 · 결투(0~1): 하늘과 벽이 보랏빛으로 어두워짐
float4 _PtcGod;      // 보스의 신전 광장: x 켜짐(북쪽 벽이 크게 트이고 해가 한가운데), y 저녁놀(세트)
float _PtcSkyOpen;   // 0 천장이 덮임, 1 천장이 무너져 하늘이 보임(보스 2페이즈)

#define TWH 26.0     // 곧은 벽의 높이(반쪽 너비 80 기준)
#define TPH 92.0     // 그 위로 모이는 피라미드의 높이
#define TBAY 32.0    // 문 하나의 칸 너비
static const half3 T_STONE = DS3(201, 156, 98), T_STONE2 = DS3(166, 121, 72), T_DARK = DS3(108, 74, 44), T_IVORY = DS3(244, 226, 188), T_TEAL = DS3(58, 158, 150), T_CLAY = DS3(190, 88, 52), T_GOLD = DS3(255, 200, 84), T_INK = DS3(74, 48, 34);

float TBox(float2 p, float2 h) { float2 d = abs(p) - h; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0); }
// 벽화 그림(-1~1 상자): 0 해, 1 앙크, 2 눈, 3 고양이, 4 풍뎅이. 음수면 그림 안쪽
float TIcon(float2 p, float id)
{
    float ax = abs(p.x);
    if (id < 0.5) { float r = length(p), a = abs(frac(atan2(p.x, p.y) * 1.2732395) - 0.5); return min(r - 0.44, max(max(0.56 - r, r - 0.98), (a - 0.30 + (r - 0.56) * 0.40) * r * 0.785)); }
    if (id < 1.5) return min(abs(length(float2(p.x, (p.y - 0.46) * 0.86)) - 0.30) - 0.11, min(TBox(p + float2(0, 0.42), float2(0.12, 0.54)), TBox(p + float2(0, 0.02), float2(0.46, 0.11))));
    if (id < 2.5)
    {
        float2 q = p - float2(0, 0.14); float l = max(length(q + float2(0, 0.62)) - 0.96, length(q - float2(0, 0.62)) - 0.96), d = min(abs(l) - 0.07, length(q) - 0.21);
        d = min(d, max(abs(length(p - float2(0, -0.58)) - 1.28) - 0.07, 0.36 - p.y)); float2 a = p - float2(-0.12, -0.18), b = float2(-0.14, -0.62); return min(d, length(a - b * saturate(dot(a, b) / dot(b, b))) - 0.07);
    }
    if (id < 3.5)
    {
        float hd = length((p - float2(0, 0.40)) * float2(1.0, 1.14)) - 0.33, ear = max(max(p.y - 0.98 + (ax - 0.27) * 0.9 * sign(ax - 0.27) * 2.2, 0.5 - p.y), abs(ax - 0.27) - 0.17), bd = max(length((p + float2(0, 0.46)) * float2(1.0, 0.72)) - 0.52, -0.92 - p.y);
        float d = min(min(hd, ear), bd); return max(d, -min(length(float2(ax - 0.13, p.y - 0.42)) - 0.05, max(ax - 0.035, abs(p.y + 0.62) - 0.24)));
    }
    float d2 = min(length((p + float2(0, 0.10)) * float2(1.15, 0.86)) - 0.50, length(p - float2(0, 0.56)) - 0.21); float lg = 1e3;
    for (int k = 0; k < 3; k++) lg = min(lg, max(abs(p.y - 0.26 + k * 0.32 - (ax - 0.45) * 0.42 * (1.0 - k)) - 0.055, max(ax - 0.92, 0.3 - ax)));
    return max(min(d2, lg), -max(ax - 0.03, abs(p.y + 0.12) - 0.42));
}
half3 TIconCol(float h) { return h < 0.34 ? T_TEAL : (h < 0.62 ? T_CLAY : (h < 0.82 ? T_IVORY : T_GOLD)); }

// 돌 줄: 큰 네모돌을 어긋나게 쌓음. s = (벽을 따라, 위로)
half3 TStones(half3 c, float2 s, float H, float W, float aa)
{
    float r = floor(s.y / H), u = s.x / W + frac(r * 0.5) + Dh(float2(r, 3.0)) * 0.3; half h = (half)Dh(float2(floor(u), r)); c *= 0.94h + 0.12h * h;
    float d = min(min(frac(u), 1.0 - frac(u)) * W, min(frac(s.y / H), 1.0 - frac(s.y / H)) * H); c = lerp(c, T_INK, Ln(d, 0.075, aa) * 0.42h);
    return lerp(c, c * 1.16h, Ln(frac(s.y / H) * H - H + 0.42, 0.06, aa) * 0.5h);
}

// 바깥 사막
half3 Desert(float3 rd, float aa)
{
    float az = atan2(rd.x, rd.z), el = rd.y / max(length(rd.xz), 1e-3);
    half3 c = lerp(DS3(255, 226, 150), DS3(255, 186, 88), (half)smoothstep(0.02, 0.30, el)); c = lerp(c, DS3(226, 128, 74), (half)smoothstep(0.26, 1.2, el));
    // 해: 출발할 때 바라보는 북쪽에서 조금 오른쪽. 딱 끊긴 세 겹의 원
    float2 sq = float2((az - 0.26 * (1.0 - _PtcGod.x)) * cos(atan(el)), el - 0.20 - 0.09 * _PtcGod.x); float sd = length(sq);
    if (_PtcGod.x > 0.5)
    {
        c = lerp(c, lerp(DS3(255, 128, 56), DS3(132, 34, 58), (half)smoothstep(0.02, 0.62, el)), 0.94h * (half)_PtcGod.y);
        c *= lerp(half3(1.0, 0.90, 0.66), half3(1, 1, 1), (half)_PtcGod.y);
        float ry = abs(frac(atan2(sq.x, sq.y) * 2.8647890 + _Time.y * 0.012) - 0.5); c *= 1.0h + 0.16h * Ov(ry, 0.25, 0.02) * (half)smoothstep(1.3, 0.2, sd); sd *= 0.56;   // 해에서 뻗는 넓은 빛살 · 두 배 큰 해
    }
    c = lerp(c, half3(1.0, 0.86, 0.50) * lerp(half3(1, 1, 1), half3(1.0, 0.52, 0.42), (half)_PtcGod.y), (1.0h - Ov(sd, 0.21, aa)) * 0.35h); c = lerp(c, half3(1.0, 0.90, 0.58) * lerp(half3(1, 1, 1), half3(1.0, 0.62, 0.42), (half)_PtcGod.y), (1.0h - Ov(sd, 0.145, aa)) * 0.55h); c = lerp(c, lerp(half3(1.25, 1.16, 0.92), half3(1.25, 0.86, 0.40), (half)_PtcGod.y), 1.0h - Ov(sd, 0.088, aa));
    if (_PtcGod.z > 0.5)   // 라메스: 해가 막 떠오르는 새벽. 지평선만 금빛이고 위는 별이 뜬 남색이라 황금 거신이 또렷이 드러남
    {
        half3 n = lerp(DS3(255, 176, 84), DS3(214, 92, 92), (half)smoothstep(0.02, 0.20, el)); n = lerp(n, DS3(86, 56, 132), (half)smoothstep(0.16, 0.42, el)); n = lerp(n, DS3(26, 34, 92), (half)smoothstep(0.40, 0.95, el));
        float2 sg = float2(az * 26.0, el * 26.0), si = floor(sg), so = frac(sg) - 0.5 - (float2(Dh(si), Dh(si + 7.3)) - 0.5) * 0.7; float sr = 0.05 + 0.09 * Dh(si + 3.1); half st = (half)(step(0.55, Dh(si + 1.7)) * (1.0 - smoothstep(sr, sr + 26.0 * aa + 0.02, abs(so.x) + abs(so.y))));
        n += half3(1.0, 0.92, 0.7) * st * (half)smoothstep(0.22, 0.5, el) * (0.75h + 0.25h * (half)sin(_Time.y * 1.7 + Dh(si) * 40.0)); float vr = abs(frac(atan2(az, el - 0.42) * 3.8197186 + _Time.y * 0.01) - 0.5); n *= 1.0h + 0.10h * Ov(vr, 0.25, 0.02);
        c = lerp(c, n, 0.96h); 
    }
    // 구름 몇 줄
    float cl = Dn(float2(az * 7.0 + _Time.y * 0.01, el * 46.0)); c = lerp(c, half3(1.0, 0.95, 0.80), (half)smoothstep(0.66, 0.70, cl) * (half)smoothstep(0.10, 0.2, el) * (half)smoothstep(0.62, 0.42, el) * 0.55h);
    // 멀고 가까운 피라미드 두 줄: 빛 받는 면과 그늘진 면
    for (int i = 0; i < 2; i++)
    {
        float n = i == 0 ? 9.0 : 6.0, k = az / 6.2831853 * n + 0.5 + i * 0.23, id = fmod(floor(k) + n, n) + i * 20.0, per = 6.2831853 / n, x = (frac(k) - 0.5) * per - (Dh(float2(id, 5.0)) - 0.5) * per * 0.35;
        float h = (i == 0 ? 0.085 : 0.15) * (0.75 + 0.5 * Dh(float2(id, 2.0))), w = h * 1.32, e = el - (h - abs(x) * h / w); half in1 = 1.0h - Ov(e, 0.0, aa); if (in1 <= 0.0h) continue;
        half lit = (half)step(x, (h - el) * 0.34); half3 b = lerp(DS3(176, 116, 68), DS3(238, 186, 112), lit); b = lerp(b, b * 0.90h, (half)step(0.5, frac(el / 0.022)) * 0.6h);
        c = lerp(c, lerp(b, DS3(255, 206, 128), i == 0 ? 0.42h : 0.08h), in1);
    }
    // 모래 언덕 두 겹
    float d1 = 0.030 + 0.012 * sin(az * 5.0 + 1.0) + 0.006 * sin(az * 13.0), d2 = 0.004 + 0.011 * sin(az * 7.0 + 3.0) + 0.006 * sin(az * 17.0 + 1.0);
    c = lerp(DS3(243, 198, 126), c, Ov(el, d1, aa)); return lerp(DS3(222, 168, 98), c, Ov(el, d2, aa));
}

// ro에서 rd로 본 피라미드 안쪽
half3 TombColor(float3 ro, float3 rd)
{
    float k = max(_PtcDome.z, 1.0) / 80.0, pix = length(fwidth(rd)) * 0.7 + 1e-5; float3 o = float3(ro.x - _PtcDome.x, ro.y - _PtcDome.w, ro.z - _PtcDome.y) / k;
    float2 ad = max(abs(rd.xz), 1e-5), tt = (80.0 - o.xz * sign(rd.xz)) / ad; float t = min(tt.x, tt.y); bool ex = tt.x < tt.y; float3 p = o + rd * t; bool wall = p.y < TWH; float side = ex ? (rd.x > 0 ? 1.0 : 3.0) : (rd.z > 0 ? 0.0 : 2.0);
    if (!wall)
    {
        // 비스듬한 네 면 가운데 가장 먼저 닿는 면
        float a = 1.0 - (o.y - TWH) / TPH, b = rd.y / TPH; float4 q = float4(a - o.z / 80.0, a - o.x / 80.0, a + o.z / 80.0, a + o.x / 80.0), v = float4(rd.z / 80.0 + b, rd.x / 80.0 + b, -rd.z / 80.0 + b, -rd.x / 80.0 + b);
        t = 1e6; for (int i = 0; i < 4; i++) if (v[i] > 1e-5 && q[i] / v[i] < t) { t = q[i] / v[i]; side = i; } p = o + rd * t;
    }
    float u = side < 0.5 ? p.x : side < 1.5 ? -p.z : side < 2.5 ? -p.x : p.z; float2 on = side < 0.5 ? float2(0, 1) : side < 1.5 ? float2(1, 0) : side < 2.5 ? float2(0, -1) : float2(-1, 0), al = float2(on.y, -on.x);
    half3 c; half open = 0, sil = 0; half3 g = 0; float fy = saturate((p.y - TWH) / TPH);
    if (wall)
    {
        float cs = max(dot(rd.xz, on), 0.12), aa = pix * t / cs; float bay = floor((u + 80.0) / TBAY), f = u + 80.0 - (bay + 0.5) * TBAY; float2 q = float2(f, p.y), sh = float2(dot(rd.xz, al), rd.y) / cs; float h = Dh(float2(bay, side + 1.0));
        c = TStones(lerp(T_STONE2, T_STONE, (half)saturate(p.y / 20.0)), float2(u, p.y), 2.6, 5.4, aa);
        // 문 사이의 벽기둥: 칠한 띠와 큰 벽화
        float xl = abs(f) - 16.0, ps = Dh(float2(f > 0 ? bay : bay - 1.0, side * 3.0 + 2.0)), px = f > 0 ? f - 16.0 : f + 16.0;
        if (xl > -5.2 && p.y < 22.6)
        {
            half3 b = lerp(T_STONE, T_IVORY, 0.34h); float ic = TIcon(float2(px, p.y - 11.6) / 3.7, floor(ps * 4.999)) * 3.7; b = lerp(TIconCol(frac(ps * 7.7)), b, Ov(ic, 0.0, aa)); b = lerp(b, T_INK, Ln(ic, 0.10, aa) * 0.8h);
            float bn = p.y - 17.2; if (bn > 0.0 && bn < 3.6) { float bi = floor(bn / 0.9); b = bi < 0.5 ? T_CLAY : bi < 1.5 ? T_GOLD : bi < 2.5 ? T_TEAL : T_IVORY; b = lerp(b, T_INK, Ln(frac(bn / 0.9) * 0.9 - 0.45, 0.0, aa)); b = lerp(b, T_INK, Ln(min(frac(bn / 0.9), 1.0 - frac(bn / 0.9)) * 0.9, 0.07, aa) * 0.7h); }
            if (p.y < 6.0) b = lerp(T_TEAL, T_IVORY, Ov(abs(frac(px / 1.7 + 0.5) - 0.5) * 1.7 - 0.62 * sqrt(saturate(1.0 - p.y / 6.0)), 0.0, aa) * 0.9h);
            c = lerp(b, c, Ov(-5.0 - xl, 0.0, aa)); c = lerp(c, T_INK, Ln(xl + 5.0, 0.12, aa) * 0.8h); sil = (half)smoothstep(-5.4, -4.6, xl) * 0.55h; if (ic < 0.0) sil *= 0.45h;
        }
        // 사다리꼴 문: 상아색 틀 · 두께 · 바깥 풍경
        float hw = 8.4 - p.y * 0.105, d = max(abs(f) - hw, p.y - 17.2); c = lerp(T_IVORY, c, Ov(d, 1.15, aa)); c = lerp(c, T_INK, max(Ln(d - 1.15, 0.10, aa), Ln(d - 0.55, 0.05, aa) * 0.6h) * 0.85h);
        // 문 위의 날개 달린 해와 처마
        if (p.y > 17.6 && p.y < 23.4 && abs(f) < 11.0)
        {
            float2 w = float2(abs(f), p.y - 20.4); float wing = max(max(abs(w.y - w.x * 0.045) - lerp(1.25, 0.35, saturate(w.x / 9.4)), w.x - 9.4), 0.9 - w.x); half3 wc = frac(w.x / 1.5) < 0.5 ? T_TEAL : T_IVORY; wc = w.y > 0.28 ? T_CLAY : wc;
            c = lerp(wc, c, Ov(wing, 0.0, aa)); c = lerp(c, T_INK, Ln(wing, 0.10, aa) * 0.85h); float dc = length(w) - 1.35; c = lerp(T_GOLD, c, Ov(dc, 0.0, aa)); c = lerp(c, T_INK, Ln(dc, 0.10, aa) * 0.85h); g += T_GOLD * (half)exp(-max(dc, 0.0) * 1.4) * 0.10h;
        }
        if (p.y > 23.4) { float fx = frac(u / 2.0) - 0.5, yy = (p.y - 23.4) / 2.6; half3 b = frac(floor(u / 2.0) * 0.5) < 0.25 ? T_TEAL : T_CLAY; b = lerp(b, T_IVORY, Ov(abs(fx) - 0.42 * sqrt(saturate(1.0 - yy * yy)), 0.0, aa * 0.5)); c = lerp(b, T_INK, max(Ln(p.y - 23.4, 0.10, aa), Ln(p.y - 25.9, 0.12, aa)) * 0.85h); sil = max(sil, 0.35h); }
        float2 q1 = q + sh * 3.2; float d1 = max(abs(q1.x) - (8.4 - q1.y * 0.105), q1.y - 17.2); open = (1.0h - Ov(d, 0.0, aa)) * (1.0h - Ov(d1, 0.0, aa));
        half3 jb = lerp(T_STONE2 * 0.72h, T_STONE, (half)step(17.2, q1.y) * 0.25h + (half)step(0.0, q1.x) * 0.35h); c = lerp(lerp(jb, Desert(rd, pix), open), c, Ov(d, 0.0, aa)); c = lerp(c, T_INK, Ln(d, 0.12, aa) * 0.85h);
        g += T_GOLD * 0.20h * (half)exp(-max(d, 0.0) * 0.34) * (1.0h - open);   // 문에서 번져 나오는 빛
    }
    else
    {
        float cs = max(dot(rd, normalize(float3(on.x * TPH, 80.0, on.y * TPH))), 0.12), aa = pix * t / cs, s = fy * 122.0, w = 80.0 * (1.0 - fy);
        c = TStones(lerp(T_STONE2, T_STONE2 * 0.62h, (half)saturate(fy * 1.6)), float2(u, s), 3.4, 7.2, aa);
        // 비스듬한 벽을 도는 벽화 두 띠
        for (int i = 0; i < 2; i++)
        {
            float s0 = i == 0 ? 15.0 : 47.0, hh = i == 0 ? 7.0 : 5.0, y = s - s0; if (abs(y) > hh + 1.4) continue; float iw = hh * 2.1, ix = floor(u / iw + 0.5), hs = Dh(float2(ix + i * 9.0, side + 11.0)); float2 iq = float2(u - ix * iw, y) / (hh * 0.84);
            half3 b = i == 0 ? lerp(T_STONE, T_IVORY, 0.42h) : lerp(T_TEAL, T_DARK, 0.45h); float ic = TIcon(iq, i == 0 ? floor(hs * 4.999) : 0.0) * hh * 0.84; b = lerp(i == 0 ? TIconCol(frac(hs * 5.3)) : T_GOLD, b, Ov(ic, 0.0, aa)); b = lerp(b, T_INK, Ln(ic, 0.12, aa) * 0.8h);
            float ed = abs(y) - hh; b = lerp(b, i == 0 ? T_TEAL : T_GOLD, Ov(ed, 0.0, aa)); c = lerp(b, c, Ov(ed, 1.0, aa)); c = lerp(c, T_INK, max(Ln(ed, 0.10, aa), Ln(ed - 1.0, 0.12, aa)) * 0.8h);
        }
        c = lerp(c, T_IVORY * 0.9h, (1.0h - Ov(w - abs(u), 1.3, aa)) * 0.8h); c = lerp(c, T_INK, Ln(w - abs(u) - 1.3, 0.10, aa) * 0.8h); sil = (half)smoothstep(3.0, 0.4, w - abs(u)) * 0.3h;
        // 꼭대기의 천창 / 무너진 천장
        float top = 0.905 - _PtcSkyOpen * (0.86 + 0.16 * (Dn(float2(u * 0.10 + side * 7.0, 2.0)) - 0.5) + 0.05 * (Dn(float2(u * 0.5, 9.0)) - 0.5)); half hole = Ov(fy, top, aa / 122.0);
        half3 sky = _PtcSkyOpen > 0.01 ? Desert(rd, pix) : half3(1.25, 1.10, 0.76); c = lerp(c, T_INK, Ln((fy - top) * 122.0, 0.35, aa) * 0.8h); c = lerp(c, sky, hole); open = hole; g += T_GOLD * 0.35h * (half)exp(-max(top - fy, 0.0) * 9.0) * (1.0h - hole);
    }
    if (_PtcGod.x > 0.5)
    {
        c *= lerp(0.58h, 1.0h, open);
        if (side < 0.5)   // 북쪽: 벽과 비스듬한 천장까지 크게 트인 창
        {
            float aa = pix * t * 1.8, d = max(abs(u) - (47.0 - p.y * 0.36), p.y - 66.0); half3 fr = d < 1.4 ? T_IVORY : d < 2.8 ? T_GOLD : d < 4.6 ? T_TEAL : T_CLAY; c = lerp(fr * 0.7h, c, Ov(d, 6.0, aa));
            c = lerp(c, T_INK, max(max(Ln(d - 6.0, 0.14, aa), Ln(d - 4.6, 0.10, aa)), max(Ln(d - 2.8, 0.10, aa), Ln(d - 1.4, 0.10, aa))) * 0.8h); half o1 = 1.0h - Ov(d, 0.0, aa); c = lerp(c, Desert(rd, pix), o1); open = max(open * (half)step(6.0, d), o1); sil *= 1.0h - o1; g *= 1.0h - o1; c = lerp(c, T_INK, Ln(d, 0.16, aa) * 0.85h);
        }
    }
    c *= lerp(1.0h, 0.42h, _PtcMood); c = lerp(c, dot(c, half3(0.3h, 0.59h, 0.11h)) * half3(0.44h, 0.36h, 0.78h), (half)_PtcEcl * 0.86h); g *= 1.0h - 0.7h * (half)_PtcEcl;
    float y = p.y * k + _PtcDome.w; half fg = HazeAt(t * k, y); fg *= 1.0h - 0.86h * open;   // 문 너머의 환한 풍경은 안개를 더 뚫고 보임
    fg *= 1.0h - 0.75h * (half)_PtcGod.x * open;   // 신전 광장의 하늘은 안개에 바래지 않음
    return lerp(c, HazeCol(y) * (1.0h - (half)_PtcDomeK.y * sil), fg) + g * fg * lerp(1.0h, 0.5h, _PtcMood);
}

// 모래 바다: 바람에 쓸린 언덕을 평평한 두 색과 밝은 능선으로 그림(물처럼 보이지 않게 반짝임 · 움직임이 없음)
half3 SandSea(float2 p)
{
    float aa = max(length(fwidth(p)) * 0.7, 1e-4), n1 = FgN(p * 0.045), w = dot(p, float2(0.35, 0.94)) * 0.080 + n1 * 2.8 + FgN(p * 0.13 + 7.0) * 0.45, t = frac(w), wa = max(fwidth(w), 1e-4), m = FgN(p * 0.05 + 31.0);
    if (wa > 0.4) wa = 0.4; half on = (half)smoothstep(0.30, 0.48, m), shd = (half)(smoothstep(0.66 - wa, 0.66 + wa, t) * (1.0 - smoothstep(0.93, 1.0, t))) * on, hi = (half)(smoothstep(0.55 - wa, 0.55 + wa, t) * (1.0 - smoothstep(0.66 - wa, 0.66 + wa, t))) * on;
    half3 c = lerp(DS3(216, 170, 106), DS3(204, 156, 94), (half)smoothstep(0.52, 0.56, FgN(p * 0.09 + 50.0))); c = lerp(c, DS3(168, 120, 70), shd); c = lerp(c, DS3(240, 204, 142), hi * 0.8h);
    float rp = sin((w * 21.0 + FgN(p * 0.6) * 1.6) * 3.14159); half fade = (half)saturate(1.4 - aa * 14.0); return lerp(c, c * 0.90h, (half)smoothstep(0.80, 0.94, rp) * fade * (1.0h - shd));
}
#endif

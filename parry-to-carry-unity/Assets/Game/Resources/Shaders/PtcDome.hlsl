// 패투캐 돔 궁전의 안쪽(카메라 시선으로 그림).
// 안개 낭떠러지를 두른 둥근 벽(회랑 · 난간 · 큰 색유리창 · 띠장식) + 그 위의 돔(창 고리 · 갈비 · 별 박힌 격자 · 달 고리 · 밤하늘 · 천창).
// 시선이 벽에 닿는 곳을 식으로 구해서 그리므로 걸으면 진짜 건물처럼 시차가 생기고, 파인 곳(창 · 격자)도 깊이만큼 어긋나 보임.
#ifndef PTC_DOME_INCLUDED
#define PTC_DOME_INCLUDED

#include "PtcFog.hlsl"
float4 _PtcDome;   // xy 가운데(xz), z 반지름(m), w 벽 밑동의 높이
float4 _PtcDomeK;  // 안개 너머로 비치는 정도: x 창빛, y 벽기둥 · 갈비의 그림자
half _PtcMood;     // 보스 연출의 어두운 분위기(0~1)
float4 _PtcTone;   // 지도 바탕색의 짙기 · 밝기(PtcMap과 같은 값) · z 돔의 밝기(섬보다 가라앉혀 창과 등불이 돋보이게)

#define DS3(r, g, b) pow(abs(half3(r, g, b) / 255.0h), 2.2h)
static const half3 D_STONE = DS3(123, 133, 227), D_STONE2 = DS3(101, 111, 211), D_TRIM = DS3(176, 188, 252), D_LINE = DS3(56, 62, 158), D_DEEP = DS3(50, 54, 151);
static const half3 D_ICE = DS3(196, 232, 255), D_BLUE = DS3(112, 164, 255), D_VIO = DS3(166, 128, 255), D_LAMP = DS3(226, 236, 255);
static const half3 D_FIRE0 = DS3(238, 30, 40);
#define D_FIRE lerp(D_FIRE0, DS3(255, 146, 48), (half)_PtcWarm)
static const half3 D_VLO = DS3(98, 109, 214), D_VHI = DS3(62, 68, 177), D_NIGHT = DS3(37, 40, 134), D_NIGHT2 = DS3(73, 83, 201);
// 빛나는 것: 나중에 걸리는 짙기 조절을 미리 거꾸로 걸어 제 밝기를 지킴
half3 Em(half3 c) { return _PtcTone.x > 0.01 ? pow(abs(c) / (_PtcTone.y * _PtcTone.z), 1.0 / _PtcTone.x) : c; }
#define DBW 20.944   // 칸 하나(24칸)의 너비(반지름 80 기준)
#define DH0 33.6     // 벽 높이
#define DHD 52.8     // 돔 높이

float Dh(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Dn(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(Dh(i), Dh(i + float2(1, 0)), f.x), lerp(Dh(i + float2(0, 1)), Dh(i + 1), f.x), f.y); }
half Ov(float x, float at, float aa) { return (half)smoothstep(at - aa, at + aa, x); }
half Ln(float d, float w, float aa) { return (1.0h - Ov(abs(d), w, aa)) * (half)saturate(w / aa * 1.6 + 0.15); }   // 멀어서 가늘어진 선은 옅게
float DArch(float2 p, float w, float s) { return p.y > s ? length(float2(p.x, p.y - s)) - w : abs(p.x) - w; }
float DOgive(float2 p, float w, float s) { return p.y > s ? length(float2(abs(p.x) + w * 0.55, p.y - s)) - w * 1.55 : abs(p.x) - w; }

// 색유리: 세 갈래 창살 + 위쪽 장미창. 아래는 보라, 가운데는 파랑, 위는 얼음빛
half3 DGlass(float2 q, float w, float s, float y0, float aa, float seed)
{
    float2 rc = float2(q.x, q.y - s - w * 0.30); float rr = length(rc), R = w * 0.60; half3 c; float ld;
    if (rr < R + 0.3)
    {
        float a = atan2(rc.x, rc.y) / 6.2831853 * 8.0, f = frac(a) - 0.5, sp = (0.5 - abs(f)) * 0.7854 * rr;
        c = rr < R * 0.4 ? D_ICE * 1.25h : (rr < R ? lerp(D_BLUE, D_VIO, (half)step(0.5, frac(floor(a) * 0.5))) * 1.15h : D_VIO);
        ld = min(abs(rr - R), abs(rr - R * 0.4)); if (rr > R * 0.4 && rr < R) ld = min(ld, sp);
    }
    else
    {
        float cw = w / 1.5, cx = q.x / cw + 1.5, ry = (q.y - y0) / 2.6, ci = floor(cx), ri = floor(ry + 0.5 * frac(ci * 0.5) * 2.0);
        float h = Dh(float2(ci + seed * 7.0, ri)), k = saturate((q.y - y0) / (s + w - y0));
        c = k < 0.5 ? lerp(D_VIO, D_BLUE, (half)(k * 2.0)) : lerp(D_BLUE, D_ICE, (half)(k * 2.0 - 1.0)); c *= 0.92h + 0.36h * (half)h;
        ld = min(min(frac(cx), 1.0 - frac(cx)) * cw, abs(frac(ry + 0.5 * frac(ci * 0.5) * 2.0 + 0.5) - 0.5) * 2.6 + 0.05);
    }
    return lerp(c, D_DEEP, Ln(ld, 0.13, aa) * 0.85h);
}

// 둥근 벽. f = 칸 안의 자리(-0.5~0.5), y = 밑동에서 잰 높이, sh = 1m 파일 때 시선이 밀리는 거리
half3 DWall(float bay, float f, float y, float2 sh, float2 aa)
{
    float x = f * DBW, e = max(aa.x, aa.y);
    half3 c = lerp(D_STONE2, D_STONE, (half)saturate(y / 26.0));
    c *= 1.0h - 0.10h * Ln(frac(y / 2.35) * 2.35 - 1.17, 0.07, aa.y);
    // 1층 회랑: 칸마다 아치 셋, 안쪽에 등불
    if (y < 9.6)
    {
        float k3 = f * 3.0 + 0.5, x3 = (frac(k3) - 0.5) * DBW / 3.0; float2 q = float2(x3, y);
        float d = max(DArch(q, 2.35, 5.1), 1.3 - y);
        half3 tr = D_TRIM * (y > 5.1 ? 0.94h + 0.10h * (half)step(0.5, frac(atan2(x3, y - 5.1) * 2.23)) : 0.98h);
        c = lerp(tr, c, Ov(d, 0.62, e)); c = lerp(c, D_LINE, Ln(d - 0.62, 0.07, e) * 0.75h);
        float2 q1 = q + sh * 1.1, q2 = q + sh * 5.0, q3 = q + sh * 2.6 - float2(0, 5.0);
        float d1 = max(DArch(q1, 2.35, 5.1), 1.3 - q1.y);
        half3 ic = lerp(D_VIO * 0.42h, D_DEEP, (half)saturate((q2.y - 1.0) / 7.0));
        ic = lerp(ic, D_BLUE * 0.8h, (1.0h - Ov(max(DArch(q2 + float2(0, 0.2), 0.95, 3.3), 1.3 - q2.y), 0.0, e)) * 0.8h);
        if (q2.y < 1.3) ic = D_STONE * 0.8h;
        float lr = length(q3 * float2(1.0, 0.8)); ic += D_FIRE * (half)(0.95 / (1.0 + lr * lr * 1.1)); float fy = q3.y + 0.12 * sin(_Time.y * 7.0 + bay * 2.0 + floor(k3) * 1.7), fw = q3.y < 0.0 ? 0.36 : 0.36 * saturate(1.0 - fy / 0.95); ic = lerp(ic, Em(lerp(lerp(half3(1.7, 0.03, 0.06), half3(2.0, 0.55, 0.06), (half)_PtcWarm), lerp(half3(2.2, 0.36, 0.09), half3(2.4, 1.4, 0.34), (half)_PtcWarm), (half)step(q3.y, 0.16))), (1.0h - Ov(abs(q3.x), fw, e)) * (half)step(-0.34, q3.y) * (half)step(q3.y, 1.0));
        half3 in1 = lerp(ic, D_STONE2 * 0.72h, Ov(d1, 0.0, e));
        c = lerp(in1, c, Ov(d, 0.0, e)); c = lerp(c, D_LINE, Ln(d, 0.08, e) * 0.9h);
    }
    // 난간 띠
    if (y > 8.8 && y < 13.4)
    {
        half3 b = D_TRIM; float bx = abs(frac(x / 1.047) - 0.5), po = abs(frac(x / (DBW / 6.0) + 0.5) - 0.5) * DBW / 6.0;
        half gap = Ov(bx, 0.24, aa.x) * (half)step(10.3, y) * (half)step(y, 11.7) * (half)saturate(1.4 - aa.x * 1.6) * Ov(po, 0.34, aa.x);
        b = lerp(b, D_DEEP, gap * 0.9h); b *= y < 9.7 ? 0.86h : 1.0h;
        b = lerp(b, D_LINE, max(max(Ln(y - 9.7, 0.06, aa.y), Ln(y - 10.3, 0.06, aa.y)), Ln(y - 11.7, 0.06, aa.y)) * 0.7h);
        c = lerp(c, b, Ov(y, 9.1, aa.y) * (1.0h - Ov(y, 12.3, aa.y))); c = lerp(c, D_LINE, max(Ln(y - 9.1, 0.08, aa.y), Ln(y - 12.3, 0.08, aa.y)) * 0.8h);
    }
    // 큰 색유리창 + 양옆의 감실
    if (y > 12.3 && y < 29.5)
    {
        float2 q = float2(x, y); float d = max(DOgive(q, 4.5, 20.2), 14.0 - y), dn = max(DArch(float2(abs(x) - 7.35, y), 0.95, 21.4), 14.2 - y);
        c += D_BLUE * 0.22h * (half)exp(-max(d, 0.0) * 0.45);
        c = lerp(c * 0.70h, c, Ov(dn, 0.0, e)); c = lerp(c, D_LINE, Ln(dn, 0.07, e) * 0.7h);
        c = lerp(D_TRIM * (1.0h - 0.12h * Ov(d, 0.55, e)), c, Ov(d, 1.05, e)); c = lerp(c, D_LINE, max(Ln(d - 1.05, 0.08, e), Ln(d - 0.55, 0.05, e) * 0.5h) * 0.8h);
        float2 q1 = q + sh * 1.7; float d1 = max(DOgive(q1, 4.5, 20.2), 14.0 - q1.y);
        half3 g = lerp(Em(pow(abs(DGlass(q1, 4.5, 20.2, 14.0, e, bay)), 1.45h) * 0.9h), D_STONE2 * 0.8h, Ov(d1, 0.0, e));
        c = lerp(g, c, Ov(d, 0.0, e)); c = lerp(c, D_LINE, Ln(d, 0.09, e) * 0.9h);
    }
    // 띠장식 + 처마
    if (y > 28.4)
    {
        half3 b = lerp(D_TRIM, D_STONE, 0.45h); float fx = frac(x / 3.4907 + 0.5) - 0.5, fy = (y - 30.0) / 1.45, dm = abs(fx) * 2.1 + abs(fy) - 0.86, ro = length(float2(fx * 3.4907, y - 30.0));
        b = lerp(D_VIO * 0.8h, b, Ov(dm, 0.0, e)); b = lerp(b, D_LINE, Ln(dm, 0.06, e) * 0.7h); b = lerp(D_ICE * 1.1h, b, Ov(ro, 0.42, e));
        if (y > 31.5) { b = y < 32.5 ? lerp(D_TRIM, D_STONE2, Ov(abs(frac(x / 0.8727) - 0.5), 0.27, aa.x) * (half)saturate(1.4 - aa.x * 2.0)) : D_TRIM * 1.04h; b = lerp(b, D_LINE, max(Ln(y - 31.5, 0.07, aa.y), Ln(y - 32.5, 0.07, aa.y)) * 0.8h); }
        c = lerp(c, b, Ov(y, 28.5, aa.y)); c = lerp(c, D_LINE, Ln(y - 28.5, 0.08, aa.y) * 0.8h);
    }
    // 칸 사이의 벽기둥: 굽과 벌어진 기둥머리
    float xl = x > 0 ? x - DBW * 0.5 : x + DBW * 0.5, cp = smoothstep(26.0, 32.2, y), pw = 1.5 + 0.55 * step(y, 2.3) + 2.0 * cp * cp;
    if (abs(xl) < pw + 0.4 && y < 32.5)
    {
        float t = xl / pw; half3 b = t < -0.4 ? D_TRIM * 1.03h : (t < 0.42 ? lerp(D_TRIM, D_STONE, 0.5h) : D_STONE2 * 0.92h);
        b = lerp(b, b * 0.82h, Ln(frac(t * 2.5) - 0.5, 0.07, aa.x / pw * 2.5) * (half)step(2.3, y));
        b = lerp(b, D_LINE, max(max(Ln(y - 2.3, 0.07, aa.y), Ln(y - 25.4, 0.07, aa.y)), Ln(y - 24.6, 0.07, aa.y)) * 0.8h);
        if (y > 24.6 && y < 25.4) b = D_ICE * 0.86h;
        c = lerp(b, c, Ov(abs(xl), pw, aa.x)); c = lerp(c, D_LINE, Ln(abs(xl) - pw, 0.09, aa.x) * 0.9h);
    }
    return c;
}

// 돔: th = 돔 안에서의 각도(0 벽 끝 ~ 1.57 꼭대기)
half3 DVault(float bay, float f, float th, float3 p, float2 sh, float2 aa, float tw)
{
    float m = max(cos(th), 0.02), x = f * DBW * m, s = th * 66.0, e = max(aa.x, aa.y); half3 c = lerp(D_VLO, D_VHI, (half)saturate(th / 0.95));
    if (s < 10.0)
    {
        // 돔 발치를 빙 두른 작은 창: 돔이 빛의 고리 위에 떠 있는 듯
        float x2 = (frac(f * 2.0 + 0.5) - 0.5) * DBW * 0.5 * m; float2 q = float2(x2, s); float d = max(DArch(q, 1.55, 4.7), 1.5 - s);
        c += D_ICE * 0.24h * (half)exp(-max(d, 0.0) * 0.6);
        c = lerp(D_TRIM, c, Ov(d, 0.55, e)); c = lerp(c, D_LINE, Ln(d - 0.55, 0.07, e) * 0.75h);
        float2 q1 = q + sh * 1.2; float d1 = max(DArch(q1, 1.55, 4.7), 1.5 - q1.y); half3 g = Em(lerp(D_BLUE, D_ICE, (half)saturate(q1.y / 5.0)) * 0.95h); g = lerp(g, D_DEEP, max(Ln(q1.x, 0.09, e), Ln(q1.y - 4.3, 0.09, e)) * 0.7h);
        g = lerp(g, D_VHI, Ov(d1, 0.0, e)); c = lerp(g, c, Ov(d, 0.0, e)); c = lerp(c, D_LINE, Ln(d, 0.08, e) * 0.85h);
        if (s > 8.0) { float fx = frac(f * 6.0) - 0.5, dm = abs(fx) * 3.0 + abs(s - 9.0) - 0.72; half3 b = lerp(D_ICE * 0.95h, D_TRIM * 0.92h, Ov(dm, 0.0, e)); c = lerp(b, D_LINE, Ln(s - 8.1, 0.08, e) * 0.8h); }
    }
    else if (th < 0.909)
    {
        // 별 박힌 격자: 위로 갈수록 작아지되 늘 정사각형으로 보이는 간격
        float row = (log(tan(0.7853982 + th * 0.5)) - 0.1521) / 0.1309, col = (f + 0.5) * 2.0, cs = DBW * 0.5 * m, ea = e / cs; float2 id = float2(floor(col) + bay * 2.0, floor(row)), q = float2(frac(col), frac(row)) - 0.5, of = sh / cs;
        float d = max(abs(q.x), abs(q.y)) - 0.385; float2 q1 = q + of * 0.9, q2 = q + of * 1.7; float d1 = max(abs(q1.x), abs(q1.y)) - 0.385, d2 = max(abs(q1.x), abs(q1.y)) - 0.25, d3 = max(abs(q2.x), abs(q2.y)) - 0.25;
        half3 fr = c * 1.22h, in1 = lerp(c * 0.80h, c * 0.62h, Ov(d1, 0.0, ea)), in2 = lerp(lerp(D_NIGHT, D_NIGHT2, 0.25h), c * 0.52h, Ov(d3, 0.0, ea));
        in1 = lerp(in2, in1, Ov(d2, 0.0, ea)); in1 = lerp(in1, D_LINE * 0.7h, Ln(d2, 0.010, ea) * 0.8h);
        float2 aq = abs(q2); float star = sqrt(aq.x) + sqrt(aq.y) - 0.36, h = Dh(id + 3.0); half tk = (half)(0.72 + 0.28 * sin(tw * (0.7 + h) + h * 40.0));
        in1 += D_BLUE * (half)(0.0035 / (dot(q2, q2) + 0.012)) * tk; in1 = lerp(Em(lerp(D_ICE, D_VIO, (half)step(0.62, h) * 0.45h) * 1.05h * tk), in1, Ov(star, 0.0, ea * 1.6));
        c = lerp(in1, fr, Ov(d, 0.0, ea)); c = lerp(c, D_LINE * 0.8h, Ln(d, 0.011, ea) * 0.85h);
    }
    else if (th < 1.02)
    {
        // 달 고리: 칸마다 차오르고 기우는 달
        float y = (th - 0.9645) * 66.0; half3 b = D_NIGHT; float k = fmod(bay + 24.0, 8.0) / 8.0, r = 2.0; float2 q = float2(x, y);
        float mo = length(q) - r, cut = length(q - float2((k * 2.0 - 1.0) * r * 2.1, 0.0)) - r * 1.04; half on = (1.0h - Ov(mo, 0.0, e)) * lerp(1.0h, Ov(cut, 0.0, e), (half)step(0.06, k));
        b = lerp(b, D_NIGHT2 * 0.8h, 1.0h - Ov(mo, 0.0, e)); b = lerp(b, Em(D_LAMP * 0.92h), on); b = lerp(b, D_TRIM, Ln(mo - 0.5, 0.06, e) * 0.6h);
        float2 dq = float2(abs(x) - DBW * 0.5 * m * 0.62, y); b = lerp(D_ICE, b, Ov(sqrt(abs(dq.x)) + sqrt(abs(dq.y)) - 1.0, 0.0, e));
        b = lerp(b, D_TRIM, Ov(abs(y), 3.05, e)); b = lerp(b, D_LINE, Ln(abs(y) - 3.05, 0.08, e) * 0.8h); c = b;
    }
    else if (th < 1.352)
    {
        // 밤하늘: 별과 별자리 선
        float2 g = p.xz / 80.0 * 21.0, i = floor(g), q = g - i - 0.5; float ea = e / 80.0 * 21.0; c = lerp(D_NIGHT, D_NIGHT2, (half)smoothstep(1.02, 1.36, th));
        float2 a = (float2(Dh(i + 1.0), Dh(i + 9.0)) - 0.5) * 0.66;
        for (int k = 0; k < 2; k++)   // 옆 칸 별까지 잇는 선(오른쪽 · 왼쪽)
        {
            float2 j = i + float2(k == 0 ? 1.0 : -1.0, 0.0), b = float2(j.x - i.x, 0) + (float2(Dh(j + 1.0), Dh(j + 9.0)) - 0.5) * 0.66; float on = step(0.42, Dh((k == 0 ? i : j) + 27.0));
            float2 ab = b - a; float l = length(q - a - ab * saturate(dot(q - a, ab) / dot(ab, ab))); c = lerp(c, D_BLUE * 0.8h, Ln(l, 0.012, ea) * 0.55h * (half)on);
        }
        float h = Dh(i + 5.0); float2 sq = abs(q - a); float st = sqrt(sq.x) + sqrt(sq.y) - lerp(0.26, 0.52, h); half tk = (half)(0.75 + 0.25 * sin(tw * (0.8 + h) + h * 50.0));
        c = lerp(Em(D_LAMP * 1.1h * tk), c, Ov(st, 0.0, ea * 2.0)); c += D_BLUE * (half)(0.004 / (dot(q - a, q - a) + 0.02)) * tk;
        c = lerp(c, D_TRIM, Ln((0.5 - abs(f)) * DBW * m, 0.10, e) * 0.35h);
    }
    else
    {
        // 천창: 돔 꼭대기의 빛
        float k = saturate((th - 1.352) / 0.045); c = k < 1.0 ? lerp(D_TRIM, D_STONE, (half)step(0.5, frac(f * 4.0)) * 0.35h) : Em(lerp(D_ICE, half3(1, 1, 1), (half)smoothstep(1.40, 1.55, th)) * 1.15h);
        c = lerp(c, D_LINE, max(Ln((th - 1.352) * 66.0, 0.1, e), Ln((th - 1.397) * 66.0, 0.1, e)) * 0.8h);
    }
    // 갈비: 벽기둥에서 천창까지
    if (th > 0.0 && th < 1.02)
    {
        float xr = (f > 0 ? f - 0.5 : f + 0.5) * DBW * m, hw = 0.42 + 0.95 * m; half3 b = xr < -0.2 * hw ? lerp(D_TRIM, D_VLO, 0.18h) : (xr < 0.42 * hw ? lerp(D_TRIM, D_VLO, 0.5h) : D_VHI);
        c = lerp(b, c, Ov(abs(xr), hw, aa.x)); c = lerp(c, D_LINE * 0.85h, Ln(abs(xr) - hw, 0.09, aa.x) * 0.9h);
    }
    return c;
}

// ro에서 rd로 본 돔 안쪽
half3 DomeColor(float3 ro, float3 rd)
{
    float k = max(_PtcDome.z, 1.0) / 80.0; float3 o = float3(ro.x - _PtcDome.x, ro.y - _PtcDome.w, ro.z - _PtcDome.y) / k;
    float a = max(dot(rd.xz, rd.xz), 1e-5), b = dot(o.xz, rd.xz), t = (-b + sqrt(max(b * b - a * (dot(o.xz, o.xz) - 6400.0), 0.0))) / a; float3 p = o + rd * t; bool wall = p.y < DH0;
    if (!wall)
    {
        const float q = 80.0 / DHD; float3 oo = float3(o.x, (o.y - DH0) * q, o.z), dd = float3(rd.x, rd.y * q, rd.z); float A = dot(dd, dd), B = dot(oo, dd);
        t = (-B + sqrt(max(B * B - A * (dot(oo, oo) - 6400.0), 0.0))) / A; p = o + rd * t;
    }
    float r = max(length(p.xz), 1e-3), th = asin(saturate((p.y - DH0) / DHD)), az = atan2(p.x, p.z) / 6.2831853 * 24.0 + 0.5, bay = floor(az), f = az - bay - 0.5;
    float3 T = float3(p.z, 0, -p.x) / r, N = wall ? float3(p.x, 0, p.z) / r : normalize(float3(p.x / 6400.0, (p.y - DH0) / (DHD * DHD), p.z / 6400.0)), M = wall ? float3(0, 1, 0) : cross(N, T);
    if (M.y < 0) M = -M;
    float3 px = ddx(p), py = ddy(p); float2 aa = 0.75 * float2(length(float2(dot(px, T), dot(py, T))), length(float2(dot(px, M), dot(py, M)))) + 1e-4;
    float2 sh = float2(dot(rd, T), dot(rd, M)) / max(dot(rd, N), 0.18);
    half3 c = wall ? DWall(bay, f, p.y, sh, aa) : DVault(bay, f, th, p, sh, aa, _Time.y);
    // 창에서 비스듬히 쏟아지는 빛줄기(옅게)
    float bm = az * 1.1 + (DH0 + 6.0 - p.y) * 0.045; half ray = (half)(smoothstep(0.55, 0.78, Dn(float2(bm, 3.0))) * saturate((DH0 + 8.0 - p.y) / 12.0) * saturate(p.y / 14.0 + 0.2)); c += D_ICE * 0.10h * ray;
    c = Warm(c);
    if (_PtcTone.x > 0.01) c = pow(abs(c), _PtcTone.x) * _PtcTone.y * _PtcTone.z;
    c *= lerp(1.0h, 0.46h, _PtcMood);
    // 안개 너머로 뿌옇게 번지는 빛: 큰 창은 끝이 뾰족한 창문 모양 그대로 보라에서 파랑으로, 회랑의 횃불은 작은 붉은 점, 돔 발치의 작은 창은 옅은 띠. 무늬는 안개에 묻히고 빛만 남음
    half3 g; float x = f * DBW, xl = (abs(f) - 0.5) * DBW; half sil;
    if (wall)
    {
        float w = smoothstep(1.3, -1.1, max(DOgive(float2(x, p.y), 4.5, 20.2), 14.0 - p.y)) * (0.80 + 0.20 * smoothstep(0.1, 0.5, abs(frac(x / 3.0) - 0.5))) + 0.16 * exp(-x * x / 40.0) * smoothstep(9.0, 16.0, p.y) * (1.0 - smoothstep(27.0, 32.0, p.y)), k3 = (frac(f * 3.0 + 0.5) - 0.5) * DBW / 3.0; float2 q = float2(k3, p.y - 6.3);
        g = lerp(D_VIO, D_BLUE * 1.15h, (half)saturate((p.y - 14.0) / 10.0)) * (half)w * 0.24h * (half)_PtcDomeK.x + D_FIRE * (half)exp(-dot(q, q) / 1.6) * 0.16h;
        float ar = smoothstep(2.9, 1.5, length(float2(k3, max(p.y - 5.0, 0.0)))) * smoothstep(-6.0, 0.5, p.y);   // 회랑의 아치: 안쪽이 희미하게 밝음
        g += lerp(D_VIO, D_BLUE, 0.5h) * (half)ar * 0.07h * (half)_PtcDomeK.x;
        sil = (half)max(max(exp(-xl * xl / 7.0) * smoothstep(-4.0, 2.0, p.y), 0.7 * exp(-pow((p.y - 30.6) / 2.2, 2.0))), 0.75 * exp(-pow((p.y - 10.6) / 1.5, 2.0)));   // 벽기둥 · 처마 · 난간 띠
    }
    else { g = D_ICE * 0.10h * (half)_PtcDomeK.x * (half)exp(-pow((th * 66.0 - 3.6) / 3.0, 2.0)) + D_ICE * 0.5h * (half)smoothstep(1.24, 1.46, th); float xr = xl * max(cos(th), 0.02); sil = (half)(exp(-xr * xr / 5.0) * (1.0 - smoothstep(0.9, 1.05, th))); }
    g = Warm(g);
    float y = p.y * k + _PtcDome.w; half fg = HazeAt(t * k, y);
    return lerp(c, HazeCol(y) * (1.0h - (half)_PtcDomeK.y * sil), fg) + g * fg * lerp(1.0h, 0.6h, _PtcMood);
}
#endif

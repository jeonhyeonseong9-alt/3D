// 패투캐 맵 안개: 먼 곳을 가리는 뿌연 안개 + 섬 아래 낭떠러지에 깔린 안개 바다. 지도 · 돔 · 등불 번짐이 같은 식을 써서 이음매가 없음
#ifndef PTC_FOG_INCLUDED
#define PTC_FOG_INCLUDED

float4 _PtcHazeK;  // 안개 색의 밝기: x 지평선, y 위쪽, z ~ w 바뀌는 높이(m)
float4 _PtcHaze;   // x 안개가 시작되는 거리(m), y 짙어지는 빠르기, z 안개 바다의 높이

float _PtcWarm;   // 0 보랏빛 돔 궁전(1스테이지), 1 모래빛 피라미드(2스테이지)
// 보라 · 파랑을 모래 · 금빛으로, 초록이 섞인 파랑(얼음빛)은 터키석으로 바꿔 칠함. 밝기는 지키고 이미 따뜻한 색은 그대로(C#의 Level.Warm과 같은 식)
half3 Warm(half3 c)
{
    float hi = max(c.r, max(c.g, c.b)), lo = min(c.r, min(c.g, c.b)), b = max(c.b, 1e-4), w = smoothstep(0.0, 0.10, (c.b - max(c.r, c.g)) / b) * _PtcWarm;
    if (w <= 0.0) return c;
    float3 d = lerp(float3(1.62, 0.89, 0.22), float3(0.34, 1.15, 1.02), smoothstep(0.08, 0.24, (c.g - c.r) / b));   // 밝기 1짜리 모래빛 · 터키석
    return (half3)lerp(c, dot(c, float3(0.2126, 0.7152, 0.0722)) * lerp(float3(1, 1, 1), d, saturate((hi - lo) / max(hi, 1e-4))), w);
}

float FgH(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float FgN(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(FgH(i), FgH(i + float2(1, 0)), f.x), lerp(FgH(i + float2(0, 1)), FgH(i + 1), f.x), f.y); }

// 거리 안개(0~1): 싸우는 자리는 맑고 멀수록 빠르게 짙어짐. 눈높이의 먼 곳은 가리고, 고개를 들면(약 12~32도) 걷히며 돔이 드러남
half HazeAt(float dist, float y)
{
    float d = max(dist - _PtcHaze.x, 0.0) * _PtcHaze.y * lerp(1.0, 0.24, smoothstep(0.20, 0.53, (y - _WorldSpaceCameraPos.y) / max(dist, 1.0)));
    return (half)(1.0 - exp(-d * d));
}
// 안개 색: 아래는 뿌옇게 밝고 위로 갈수록 가라앉음
half3 HazeCol(float y) { return unity_FogColor.rgb * lerp((half)_PtcHazeK.x, (half)_PtcHazeK.y, (half)smoothstep(_PtcHazeK.z, _PtcHazeK.w, y)); }

// 유수검 슬로우의 집중(FocusFx.cs): 플레이어에서 r보다 먼 맵이 어둡고 푸르게 가라앉음. 발밑은 조금 밝게 남김. 캐릭터 · 이펙트는 이 식을 안 써서 그대로 도드라짐
float4 _PtcFocus;   // xyz 플레이어, w 세기
float _PtcFocusR;
half FocusK(float d) { return (half)(_PtcFocus.w * smoothstep(_PtcFocusR - 5.0, _PtcFocusR, d + 0.001)); }
half3 Focus(half3 c, float d)
{
    half k = FocusK(d); if (k <= 0.0h) return c;
    half g = dot(c, half3(0.2126, 0.7152, 0.0722));
    return lerp(c, lerp(g * half3(0.70, 0.92, 1.25), c, 0.45h) * lerp(0.50h, 0.13h, (half)smoothstep(1.5, 9.0, d)), k);
}

// 안개 바다: 크고 느린 뭉게 모양(부드러운 두 단). 물처럼 보이지 않게 반짝임 · 줄무늬 · 반사가 없음
float MistN(float2 p)
{
    float t = _Time.y; float2 w = float2(FgN(p * 0.07 + t * 0.020), FgN(p * 0.07 + 9.0 - t * 0.017)) - 0.5;
    return FgN(p * 0.085 + w * 1.6 + float2(t * 0.022, t * 0.013)) * 0.64 + FgN(p * 0.21 + w * 2.2 - float2(t * 0.030, -t * 0.020)) * 0.36;
}
half3 MistCol(float2 p)
{
    float n = MistN(p);
    return unity_FogColor.rgb * (0.56h + 0.26h * (half)smoothstep(0.40, 0.47, n) + 0.32h * (half)smoothstep(0.58, 0.65, n));
}
// 섬 아래로 내려갈수록 안개에 잠김(바닥 층에 닿을 때 꼭 1)
half MistAt(float3 ws)
{
    float e = (FgN(ws.xz * 0.35 + _Time.y * 0.05) - 0.5) * 1.5 * saturate((ws.y - _PtcHaze.z) * 0.5);
    return (half)smoothstep(0.0, 1.0, (e - 1.2 - ws.y) / (-1.2 - _PtcHaze.z));
}
// keep = 안개를 뚫고 남는 정도(불꽃 · 등불)
half3 Haze(half3 c, float3 ws, half keep)
{
    if (ws.y < 0.0) c = lerp(c, MistCol(ws.xz), MistAt(ws));
    return Focus(lerp(c, HazeCol(ws.y), HazeAt(length(ws - _WorldSpaceCameraPos), ws.y) * (1.0h - keep)), length(ws.xz - _PtcFocus.xz));
}
#endif

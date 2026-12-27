// 패투캐 등불 번짐과 빛줄기: 늘 카메라를 보는 둥근 빛(흐릿한 번짐 대신 딱 끊긴 세 겹), 반지름이 0이면 창에서 쏟아지는 빛줄기. 가까우면 옅어져 화면을 가리지 않음
Shader "Ptc/MapHalo"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PtcFog.hlsl"
            float4 _PtcCut, _PtcCutDir; half _PtcMood;
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 s : TEXCOORD1; };   // uv = 모서리(-1~1), s = 반지름 · 위상 · 벽에 걸린 것(1) · 부드러운 번짐(-1)
            struct V { float4 cs : SV_POSITION; half3 c : COLOR; float3 uv : TEXCOORD0; };
            V vert (A i)
            {
                V o; o.uv = float3(i.uv, i.s.z); float3 ws = TransformObjectToWorld(i.p.xyz), f = _WorldSpaceCameraPos - ws; float d = max(length(f), 0.01); f /= d;
                if (i.s.z > 0.5 && _PtcCut.w > 0.004)   // 벽을 걷어 횃불이 사라진 자리(PtcMap의 CutAt과 같은 식)
                {
                    float2 r = ws.xz - _PtcCut.xz; float a = dot(r, _PtcCutDir.xy), l = abs(dot(r, float2(-_PtcCutDir.y, _PtcCutDir.x)));
                    if (lerp(0.4, 0.86, smoothstep(0.9, 3.0, l)) + max(0.0, a - lerp(-11.0, -0.5 + _PtcCutDir.z * (1.0 - smoothstep(_PtcCutDir.w, _PtcCutDir.w + 1.6, l)), _PtcCut.w)) * 2.6 < 2.3) { o.cs = float4(0, 0, -2, 1); o.c = 0; return o; }
                }
                if (i.s.x <= 0.0) { o.cs = TransformWorldToHClip(ws); o.c = i.c.rgb * i.c.a * saturate((d - 6.0) / 10.0) * (1.0 - HazeAt(d, ws.y)) * lerp(1.0, 0.2, _PtcMood) * (1.0 - 0.85 * FocusK(length(ws.xz - _PtcFocus.xz))); return o; }   // 빛줄기
                float3 x = normalize(cross(float3(0, 1, 0), f)), y = cross(f, x); float k = 1.0 + 0.05 * sin(_Time.y * 5.0 + i.s.y) + 0.03 * sin(_Time.y * 13.0 + i.s.y * 2.0);
                o.cs = TransformWorldToHClip(ws + (x * i.uv.x + y * i.uv.y) * i.s.x * k + f * min(i.s.x * 0.6, d * 0.4));   // 등 자신에게 잘리지 않게 조금 앞으로
                o.c = i.c.rgb * i.c.a * saturate((d - 2.5) / 4.5) * (1.0 - HazeAt(d, ws.y) * 0.75) * lerp(1.0, 0.75, _PtcMood) * (1.0 - 0.85 * FocusK(length(ws.xz - _PtcFocus.xz))); return o;
            }
            half4 frag (V i) : SV_Target
            {
                float d = length(i.uv.xy); if (i.uv.z < -0.5) { half g = saturate(1.0h - (half)d); return half4(i.c * g * g * 1.15h, 0); }   // 샹들리에 · 빛 구슬: 테두리 원이 없는 은은한 번짐
                float aa = max(fwidth(d), 1e-3);
                half k = 0.20h * (half)(1.0 - smoothstep(1.0 - aa * 2.0, 1.0, d)) + 0.32h * (half)(1.0 - smoothstep(0.66 - aa, 0.66 + aa, d)) + 0.48h * (half)(1.0 - smoothstep(0.36 - aa, 0.36 + aa, d));
                return half4(i.c * k, 0);
            }
            ENDHLSL
        }
    }
}

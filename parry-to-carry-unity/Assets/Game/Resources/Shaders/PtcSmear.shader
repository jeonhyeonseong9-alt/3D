// 회피: 몸이 지나온 쪽으로 쭉 늘어난 잔상(스미어). 몸 메시의 뒤쪽 절반을 뒤로 당기고,
// 결을 따라 긁어낸 듯한 틈(스크래치)으로 끊음. 투명해지지 않고 긁힌 줄로 갈라지며 사라짐.
Shader "Ptc/Smear"
{
    Properties
    {
        _Col ("Body Color", Color) = (1,1,1,1)
        _Tail ("Tail Color", Color) = (0.5,0.9,1,1)
        _Ink ("Ink", Color) = (0.024,0.016,0.04,1)
        _Back ("Back dir (xyz) + length", Vector) = (0,0,1,1)
        _Org ("Part center", Vector) = (0,0,0,0)
        _K ("Gone", Float) = 0
        _Seed ("Seed", Float) = 0
        _Open ("카메라 쪽으로 늘어날 때 1(몸을 가리지 않게 성기게)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Col, _Tail, _Ink; float4 _Back, _Org; float _K, _Seed, _Open;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 q : TEXCOORD0; };   // q = (옆, 높이, 뒤로 간 비율)

            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float b = smoothstep(-0.06, 0.1, dot(ws - _Org.xyz, _Back.xyz));   // 몸 뒤쪽 절반만 뒤로
                ws += _Back.xyz * _Back.w * b;
                o.cs = TransformWorldToHClip(ws);
                o.q = float3(dot(ws, float3(-_Back.z, 0, _Back.x)), ws.y, b);
                return o;
            }
            float H3(float3 p) { p = frac(p * 0.1031 + _Seed); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float N3(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i), H3(i + float3(1,0,0)), f.x), lerp(H3(i + float3(0,1,0)), H3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(H3(i + float3(0,0,1)), H3(i + float3(1,0,1)), f.x), lerp(H3(i + float3(0,1,1)), H3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 frag (V i) : SV_Target
            {
                float k = i.q.z;
                clip(min(k - lerp(0.02, 0.24, _Open), 0.985 - k));                                      // 몸과 겹치는 곳 · 늘어난 끝 뚜껑은 안 그림
                float2 s = i.q.xy;
                float end = (0.25 + 0.95 * N3(float3(s * 9, 3))) * (1 - _K);         // 줄마다 끝나는 지점이 다름
                float scr = N3(float3(s * 17, k * _Back.w * 1.3)) * 0.7 + N3(float3(s * 38, k * _Back.w * 2.2 + 9)) * 0.3;
                float m = min((end - k) * 0.9, scr - lerp(lerp(0.14, 0.44, _Open), 0.57, saturate(k * 1.15 + _K * 0.6)));   // 뒤로 갈수록 긁힌 틈이 넓어짐
                clip(m);
                float w = max(fwidth(m), 1e-4);
                float2 p = i.cs.xy * (720.0 / _ScreenParams.y) / 5.0; p = float2(p.x + p.y, p.x - p.y) * 0.7071;
                float dv = length(frac(p) - 0.5) * 1.4142;
                half3 c = lerp(_Col.rgb, _Tail.rgb, smoothstep(-0.12, 0.12, saturate((k - 0.2) / 0.35) * 1.24 - 0.12 - dv));   // 몸 색 → 꼬리 색도 점무늬로
                c = lerp(_Ink.rgb, c, smoothstep(0.3, 1.0, m / w));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}

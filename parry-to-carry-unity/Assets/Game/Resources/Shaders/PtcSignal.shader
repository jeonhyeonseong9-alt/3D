// 신호 시안(Signals.Cartoon일 때만): 잉크 테두리 + 신호 색 선, 차오르는 쪽은 바닥에 붙은 점무늬.
Shader "Ptc/Signal"
{
    Properties
    {
        _Col ("Color", Color) = (1,0.8,0.2,1)
        _Kind ("0 Lane 1 Circle 2 Laser", Float) = 0
        _Size ("Size (m)", Vector) = (1,1,0,0)
        _Fill ("Fill", Float) = 0
        _A ("Strength", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" }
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
                half4 _Col; float4 _Size; float _Kind, _Fill, _A;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };
            V vert (A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.p = i.pos.xz; return o; }
            half4 frag (V i) : SV_Target
            {
                const half3 INK = half3(0.1, 0.07, 0.16);
                float2 m = i.p * _Size.xy * 0.5;            // 미터
                half3 hot = lerp(_Col.rgb, 1, 0.55);
                float aa = max(fwidth(m.x), fwidth(m.y));
                if (_Kind > 1.5)
                {
                    float e = _Size.x * 0.5 - abs(m.x);
                    float dash = step(frac(m.y * 1.1 - _Time.y * 3), 0.78);
                    if (dash < 0.5) hot = _Col.rgb;   // 흐르는 마디: 끊기지 않게 색만 바뀜
                    half3 c = e < 0.022 ? INK : (e < 0.045 ? _Col.rgb : hot);
                    return half4(c, _A);
                }
                float edge, along;
                if (_Kind < 0.5) { edge = min(_Size.x * 0.5 - abs(m.x), _Size.y * 0.5 - abs(m.y)); along = (m.y / _Size.y + 0.5 - _Fill) * _Size.y; }
                else { float r = length(m); edge = _Size.x * 0.5 - r; along = r - _Fill * _Size.x * 0.5; }
                clip(edge);
                if (edge < 0.05) return half4(INK, 1);
                if (edge < 0.13) return half4(_Col.rgb, 1);
                if (edge < 0.155) return half4(INK, 1);
                if (_Fill > 0.01 && abs(along) < 0.05) return half4(hot, 1);
                float2 q = m / 0.24; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
                float dv = length(frac(q) - 0.5), R = along < 0 ? 0.3 + 0.12 * _A : 0.12;
                float dt = smoothstep(R + aa * 4, R - aa * 4, dv);
                float a = along < 0 ? lerp(0.3, 0.85, dt) : lerp(0.08, 0.5, dt);
                return half4(_Col.rgb, a * (0.6 + 0.4 * _A));
            }
            ENDHLSL
        }
    }
}

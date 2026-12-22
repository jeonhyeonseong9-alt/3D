// 몸 모양 잔상. _Holo 1 = 홀로그램(주사선 · 가장자리 빛 · 노이즈로 옆으로 튐, 줄 단위로 꺼짐), 0 = 납작한 실루엣(점무늬로 걷힘).
Shader "Ptc/Holo"
{
    Properties
    {
        _Main ("Main", Color) = (0.37,0.86,1,1)
        _Deep ("Deep", Color) = (0.18,0.42,1,1)
        _Holo ("Hologram", Float) = 1
        _T ("Progress", Float) = 0
        _Inf ("Inflate", Float) = 0
        _Glitch ("Glitch (m)", Float) = 0.1
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+380" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Main, _Deep; float _Holo, _T, _Inf, _Glitch, _Seed;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
        float H(float2 n) { return frac(sin(dot(n, float2(127.1, 311.7))) * 43758.547); }
        V vert (A i)
        {
            V o;
            o.n = TransformObjectToWorldNormal(i.n);
            float3 ws = TransformObjectToWorld(i.pos.xyz) + o.n * _Inf;
            o.ws = ws;
            // 가로 띠가 가끔 옆으로 튐
            float2 id = float2(floor(ws.y * 9), floor(_Time.y * 22) + _Seed);
            float g = H(id) > 0.82 ? (H(id + 7.7) - 0.5) * 2 : 0;
            ws += UNITY_MATRIX_I_V._m00_m10_m20 * g * _Glitch * _Holo;
            o.cs = TransformWorldToHClip(ws);
            return o;
        }
        // 줄 단위로 꺼짐(홀로그램) / 화면 점무늬로 걷힘(납작)
        void Gone(V i)
        {
            if (_Holo > 0.5) { clip(H(float2(floor(i.ws.y * 34), _Seed)) * 0.95 + 0.05 - _T); return; }
            float2 q = i.cs.xy * (720.0 / _ScreenParams.y) / 6; q = float2(q.x + q.y, q.x - q.y) * 0.7071;
            clip(length(frac(q) - 0.5) * 1.4142 + 0.12 - _T * 1.15);
        }
        ENDHLSL
        Pass   // 앞면만 보이게 깊이를 먼저 씀
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0 ZWrite On ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (V i) : SV_Target { Gone(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (V i) : SV_Target
            {
                Gone(i);
                float rim = 1 - saturate(dot(normalize(i.n), normalize(GetCameraPositionWS() - i.ws)));
                if (_Holo < 0.5)
                {
                    half3 f = lerp(_Main.rgb, _Deep.rgb, step(0.62, rim));
                    return half4(f, 0.8);
                }
                float t = _Time.y;
                float ln = abs(frac(i.ws.y * 17 - t * 2.2) - 0.5) * 2;             // 주사선
                float aa = max(fwidth(i.ws.y) * 34, 0.05);
                float on = smoothstep(0.36 - aa, 0.36 + aa, ln);
                float sweep = smoothstep(0.93, 1, 1 - abs(frac(i.ws.y * 0.55 - t * 1.6) - 0.5) * 2);   // 위로 훑는 밝은 띠
                half3 c = lerp(_Deep.rgb, _Main.rgb, smoothstep(0.12, 0.5, rim));
                c = lerp(c, half3(0.95, 1, 1), max(smoothstep(0.6, 0.78, rim), sweep));
                float a = lerp(0.3, 0.82, on) + 0.3 * smoothstep(0.55, 0.8, rim) + sweep * 0.4;
                a *= 0.88 + 0.12 * sin(t * 70 + _Seed * 6);
                return half4(c * 1.15, saturate(a) * (1 - 0.4 * _T));
            }
            ENDHLSL
        }
    }
}

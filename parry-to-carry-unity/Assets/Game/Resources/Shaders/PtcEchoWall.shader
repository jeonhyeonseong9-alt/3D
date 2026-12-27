// 메아리 공명파의 「소리의 벽」: 둥근 벽이 솟아 바깥으로 밀려 나감. 메시는 (cos, 높이 0~1, sin) 원통.
// 카메라 쪽 반은 그리지 않아(바깥에서 보이는 면을 버림) 플레이어와 적을 가리지 않음. 3단 색 + 잉크 선, 사라질 때는 아래부터 갈라지며 걷힘.
Shader "Ptc/EchoWall"
{
    Properties
    {
        _C0 ("Crest", Color) = (1,1,1,1)
        _C1 ("Main", Color) = (0.42,0.82,1,1)
        _C2 ("Deep", Color) = (0.18,0.42,1,1)
        _Ink ("Ink", Color) = (0.1,0.06,0.25,1)
        _R ("Radius (m)", Float) = 1
        _H ("Height (m)", Float) = 3
        _Cut ("걷힌 정도 0~1", Float) = 0
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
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
                half4 _C0, _C1, _C2, _Ink; float _R, _H, _Cut, _Seed;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; float3 ws : TEXCOORD1; };
            #define TAU 6.2831853
            float H1(float n) { return frac(sin(n * 91.7 + _Seed * 7.3) * 43758.547); }
            // 둘레를 n칸으로 나눈 뾰족한 톱니(0~1, 이어짐)
            float Jag(float a, float n, float s)
            {
                float u = a * n, i = floor(u), f = u - i;
                float p = lerp(H1(i + s), H1(fmod(i + 1, n) + s), f), z = 1 - abs(f * 2 - 1);
                return p * 0.55 + z * 0.45;
            }
            V vert (A i)
            {
                V o; float h = i.pos.y;
                float r = _R + (h * h * 0.32 - 0.1) * _H;                       // 위쪽이 바깥으로 넘어감
                float3 p = float3(i.pos.x * r, h * _H, i.pos.z * r);
                o.ws = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.ws); o.d = i.pos.xyz; return o;
            }
            half4 frag (V i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.ws;
                clip(-dot(toCam.xz, i.d.xz) + 0.2);                              // 카메라가 벽 바깥에 있는 쪽은 버림
                float a = frac(atan2(i.d.z, i.d.x) / TAU + 1), v = i.d.y;
                float crest = 0.62 + 0.36 * Jag(a, 46, 3);
                float b1 = crest * (0.7 + 0.18 * Jag(a, 92, 11)), b2 = crest * (0.2 + 0.4 * Jag(a, 64, 23));
                float low = _Cut * (0.35 + 0.85 * Jag(a, 58, 37)) * 1.05;        // 아래부터 걷힘
                float aa = max(fwidth(v), 1e-4), ink = max(0.028, aa * 1.6);
                float cover = smoothstep(crest + aa, crest - aa, v) * smoothstep(low - aa, low + aa, v - 0.001);
                half3 c = lerp(_C2.rgb, _C1.rgb, smoothstep(b2 - aa, b2 + aa, v));
                c = lerp(c, _C0.rgb, smoothstep(b1 - aa, b1 + aa, v));
                float edge = smoothstep(crest - ink - aa, crest - ink, v);
                if (_Cut > 0.02) edge = max(edge, smoothstep(low + ink + aa, low + ink, v));
                c = lerp(c, _Ink.rgb, edge);
                float al = lerp(0.62, 0.95, smoothstep(0, 0.45, v));             // 아래는 비쳐서 적이 보임
                al *= saturate(length(toCam) / 3 - 0.4);                         // 카메라 바로 앞은 옅게
                return half4(c, cover * al);
            }
            ENDHLSL
        }
    }
}

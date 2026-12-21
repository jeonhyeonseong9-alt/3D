// 공격 직전 섬광: 십자 빛줄기 + 대각선 잔빛 + 고리. 벽 너머에서도 보이고 항상 카메라를 바라봅니다.
Shader "Ptc/Flare"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,0.2,0.25,1)
        _Power ("Power", Float) = 1
        _Spin ("Spin", Float) = 0
        _RingR ("Ring", Float) = 0.5
        _Dots ("Halftone", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _Power; float _Spin; float _RingR; float _Dots;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i)
            {
                V o;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float s = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 ws = center + (right * i.pos.x + up * i.pos.y) * s;
                o.cs = TransformWorldToHClip(ws);
                o.uv = i.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float c = cos(_Spin), sn = sin(_Spin);
                float2 q = float2(c * p.x - sn * p.y, sn * p.x + c * p.y);
                float r = length(p);
                float core = exp(-r * r * 60.0);
                float halo = exp(-r * 5.0) * 0.55;
                float h = exp(-abs(q.y) * 70.0) * exp(-abs(q.x) * 1.6);
                float v = exp(-abs(q.x) * 70.0) * exp(-abs(q.y) * 2.6);
                float2 d = float2(q.x + q.y, q.x - q.y) * 0.7071;
                float diag = (exp(-abs(d.y) * 110.0) * exp(-abs(d.x) * 5.0) + exp(-abs(d.x) * 110.0) * exp(-abs(d.y) * 5.0)) * 0.6;
                float ring = exp(-pow((r - _RingR) * 18.0, 2.0)) * 0.7;
                float edge = smoothstep(1.0, 0.85, r);
                float a = (core * 2.5 + halo + h * 1.3 + v + diag + ring) * _Power * edge;
                // 강한 이펙트: 빛이 옅어지는 가장자리에만 망점(하프톤). 밝을수록 점이 커지고, 한가운데 · 아주 옅은 끝은 그대로.
                if (_Dots > 0.5)
                {
                    float cellPx = max(_ScreenParams.y / 170.0, 3.0);
                    float2 g = i.cs.xy / cellPx;
                    g = float2(g.x + g.y, g.x - g.y) * 0.7071;   // 45도 망점
                    float dist = length(frac(g) - 0.5);
                    float tone = saturate(a);
                    float dotR = sqrt(tone) * 0.6;
                    float dotM = smoothstep(dotR + 0.07, dotR - 0.07, dist);
                    float zone = smoothstep(0.04, 0.16, tone) * (1.0 - smoothstep(0.5, 0.85, tone));
                    a *= lerp(1.0, 0.4 + 1.0 * dotM, zone);
                }
                float3 tint = lerp(_BaseColor.rgb, float3(1,1,1), saturate(core * 1.6 + (h + v) * 0.35));
                return half4(tint * (1.0 + core * 2.5), saturate(a));
            }
            ENDHLSL
        }
    }
}

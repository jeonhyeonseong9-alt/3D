// 패투캐 코믹 재질: 셀 음영 + 망점(하프톤) 그림자 + 딱 끊긴 하이라이트 · 림 + 횃불 + 그림자 + 잉크 테두리(뒤집힌 껍질)
Shader "Ptc/Toon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _OutlineColor ("Outline", Color) = (0.165,0.129,0.22,1)
        _Outline ("Outline Width", Float) = 0.03
        _Alpha ("Fade", Range(0,1)) = 1
        _BaseMap ("Texture", 2D) = "white" {}
        _TriScale ("Triplanar Scale (xyz, w=on)", Vector) = (0,0,0,0)
        _Spec ("Comic Highlight (캐릭터 1, 배경 0)", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _Outline;
            half _Alpha;
            float4 _TriScale;
            half _Spec;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // 카메라가 머리에 붙으면 캐릭터를 반투명하게(점 무늬로 걸러 내는 방식: 정렬 문제 없음)
        void DitherClip(float4 cs, half a)
        {
            if (a >= 0.999h) return;
            uint2 q = uint2(cs.xy) % 4;
            const float B[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            clip(a - (B[q.y * 4 + q.x] + 0.5) / 16.0);
        }

        // 만화 망점: 화면에 45° 기울어진 점 격자(720p 기준 한 칸 7px). tone 0 = 점 없음, 1 = 칸을 다 덮음.
        // 반환 1 = 점(그림자 잉크) 안
        half Halftone(float4 cs, half tone, float shift)
        {
            float2 sp = cs.xy * (720.0 / _ScreenParams.y);
            float2 r = float2(sp.x + sp.y, sp.y - sp.x) * (0.70710678 / 7.0) + shift;
            float d = length(frac(r) - 0.5) * 2.0;
            float rad = tone * 1.45;
            float aa = max(fwidth(d), 1e-4);
            return (half)(1.0 - smoothstep(rad - aa, rad + aa, d)) * step(0.001, tone);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; };

            V vert (A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.cs = p.positionCS;
                o.ws = p.positionWS;
                o.n = TransformObjectToWorldNormal(i.n);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // 빛 → 밝기: 밝은 면은 평평하게, 경계는 망점이 점점 커지며 그림자로, 뒷면은 한 번 더 진한 망점
            half Shade(float4 cs, half x)
            {
                half t1 = saturate((0.62h - x) / 0.5h);
                half t2 = saturate((0.1h - x) / 0.1h);
                half k = 1.0h - 0.45h * Halftone(cs, t1, 0.0);
                return k - 0.55h * Halftone(cs, t2, 0.5);
            }

            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 vdir = normalize(GetWorldSpaceViewDir(i.ws));
                DitherClip(i.cs, _Alpha);
                half3 baseC = _BaseColor.rgb;
                if (_TriScale.w > 0.5)
                {
                    // 돌바닥·돌벽: 월드 좌표 3면 투영(Godot uv1_world_triplanar)
                    float3 p = i.ws * _TriScale.xyz;
                    float3 w = abs(n); w /= (w.x + w.y + w.z);
                    half3 tx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy).rgb;
                    half3 ty = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz).rgb;
                    half3 tz = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy).rgb;
                    baseC *= tx * w.x + ty * w.y + tz * w.z;
                }
                half3 amb = SampleSH(n) * baseC;
                Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half nl = saturate(dot(n, ml.direction));
                half L = nl * ml.shadowAttenuation;
                half lit = Shade(i.cs, L);
                half3 c = amb + baseC * ml.color * lit;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                uint cnt = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l2 = GetAdditionalLight(li, i.ws, half4(1,1,1,1));
                    c += baseC * l2.color * Shade(i.cs, saturate(dot(n, l2.direction)) * l2.shadowAttenuation);
                }
                #endif
                LIGHT_LOOP_BEGIN(cnt)
                    Light l = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    half k = saturate(dot(n, l.direction)) * a;
                    // 횃불 빛: 가까운 곳은 평평하게 밝고, 멀어질수록 망점으로 빠짐(만화 인쇄 느낌)
                    half b = k > 0.38h ? 1.0h : (1.0h - Halftone(i.cs, saturate((0.38h - k) / 0.36h), 0.25));
                    c += baseC * l.color * b * min(a * 4.0h, 1.0h);
                LIGHT_LOOP_END
                #endif
                half fres = 1.0h - saturate(dot(n, vdir));
                // 배경: 예전처럼 부드러운 림. 캐릭터: 딱 끊긴 림 + 하이라이트 점(만화 광택)
                c += baseC * pow(fres, 3.0h) * 0.35h * (0.4h + 0.6h * lit) * (1.0h - _Spec);
                half rimK = smoothstep(0.58h, 0.62h, fres);
                c += (baseC * 0.6h + 0.08h) * rimK * 0.55h * _Spec;
                half nh = saturate(dot(n, normalize(ml.direction + vdir)));
                half spec = smoothstep(0.93h, 0.95h, nh) * step(0.5h, L);
                c += (ml.color * 0.5h + 0.25h) * spec * 0.6h * _Spec;
                c += _EmissionColor.rgb;
                c = MixFog(c, i.fog);
                return half4(c, 1);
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
            #pragma multi_compile_fog
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float fog : TEXCOORD0; };
            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float3 nw = normalize(TransformObjectToWorldNormal(i.n));
                float dist = length(_WorldSpaceCameraPos - ws);
                ws += nw * _Outline * 1.2 * clamp(dist / 6.0, 0.75, 2.4);
                o.cs = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                clip(_Outline - 0.0001);
                DitherClip(i.cs, _Alpha);
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            float4 vert (A i) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float3 nw = TransformObjectToWorldNormal(i.n);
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
            struct A { float4 pos : POSITION; };
            float4 vert (A i) : SV_POSITION { return TransformObjectToHClip(i.pos.xyz); }
            half4 frag () : SV_Target { return 0; }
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
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V vert (A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag (V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

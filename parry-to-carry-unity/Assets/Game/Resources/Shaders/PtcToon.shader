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
        _Scratch ("Scratch Wall (벽돌 + 긁어낸 선)", Range(0,1)) = 0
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
            half _Scratch;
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

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; float2 uv : TEXCOORD3; };

            V vert (A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.cs = p.positionCS;
                o.ws = p.positionWS;
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // 빛 → 밝기: 밝은 면 · 그림자 면은 평평하게, 둘이 만나는 좁은 띠에만 망점(만화 인쇄).
            // 2026-12-22 사용자: 망점이 많아 눈이 아픔 · 색을 더 밝게 → 띠 폭 0.22 → 0.1, 점 진하기 0.45 → 0.25, 그림자 0.55 / 0.3 → 0.75 / 0.5
            half Shade(float4 cs, half x)
            {
                half t1 = saturate((0.5h - x) / 0.1h);
                half k = 1.0h - 0.25h * Halftone(cs, t1, 0.0);
                return x < 0.02h ? 0.5h : k;
            }

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            // 스크래치 기법 벽: 벽돌(어두운 줄눈) 위에 짧은 선을 긁어낸 것처럼. 빛을 많이 받는 곳일수록 선이 촘촘하고 밝음.
            half3 ScratchWall(half3 c, half3 baseC, float3 ws, float3 n)
            {
                float2 uv = abs(n.x) > abs(n.z) ? ws.zy : ws.xy;
                if (abs(n.y) > 0.6) uv = ws.xz;
                const float BW = 1.0, BH = 0.5;
                float row = floor(uv.y / BH);
                float2 b = float2(uv.x / BW + row * 0.5, uv.y / BH);
                float2 cell = floor(b), f = frac(b);
                float h = Hash21(cell);
                float2 e = min(f, 1.0 - f) * float2(BW, BH);
                float edge = min(e.x, e.y);
                float aa = max(fwidth(edge), 1e-4);
                half mortar = (half)(1.0 - smoothstep(0.022 - aa, 0.022 + aa, edge));
                // 빛의 양(바탕색 대비 밝기)
                half lum = saturate(Luminance(c) / max(Luminance(baseC), 0.04h) * 0.8h);
                half3 o = c * (0.7h + 0.25h * (half)h);   // 벽돌마다 조금씩 다른 밝기, 바탕은 어둡게
                // 긁은 선: 벽돌마다 방향이 다른(±35°) 평행선을 짧게 끊어서
                float ang = (h > 0.5 ? 0.62 : -0.62) + (h - 0.5) * 0.5;
                float2 d = float2(cos(ang), sin(ang));
                float2 q = float2(dot(uv, d), dot(uv, float2(-d.y, d.x)));
                const float SP = 0.05, SEG = 0.2;
                float lid = floor(q.y / SP);
                float lf = frac(q.y / SP);
                float sx = q.x / SEG + Hash21(float2(lid, h * 17.0)) * 7.0;
                float sid = floor(sx), sf = frac(sx);
                float hs = Hash21(float2(lid, sid) + cell * 3.17);
                half dens = saturate(lum * 1.1h - 0.15h);
                float w = 0.22 * sin(sf * 3.14159);   // 끝이 가늘어지는 획
                float dl = abs(lf - 0.5) * 2.0;
                float aa2 = max(fwidth(dl), 1e-4);
                half stroke = (half)((1.0 - smoothstep(w - aa2, w + aa2, dl)) * step(hs, dens) * step(0.12, sf) * step(sf, 0.88));
                stroke *= (half)(1.0 - step(edge, 0.05));   // 줄눈 근처는 비움
                half3 scr = c * 1.55h + baseC * 0.12h;
                o = lerp(o, scr, stroke);
                return lerp(o, half3(0.1h, 0.08h, 0.14h), mortar);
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
                else if (_TriScale.w < -0.5) baseC *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;   // UV 텍스처(용사 모델 눈 · 볼)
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
                    // 횃불 빛: 가까운 곳은 평평하게 밝고, 빛 웅덩이 가장자리 띠에만 망점, 그 밖은 빛 없음
                    // (2026-12-22: 망점 띠를 좁히고 점을 옅게, 띠 밖은 부드럽게 사라짐)
                    half b = k > 0.3h ? 1.0h : (k > 0.18h ? 1.0h - 0.45h * Halftone(i.cs, saturate((0.3h - k) / 0.12h), 0.25) : 0.55h * k / 0.18h);
                    c += baseC * l.color * b * min(a * 4.0h, 1.0h);
                LIGHT_LOOP_END
                #endif
                if (_Scratch > 0.5h) c = ScratchWall(c, baseC, i.ws, n);
                // 캐릭터는 색을 조금 더 선명하게(채도 +18%)
                if (_Spec > 0.5h) { half lm = Luminance(c); c = max(lerp(lm.xxx, c, 1.18h), 0.0h); }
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

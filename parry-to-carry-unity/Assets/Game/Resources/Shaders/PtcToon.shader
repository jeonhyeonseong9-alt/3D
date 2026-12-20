// 패투캐 툰 재질: 두 단계 셀 음영 + 림 + 횃불(추가 조명) + 그림자 + 잉크 테두리(뒤집힌 껍질)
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

            half Band(half x) { return x > 0.5h ? 1.0h : (x > 0.08h ? 0.55h : 0.0h); }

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
                half lit = Band(nl * ml.shadowAttenuation);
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
                    c += baseC * l2.color * Band(saturate(dot(n, l2.direction)) * l2.shadowAttenuation);
                }
                #endif
                LIGHT_LOOP_BEGIN(cnt)
                    Light l = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    half k = saturate(dot(n, l.direction)) * a;
                    // 횃불 빛도 계단식으로 끊어 만화 느낌 유지
                    half b = k > 0.35h ? 1.0h : (k > 0.06h ? 0.5h : 0.0h);
                    c += baseC * l.color * b * min(a * 4.0h, 1.0h);
                LIGHT_LOOP_END
                #endif
                half rim = pow(1.0h - saturate(dot(n, vdir)), 3.0h);
                c += baseC * rim * 0.35h * (0.4h + 0.6h * lit);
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
                ws += nw * _Outline;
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

// 스미어 프레임: 몸 메시의 뒤쪽을 움직인 방향 반대로 잡아 늘임. 가로 갈래마다 길이가 달라 끝이 뾰족하게 갈라짐.
// 몸 쪽 = 주황(_Main), 꼬리 쪽 = 하늘(_Deep), 경계도 갈래를 따라 뾰족함. 잉크 테두리.
Shader "Ptc/Smear"
{
    Properties
    {
        _Main ("Body side", Color) = (1,0.54,0.12,1)
        _Deep ("Tail side", Color) = (0.37,0.8,1,1)
        _Root ("Root (world)", Vector) = (0,0,0,0)
        _Back ("Back dir (world)", Vector) = (0,0,-1,0)
        _Len ("Length (m)", Float) = 1
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Main, _Deep; float4 _Root, _Back; float _Len, _Seed;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; };
        struct V { float4 cs : SV_POSITION; float3 k : TEXCOORD0; };   // x = 늘어난 정도, y = 높이, z = 옆
        float H(float n) { return frac(sin(n * 127.1 + _Seed * 3.7) * 43758.547); }
        V vert0 (A i, float ink)
        {
            V o;
            float3 ws = TransformObjectToWorld(i.pos.xyz);
            float3 d = ws - _Root.xyz;
            float s = smoothstep(-0.14, 0.34, dot(d, _Back.xyz) + d.y * _Back.w);   // _Back.w = 몸이 앞으로 기운 만큼 보정
             // 몸 앞쪽은 그대로, 뒤쪽일수록 많이 늘어남
            o.k = float3(s, d.y, dot(d, float3(_Back.z, 0, -_Back.x)));
            ws += _Back.xyz * _Len * s;
            ws.y -= (d.y - 0.75) * s * 0.3;                         // 꼬리로 갈수록 가운데로 모임
            ws += TransformObjectToWorldNormal(i.n) * ink;
            if (ink > 0) ws += normalize(ws - GetCameraPositionWS()) * 0.14;   // 테두리는 뒤로 물려 바깥 윤곽에만 보임
            o.cs = TransformWorldToHClip(ws);
            return o;
        }
        // 갈래: 높이 0.34m마다 하나, 끝이 뾰족하고 길이가 제각각
        float Tip(V i, out float near)
        {
            float u = i.k.y / 0.34 + _Seed, id = floor(u);
            float w = abs(frac(u) - 0.5) * 2;             // 갈래 가운데 0, 가장자리 1
            near = 0.64 + 0.12 * H(id + 5) - 0.2 * w;     // 주황 → 하늘 경계
            return 0.8 + 0.24 * H(id) - 0.34 * w * w;     // 갈래 끝
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert (A i) { return vert0(i, 0); }
            half4 frag (V i) : SV_Target
            {
                float near, tip = Tip(i, near);
                clip(min(tip - i.k.x, i.k.x - 0.06));     // 몸과 겹치는 앞쪽은 진짜 몸이 보임
                return half4(i.k.x < near ? _Main.rgb : _Deep.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert (A i) { return vert0(i, 0.03); }
            half4 frag (V i) : SV_Target
            {
                float near, tip = Tip(i, near);
                clip(min(tip + 0.035 / max(_Len, 0.3) - i.k.x, i.k.x - 0.06));
                return half4(0.1, 0.07, 0.16, 1);
            }
            ENDHLSL
        }
    }
}

// 녹타 시안: 몸 가장자리에 딱 끊긴 옅은 테두리 빛(만화의 뒤쪽 빛). 원래 색은 그대로 두고 위에 더하기만 함
Shader "Ptc/BossRim"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.42,0.42,1.05,1)
        _Edge ("Edge", Range(0,1)) = 0.58
        _MinY ("Min Y", Float) = -99
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off ZTest LEqual Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Edge; float _MinY;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float oy : TEXCOORD2; };
            V vert (A i) { V o; o.oy = i.pos.y; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(GetWorldSpaceViewDir(i.ws)); half f = 1.0 - saturate(dot(n, v));
                half up = saturate(n.y * 0.5 + 0.62);   // 위 · 옆에서 넓고 아래로 갈수록 가늘어짐
                half e = lerp(1.0, _Edge, up), aa = clamp(fwidth(f), 1e-3, 0.04);
                return half4(_BaseColor.rgb * smoothstep(e - aa, e + aa, f) * smoothstep(_MinY, _MinY + 0.12, i.oy), 0);
            }
            ENDHLSL
        }
    }
}

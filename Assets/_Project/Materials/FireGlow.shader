Shader "AdaptiveArena/Fire Glow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct GlowVertex { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            GlowVertex vert(float4 vertex : POSITION)
            {
                GlowVertex o;
                float3 centre = UnityObjectToViewPos(float3(0,0,0));
                float size = length(unity_ObjectToWorld._m00_m10_m20);
                o.pos = mul(UNITY_MATRIX_P, float4(centre + float3(vertex.xy * size,0),1));
                o.uv = vertex.xy * 2;
                return o;
            }
            half4 frag(GlowVertex i) : SV_Target
            {
                half r = length(i.uv);
                half a = saturate(1-r);
                half flicker = .94 + .06*sin(11*_Time.y + unity_ObjectToWorld._m03);
                return half4(float3(1,.255,.035)*a*a*a*flicker*.64,0);
            }
            ENDCG
        }
    }
}

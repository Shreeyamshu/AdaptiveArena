Shader "AdaptiveArena/Embers"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct FireVertex { float4 position : SV_POSITION; float height : TEXCOORD0; };
            FireVertex vert(float4 vertex : POSITION)
            {
                FireVertex o;
                float h = vertex.y + .5;
                float phase = _Time.y * 8 + unity_ObjectToWorld._m03 * 2;
                vertex.xz *= (1.1 - .95*h) * (1 + .14*sin(phase + 5*h));
                vertex.x += h*h * (.23*sin(phase) + .12*cos(phase*2 + h*6));
                vertex.y += h*h * .16 * sin(phase * 1.3);
                o.position = UnityObjectToClipPos(vertex);
                o.height = h;
                return o;
            }
            half4 frag(FireVertex i) : SV_Target
            {
                return half4(lerp(float3(2,1.2,.19), float3(1.5,.085,.004), smoothstep(.15,.85,i.height)), 1);
            }
            ENDCG
        }
    }
}

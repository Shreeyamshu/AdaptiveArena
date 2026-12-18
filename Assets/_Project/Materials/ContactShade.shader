Shader "AdaptiveArena/Contact Shade"
{
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct ShadeVertex { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            ShadeVertex vert(appdata_base vertex)
            {
                ShadeVertex output;
                // The fortress floor is level. Keep the shade anchored to the slab even
                // when the agent or controller rides slightly above the baked surface.
                float3 world = mul(unity_ObjectToWorld, vertex.vertex).xyz;
                world.y = .014;
                output.position = UnityWorldToClipPos(world);
                output.uv = vertex.texcoord.xy * 2 - 1;
                return output;
            }

            half4 frag(ShadeVertex input) : SV_Target
            {
                float weight = saturate(1 - dot(input.uv, input.uv));
                return half4(.026, .017, .036, .55 * weight * weight);
            }
            ENDCG
        }
    }
}

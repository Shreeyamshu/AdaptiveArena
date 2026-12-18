Shader "AdaptiveArena/Highland Facets"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert noforwardadd
        struct Input { float4 color : COLOR; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = IN.color.rgb;
            o.Emission = IN.color.rgb * float3(.007,.018,.048);
        }
        ENDCG
    }
    Fallback "Diffuse"
}

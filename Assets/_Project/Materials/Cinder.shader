Shader "AdaptiveArena/Cinder"
{
    Properties {
        _RoleTint ("Role tint", Color) = (0,0,0,0)
        _MainTex ("Monster atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        half4 _RoleTint;
        struct Input { float2 uv_MainTex; float3 viewDir; };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 paint = tex2D(_MainTex, IN.uv_MainTex).rgb;
            half eyes = smoothstep(.19,.38,min(paint.r,min(paint.g,paint.b)));
            half rim = pow(1-saturate(dot(normalize(IN.viewDir),o.Normal)),3);
            o.Albedo = paint * half3(.32,.23,.32);
            o.Emission = half3(1,.21,.018)*eyes*(1.25+.15*sin(_Time.y*4))
                       + half3(.16,.017,.005)*rim;
            o.Emission += _RoleTint.rgb * (.17 + .62 * rim + eyes);
            o.Smoothness = .26;
        }
        ENDCG
    }
    Fallback "Diffuse"
}

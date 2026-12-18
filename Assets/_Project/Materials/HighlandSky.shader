Shader "AdaptiveArena/Highland Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct SkyVertex { float4 position : SV_POSITION; float3 ray : TEXCOORD0; };
            SkyVertex vert(float4 vertex : POSITION)
            {
                SkyVertex o;
                o.position = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = smoothstep(0, 1, frac(p));
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x),
                            lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }

            float4 frag(SkyVertex input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float h = saturate(ray.y);
                float3 moon = normalize(float3(-.49,.31,1));
                float d = length(ray - moon);
                float3 sky = lerp(float3(.095,.149,.28), float3(.009,.021,.088), smoothstep(.045,.44,h));
                sky = lerp(sky, float3(.001,.003,.018), smoothstep(.3,.95,h));

                // Sparse stars on a continuous projection over the upper hemisphere.
                float2 field = ray.xz / (1 + h) * 315;
                float seed = hash(floor(field));
                float star = 1 - smoothstep(.025,.235,length(frac(field)-.5));
                sky += star * step(.973,seed) * smoothstep(.11,.4,h) * (.4 + .35*sin(358*seed));

                float2 p = ray.xz / (h + .08) * 2.3;
                float cloud = .52*noise(p) + .26*noise(2.1*p) + .14*noise(4.4*p) + .08*noise(9*p);
                sky = lerp(sky, float3(.104,.15,.26), smoothstep(.49,.72,cloud) * .72 * smoothstep(.05,.32,h));
                sky += float3(.23,.55,1) * (.28*exp(-d*6) + .36*exp(-d*27));
                float2 uv = (ray.xy - moon.xy) * 65;
                float maria = noise(uv) * .58 + noise(uv * 2.4) * .28 + noise(uv * 7) * .14;
                float3 disc = float3(.83,.95,1.08) * (1 - .33*smoothstep(.48,.72,maria));
                sky = lerp(sky, disc, 1-smoothstep(.059,.061,d));
                return float4(sky,1);
            }
            ENDCG
        }
    }
}

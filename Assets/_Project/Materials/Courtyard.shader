Shader "AdaptiveArena/Courtyard"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        struct Input { float3 worldPos; };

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

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.worldPos.xz;
            float radius = length(p);
            float span = max(abs(p.x), abs(p.y));
            float path = min(abs(p.x), abs(p.y));
            float broad = noise(p * .32);
            float grain = noise(p * 7);
            float wear = .55*broad + .3*noise(p*1.5) + .15*grain;
            float3 grass = lerp(float3(.034,.078,.049), float3(.195,.335,.075), smoothstep(.18,.83,wear));
            float edge = min(path - 2.65, radius - 7.8) + 3.8*(wear-.5);
            float3 soil = lerp(float3(.16,.094,.054), float3(.45,.33,.18), wear);
            float3 ground = lerp(soil, grass, smoothstep(-.4,1.25,edge));
            ground *= .83 + grain * .32;

            // Staggered flagstones with chipped corners, a dark joint and a bevel.
            float2 grid = abs(p.x) < abs(p.y) ? p : p.yx;
            grid += .038 * (grain - .5);
            grid.y /= .93;
            grid.x = grid.x / 1.32 + .5 + .5 * fmod(abs(floor(grid.y)),2);
            float tile = hash(floor(grid));
            float2 cell = frac(grid) - .5;
            float2 sides = .5 - abs(cell);
            float seam = min(min(sides.x,sides.y), sides.x + sides.y - .035 - .11*tile);
            float aa = min(.09, fwidth(p.x) + fwidth(p.y)) * .43;
            float fill = smoothstep(.014-aa,.028+aa,seam);
            float bevel = smoothstep(.025-aa,.06+aa,seam);
            float3 paving = lerp(float3(.165,.185,.20), float3(.39,.365,.31), tile);
            paving *= (.63 + .57 * wear + .14 * grain);
            paving *= lerp(.87 - .63 * (cell.x + cell.y), 1, bevel);
            float intact = smoothstep(-.48,.15, -edge + (tile-.55)*1.7);
            float3 colour = lerp(ground * (1-.44*intact), paving, fill*intact);

            // A segmented bronze compass inset identifies the centre of the combat area.
            float angle = atan2(p.y,p.x + .00001);
            float ring = min(abs(radius-6.65), abs(radius-3.3));
            float band = 1-smoothstep(.29-aa,.32+aa,ring);
            float joint = smoothstep(.03,.08,abs(sin(angle*24)));
            float compass = abs(cos(angle*4));
            float points = (1-smoothstep(.01,.06,radius-1.18-1.95*pow(compass,8))) * step(.42,radius);
            float3 slate = float3(.085,.11,.13) * (.7+.48*joint);
            float3 brass = float3(.69,.39,.12) * (.68+.6*wear);
            colour = lerp(colour, slate, band);
            float trim = (1-smoothstep(.028-aa,.05+aa,abs(ring-.19))) * joint;
            colour = lerp(colour, brass, max(trim,points));
            colour *= lerp(1,.5,smoothstep(29.8,32,span));
            o.Albedo = colour;
            // The floor is a single mesh. Keep distant pools visible even when the
            // forward renderer allocates its per-object pixel lights to nearer fires.
            float2 q = abs(p);
            float nearFire = min(distance(q,float2(3.85,23)), distance(q,float2(5.25,10.8)));
            nearFire = min(nearFire,distance(q,float2(17,3.9)));
            nearFire = min(nearFire,distance(q,float2(28.6,5.7)));
            nearFire = min(nearFire,distance(q,float2(23.5,17)));
            nearFire = min(nearFire,distance(float2(q.x,p.y),float2(4.78,28.95)));
            float pool = saturate(1 - nearFire * .188);
            o.Emission = colour * float3(1.45,.34,.045) * pool * pool;
            o.Smoothness = .19 + .18 * intact * wear;
            o.Metallic = .0;
        }
        ENDCG
    }
    Fallback "Diffuse"
}

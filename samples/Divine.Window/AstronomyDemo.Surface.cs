internal sealed partial class AstronomyDemo
{
    private const string Surface = """
        uniform sampler2D noiseTable;
        uniform vec3 toPlanet, toStar;
        uniform float planetSine, starSine, body, pixelAngle;
        const mat3 twist = mat3(0,0.8,0.6, -0.8,0.36,-0.48, -0.6,-0.48,0.64);

        float field(vec3 p) {
            vec3 cell = floor(p), f = fract(p);
            f = f*f*(3.0-2.0*f);
            vec2 uv = mod(cell.xy + vec2(37,17)*cell.z, 256.0) + f.xy;
            vec2 s = textureLod(noiseTable, (uv+0.5)/257.0, 0.0).rg;
            return mix(s.x, s.y, f.z);
        }

        float terrain(vec3 p) {
            float sum = 0.0, weight = 0.51;
            for (int i = 0; i < 7; ++i) {
                sum += field(p)*weight;
                p = twist*p*2.03 + vec3(14,7,10);
                weight *= 0.5;
            }
            return sum;
        }

        float hash(vec2 p) {
            vec3 q = fract(p.xyx*vec3(0.1031,0.1030,0.0973));
            q += dot(q, q.yzx+33.33);
            return fract((q.x+q.y)*q.z);
        }

        vec3 shadeSky(vec3 ray) {
            vec2 uv = vec2(atan(ray.x, ray.z), asin(clamp(ray.y,-1.0,1.0)));
            vec2 p = uv*195.0;
            float seed = hash(floor(p));
            vec2 delta = fract(p)-0.5;
            float spread = clamp(200.0*pixelAngle,0.012,0.3);
            float star = pow(seed, 62.0)*exp(-dot(delta,delta)/(spread*spread));
            float dust = exp(-7.0*abs(dot(ray, vec3(0.32,0.9,-0.29))+0.27));
            vec3 rgb = vec3(0.012,0.022,0.046) + dust*terrain(ray*12.0)*vec3(0.09,0.10,0.16);
            rgb += star*mix(vec3(0.56,0.78,1),vec3(1,0.87,0.68),hash(floor(p)+11.0));

            float s = length(ray-toStar)/starSine;
            float glow = max(0.0, s-1.0);
            float rays = field((ray-toStar)*13.0/max(length(ray-toStar),1e-8));
            float glare = 0.72*exp(-glow*6.0) + (0.18+0.38*rays)*exp(-glow*1.65);
            glare += 0.16*exp(-glow*0.055)*smoothstep(0.00006,0.0005,pixelAngle);
            rgb += vec3(1,0.73,0.45)*glare;
            float impact = length(cross(ray,toPlanet))/planetSine;
            if (dot(ray,toPlanet) > 0.0 && impact >= 1.0) {
                vec3 normal = normalize(ray*dot(toPlanet,ray)-toPlanet);
                float edge = impact-1.0;
                float day = smoothstep(-0.2,0.45,dot(normal,toStar));
                vec3 tint = mix(vec3(1,0.33,0.09),vec3(0.19,0.57,1.0),day);
                rgb += tint*(0.62*exp(-edge*160.0)+0.25*exp(-edge*50.0))
                    *smoothstep(-0.25,0.1,dot(normal,toStar));
            }
            return rgb;
        }

        float clouds(vec3 n) {
            vec3 p = n*7.0;
            vec2 center = vec2(-3.3,1.15);
            vec2 d = p.xy-center;
            float a = 3.65*exp(-0.58*dot(d,d));
            p.xy = center + mat2(cos(a),-sin(a),sin(a),cos(a))*d;
            p.x += 0.68*sin(p.y*1.6+field(p)*1.5);
            float banks = terrain(p*1.45+41.0);
            float cells = terrain(p*10.0+1.6*field(p*4.0));
            return smoothstep(0.45,0.68,banks*0.64+cells*0.36);
        }

        vec3 planet(vec3 n, vec3 ray, float light, float facing) {
            float relief = terrain(n*4.1+vec3(19,1,7));
            float ridges = terrain(n*73.0);
            float height = relief + (ridges-0.5)*0.12;
            float land = smoothstep(0.508,0.519,height);
            vec3 sea = mix(vec3(0.025,0.14,0.31),vec3(0.04,0.57,0.63),smoothstep(0.468,0.515,height));
            float shine = max(0.0,dot(reflect(ray,n),toStar));
            sea += vec3(0.95,0.91,0.81)*(pow(shine,65.0)*0.55+pow(shine,8.0)*0.17);
            float dry = smoothstep(0.37,0.63,terrain(n*5.0+10.0)+0.08*sin(11.0*n.y));
            vec3 rock = mix(vec3(0.14,0.31,0.21),vec3(0.77,0.58,0.37),dry);
            rock = mix(rock, vec3(0.48,0.39,0.33),smoothstep(0.55,0.7,height));
            rock *= 0.48+1.07*ridges;
            float ice = smoothstep(0.72,0.84,abs(n.y)+0.38*(ridges-0.5)) + smoothstep(0.70,0.78,height);
            vec3 ground = mix(mix(sea,rock,land),vec3(0.88,0.94,1),min(1.0,ice));
            float cover = clouds(n);
            float detail = field(n*730.0);
            vec3 cloud = vec3(0.97,0.98,1.0)*(0.83+0.28*detail);
            vec3 rgb = mix(ground,cloud,cover);
            float daylight = smoothstep(-0.10,0.22,light);
            rgb *= vec3(0.018,0.037,0.085)+vec3(1.14,1.10,1.05)*sqrt(max(0.0,light));
            float rim = pow(1.0-facing,3.0);
            rgb = mix(rgb, vec3(0.32,0.65,1.0),daylight*(0.10+0.75*rim));
            rgb += vec3(0.22,0.36,0.62)*rim*daylight;
            float twilight = exp(-abs(light)*14.0);
            rgb += vec3(0.63,0.21,0.08)*twilight*(0.23+rim+cover*0.32);
            rgb += vec3(0.024,0.065,0.14)*(0.4+cover)*exp(-abs(light)*6.0);
            float towns = smoothstep(0.74,0.9,field(n*1900.0))*smoothstep(0.52,0.68,field(n*110.0));
            rgb += vec3(1,0.59,0.19)*towns*land*(1.0-cover)*(1.0-daylight);
            return rgb;
        }

        float crater(vec3 n, float frequency) {
            vec3 p = n*frequency;
            vec3 cell = floor(p);
            float seed = hash(cell.xy+cell.z*17.0);
            vec3 delta = fract(p)-0.5;
            float radius = 0.11+0.27*seed;
            float d = length(delta)/radius;
            float wall = exp(-55.0*(d-0.83)*(d-0.83));
            float floorShade = 1.0-smoothstep(0.55,0.96,d);
            float slope = dot(delta,toStar-n*dot(n,toStar))/radius;
            return (0.18-0.75*slope)*wall-0.26*floorShade;
        }

        vec3 shadeSphere(vec3 ray, vec3 normal) {
            float facing = clamp(dot(-ray,normal),0.0,1.0);
            float light = dot(normal,toStar);
            if (body > 2.5)
                return mix(vec3(1.0,0.72,0.31),vec3(1.05,1.04,0.95),sqrt(facing));
            if (body > 1.5)
                return planet(normal,ray,light,facing);

            float basalt = smoothstep(0.32,0.63,terrain(normal*4.0));
            float rock = terrain(normal*32.0);
            float grain = field(normal*265.0);
            float relief = 0.67+0.56*rock+0.28*(grain-0.5);
            relief += crater(normal,5.3) + 0.67*crater(normal,15.0) + 0.44*crater(normal,31.0);
            vec3 albedo = mix(vec3(0.28,0.26,0.26),vec3(0.81,0.77,0.72),basalt);
            return albedo*relief*(vec3(0.018,0.026,0.046)+sqrt(max(0.0,light)));
        }
        """;
}

shader_type canvas_item;
render_mode unshaded;

uniform sampler2D media : source_color, filter_linear;
uniform bool has_media;
uniform bool has_art;
uniform sampler2D decor : source_color, filter_linear;
uniform sampler2D frost : source_color, filter_linear, repeat_enable;
uniform sampler2D heat : source_color, filter_linear, repeat_enable;
uniform int world;
uniform int page;
uniform vec2 panel_size;

float hash(float n) {
    return fract(sin(n * 127.1) * 4375.5453);
}

float ridge(float x, float freq) {
    float f = x * freq;
    return mix(hash(floor(f)), hash(floor(f) + 1.0), fract(f));
}

float disc(vec2 p, float radius) {
    return 1.0 - smoothstep(radius - .002, radius + .002, length(p));
}

vec3 islands(vec2 uv, float aspect, float t) {
    vec2 p = vec2((uv.x - .5) * aspect, uv.y);
    vec3 sky = vec3(.025,.40,.63);
    vec3 glow = vec3(.79,.99,.77);
    vec3 stone = vec3(.025,.22,.29);
    if (world == 1) {
        sky = vec3(.22,.12,.62);
        glow = vec3(1.,.65,.95);
        stone = vec3(.15,.06,.36);
    } else if (world == 2) {
        sky = vec3(.09,.38,.76);
        glow = vec3(1.,.68,.38);
        stone = vec3(.14,.12,.29);
    }
    vec3 col = mix(sky, glow, smoothstep(-.12,.63,p.y));
    vec2 sun = p - vec2(.079,.324);
    col += glow * (.12 * disc(sun,.238) + .15 * disc(sun,.20));
    col = mix(col,vec3(1.,1.,.87),disc(sun,.163));
    float stripe = floor(p.y * 58.);
    float cloud = fract(p.x * .77 + t * .016 + hash(stripe));
    col = mix(col, vec3(1.), .27 * step(.72,cloud) * step(.31,hash(stripe)));
    float h = .59 - ridge(p.x + .025,10.)*.2;
    col = mix(col,mix(sky,glow,.49),step(h,p.y));
    float shift = p.x + t * .002;
    float mountain = .64 - .24 * ridge(shift,6.) - .038 * ridge(shift,30.);
    col = mix(col,mix(stone,sky,.56),step(mountain,p.y));
    float x = p.x + .17;
    float y = p.y - .30;
    if (world == 0) {
        float arch = length(vec2(x,y));
        float opening = step(.18,abs(atan(y,x)));
        float blocks = step(.06,fract(atan(y,x)*3.82));
        if (arch > .108 && arch < .151 && opening * blocks > .5) {
            col = mix(stone,glow,.18*step(.137,arch));
        }
        float pillar = abs(abs(x) - .129);
        float width = .024 + .021*max(y,0.) + .012*step(.82,fract(y*9.));
        if (pillar < width && y > .005) {
            col = mix(stone,sky,.47*step(.01,pillar));
        }
        col = mix(col,glow,disc(vec2(x,y+.012*sin(t*2.)),.038));
    } else {
        float cell = floor((p.x + .29)*6.);
        float side = fract((p.x + .29)*6.);
        float tip = .19 + .29 * hash(cell+8.);
        float edge = abs(side-.5)*.27 + tip;
        if (p.y > edge && abs(side-.5) < .39) {
            col = mix(stone,glow,.24 + .37 * step(.5,side));
        }
    }
    if (p.y > .61) {
        float wave = sin(p.y*230. + sin(p.x*35. + t*2.)*1.2 + t*3.);
        col = mix(sky,stone,.18 + (p.y-.61)*2.);
        col += glow * smoothstep(.61,.99,wave)*.29;
    }
    float near_edge = .68 - .14*ridge(shift + .73,9.) + .14*(1.-smoothstep(.02,.26,abs(p.x)));
    col = mix(col,stone,step(near_edge,p.y));
    return col;
}

vec3 shrine(vec2 uv) {
    vec2 p = (uv - vec2(.48,.47))*vec2(1.78,1.);
    float d = length(p);
    float a = atan(p.y,p.x) + .07*TIME;
    float beam = pow(.5+.5*sin(17.*a + 2.*sin(11.*a)),5.);
    vec2 left = vec2(.067+.772*uv.x,.295+.624*uv.y);
    vec2 right = vec2(.601+.743*(uv.x-.48),.17+.76*uv.y);
    vec4 stone = texture(decor,uv.x < .48 ? left : right);
    float leftMask = smoothstep(.632,.707,left.y) * smoothstep(.39,.406,left.x);
    float rightMask = smoothstep(.66,.72,right.y) * (1.-smoothstep(.644,.67,right.x));
    stone.a *= 1.-(uv.x < .48 ? leftMask : rightMask);
    vec3 base = mix(vec3(.01,.022,.23),stone.rgb*vec3(.84,1.26,1.96),stone.a);
    vec3 glow = vec3(.25,.42,1.)*(.13+beam*.36)*max(0.,1.-d);
    return base + glow + vec3(.78,.87,1.)*.025/(.009+d*d);
}

float turbulence(vec2 p) {
    vec2 u = fract(p);
    u *= u * (3. - 2. * u);
    float i = dot(floor(p), vec2(1., 157.));
    return mix(mix(hash(i), hash(i+1.), u.x), mix(hash(i+157.), hash(i+158.), u.x), u.y);
}

vec3 elements(vec2 uv) {
    vec4 ring = texture(decor, uv);
    vec2 p = (uv - .5) * vec2(1.78, 1.);
    // Sweep both elements around the edge of the rotating ring.
    float radius = length(p * vec2(1., .83));
    float angle = atan(p.y, abs(p.x) + .001);
    vec2 flow = vec2(radius, angle + .68 * TIME);
    float curl = turbulence(flow * vec2(12., 4.)) - .5;
    flow.x += curl * .068;
    float streak = turbulence(flow * vec2(69., 10.));
    vec2 flurry = flow * vec2(182., 32.) + streak * 1.4;
    float drift = turbulence(flurry) + .48 * turbulence(flurry * 2.4);
    vec3 snow = texture(frost, flow * vec2(2., .36)).rgb;
    vec3 ice = snow * vec3(.84, .96, 1.) * (.14 + 1.26 * smoothstep(.38, 1.46, drift + .72 * (streak-.5)));
    vec2 flames = vec2((flow.x-.33)*1.14 + streak * .048, flow.y * .26);
    vec3 fire = texture(heat, flames).rgb;
    fire = max(fire, texture(heat, flames * vec2(1.8, 1.3) + .4).rgb * vec3(.95,.57,.32));
    vec3 field = p.x < 0. ? ice : fire * 1.48;
    float edge = flow.x + .04 * streak;
    vec3 center = mix(vec3(.005,.018,.042), ring.rgb * 1.1, ring.a);
    return mix(center, field, smoothstep(.31, .57, edge));
}

void fragment() {
    float aspect = panel_size.x / panel_size.y;
    vec3 col;
    if (has_media) {
        vec2 size = vec2(textureSize(media,0));
        float ratio = size.x / max(size.y,1.);
        vec2 crop = min(vec2(aspect/ratio,ratio/aspect),vec2(1.));
        col = texture(media,(UV-.5)*crop+.5).rgb;
    } else {
        col = islands(UV,aspect,TIME);
    }
    vec3 ink = vec3(.018,.043,.115);
    float dim = 0.;
    if (page == 2 || page == 3) {
        if (has_art) { col = world == 1 ? shrine(UV) : elements(UV); }
        dim = world == 0 ? .35 : .12;
    } else if (page >= 4) {
        dim = .1;
    }
    COLOR = vec4(mix(col,ink,dim),1.);
}

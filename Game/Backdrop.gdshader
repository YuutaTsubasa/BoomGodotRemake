shader_type canvas_item;
render_mode unshaded;

uniform sampler2D media : source_color, filter_linear;
uniform bool has_media;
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
    float dim = smoothstep(.34,.95, UV.y)*.94;
    if (page == 1) {
        dim = .18 + .79*smoothstep(.23,1.,UV.y);
    } else if (page == 2) {
        dim = .73;
    } else if (page == 3) {
        dim = .1;
    }
    COLOR = vec4(mix(col,ink,dim),1.);
}

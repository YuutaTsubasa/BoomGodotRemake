shader_type spatial;
render_mode unshaded, cull_disabled;

uniform float center_x = .5;

float ellipse(vec2 p, vec2 size) {
    float d = length(p / size);
    float aa = max(.005, fwidth(d) * .5);
    return 1. - smoothstep(1. - aa, 1. + aa, d);
}

void fragment() {
    vec2 eye = UV - vec2(center_x, .365);
    vec3 sclera = mix(vec3(.78,.85,.94), vec3(.99), smoothstep(-.25, .03, eye.y));
    vec3 ink = vec3(.018,.036,.062);
    vec3 iris = mix(vec3(.008,.22,.15), vec3(.07,.85,.49), smoothstep(-.18,.18,eye.y));
    vec3 color = mix(sclera, ink, ellipse(eye, vec2(.14,.29)));
    color = mix(color, iris, ellipse(eye, vec2(.123,.27)));
    color = mix(color, ink, ellipse(eye, vec2(.083,.226)));
    color = mix(color, vec3(1.), ellipse(eye + vec2(.022,.071), vec2(.038,.053)));
    ALBEDO = color;
}

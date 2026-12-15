shader_type spatial;
render_mode unshaded;

uniform vec4 paint : source_color;

void fragment() {
    vec3 key = normalize(vec3(-.45, .74, .52));
    vec3 normal = normalize(NORMAL);
    float facing = max(dot(normal, VIEW), 0.);
    float diffuse = smoothstep(-.58, .85, dot(normal, key));
    float glint = pow(max(dot(normal, normalize(VIEW + key)), 0.), 24.);
    float edge = pow(1. - facing, 3.);
    vec3 shade = mix(paint.rgb * vec3(.42, .48, .6), paint.rgb * 1.08, diffuse);
    ALBEDO = shade + vec3(.92, .96, 1.) * (glint * .62 + edge * .24);
}

shader_type spatial;
render_mode cull_disabled, unshaded;

varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX,1.)).xyz;
}

void fragment() {
    vec3 local = world - CAMERA_POSITION_WORLD;
    if (length(local.xz) < 6.25 && local.y > -3.55) {
        discard;
    }
    float across = abs(UV.x * 2.0 - 1.0);
    float tread = fract(UV.y * .38);
    float lane = smoothstep(.88, .94, across);
    float seam = smoothstep(.955, .99, tread);
    float arrows = smoothstep(.89,.93,fract((UV.y + across * 1.8 - TIME * 3.) * .14));
    vec3 slate = mix(vec3(.025,.067,.108),vec3(.08,.19,.26),across);
    vec3 energy = vec3(.12, .96, .89);
    ALBEDO = slate * (1.-.7*seam) + energy * (lane + .24 * arrows + .12*step(.86,across));
}

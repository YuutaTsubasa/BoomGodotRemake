shader_type spatial;
render_mode cull_disabled, unshaded;
uniform sampler2D diffuse : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 tint : source_color = vec4(1.0);
uniform float threshold = 0.0;
varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 local = world - CAMERA_POSITION_WORLD;
    float radius = length(local.xz);
    float near_floor = -3.65 - max(0.0, 6.3 - radius) * 1.7;
    if (radius < 13.5 && local.y > near_floor && local.y < 6.0) {
        discard;
    }
    vec4 color = texture(diffuse, UV) * tint;
    if (color.a < threshold) {
        discard;
    }
    float diffuse_light = .87 + .32 * max(dot(NORMAL,normalize(vec3(.6,.85,.3))),0.);
    ALBEDO = color.rgb * diffuse_light;
}

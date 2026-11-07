shader_type canvas_item;
render_mode unshaded;

uniform vec2 canvas_size = vec2(1920.0, 1080.0);
uniform vec2 cut_start;
uniform vec2 cut_end;
uniform float split_pixels = 8.0;
uniform float progress : hint_range(0.0, 1.0) = 0.0;

void fragment() {
    vec2 point = UV * canvas_size;
    vec2 tangent = normalize(cut_end - cut_start);
    vec2 normal = vec2(-tangent.y, tangent.x);
    float along = dot(point - cut_start, tangent) / length(cut_end - cut_start);
    float distance_to_cut = dot(point - cut_start, normal);
    float revealed = 1.0 - smoothstep(progress - 0.025, progress, along);
    float displacement = split_pixels * revealed;
    float side = distance_to_cut >= 0.0 ? 1.0 : -1.0;
    vec2 source_uv = UV - normal * side * displacement / canvas_size;
    vec3 scene = texture(TEXTURE, clamp(source_uv, vec2(0.0), vec2(1.0))).rgb;
    float gap = (1.0 - smoothstep(max(0.0, displacement - 0.8), displacement + 0.8, abs(distance_to_cut))) * revealed;
    scene *= 1.0 - gap;

    float scale = canvas_size.y / 1080.0;
    float edge = abs(abs(distance_to_cut) - displacement);
    float glow = exp(-edge / (12.0 * scale)) * revealed;
    float core = exp(-edge / (1.1 * scale)) * revealed;
    // A short, bright blade travels along the fracture, then leaves the two glowing lips.
    float head = exp(-pow((along - progress) / 0.035, 2.0));
    float blade = exp(-abs(distance_to_cut) / (4.0 * scale)) * head;
    scene += vec3(0.24, 0.04, 0.42) * glow * 0.65;
    scene += vec3(0.42, 0.12, 0.64) * (core * 0.85 + blade * 1.8);
    COLOR = vec4(scene, 1.0);
}

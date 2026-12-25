shader_type spatial;
// Simple water that is not drawn inside a boat. The cut-out table comes from "waterCutOut" in the .ship.json.
render_mode cull_disabled;
uniform sampler2D cut_out : filter_linear, repeat_disable;
uniform vec4 cut_range; // aft, fore, lowest, highest
uniform mat4 to_ship;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 s = (to_ship * vec4(world, 1.0)).xyz;
	vec2 at = vec2((s.z - cut_range.x) / (cut_range.y - cut_range.x), (s.y - cut_range.z) / (cut_range.w - cut_range.z));
	if (at.x > 0.0 && at.x < 1.0 && at.y < 1.0) {
		vec2 cells = vec2(textureSize(cut_out, 0));
		float room = texture(cut_out, (clamp(at, 0.0, 1.0) * (cells - 1.0) + 0.5) / cells).r;
		if (abs(s.x) < room) discard;
	}
	ALBEDO = vec3(0.02, 0.16, 0.18);
	ROUGHNESS = 0.12;
	METALLIC = 0.0;
}

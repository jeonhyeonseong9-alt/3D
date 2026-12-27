shader_type spatial;
// 공격 직전 섬광: 십자 빛줄기 + 대각선 잔빛 + 고리. 벽 너머에서도 보이고 항상 카메라를 바라봅니다.
render_mode unshaded, blend_add, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform vec4 col : source_color = vec4(1.0, 0.2, 0.25, 1.0);
uniform float power = 1.0;
uniform float spin = 0.0;
uniform float ring_r = 0.5;

void vertex() {
	mat4 bb = mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	float s = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * bb * mat4(vec4(s, 0, 0, 0), vec4(0, s, 0, 0), vec4(0, 0, s, 0), vec4(0, 0, 0, 1));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float c = cos(spin);
	float sn = sin(spin);
	vec2 q = vec2(c * p.x - sn * p.y, sn * p.x + c * p.y);
	float r = length(p);
	float core = exp(-r * r * 60.0);
	float halo = exp(-r * 5.0) * 0.55;
	float h = exp(-abs(q.y) * 70.0) * exp(-abs(q.x) * 1.6);
	float v = exp(-abs(q.x) * 70.0) * exp(-abs(q.y) * 2.6);
	vec2 d = vec2(q.x + q.y, q.x - q.y) * 0.7071;
	float diag = (exp(-abs(d.y) * 110.0) * exp(-abs(d.x) * 5.0) + exp(-abs(d.x) * 110.0) * exp(-abs(d.y) * 5.0)) * 0.6;
	float ring = exp(-pow((r - ring_r) * 18.0, 2.0)) * 0.7;
	float edge = smoothstep(1.0, 0.85, r);
	float a = (core * 2.5 + halo + h * 1.3 + v + diag + ring) * power * edge;
	vec3 tint = mix(col.rgb, vec3(1.0), clamp(core * 1.6 + (h + v) * 0.35, 0.0, 1.0));
	ALBEDO = tint * (1.0 + core * 2.5);
	ALPHA = clamp(a, 0.0, 1.0);
}

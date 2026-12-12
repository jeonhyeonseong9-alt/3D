shader_type spatial;
// 적 머리 위 체력 막대: 항상 카메라를 바라봅니다.
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

instance uniform float fill = 1.0;
uniform vec4 fill_col : source_color = vec4(1.0, 0.36, 0.45, 1.0);

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
	vec2 uv = UV;
	bool edge = uv.x < 0.035 || uv.x > 0.965 || uv.y < 0.2 || uv.y > 0.8;
	vec3 c = uv.x < fill ? fill_col.rgb : vec3(0.16, 0.12, 0.22);
	ALBEDO = edge ? vec3(0.08, 0.06, 0.12) : c;
}

shader_type spatial;
// 적 머리 위 체력 막대: 항상 카메라를 바라봅니다.
// fill = 현재 체력, trail = 방금 잃은 체력을 보여 주는 흰 줄의 끝(천천히 fill까지 줄어듦)
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

instance uniform float fill = 1.0;
instance uniform float trail = 1.0;
uniform vec4 fill_col : source_color = vec4(1.0, 0.36, 0.45, 1.0);

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
	vec2 uv = UV;
	bool edge = uv.x < 0.035 || uv.x > 0.965 || uv.y < 0.2 || uv.y > 0.8;
	vec3 c = vec3(0.16, 0.12, 0.22);
	if (uv.x < fill) {
		c = fill_col.rgb;
	} else if (uv.x < trail) {
		c = vec3(0.98, 0.96, 1.0);
	}
	ALBEDO = edge ? vec3(0.08, 0.06, 0.12) : c;
}

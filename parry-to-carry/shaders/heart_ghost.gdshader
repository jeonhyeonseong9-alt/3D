shader_type canvas_item;
// 방금 잃은 하트: 하얀 하트가 잠깐 남았다가 위에서부터 줄어듦(level 1 → 0)

uniform float level = 0.0;

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	float keep = step(1.0 - level, UV.y);
	COLOR = vec4(0.98, 0.96, 1.0, c.a * keep * 0.95);
}

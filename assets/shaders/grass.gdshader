shader_type spatial;
render_mode cull_disabled;

global uniform vec4 grass_color : source_color;
global uniform vec4 grass_tip_color : source_color;
uniform sampler2D noise;
uniform float noiseScale = 20.0;
uniform float noiseStrength = 0.25;
uniform float normalBlend : hint_range(0.0, 1.0) = 0.4;

varying vec3 worldPos;

void vertex() {
	worldPos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;

	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), normalBlend));
}

void fragment() {
	float n = texture(noise, worldPos.xz / noiseScale).r;
	vec3 col = mix(grass_color.rgb, grass_tip_color.rgb, UV.y);
	col *= 1.0 + (n - 0.5) * 2.0 * noiseStrength;

	col *= mix(0.6, 1.0, UV.y);
	ALBEDO = col;
	ROUGHNESS = 0.9;
	if (!FRONT_FACING) {
		NORMAL = -NORMAL;
	}
}
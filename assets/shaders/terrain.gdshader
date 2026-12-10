shader_type spatial;

uniform sampler2D mask : filter_linear, repeat_disable, hint_default_black;
uniform vec2 map_origin = vec2(-1250.0, -1250.0);
uniform vec2 map_size = vec2(2500.0, 2500.0);

global uniform vec4 grass_color : source_color;
uniform vec4 color_dirt  : source_color = vec4(0.45, 0.33, 0.2, 1.0);
uniform vec4 color_rock  : source_color = vec4(0.4, 0.4, 0.42, 1.0);

uniform float slope_start = 0.35;
uniform float slope_end = 0.6;

varying vec3 w_pos;
varying vec3 w_nrm;

void vertex() {
	w_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	w_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec2 muv = (w_pos.xz - map_origin) / map_size;
	vec3 m = texture(mask, muv).rgb;

	float slope = 1.0 - clamp(normalize(w_nrm).y, 0.0, 1.0);
	float s = smoothstep(slope_start, slope_end, slope);
	m = mix(m, vec3(0.0, 0.0, 1.0), s);

	m /= max(m.r + m.g + m.b, 0.0001);

	ALBEDO = grass_color.rgb * m.r + color_dirt.rgb * m.g + color_rock.rgb * m.b;
	ROUGHNESS = 0.9;
}
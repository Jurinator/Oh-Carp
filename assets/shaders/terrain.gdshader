shader_type spatial;

uniform sampler2D mask : filter_linear, repeat_disable, hint_default_black;
uniform vec2 map_origin = vec2(-1250.0, -1250.0);
uniform vec2 map_size = vec2(2500.0, 2500.0);

uniform sampler2D grass_col : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D grass_nrm : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D grass_h   : repeat_enable, filter_linear_mipmap;

uniform sampler2D dirt_col  : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D dirt_nrm  : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D dirt_h    : repeat_enable, filter_linear_mipmap;

uniform sampler2D rock_col  : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D rock_nrm  : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D rock_h    : repeat_enable, filter_linear_mipmap;

uniform vec4 tint_grass : source_color = vec4(1.0);
uniform vec4 tint_dirt  : source_color = vec4(1.0);
uniform vec4 tint_rock  : source_color = vec4(1.0);

uniform float tex_scale = 0.3;     // zemla/trava
uniform float rock_scale = 0.15;   // kamn
uniform float blend_depth = 0.15;  // blend robov

uniform float slope_start = 0.35;  // slope za auto rock
uniform float slope_end = 0.6;     // end slope

varying vec3 w_pos;
varying vec3 w_nrm;

void vertex() {
	w_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	w_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

// unstreatchej cliffe
vec3 rock_tri(vec3 p, vec3 n) {
	vec3 w = pow(abs(n), vec3(4.0));
	w /= (w.x + w.y + w.z);
	return texture(rock_col, p.zy * rock_scale).rgb * w.x
	     + texture(rock_col, p.xz * rock_scale).rgb * w.y
	     + texture(rock_col, p.xy * rock_scale).rgb * w.z;
}

void fragment() {
	vec2 muv = (w_pos.xz - map_origin) / map_size;
	vec3 m = texture(mask, muv).rgb;   // R grass, G dirt, B rock

	// strmo = kamn
	float slope = 1.0 - clamp(normalize(w_nrm).y, 0.0, 1.0);
	float s = smoothstep(slope_start, slope_end, slope);
	m = mix(m, vec3(0.0, 0.0, 1.0), s);

	vec2 p = w_pos.xz * tex_scale;
	vec2 pr = w_pos.xz * rock_scale;

	float h0 = (texture(grass_h, p).r + m.r) * step(0.001, m.r);
	float h1 = (texture(dirt_h,  p).r + m.g) * step(0.001, m.g);
	float h2 = (texture(rock_h, pr).r + m.b) * step(0.001, m.b);

	float top = max(h0, max(h1, h2)) - blend_depth;
	float b0 = max(h0 - top, 0.0);
	float b1 = max(h1 - top, 0.0);
	float b2 = max(h2 - top, 0.0);
	float sum = max(b0 + b1 + b2, 0.0001);
	b0 /= sum; b1 /= sum; b2 /= sum;

	vec3 c = texture(grass_col, p).rgb * tint_grass.rgb * b0
	       + texture(dirt_col,  p).rgb * tint_dirt.rgb  * b1
	       + rock_tri(w_pos, w_nrm)    * tint_rock.rgb  * b2;

	vec3 n = texture(grass_nrm, p).rgb * b0
	       + texture(dirt_nrm,  p).rgb * b1
	       + texture(rock_nrm, pr).rgb * b2;

	ALBEDO = c;
	NORMAL_MAP = n;
	ROUGHNESS = 0.9;
}
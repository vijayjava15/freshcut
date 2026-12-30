shader_type spatial;
// Glazed wall or floor tiles laid by world position, so every wall lines up.
uniform vec3 tile_colour : source_color = vec3(0.86, 0.88, 0.86);
uniform vec3 grout_colour : source_color = vec3(0.45, 0.45, 0.42);
uniform float tile_size = 0.2;
uniform float grout = 0.02;
uniform float shine : hint_range(0.0, 1.0) = 0.8;
uniform float dirt : hint_range(0.0, 1.0) = 0.3;
varying vec3 place;
varying vec3 facing;

float rnd(vec2 v) { v = fract(v * vec2(0.1031, 0.1030)); v += dot(v, v.yx + 33.33); return fract((v.x + v.y) * v.x * 7.0); }
float soft(vec2 v) {
	vec2 i = floor(v), f = fract(v); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(rnd(i), rnd(i + vec2(1, 0)), f.x), mix(rnd(i + vec2(0, 1)), rnd(i + vec2(1, 1)), f.x), f.y);
}
void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz + 100.0;
	facing = abs((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
void fragment() {
	vec2 uv = facing.y > 0.5 ? place.xz : (facing.x > 0.5 ? place.zy : place.xy);
	vec2 cell = uv / tile_size, f = fract(cell);
	vec2 d = min(f, 1.0 - f);
	float blur = max(fwidth(cell.x), fwidth(cell.y));
	float line = 1.0 - smoothstep(grout, grout + max(blur, 0.01), min(d.x, d.y));
	line *= 1.0 - smoothstep(0.25, 0.8, blur) * 0.8;
	float tone = 0.94 + 0.09 * rnd(floor(cell) + 3.0);
	float stain = smoothstep(0.45, 0.9, soft(uv * 2.3) * 0.6 + soft(uv * 7.0) * 0.4) * dirt;
	vec3 c = mix(tile_colour * tone, grout_colour, line);
	ALBEDO = c * mix(vec3(1.0), vec3(0.72, 0.64, 0.55), stain);
	ROUGHNESS = mix(mix(0.8, 0.14, shine), 0.9, max(line, stain * 0.6));
}

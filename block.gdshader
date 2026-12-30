shader_type spatial;
// A used butcher's block: tree rings, knife marks and dark wet patches in the middle.
uniform vec3 wood_light : source_color = vec3(0.66, 0.47, 0.29);
uniform vec3 wood_dark : source_color = vec3(0.38, 0.23, 0.13);
varying vec3 p;
float rnd(vec2 v) { v = fract(v * vec2(0.1031, 0.1030)); v += dot(v, v.yx + 33.33); return fract((v.x + v.y) * v.x * 7.0); }
float soft(vec2 v) {
	v += 40.0;
	vec2 i = floor(v), f = fract(v); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(rnd(i), rnd(i + vec2(1, 0)), f.x), mix(rnd(i + vec2(0, 1)), rnd(i + vec2(1, 1)), f.x), f.y);
}
float cuts(vec2 v, float angle, float density) {
	vec2 r = mat2(vec2(cos(angle), sin(angle)), vec2(-sin(angle), cos(angle))) * v;
	float row = floor(r.y * density);
	float on = step(0.55, rnd(vec2(row, floor(r.x * 7.0 + rnd(vec2(row, 3.0)) * 5.0)) + 60.0));
	float line = abs(fract(r.y * density) - 0.5);
	return on * (1.0 - smoothstep(0.0, 0.09, line));
}
void vertex() { p = VERTEX; }
void fragment() {
	bool upper = abs(NORMAL.y) >= 0.0 && p.y > 0.0;
	float r = length(p.xz + vec2(0.03, -0.02)) + (soft(p.xz * 9.0) - 0.5) * 0.03;
	float ring = 0.5 + 0.5 * sin(r * 260.0 + soft(p.xz * 20.0) * 4.0);
	vec3 c = mix(wood_dark, wood_light, 0.45 + 0.4 * ring * (0.6 + 0.4 * soft(p.xz * 60.0)));
	if (p.y < 0.045) { // the bark side
		float side = soft(vec2(atan(p.x, p.z) * 14.0, p.y * 12.0));
		c = mix(wood_dark * 0.6, wood_dark * 1.2, side);
	}
	float marks = max(cuts(p.xz, 0.3, 90.0), max(cuts(p.xz, -0.5, 80.0), cuts(p.xz, 1.5, 85.0)));
	float used = 1.0 - smoothstep(0.12, 0.34, length(p.xz));
	c *= 1.0 - marks * 0.35 * (0.4 + used);
	float wet = used * smoothstep(0.35, 0.7, soft(p.xz * 13.0));
	c = mix(c, vec3(0.20, 0.055, 0.04), wet * 0.5);
	ALBEDO = c;
	ROUGHNESS = mix(0.8, 0.35, wet);
}

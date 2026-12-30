shader_type spatial;
// Procedural raw meat. The pattern is solid: it is worked out from the position inside the
// original block, so a cut anywhere shows the matching grain, marbling and fat.

uniform bool inside = false;                 // true for faces made by the knife
uniform vec3 half_size = vec3(0.16, 0.05, 0.09); // set from code
uniform vec3 lean_dark : source_color = vec3(0.36, 0.06, 0.06);
uniform vec3 lean_light : source_color = vec3(0.62, 0.17, 0.15);
uniform vec3 fat_colour : source_color = vec3(0.86, 0.77, 0.67);
uniform float marbling : hint_range(0.0, 1.0) = 0.7;
uniform float fat_edge = 0.007;              // metres
uniform float wetness : hint_range(0.0, 1.0) = 0.75;

uniform float roundness = 3.2;
uniform float seams : hint_range(0.0, 1.0) = 1.0;
uniform float membrane : hint_range(0.0, 1.0) = 0.35;
uniform bool has_bone = false;
uniform float age = 0.0;                     // nights since it was fresh
varying vec3 p;
varying vec2 bone_at; // distance from the bone, measured in bone radii

float hash3(vec3 v) {
	v = fract(v * 0.1031);
	v += dot(v, v.zyx + 31.32);
	return fract((v.x + v.y) * v.z);
}
vec2 hash2(vec2 v) {
	vec3 a = fract(vec3(v.xyx) * vec3(0.1031, 0.1030, 0.0973));
	a += dot(a, a.yzx + 33.33);
	return fract((a.xx + a.yz) * a.zy);
}
float noise(vec3 v) {
	v += 50.0;
	vec3 i = floor(v), f = fract(v);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(mix(hash3(i), hash3(i + vec3(1, 0, 0)), f.x), mix(hash3(i + vec3(0, 1, 0)), hash3(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash3(i + vec3(0, 0, 1)), hash3(i + vec3(1, 0, 1)), f.x), mix(hash3(i + vec3(0, 1, 1)), hash3(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float fbm(vec3 v) {
	return noise(v) * 0.55 + noise(v * 2.1 + 3.7) * 0.3 + noise(v * 4.3 + 9.1) * 0.15;
}
// x: distance to the border between cells, y: random value of the cell
vec2 cells(vec2 v) {
	v += 50.0;
	vec2 i = floor(v), f = fract(v);
	float d1 = 9.0, d2 = 9.0, id = 0.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 o = vec2(float(x), float(y));
			vec2 h = hash2(i + o);
			float d = length(o + h - f);
			if (d < d1) { d2 = d1; d1 = d; id = h.x; }
			else if (d < d2) { d2 = d; }
		}
	}
	return vec2(d2 - d1, id);
}

void vertex() {
	p = vec3(UV, UV2.x);
	bone_at = CUSTOM0.xy;
}

void fragment() {
	vec3 warp = vec3(noise(p * 17.0), noise(p * 17.0 + 7.3), noise(p * 17.0 + 13.9)) - 0.5;
	vec3 fine = vec3(noise(p * 61.0 + 2.0), noise(p * 61.0 + 5.1), noise(p * 61.0 + 8.7)) - 0.5;
	vec2 across = p.yz + warp.yz * 0.045 + fine.yz * 0.009; // the grain runs along x

	// Fine muscle fibres, faded out where they would be smaller than a pixel.
	vec2 fibre = cells(across * 270.0);
	float fade = 1.0 - smoothstep(0.35, 1.0, max(fwidth(across.x), fwidth(across.y)) * 270.0);
	float fibre_line = (1.0 - smoothstep(0.0, 0.22, fibre.x)) * fade;

	// Fat between the big muscles, and thin marbling inside them.
	vec2 muscle = cells(across * vec2(17.0, 21.0) + 0.35);
	float seam_width = 0.11 * smoothstep(0.38, 0.8, noise(p * vec3(22.0, 40.0, 40.0) + 1.7)); // fades in and out
	float seam = (1.0 - smoothstep(seam_width * 0.4, seam_width + 0.012, muscle.x)) * smoothstep(0.0, 0.03, seam_width) * seams;
	float vein = 1.0 - abs(2.0 * fbm(vec3(p.x * 20.0, across * 85.0)) - 1.0);
	float marble = smoothstep(0.9, 0.985, vein) * smoothstep(0.38, 0.62, noise(p * 32.0 + 4.0)) * marbling;

	// A band of fat along the back edge, following the original surface.
	vec3 s = pow(abs(p / half_size), vec3(roundness));
	float back = half_size.z * pow(max(0.0, 1.0 - s.x - 0.45 * s.y), 1.0 / roundness);
	float band = fat_edge * (0.45 + 1.3 * noise(p * 30.0 + 2.0));
	float edge = 1.0 - smoothstep(band - 0.0012, band + 0.0012, p.z + back);
	edge *= step(0.0001, fat_edge);

	float fat = max(edge, max(seam * 0.85, marble * 0.8));

	vec3 lean = mix(lean_dark, lean_light, fbm(p * vec3(18.0, 55.0, 55.0)));
	lean *= mix(1.0, 0.82 + 0.36 * fibre.y, fade);
	lean *= 0.9 + 0.2 * muscle.y;
	lean = mix(lean, lean_light * 1.25, fibre_line * 0.35);

	vec3 fat_tint = fat_colour * (0.86 + 0.2 * fbm(p * 90.0));
	fat_tint = mix(fat_tint, vec3(0.80, 0.36, 0.30), 0.22 * noise(p * 60.0));

	if (!inside) {
		// The outside is darker, with patches of thin silvery skin.
		lean *= 0.78;
		float skin = smoothstep(0.66 - membrane * 0.4, 0.92 - membrane * 0.4, fbm(p * vec3(14.0, 34.0, 34.0) + 5.0));
		lean = mix(lean, mix(lean_light, fat_colour, 0.55), skin * (0.35 + 0.4 * membrane));
		fat = max(edge, max(seam * 0.35, marble * 0.3));
	}

	vec3 colour = mix(lean, fat_tint, fat);

	// A round leg bone along the middle: a thin film around it, a hard ring, soft marrow inside.
	float bone = 0.0;
	if (has_bone) {
		float d = length(bone_at + (warp.yz + fine.yz) * 0.28);
		bone = 1.0 - smoothstep(0.97, 1.03, d);
		float film = (1.0 - smoothstep(1.05, 1.22, d)) * (1.0 - bone);
		float marrow = 1.0 - smoothstep(0.52, 0.62, d + (fine.x) * 0.2);
		vec3 bone_colour = mix(vec3(0.80, 0.72, 0.60), vec3(0.45, 0.13, 0.09) * (0.8 + 0.5 * noise(p * 400.0)), marrow);
		colour = mix(colour, vec3(0.66, 0.48, 0.42), film * 0.8);
		colour = mix(colour, bone_colour, bone);
	}
	// Old meat turns dull and brown.
	float old = clamp(age / 4.0, 0.0, 1.0);
	float grey = dot(colour, vec3(0.3, 0.55, 0.15));
	colour = mix(colour, mix(vec3(grey), vec3(0.33, 0.22, 0.13), 0.55) * 0.85, old * (0.55 + 0.35 * noise(p * 26.0)));
	ALBEDO = colour;

	// Small bumps, taken from the same pattern.
	float height = (fibre.x * 0.00022 * fade) + max(fat, bone) * 0.0005 + fbm(p * 130.0) * 0.0007;
	vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
	vec3 r1 = cross(dy, NORMAL), r2 = cross(NORMAL, dx);
	float det = dot(dx, r1);
	vec3 slope = sign(det) * (dFdx(height) * r1 + dFdy(height) * r2);
	NORMAL = normalize(abs(det) * NORMAL - slope);

	float damp = wetness * (1.0 - 0.6 * old) * (0.7 + 0.3 * noise(p * 50.0 + 8.0));
	ROUGHNESS = mix(mix(0.75, 0.24, damp), mix(0.8, 0.4, damp), fat);
	SPECULAR = 0.5;
}

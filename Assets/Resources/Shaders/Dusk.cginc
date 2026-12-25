// Shared by level 1's dusk looks (Isle, Foliage, Glow, Sky): noise, banded light and the far-off haze.
// _HazeRange and _HazeColor are set by LevelManager.ApplySky (x: where the haze starts, y: where it is thickest,
// z: how thick it gets there; all 0: none). _PlayerQ is the player's place in the 4th dimension (LevelManager.Update).
#ifndef FORDYLAND_DUSK
#define FORDYLAND_DUSK

float4 _HazeRange;
fixed4 _HazeColor;
float _PlayerQ;
float _Climbed; // on a climb (Levels.Climb), how far up you are: 0 at its foot and in every other level, 1 at the top

// the key light: from above, behind and to the left of the camera, so what faces you is lit; the sunset ahead
// only adds a warm rim (the looks do that themselves)
static const half3 duskLight = half3(-0.45, 0.75, -0.45);

float hash21(float2 p)
{
	p = frac(p * float2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return frac(p.x * p.y);
}

float noise2(float2 p)
{
	float2 i = floor(p), f = frac(p);
	float2 u = f * f * (3 - 2 * f);
	return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
	            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
}

float fbm2(float2 p)
{
	float v = 0, a = 0.5;
	for (int k = 0; k < 4; k++) { v += a * noise2(p); p = p * 2.03 + 17.1; a *= 0.5; }
	return v;
}

// light in three soft bands, the shadow side tinted towards violet so it never goes grey
half3 bandedLight(half3 n)
{
	half d = dot(normalize(n), normalize(duskLight));
	half lit = lerp(0.62, 0.84, smoothstep(-0.2, -0.1, d));
	lit = lerp(lit, 1.08, smoothstep(0.38, 0.48, d));
	half3 shade = lerp(half3(0.78, 0.7, 1.0), half3(1.0, 0.95, 0.88), smoothstep(-0.2, 0.45, d));
	return lit * shade;
}

half3 applyHaze(half3 col, float3 worldPos, half amount)
{
	if (_HazeRange.y <= _HazeRange.x) return col;
	float d = distance(worldPos, _WorldSpaceCameraPos);
	half f = saturate((d - _HazeRange.x) / (_HazeRange.y - _HazeRange.x)) * _HazeRange.z * amount;
	return lerp(col, _HazeColor.rgb, f);
}

#endif

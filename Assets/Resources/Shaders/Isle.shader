// Level 1's floating islands (LevelManager.LookMaterial "isle", "moss", "farisle"): grass on top, with patches and
// a ripple of wind running over it, a ragged grass edge hanging over the sides, then warm rock in strata that darken
// downwards, and a sunset rim on the edges. The grass edge comes from height (_TopY), so the side view, whose faces
// all point at its camera, shows it too. _Runes: a band of glowing runes that pulses round the sides (the shuttle).
Shader "Fordyland/Isle"
{
	Properties
	{
		_Color ("Grass", Color) = (0.55, 0.86, 0.42, 1)
		_GrassDark ("Grass, dark patches", Color) = (0.2, 0.5, 0.36, 1)
		_Rock ("Rock", Color) = (0.78, 0.5, 0.42, 1)
		_RockDark ("Rock, dark strata", Color) = (0.42, 0.25, 0.36, 1)
		_Rim ("Sunset rim", Color) = (1, 0.62, 0.45, 1)
		_TopY ("Height of the top (-1000: by slope only)", Float) = 4
		_Runes ("Glowing runes", Float) = 0
		_RuneColor ("Rune colour", Color) = (0.45, 1, 0.95, 1)
		_High ("Colder the higher it is (Spire.cs)", Float) = 0
		_Bare ("No grass on top", Range(0, 1)) = 0
		_Strata ("How strong the dark strata are", Range(0, 1)) = 0.6
		_Fade ("See-through, 0 to 1 (SeeThrough.cs)", Range(0, 1)) = 0
		[HideInInspector] _ZWrite ("", Float) = 1
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Pass
		{
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite [_ZWrite]
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color, _GrassDark, _Rock, _RockDark, _Rim, _RuneColor;
			float _TopY, _Runes, _Fade, _High, _Strata;
			float _Bare;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				o.wpos = mul(unity_ObjectToWorld, vertex).xyz;
				o.pos = mul(UNITY_MATRIX_VP, float4(o.wpos, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				float3 p = i.wpos;
				float t = _Time.y;
				float along = p.x + p.z; // round the side in 3D; along q in the side view

				// grass: patches, and a brighter ripple of wind running across
				float patch = fbm2(p.xz * 0.55 + float2(_PlayerQ * 0.08, 0));
				half3 grass = lerp(_GrassDark.rgb, _Color.rgb, smoothstep(0.25, 0.75, patch));
				float wind = sin(dot(p.xz, float2(0.55, 0.8)) * 1.3 - t * 1.6 + patch * 4);
				grass *= 1 + 0.14 * smoothstep(0.55, 1, wind);
				half topness0 = step(0.5, n.y);
				// brush-stroke blades: fine streaks leaning with the wind, gold at the tips where the sun catches them
				float2 bp = float2(along * 5, p.y * 24) + float2(wind * 0.6, 0);
				float blade = noise2(bp * float2(1, 2.6)) * 0.6 + noise2(bp * 2.3 + 9.0) * 0.4;
				half3 shadowCol = grass * half3(0.38, 0.45, 0.62); // the dark, bluish gap between blades
				half3 tipCol = grass * 1.18 + half3(0.5, 0.4, 0.04) * (0.25 + 0.4 * smoothstep(0.4, 0.8, patch));
				if (topness0 > 0.5)
				{
					// grass with depth: six thin layers of blades at rising heights, each seen along the view ray, so they slide
					// over one another as you move and dark gaps open between tufts
					half3 v0 = normalize(_WorldSpaceCameraPos - p);
					float2 shift = v0.xz / max(v0.y, 0.2);
					half3 acc = shadowCol;
					for (int k = 0; k < 6; k++)
					{
						float h = (k + 1) / 6.0;
						float2 sp = (p.xz + shift * h * 0.22) * 6 + float2(wind * 0.25 * h, 0);
						float nz = noise2(sp) * 0.6 + noise2(sp * 2.1 + 5.0) * 0.4;
						float cover = smoothstep(h * 0.75 - 0.04, h * 0.75 + 0.04, nz);
						acc = lerp(acc, lerp(grass * 0.85, tipCol, h), cover);
					}
					grass = acc;
				}
				else
				{
					// the thin strip seen from the side: the same layered tufts, drawn flat along q and up the blade
					half3 acc = shadowCol;
					for (int k = 0; k < 6; k++)
					{
						float h = (k + 1) / 6.0;
						float2 sp = float2(along * 6 + h * 2.1, p.y * 22 + h * 3.0 + wind * 0.2 * h);
						float nz = noise2(sp) * 0.6 + noise2(sp * 2.1 + 5.0) * 0.4;
						float cover = smoothstep(h * 0.75 - 0.04, h * 0.75 + 0.04, nz);
						acc = lerp(acc, lerp(grass * 0.85, tipCol, h), cover);
					}
					grass = acc;
				}

				// the ragged edge where grass hangs over the sides
				float below = _TopY - p.y;
				float lip = 0.28 + 0.3 * noise2(float2(along * 2.2, 0)) + 0.18 * noise2(float2(along * 7, 3));
				half topness = smoothstep(0.5, 0.7, n.y) * (1 - _Bare);
				half onLip = _TopY > -999 ? 1 - smoothstep(lip - 0.04, lip + 0.04, below) : 0;
				half grassy = max(topness, onLip);

				// rock: strata bands, wobbling, darker the deeper they go
				float wob = noise2(float2(along * 0.6, p.y * 0.4)) * 0.8;
				float band = frac(p.y * 0.9 + wob);
				float cold = _High * smoothstep(12, 60, p.y); // from warm sandstone to slate under the stars
				half3 rockHere = lerp(_Rock.rgb, half3(0.42, 0.42, 0.7), cold), darkHere = lerp(_RockDark.rgb, half3(0.22, 0.2, 0.45), cold);
				half3 rock = lerp(rockHere, darkHere, smoothstep(0.55, 0.62, band) * _Strata);
				rock *= 0.95 + 0.1 * noise2(float2(along * 3, p.y * 3));
				float deep = _TopY > -999 ? saturate(below / 8) : saturate(-n.y * 0.6);
				rock = lerp(rock, darkHere * 0.75, deep);
				rock = lerp(rock, rock * half3(0.75, 0.7, 1), saturate(-n.y)); // undersides, cooler

				// cracks and warm sunlit streaks in the stone
				float crack = abs(noise2(float2(along * 1.7 + p.y * 0.5, p.y * 1.3)) - 0.5);
				rock *= 0.84 + 0.16 * smoothstep(0.0, 0.09, crack);
				rock += half3(0.55, 0.22, 0.05) * smoothstep(0.62, 0.9, noise2(float2(along * 2.4, p.y * 0.9 + 5))) * 0.4 * (1 - deep) * (1 - 0.8 * cold);

				half3 col = lerp(rock, grass, grassy) * bandedLight(n);

				// little white flowers with yellow hearts dotted over the turf
				if (topness > 0.9)
				{
					float2 fc = p.xz * 1.15;
					float2 cell = floor(fc);
					float2 off = float2(hash21(cell + 1.7), hash21(cell + 8.3)) * 0.6 + 0.2;
					float fd = distance(frac(fc), off);
					float on = step(0.86, hash21(cell));
					float petals = (1 - smoothstep(0.075, 0.1, fd)) * on;
					float heart = (1 - smoothstep(0.025, 0.04, fd)) * on;
					col = lerp(col, half3(1, 0.96, 0.9), petals);
					col = lerp(col, half3(1, 0.8, 0.2), heart);
				}

				// the sunset catching the edges
				half3 v = normalize(_WorldSpaceCameraPos - p);
				half rim = pow(1 - saturate(dot(n, v)), 3);
				col += _Rim.rgb * rim * 0.45;
				// long golden rim light on the grass tips, from the low sun ahead
				col += half3(1, 0.75, 0.3) * rim * rim * grassy * 0.35;

				// runes round the sides, pulsing in a wave
				if (_Runes > 0.5 && _TopY > -999)
				{
					// a thin line, broken into strokes of different lengths, with a dot above each gap
					float runeLine = smoothstep(1.02, 1.06, below) * (1 - smoothstep(1.12, 1.16, below));
					float stroke = step(0.3, hash21(floor(float2(along * 1.6, 7))));
					float spot = (1 - stroke) * smoothstep(0.86, 0.9, below) * (1 - smoothstep(0.94, 0.98, below))
					          * step(0.3, frac(along * 1.6)) * (1 - step(0.6, frac(along * 1.6)));
					float row = runeLine * stroke + spot;
					float glyph = 1;
					float pulse = 0.55 + 0.45 * sin(t * 2.4 - along * 0.8);
					col = lerp(col, _RuneColor.rgb * (1.1 + 0.3 * pulse), row * glyph * pulse * (1 - topness));
				}

				col = applyHaze(col, p, 1);
				return fixed4(col, lerp(1, 0.2, _Fade));
			}
			ENDCG
		}
	}
}

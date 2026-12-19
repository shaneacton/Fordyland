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
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color, _GrassDark, _Rock, _RockDark, _Rim, _RuneColor;
			float _TopY, _Runes;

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

				// the ragged edge where grass hangs over the sides
				float below = _TopY - p.y;
				float lip = 0.28 + 0.3 * noise2(float2(along * 2.2, 0)) + 0.18 * noise2(float2(along * 7, 3));
				half topness = smoothstep(0.5, 0.7, n.y);
				half onLip = _TopY > -999 ? 1 - smoothstep(lip - 0.04, lip + 0.04, below) : 0;
				half grassy = max(topness, onLip);

				// rock: strata bands, wobbling, darker the deeper they go
				float wob = noise2(float2(along * 0.6, p.y * 0.4)) * 0.8;
				float band = frac(p.y * 0.9 + wob);
				half3 rock = lerp(_Rock.rgb, _RockDark.rgb, smoothstep(0.55, 0.62, band) * 0.6);
				rock *= 0.95 + 0.1 * noise2(float2(along * 3, p.y * 3));
				float deep = _TopY > -999 ? saturate(below / 8) : saturate(-n.y * 0.6);
				rock = lerp(rock, _RockDark.rgb * 0.75, deep);
				rock = lerp(rock, rock * half3(0.75, 0.7, 1), saturate(-n.y)); // undersides, cooler

				half3 col = lerp(rock, grass, grassy) * bandedLight(n);

				// the sunset catching the edges
				half3 v = normalize(_WorldSpaceCameraPos - p);
				half rim = pow(1 - saturate(dot(n, v)), 3);
				col += _Rim.rgb * rim * 0.45;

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
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}

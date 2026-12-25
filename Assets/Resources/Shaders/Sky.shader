// Level 1's sunset sky (LevelManager.ApplySky): indigo overhead through lilac to a peach horizon, a low sun ahead
// (+z, where level 1 leads), soft drifting clouds, twinkling stars up high, and below the horizon a sea of pink
// clouds the islands float over. Moving through the 4th dimension (_PlayerQ, -10..10 in level 1) sets the sun:
// higher and golden at one end, low and red at the other.
Shader "Fordyland/Sky"
{
	Properties { }
	SubShader
	{
		Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
		Cull Off ZWrite Off
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 dir : TEXCOORD0;
			};

			v2f vert(float4 vertex : POSITION)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(vertex);
				o.dir = vertex.xyz;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				float3 d = normalize(i.dir);
				float h = d.y;
				float t = _Time.y;
				float s = saturate((_PlayerQ + 10) / 20); // 0: golden hour, 1: deep sunset

				half3 zenith = lerp(half3(0.2, 0.2, 0.5), half3(0.11, 0.08, 0.3), s);
				half3 middle = lerp(half3(0.55, 0.5, 0.8), half3(0.5, 0.32, 0.62), s);
				half3 horizon = lerp(half3(1.0, 0.78, 0.55), half3(1.0, 0.55, 0.45), s);
				// climbing (_Climbed): the dusk stays behind and below, and night comes down from above
				float night = smoothstep(0.3, 1.0, _Climbed);
				zenith = lerp(zenith, half3(0.025, 0.02, 0.11), night);
				middle = lerp(middle, half3(0.13, 0.1, 0.32), night);
				horizon = lerp(horizon, half3(0.72, 0.38, 0.5), night * 0.8);
				half3 col = lerp(horizon, middle, smoothstep(0.0, 0.22, h));
				col = lerp(col, zenith, smoothstep(0.22, 0.85, h));

				// the sun, low ahead
				float3 sunDir = normalize(float3(0.25, lerp(0.16, 0.035, s), 1));
				float sd = saturate(dot(d, sunDir));
				half3 sunCol = lerp(half3(1, 0.9, 0.6), half3(1, 0.5, 0.3), s);
				col += sunCol * (pow(sd, 18) * 0.45 + pow(sd, 4) * 0.12);
				col = lerp(col, half3(1, 0.97, 0.85), smoothstep(0.9985, 0.9992, sd));

				// a wide warm glow round the sun, and far mountains in layers of violet along the horizon
				col += sunCol * pow(sd, 1.6) * 0.14 * (1 - smoothstep(0.0, 0.5, h));
				float az = atan2(d.x, d.z);
				float ridge1 = 0.012 + 0.03 * fbm2(float2(az * 2.2 + 3, 1));
				float ridge2 = 0.004 + 0.022 * fbm2(float2(az * 3.5, 9));
				half3 farMt = lerp(horizon, half3(0.5, 0.36, 0.66), 0.62);
				half3 nearMt = lerp(horizon, half3(0.38, 0.26, 0.55), 0.82);
				col = lerp(col, farMt, (1 - smoothstep(ridge1 - 0.002, ridge1 + 0.002, h)) * step(-0.004, h));
				col = lerp(col, nearMt, (1 - smoothstep(ridge2 - 0.002, ridge2 + 0.002, h)) * step(-0.004, h));

				// clouds drifting, lit pink underneath
				if (h > -0.02)
				{
					// long streaky cirrus, glowing apricot on the sunward side
					float2 cu = d.xz / (h + 0.25);
					float streak = fbm2(float2(cu.x * 0.9 + cu.y * 0.35 + t * 0.01, cu.y * 4.5));
					float cir = smoothstep(0.52, 0.8, streak) * smoothstep(0.03, 0.2, h) * (1 - smoothstep(0.5, 0.9, h));
					col = lerp(col, lerp(half3(1, 0.7, 0.55), half3(0.85, 0.6, 0.85), 1 - pow(sd, 0.6)), cir * 0.55 * (1 - 0.85 * night));

					float2 uv = d.xz / (h + 0.18);
					float c = fbm2(uv * 1.1 + float2(t * 0.015, t * 0.004));
					float cloud = smoothstep(0.5, 0.78, c) * (1 - smoothstep(0.3, 0.75, h));
					half3 cloudCol = lerp(half3(1, 0.72, 0.68), half3(0.95, 0.55, 0.65), s) * (0.85 + 0.3 * pow(sd, 3));
					col = lerp(col, cloudCol, cloud * 0.65 * (1 - 0.85 * night));

					// stars, coming out higher up and as the sun sets
					float3 sp = d * 140;
					float2 cell = floor(sp.xz + sp.y * 0.37);
					float star = step(0.992, hash21(cell)) * smoothstep(0.3, 0.75, h);
					star *= 0.5 + 0.5 * sin(t * 3 + hash21(cell + 3) * 40);
					star *= 1 - night;
					col += star * (0.35 + 0.65 * s) * half3(1, 0.95, 1);
					// at night: round stars all over, some bigger, twinkling, thinning out towards the horizon
					if (night > 0.01)
					{
						float3 g = d * 34, gc = floor(g);
						float h1 = hash21(gc.xy + gc.z * 7.13), h2 = hash21(gc.yz + gc.x * 3.7), h3 = hash21(gc.zx + gc.y * 5.1);
						float away = distance(frac(g), 0.3 + 0.4 * float3(h2, h3, h1));
						float size = lerp(0.05, 0.13, h2 * h2);
						float dotted = step(0.62, h1) * (1 - smoothstep(size * 0.4, size, away)) * smoothstep(0.03, 0.3, h);
						col += dotted * night * (0.65 + 0.35 * sin(t * (1.5 + 2 * h3) + h2 * 40)) * lerp(half3(1, 0.93, 0.85), half3(0.8, 0.88, 1), h3);
					}
				}
				else
				{
					// the sea of clouds below
					float2 uv = d.xz / (-h + 0.06);
					float c = fbm2(uv * 0.5 + float2(t * 0.01, 0));
					half3 sea = lerp(half3(0.62, 0.42, 0.68), half3(1, 0.74, 0.74), smoothstep(0.35, 0.75, c));
					sea = lerp(sea, horizon, 1 - smoothstep(0.0, 0.12, -h)); // haze at the horizon
					sea = lerp(sea, half3(0.3, 0.2, 0.42), smoothstep(0.35, 0.95, -h)); // the deep below
					sea = lerp(sea, sea * half3(0.42, 0.36, 0.62), night); // moonlit, far down
					col = sea;
				}
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}

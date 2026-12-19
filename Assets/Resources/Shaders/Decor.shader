// The decorations' look: one colour, shaded by a fixed light from above (the scene has no lights of its own),
// so every side of a 4D decoration's slice reads clearly in both views. Used by LevelManager for pieces with a colour.
Shader "Fordyland/Decor"
{
	Properties
	{
		_Color ("Color", Color) = (1, 1, 1, 1)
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

			fixed4 _Color;

			struct v2f
			{
				float4 pos : SV_POSITION;
				half3 worldNormal : TEXCOORD0;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(vertex);
				o.worldNormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.worldNormal);
				half3 light = normalize(half3(0.35, 0.85, -0.4));
				half lit = 0.55 + 0.45 * saturate(dot(n, light)) + 0.1 * saturate(n.y);
				// a faint tint by which way a side faces, like the platforms, so neighbouring faces stay apart
				half3 tint = (n * 0.5 + 0.5) * 0.12;
				return fixed4(_Color.rgb * lit + tint, 1);
			}
			ENDCG
		}
	}
}

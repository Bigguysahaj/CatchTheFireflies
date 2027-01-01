Shader "Forest/Firefly" {
 Properties { _Spark("Spark", Float)=0 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Blend One One
 ZWrite Off Cull Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float _Spark;
 struct v2f {float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR;};
 v2f vert(appdata_full v){
   v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy*2-1; o.color=v.color; return o;
 }
 float4 frag(v2f i):SV_Target {
   float2 p=i.uv;
   float r=length(p);
   if(_Spark>.5) return i.color*exp(-6*r*r);
   float t=_Time.y;
   float pulse=1+.14*sin(4*t);
   float d=r/pulse;
   float3 c=float3(.72,1,.24)*(.38*exp(-6*d*d)+.88*exp(-56*d*d));
   c+=float3(1,.87,.68)*(1-smoothstep(.069,.092,d));
   float2 q=float2(abs(p.x),p.y)-float2(.106,.137);
   q.y-=q.x*(.62+.45*sin(39*t));
   float wing=length(q/float2(.094,.038+.012*cos(39*t)));
   c+=float3(.55,.8,.64)*(1-smoothstep(.78,1.,wing));
   return float4(c*(1-smoothstep(.84,1.,r)),1);
 }
 ENDCG
 }
 }
}

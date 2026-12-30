Shader "Era/Realm Leaves"
{
    Properties {_MainTex("Painted leaf grain",2D)="white"{} _Opacity("Leaf opacity",Range(0,1))=.58 _InteractivePile("Collectible pile",Float)=0}
    SubShader {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"} Cull Off ZWrite Off
        CGPROGRAM
        #pragma surface surf Standard alpha:fade vertex:vert fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex,_EraGroundMarks;half _Opacity,_InteractivePile;
        struct Input {float4 color:COLOR;float2 uv_MainTex;float3 worldPos;float facing:VFACE;};
        void vert(inout appdata_full v,out Input o){
            UNITY_INITIALIZE_OUTPUT(Input,o);o.color=v.color;
            float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
            float weight=saturate((p.y+1)*.11);
            float gust=sin(p.x*.31+p.z*.17+_Time.y*1.1)*.10;
            float flutter=sin(p.x*2.8+p.z*2.1+_Time.y*3.4)*.025*saturate(v.texcoord.y);
            v.vertex.xz+=float2(gust+flutter,gust*.46-flutter*.3)*weight;
        }
        void surf(Input i,inout SurfaceOutputStandard o){
            // Fade only low, non-solid foliage at paved landings. Preserve
            // the overhead canopy and interactive leaf piles, including those on stone.
            float platform=tex2D(_EraGroundMarks,i.worldPos.xz/640+.5).a;
            float clear=platform*(1-_InteractivePile)*(1-smoothstep(1.8,2.7,i.worldPos.y));
            float shell=step(i.uv_MainTex.x,-.5);
            float grain=tex2D(_MainTex,lerp(i.uv_MainTex*1.7,i.worldPos.xz*.35,shell)).r;
            float vein=(1-smoothstep(.008,.035,abs(i.uv_MainTex.x-.5)))*(1-shell);
            float secondary=pow(saturate(cos((i.uv_MainTex.y-abs(i.uv_MainTex.x-.5f)*.75)*55)),16)*.045*(1-shell);
            o.Normal=float3(0,0,i.facing>0?1:-1);
            half gray=dot(i.color.rgb,half3(.24,.62,.14));
            half3 pigment=lerp(i.color.rgb,gray.xxx,.14);
            o.Albedo=pigment*(.90+grain*.16+vein*.09+secondary);
            o.Emission=pigment*(i.facing>0?.13:.22);o.Smoothness=.07;o.Occlusion=.96;o.Alpha=_Opacity*(.96+grain*.04)*(1-clear);
        }
        ENDCG
    }
    Fallback "Diffuse"
}

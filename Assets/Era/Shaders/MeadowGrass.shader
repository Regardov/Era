Shader "Era/Meadow Grass"
{
    Properties {_Color("Tint",Color)=(1,1,1,1)}
    SubShader {
        Tags {"RenderType"="Opaque"} Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows
        #pragma target 3.0
        fixed4 _Color;float4 _GrassBend0,_GrassBend1,_GrassBend2,_GrassImpact;float _EraVisualTime;
        sampler2D _EraGroundMarks,_EraFieldBrush;
        half4 _FieldTone,_FieldShadow,_FieldSun;
        struct Input {float4 color:COLOR;float2 bladeUV;};
        float2 bend(float3 p,float4 player){
            float2 delta=p.xz-player.xz;float distance=length(delta);
            float height=1-smoothstep(.6,2.0,abs(p.y-player.y));
            return delta/max(.08,distance)*pow(saturate(1-distance/1.8),1.4)*height*player.w*.85;
        }
        void vert(inout appdata_full v,out Input o){
            UNITY_INITIALIZE_OUTPUT(Input,o);o.color=v.color;o.bladeUV=v.texcoord.xy;
            float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
            float2 cell=floor(w.xz*1.6)*.625+.3125;
            half4 mask=tex2Dlod(_EraGroundMarks,float4(w.xz/640+.5,0,0));
            half4 wash=tex2Dlod(_EraFieldBrush,float4(cell*.024,0,1));
            float road=abs(w.z-sin(w.x*.026)*8);
            float viewDistance=distance(w,_WorldSpaceCameraPos);
            float density=(1-smoothstep(.15,.80,mask.r))*smoothstep(1.20,2.28,road);
            float visible=density*(1-smoothstep(47,74,viewDistance));
            // Lower root vertices into the soil, so a blade never floats on the downhill side.
            float up=v.texcoord.y;
            float tuft=clamp(.65+(wash.g-.5)*1.6,.32,1);
            v.vertex.y-=(1-up)*.058+up*(1-tuft)*.27+(1-visible)*1.42;
            o.color.rgb=lerp(_FieldShadow.rgb,_FieldTone.rgb,.27+.72*wash.g);
            o.color.rgb=lerp(o.color.rgb,_FieldSun.rgb,smoothstep(.45,.87,wash.a)*.55);
            o.color.rgb*=(.92+.19*v.color.g)*(1-mask.g*.29);
            float sway=(sin(w.x*.75+w.z*.4+_EraVisualTime*1.5)+sin(w.z*1.4+_EraVisualTime*2.1)*.4)*.081;
            float2 interaction=bend(w,_GrassBend0)+bend(w,_GrassBend1)+bend(w,_GrassBend2);
            float2 impactDelta=w.xz-_GrassImpact.xy;float impactDistance=length(impactDelta);interaction+=impactDelta/max(.1,impactDistance)*saturate(1-impactDistance/max(.1,_GrassImpact.z))*_GrassImpact.w*.55;
            float tip=v.texcoord.y*v.texcoord.y;
            v.vertex.xz+=(float2(sway,sway*.48)+interaction)*tip;
            v.vertex.y-=saturate(length(interaction))*.23*tip;
            v.normal=normalize(float3(v.normal.x*.22,1,v.normal.z*.22));
        }
        void surf(Input i,inout SurfaceOutputStandard o){
            half tip=saturate(i.bladeUV.y);
            o.Albedo=lerp(i.color.rgb*.75,lerp(i.color.rgb,_FieldSun.rgb,.27)*1.14,tip)*_Color.rgb;
            o.Emission=o.Albedo*(.043+.048*tip);
            o.Metallic=0;o.Smoothness=.04;o.Occlusion=.76+.24*tip;o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}

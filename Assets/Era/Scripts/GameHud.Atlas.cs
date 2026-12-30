using UnityEngine;

namespace Era
{
    public sealed partial class GameHud
    {
        static readonly Color Jade=new Color(.53f,.84f,.72f), Brass=new Color(.64f,.52f,.33f),
            Pressed=new Color(.105f,.32f,.30f), Seam=new Color(.29f,.38f,.37f,.72f),
            Shade=new Color(.02f,.045f,.055f,.68f);
        Font titleFont;
        Texture2D bevel, diamond, treeSeal, skyline;
        float bleedX,bleedY;

        // The same four small masks are used by IMGUI and the off-screen recorder.
        static Texture2D Mask(string label,int w,int h,System.Func<int,int,float> sample)
        {
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false)
                {name="Atlas / "+label,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                pixels[(h-y-1)*w+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(sample(x,y))));
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return texture;
        }
        // Engraved tree and seven waystones, drawn once at startup.
        static Texture2D Seal()
        {
            const int n=256;
            var alpha=new float[n*n];
            void Stroke(float x,float y,float endX,float endY,float width)
            {
                var a=new Vector2(x,y);var v=new Vector2(endX,endY)-a;
                float length=Mathf.Max(.001f,v.sqrMagnitude);
                int maxX=Mathf.Min(n,Mathf.CeilToInt(Mathf.Max(x,endX)+width+1));
                int maxY=Mathf.Min(n,Mathf.CeilToInt(Mathf.Max(y,endY)+width+1));
                for(int j=Mathf.Max(0,(int)(Mathf.Min(y,endY)-width-1));j<maxY;++j)
                    for(int i=Mathf.Max(0,(int)(Mathf.Min(x,endX)-width-1));i<maxX;++i)
                    {
                        var p=new Vector2(i,j)-a;
                        float d=(p-v*Mathf.Clamp01(Vector2.Dot(p,v)/length)).magnitude;
                        alpha[j*n+i]=Mathf.Max(alpha[j*n+i],width+.7f-d);
                    }
            }
            void Gem(float x,float y,float size)
            {
                for(int k=0;k<size;k++)Stroke(x-k*.61f,y,x,y-size+k,.85f);
                for(int k=0;k<size;k++)Stroke(x+k*.61f,y,x,y+size-k,.85f);
                for(int k=0;k<size;k++)Stroke(x-k*.61f,y,x,y+size-k,.85f);
                for(int k=0;k<size;k++)Stroke(x+k*.61f,y,x,y-size+k,.85f);
            }
            for(int i=0;i<180;i++)
            {
                float t=i*2*Mathf.PI/180,u=t+2*Mathf.PI/180;
                if(i%30>1)Stroke(128+111*Mathf.Cos(t),128+111*Mathf.Sin(t),128+111*Mathf.Cos(u),128+111*Mathf.Sin(u),1.3f);
                if(i%3==0)Stroke(128+102*Mathf.Cos(t),128+102*Mathf.Sin(t),128+106*Mathf.Cos(t),128+106*Mathf.Sin(t),1);
            }
            Gem(128,28,21);
            for(int side=-1;side<=1;side+=2)
            {
                void Branch(float x,float y,float a,float b,float w)
                    =>Stroke(128+x*side,y,128+a*side,b,w);
                Gem(128+side*52,46,12);Gem(128+side*87,81,10);Gem(128+side*97,132,9);
                Branch(0,51,0,187,4);
                Branch(0,96,32,63,3);Branch(32,63,32,49,2);
                Branch(0,127,53,78,3);Branch(53,78,53,64,2);
                Branch(31,98,57,98,2);Branch(57,98,71,84,2);
                Branch(0,158,41,119,4);Branch(41,119,69,119,3);Branch(69,119,83,104,2);
                Branch(19,159,47,135,2);Branch(47,135,78,135,2);
                Branch(0,185,35,154,3);Branch(35,154,54,154,2);
                Branch(0,181,31,208,3);Branch(0,195,16,209,2);
                Branch(24,175,44,192,2);Branch(44,192,59,192,2);
                Branch(0,218,10,208,2);Branch(0,218,0,245,2);
            }
            return Mask("Seven realms",n,n,(x,y)=>alpha[y*n+x]);
        }
        static Texture2D Mountains()
        {
            // Alternating lithographic planes, woodcut hatching on the shaded slopes.
            float[] peaks={52,93,61,73,112,64,150,122,209,144,177,128,140,99,66,95,85,127,172,140,110,133,93};
            return Mask("Horizon",540,225,(x,y)=>
            {
                int i=x/25;float a=peaks[i],b=peaks[i+1];
                float edge=225-Mathf.Lerp(a,b,x%25/25f)+Mathf.Sin(x*.7f)*1.5f+Mathf.Sin(x*.29f)*2;
                float d=y-edge;
                if(d<0)return 0;
                float foreground=166+Mathf.Sin(x*.018f)*23+Mathf.Sin(x*.064f)*7;
                if(y>foreground)return .12f;
                if(d<1.6f)return .92f;
                if(b>a)return (x+y)%8<2?.58f:.33f;
                return (x-y+540)%11<2?.29f:.13f;
            });
        }
        void InitAtlas()
        {
            titleFont=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Cambria","Times New Roman"},32);
            bevel=Mask("Cut corner",64,128,(x,y)=>x-Mathf.Max(0,23-Mathf.Min(y,127-y))+.5f);
            diamond=Mask("Compass",64,64,(x,y)=>31.9f-Mathf.Abs(x-31.5f)-Mathf.Abs(y-31.5f));
            treeSeal=Seal();skyline=Mountains();
        }
        void ReleaseAtlas()
        {
            if(titleFont!=null)Destroy(titleFont);
            if(treeSeal!=null)Destroy(treeSeal);
            if(skyline!=null)Destroy(skyline);
            if(bevel!=null)Destroy(bevel);
            if(diamond!=null)Destroy(diamond);
        }
        void Stamp(Texture2D mask,float x,float y,float w,float h,Color c,bool flip=false)
        {
            if(!capturing&&Event.current.type!=EventType.Repaint)return;
            var r=new Rect(x,y,w,h);var uv=flip?new Rect(1,0,-1,1):new Rect(0,0,1,1);
            if(capturing){capture.Rect(r,WithAlpha(c),mask,uv);return;}
            var old=GUI.color;GUI.color=WithAlpha(c);
            GUI.DrawTextureWithTexCoords(r,mask,uv);GUI.color=old;
        }
        void Plate(float x,float y,float w,float h,Color color,float cap=18)
        {
            float cut=Mathf.Min(cap,Mathf.Min(w*.45f,h*.52f));
            if(cut<4){Flat(x,y,w,h,color);return;}
            Stamp(bevel,x,y,cut,h,color);
            Flat(x+cut,y,w-2*cut,h,color);
            Stamp(bevel,x+w-cut,y,cut,h,color,true);
        }
        void Jewel(float x,float y,float r,Color color)=>Stamp(diamond,x-r,y-r,2*r,2*r,color);
        void Ruling(float x,float y,float width,Color color)
        {
            Flat(x,y,width*.5f-12,1,color);Flat(x+width*.5f+12,y,width*.5f-12,1,color);
            Jewel(x+width*.5f,y,5,color);
        }
        void Curtain()=>Flat(-bleedX,-bleedY-14,1600+2*bleedX,928+2*bleedY,Shade);
        void Journey(int current,float x,float y,float width,bool won=false)
        {
            float gap=width/6;
            for(int i=0;i<7;i++)
            {
                float cx=x+i*gap;
                if(i>0)Flat(cx-gap+10,y-1,gap-20,2,i<current?Jade:Seam);
                bool here=i==current-1;
                Jewel(cx,y,here?12:7,here?Sage:i<current?Jade:Seam);
                if(here||i>=current)Jewel(cx,y,here?9:5,Panel);
                if(here)Jewel(cx,y,5,won?Jade:Sage);
            }
        }
        GUIStyle sliderGrip;
        float Adjust(string title,float y,float width,float value,float min,float max)
        {
            var area=new Rect(513,y+(width>300?38:29),width,28);
            bool hover=!capturing&&area.Contains(Event.current.mousePosition);
            if(!capturing)
            {
                sliderGrip??=new GUIStyle{fixedWidth=18,fixedHeight=28};
                value=GUI.HorizontalSlider(area,value,min,max,GUIStyle.none,sliderGrip);
            }
            float fill=Mathf.InverseLerp(min,max,value);
            float at=area.x+9+fill*(width-18);
            string amount=min==0?Mathf.RoundToInt(fill*100)+"%":value.ToString("0.00");
            Text(title,513,y,width-78,28,width>300?20:17,Ink,true);
            Text(amount,513+width-78,y,78,28,17,hover?Ink:Sage,true,TextAnchor.MiddleRight);
            Flat(522,area.center.y-2,width-18,4,Seam);
            Flat(522,area.center.y-2,at-522,4,Jade);
            Jewel(at,area.center.y,hover?12:10,Sage);
            Jewel(at,area.center.y,6,Pressed);
            return value;
        }
        void HomeChoice(string icon,string title,string hint,float y,bool primary,System.Action activate)
        {
            var area=new Rect(65,y,422,68);
            string key="journey/"+icon;
            float t=capturing?0:hudMotion.Value(key,area.Contains(Event.current.mousePosition)?1:0,16,0);
            var border=Color.Lerp(primary?Brass:Seam,Sage,t);
            Plate(65,y,422,68,border,28);
            Plate(67,y+2,418,64,Color.Lerp(primary?Pressed:Soft,new Color(.15f,.39f,.35f),t),26);
            Icon(icon,85+t*4,y+15,38);
            Text(title,144+t*4,y+3,315,38,21,Ink,true,TextAnchor.MiddleLeft);
            Text(hint,145+t*4,y+39,314,22,14,primary?Jade:Muted);
            Jewel(453+9*t,y+34,8,Sage);Jewel(453+9*t,y+34,5,Panel);
            if(!capturing&&GUI.Button(area,GUIContent.none,GUIStyle.none)){activate();SynthAudio.Instance?.Play(10);}
        }
        void Home()
        {
            Flat(-bleedX,-bleedY-16,552+bleedX,932+bleedY*2,Panel);
            Stamp(skyline,0,675,549,225,new Color(.4f,.67f,.60f,.53f));
            Flat(539,-bleedY-16,1,932+bleedY*2,Brass);
            Flat(548,-bleedY-16,4,932+bleedY*2,Brass);
            Stamp(treeSeal,199,48,154,154,Sage);
            Text("E R A",38,190,476,126,96,Ink,false,TextAnchor.MiddleCenter);
            Text(I18n.P("S E V E N\u00A0\u00A0\u00A0 R E A L M S","С Е М Ь\u00A0\u00A0\u00A0 М И Р О В"),58,314,436,35,20,Sage,true,TextAnchor.MiddleCenter);
            Ruling(132,376,288,Brass);
            HomeChoice("compass",I18n.P("Play solo","Одиночная игра"),I18n.P("Choose your hero and relic","Выбрать героя и артефакт"),418,true,()=>App.BeginSelection(SessionMode.Solo));
            HomeChoice("shield",I18n.P("Play co-op","Кооператив"),I18n.P("Party of two or three","Отряд из двух или трёх игроков"),501,false,()=>App.Page=MenuPage.Connection);
            HomeChoice("book",I18n.P("Field guide","Каталог предметов"),ItemCatalog.ActiveCount+I18n.P(" items and their synergies"," предметов и их сочетания"),584,false,()=>{App.Page=MenuPage.Catalogue;ownedOnly=false;cataloguePage=0;});
            if(Button("Settings",65,678,202,48))App.Page=MenuPage.Settings;
            if(Button("Quit",285,678,202,48))Application.Quit();
            Text("v"+Application.version,72,836,410,28,15,Ink,false,TextAnchor.MiddleCenter);
            if(App.Status.Length>0){Box(680,785,820,70,Panel);Text(App.Status,704,791,772,57,18,Ink,true,TextAnchor.MiddleCenter);}
        }
        // Reserve the projected player silhouette and HUD before placing labels.
        // Close interactions still have a fixed bottom prompt if no tag fits.
        readonly Rect[] labelBounds=new Rect[19];
        int labelCount;
        void ReservedLabels(WorldState state,PlayerState player)
        {
            labelCount=0;
            if(!capturing&&Event.current.type!=EventType.Repaint)return;
            labelBounds[labelCount++]=new Rect(0,0,376,App.Online?320:226);
            labelBounds[labelCount++]=new Rect(1376,0,224,347);
            if(App.UpgradeSelection)labelBounds[labelCount++]=new Rect(1210,230,390,590);
            if(player.hero==Hero.Lumen)labelBounds[labelCount++]=new Rect(20,315,307,292);
            if(state.noticeTime>0&&state.noticeKind==1)labelBounds[labelCount++]=new Rect(494,160,612,55);
            var head=Project(App.View.PlayerHealthAnchor(player));
            var feet=Project(player.position);
            if(head.z>0&&feet.z>0)
            {
                float half=Mathf.Clamp(Mathf.Abs(feet.y-head.y)*.45f,38,160);
                labelBounds[labelCount++]=new Rect(head.x-half,Mathf.Min(head.y,feet.y)-8,half*2,Mathf.Abs(feet.y-head.y)+15);
            }
        }
        bool PlaceWorldTag(ref Rect tag)
        {
            if(labelCount==labelBounds.Length)return false;
            for(int step=0;step<3 && tag.y>158;step++)
            {
                bool blocked=false;
                for(int i=0;i<labelCount;i++)if(labelBounds[i].Overlaps(tag)){blocked=true;break;}
                if(!blocked)
                {
                    labelBounds[labelCount++]=new Rect(tag.x-4,tag.y-5,tag.width+8,tag.height+10);
                    return true;
                }
                tag.y-=tag.height+6;
            }
            return false;
        }
        static Color Legible(Color c)=>Color.Lerp(c,Ink,.36f);
        void Vitals(WorldState s,PlayerState p)
        {
            Plate(24,22,348,152,Panel,36);
            Plate(24,22,348,3,Brass);
            Jewel(69,70,37,Brass);
            Jewel(69,70,35,Pressed);
            Text(s.level.ToString(),40,46,58,43,26,Ink,true,TextAnchor.MiddleCenter);
            Text(I18n.P("LV","УР"),53,78,32,17,11,Jade,true,TextAnchor.MiddleCenter);
            Text(GameData.HeroName(p.hero),117,32,112,29,18,Ink,true,TextAnchor.MiddleLeft);
            Text(Mathf.CeilToInt(p.hp)+" / "+p.maxHp.ToString("0"),224,32,127,29,17,Ink,true,TextAnchor.MiddleRight);
            HealthBar(117,64,234,11);
            if(p.shield>0)Flat(117,76,234*Mathf.Clamp01(p.shield/Mathf.Max(p.maxHp,p.shield)),3,Blue);
            Bar(117,86,234,4,capturing?s.xp/(float)Mathf.Max(1,s.xpRequired):xpFill,Color.Lerp(Jade,Ink,xpFlash));
            Text(I18n.P("XP  ","ОПЫТ  ")+s.xp+" / "+s.xpRequired,117,91,157,21,13,Muted,false,TextAnchor.MiddleLeft);
            if(p.shield>0)
            {
                Icon("shield",271,93,17);
                Text("+"+Mathf.CeilToInt(p.shield),290,91,62,21,13,Blue,true,TextAnchor.MiddleRight);
            }
            for(int i=0;i<GameData.WeaponSlots;i++)WeaponSlot(p,i,40+i*50,118);
            Flat(145,122,1,35,Seam);
            for(int i=0;i<GameData.AccessorySlots;i++)AccessorySlotCard(p,i,155+i*50,118,45,43,true);
        }
        void Chronicle(WorldState s)
        {
            string wave;
            if(s.stage==1&&s.bossSpawned&&!s.postBossActive)wave=I18n.P("The horde scattered","Орда отступила");
            else if(s.postBossActive)wave=I18n.P("Horde ×2 · HP / DMG ×","Орда ×2 · ХП / урон ×")+Mathf.Pow(1.1f,s.postBossGrowthSteps).ToString("0.00");
            else if(s.waveActive)wave=I18n.P("Horde ","Орда ")+(s.wave-1)+I18n.P(" · Incoming "," · На подходе ")+s.waveQuota;
            else if(s.nextWave>0)wave=I18n.P("Next horde in ","До орды ")+Mathf.CeilToInt(s.nextWave)+I18n.P(" s"," с");
            else wave=I18n.P("Ten minutes survived","Десять минут пройдены");
            float remaining=CampaignData.Remaining(s.stageElapsed);
            Plate(604,15,392,44,Panel,26);
            Icon("hourglass",625,24,26);
            Text(Clock(Mathf.Ceil(remaining)),657,15,67,43,20,remaining<60?Legible(Red):Ink,true,TextAnchor.MiddleCenter);
            Flat(738,25,1,23,Seam);
            Text(wave,751,15,225,43,16,Sage,true,TextAnchor.MiddleCenter);
        }
        void PartyAndMap(WorldState s,PlayerState p)
        {
            Plate(1280,22,296,79,Panel,27);
            Text(CampaignData.Name(s.stage),1296,29,210,29,18,Ink,true,TextAnchor.MiddleLeft);
            Text(s.stage+" / 7",1507,29,52,29,15,Sage,true,TextAnchor.MiddleRight);
            Flat(1296,60,264,1,Seam);
            Icon("gold",1296,65,27);Text(s.coins.ToString(),1328,62,92,35,17,Sage,true,TextAnchor.MiddleLeft);
            Icon("skull",1437,65,27);Text(s.kills.ToString(),1470,62,90,35,17,Ink,true,TextAnchor.MiddleLeft);
            if(!App.UpgradeSelection)Minimap(s,1382,110,194,true);
            int row=0;
            if(App.Online)foreach(var partner in s.players)if(partner.id!=p.id)
            {
                float y=182+row++*47;
                Plate(25,y,303,43,Panel);
                Text(partner.name+(partner.downed?I18n.P(" · DOWN"," · ПОМОЩЬ"):""),41,y+3,228,25,15,partner.downed?Legible(Red):Ink,true);
                Bar(41,y+31,268,5,partner.hp/partner.maxHp,Red);
                if(partner.shield>0)Text("+"+Mathf.CeilToInt(partner.shield),249,y+3,61,23,13,Blue,true,TextAnchor.MiddleRight);
            }
            int blessings=0;
            for(int i=0;i<p.blessings.Length;i++)if(p.blessings[i]>0)
            {
                float x=26+blessings++*37,y=row==0?182:row==1?230:280;
                Plate(x,y,34,35,Panel);
                Icon(GameData.BlessingIcons[i],x+4,y+3,26);
                if(p.blessings[i]>1)Text(p.blessings[i].ToString(),x+20,y+18,14,16,11,Ink,true);
                if(!capturing&&new Rect(x,y,34,35).Contains(Event.current.mousePosition))Tooltip(GameData.BlessingName(i)+" · "+GameData.BlessingDescription(i),215,y+42);
            }
        }
    }
}

using UnityEngine;
using System.Collections.Generic;

namespace Era
{
    [DefaultExecutionOrder(100)]
    public sealed partial class GameHud : MonoBehaviour
    {
        static readonly Color Ink=new Color(.97f,.945f,.865f),Muted=new Color(.72f,.79f,.77f),
            Panel=new Color(.058f,.109f,.131f,.98f),Soft=new Color(.117f,.188f,.205f),
            Sage=new Color(.94f,.792f,.521f),Peach=new Color(.25f,.37f,.37f),
            Lilac=new Color(.76f,.70f,.97f),Red=new Color(.831f,.273f,.218f),Blue=new Color(.37f,.76f,.93f);
        Font font;GUIStyle label,bold,field;Texture2D disc;FrameCapture capture;
        readonly Queue<RewardNotice> rewardQueue=new Queue<RewardNotice>();readonly HashSet<int> seenRewards=new HashSet<int>();int rewardSeed;float rewardClock;
        bool initialized,capturing;string capturePath;float scale;
        int hoveredItem=-1,itemPage,cataloguePage;bool catalogue,ownedOnly;
        int captureItem=-1;
        int captureAttribute=-1;string pendingTooltip;Vector2 tooltipPoint;
        public bool AuditTextLayout;
        public int AuditedTextLines{get;private set;}
        public readonly List<string> TextOverflows=new List<string>();
        GameApp App=>GameApp.Instance;
        void Init()
        {
            InitAtlas();
            font=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Trebuchet MS","Arial"},20);
            label=new GUIStyle{font=font,richText=false,wordWrap=false,padding=new RectOffset(0,0,0,0),clipping=TextClipping.Clip};bold=new GUIStyle(label){fontStyle=FontStyle.Bold};
            field=new GUIStyle{font=font,fontSize=20,padding=new RectOffset(14,14,10,10)};field.normal.textColor=Ink;field.focused.textColor=Ink;
            disc=new Texture2D(64,64,TextureFormat.RGBA32,false);var pixels=new Color[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f));pixels[y*64+x]=new Color(1,1,1,Mathf.Clamp01(31.5f-d));}disc.SetPixels(pixels);disc.Apply();
            initialized=true;
        }
        void Update()
        {
            TickPresentation();
            var s=App?.State;if(s==null){rewardQueue.Clear();seenRewards.Clear();return;}
            if(rewardSeed!=s.seed){rewardSeed=s.seed;rewardQueue.Clear();seenRewards.Clear();rewardClock=0;}
            foreach(var reward in s.rewards)if(reward.owner==App.LocalId&&seenRewards.Add(reward.id)){if(rewardQueue.Count==0)rewardClock=4.5f;rewardQueue.Enqueue(reward);}
            if(rewardQueue.Count>0&&!App.WorldPaused){rewardClock-=Time.unscaledDeltaTime;if(rewardClock<=0){rewardQueue.Dequeue();rewardClock=4.5f;}}
        }
        public void RequestCapture(string path){capturePath=path;}
        public void CaptureItemCatalogue(string path,int page,int item=-1){catalogue=true;ownedOnly=false;cataloguePage=page;captureItem=item;App.Inventory=true;capturePath=path;}
        public void CaptureAttribute(string path,int attribute){catalogue=false;captureAttribute=attribute;App.Inventory=true;capturePath=path;}
        void LateUpdate()
        {
            if(capturePath==null || App?.View?.Camera==null)return;if(!initialized)Init();capture??=new FrameCapture(font);capturing=true;scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            try{capture.Save(capturePath,App.View.Camera,Draw);}finally{capturing=false;capturePath=null;captureItem=captureAttribute=-1;}
        }
        void OnGUI()
        {
            if(App==null||Screen.width<=0||Screen.height<=0)return;if(!initialized)Init();
            var safe=Screen.safeArea;
            if(safe.width<1||safe.height<1)safe=new Rect(0,0,Screen.width,Screen.height);
            scale=Mathf.Min(safe.width/1600f,safe.height/900f);
            bleedX=Mathf.Max(safe.center.x,Screen.width-safe.center.x)/scale-800;
            bleedY=Mathf.Max(safe.center.y,Screen.height-safe.center.y)/scale-450;
            var matrix=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3(safe.center.x-800*scale,Screen.height-safe.center.y-450*scale),Quaternion.identity,Vector3.one*scale);
            try{Draw();}finally{GUI.matrix=matrix;}
        }
        void Draw()
        {
            drawAlpha=1;tooltipRequested=false;hoveredItem=-1;pendingTooltip=null;
            DrawPage();
            if(!App.InRun && App.Page!=MenuPage.Settings&&App.Page!=MenuPage.Catalogue)LanguageToggle(1434,22);
            else if(App.InRun && App.State.phase==RunPhase.Playing&&!App.Inventory&&!App.Paused&&!App.UpgradeSelection)RewardToast();
            if(capturing&&captureAttribute>=0)Tooltip(GameData.Attributes[captureAttribute].name+"\n"+StatHelp(captureAttribute),980,340);
            if(capturing&&captureItem>=0)hoveredItem=captureItem;
            PresentTooltip();
        }
        void DrawPage()
        {
            if(App.InRun)
            {
                if(App.State.phase==RunPhase.Victory || App.State.phase==RunPhase.Defeat){PageLayer(Results);return;}
                if(App.Inventory&&!App.Paused&&App.State.phase==RunPhase.Playing){PageLayer(Inventory);return;}
                if(!App.Paused && (!App.UpgradeSelection || App.Online))HUD();
                if(App.Paused)PageLayer(PauseSettings);
                else if(App.LocalPlayer?.pendingLevels>0&&!App.LocalPlayer.downed&&!App.LocalPlayer.eliminated)PageLayer(Upgrades);
                return;
            }
            if(App.Page==MenuPage.Catalogue){PageLayer(MenuCatalogue);return;}
            if(App.Page==MenuPage.Characters){PageLayer(Characters);return;}
            if(App.State!=null || App.Connecting){PageLayer(Lobby);return;}
            if(App.Page==MenuPage.Connection)PageLayer(Connection);else if(App.Page==MenuPage.HostLobby)PageLayer(HostLobby);else if(App.Page==MenuPage.JoinLobby)PageLayer(JoinLobby);else if(App.Page==MenuPage.Settings)PageLayer(MenuSettings);else PageLayer(Home);
        }
        void Flat(float x,float y,float w,float h,Color c)
        {if(w<=0||h<=0)return;c=WithAlpha(c);if(capturing){capture.Rect(new Rect(x,y,w,h),c);return;}var old=GUI.color;GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=old;}
        void Dot(float x,float y,float size,Color c)
        {c=WithAlpha(c);if(capturing){capture.Rect(new Rect(x,y,size,size),c,disc);return;}var old=GUI.color;GUI.color=c;GUI.DrawTexture(new Rect(x,y,size,size),disc);GUI.color=old;}
        void Box(float x,float y,float w,float h,Color c,float r=16)
        {
            if(w<=0||h<=0)return;
            if(w<110||h<32){Flat(x,y,w,h,c);return;}
            if(w>=360&&h>=300)
            {
                Plate(x+1,y+5,w,h,Shade,36);
                Plate(x,y,w,h,c,36);
                Flat(x+14,y+1,w-28,2,Brass);
                Flat(x+14,y+h-3,w-28,2,Brass);
                return;
            }
            Plate(x,y,w,h,c,Mathf.Min(r,18));
        }
        void Text(string value,float x,float y,float w,float h,int size=20,Color? c=null,bool heavy=false,TextAnchor align=TextAnchor.UpperLeft)
        {
            if(!capturing&&Event.current.type!=EventType.Repaint)return;
            value=I18n.T(value);var rect=new Rect(x,y,w,h);
            var face=size>=26 && (c==null || c.Value==Ink || value=="ERA")?titleFont:font;
            if(capturing){capture.Text(value,rect,size,WithAlpha(c??Ink),heavy,align,face);return;}
            var block=HudTextLayout.Fit(face,value,size,w,h,heavy);
            var style=heavy?bold:label;style.font=face;style.fontSize=block.size;style.normal.textColor=WithAlpha(c??Ink);
            bool center=align==TextAnchor.UpperCenter||align==TextAnchor.MiddleCenter||align==TextAnchor.LowerCenter;
            bool right=align==TextAnchor.UpperRight||align==TextAnchor.MiddleRight||align==TextAnchor.LowerRight;
            style.alignment=center?TextAnchor.UpperCenter:right?TextAnchor.UpperRight:TextAnchor.UpperLeft;
            if(AuditTextLayout)
            {
                AuditedTextLines+=block.lines.Length;
                bool fits=block.lines.Length*block.lineHeight<=h+.5f;
                foreach(var line in block.lines)fits&=style.CalcSize(new GUIContent(line)).x<=w+.5f;
                if(!fits&&TextOverflows.Count<30&&!TextOverflows.Contains(value))TextOverflows.Add(value);
            }
            float top=HudTextLayout.Top(rect,block,align);
            GUI.BeginGroup(rect);
            for(int i=0;i<block.lines.Length;i++)GUI.Label(new Rect(0,top-y+i*block.lineHeight,w,block.lineHeight),block.lines[i],style);
            GUI.EndGroup();
        }
        void Icon(string name,float x,float y,float size)
        {var texture=IconLibrary.Get(name);if(texture==null)return;if(capturing){capture.Rect(new Rect(x,y,size,size),WithAlpha(Color.white),texture);return;}var old=GUI.color;GUI.color=WithAlpha(Color.white);GUI.DrawTexture(new Rect(x,y,size,size),texture);GUI.color=old;}
        void ItemIcon(int item,float x,float y,float size)
        {
            var texture=IconLibrary.ItemTexture(item);if(texture==null)return;
            var uv=IconLibrary.ItemUV(item);float height=size*uv.height*texture.height/(uv.width*texture.width);var rect=new Rect(x,y+(size-height)/2,size,height);
            if(capturing)capture.Rect(rect,WithAlpha(Color.white),texture,uv);else{var previous=GUI.color;GUI.color=WithAlpha(Color.white);GUI.DrawTextureWithTexCoords(rect,texture,uv);GUI.color=previous;}
        }
        void AttributeIcon(int attribute,float x,float y,float size)=>Icon(GameData.AccessoryIcons[attribute],x,y,size);
        void LanguageToggle(float x,float y)
        {if(Button("RU",x,y,62,32,I18n.Russian))App.SetLanguage(GameLanguage.Russian);if(Button("EN",x+70,y,62,32,!I18n.Russian))App.SetLanguage(GameLanguage.English);}
        bool Button(string title,float x,float y,float w,float h,bool primary=false,bool enabled=true)
        {
            var rect=new Rect(x,y,w,h);bool hover=!capturing&&rect.Contains(Event.current.mousePosition)&&enabled;
            string motionKey="button/"+pageToken+"/"+x+"/"+y;float focus=capturing?0:hudMotion.Value(motionKey,hover?1:0,18,0),press=hudMotion.Read(motionKey+"/press");
            Color color=!enabled?new Color(.095f,.14f,.155f):primary?Pressed:Soft;
            color=Color.Lerp(color,new Color(.185f,.39f,.35f),focus*.75f);
            float offset=press*1.5f-focus;
            var edge=Color.Lerp(primary?Brass:Seam,Sage,focus);
            Plate(x,y+offset,w,h,edge,h*.39f);
            Plate(x+1.5f,y+offset+1.5f,w-3,h-3,color,h*.39f-2);
            if(primary&&w>190)Jewel(x+19,y+h*.5f+offset,4+focus*1.5f,Sage);
            if(!string.IsNullOrEmpty(title))Text(title,x+(w>85?15:4),y+offset,w-(w>85?30:8),h,h<40?15:h>55?20:17,enabled?Ink:Muted,true,TextAnchor.MiddleCenter);
            if(focus>.01f)Flat(x+14,y+h+offset-3,(w-28)*focus,2,Jade);
            if(capturing)return false;bool old=GUI.enabled;GUI.enabled=enabled&&old;bool clicked=GUI.Button(rect,GUIContent.none,GUIStyle.none);GUI.enabled=old;if(clicked){hudMotion.Pulse(motionKey+"/press");SynthAudio.Instance?.Play(10);}return clicked;
        }
        string Field(string value,float x,float y,float w,int max=40)
        {
            Box(x,y,w,46,Soft,12);
            string key="input-"+x+"-"+y;
            bool active=!capturing&&GUI.GetNameOfFocusedControl()==key;
            Flat(x+7,y+44,w-14,2,active?Jade:Seam);
            if(capturing){Text(value,x+14,y+10,w-28,30);return value;}
            GUI.SetNextControlName(key);return GUI.TextField(new Rect(x,y,w,46),value,max,field);
        }
        void Bar(float x,float y,float w,float h,float progress,Color c)
        {Flat(x,y,w,h,new Color(.025f,.035f,.045f,.9f));float smooth=capturing?progress:hudMotion.Value("bar/"+pageToken+"/"+x+"/"+y,progress,16);float f=w*Mathf.Clamp01(smooth);if(f>0){Flat(x,y,f,h,c);Flat(x,y,f,Mathf.Min(2,h/3),Color.Lerp(c,Color.white,.35f));}}

        void Characters()
        {
            var hero=App.SelectedHero;int weapon=(int)GameData.StarterWeapon(hero);
            Box(42,65,444,780,Panel);
            Text(I18n.P("Choose your hero","Выбор героя"),73,90,382,47,31,Ink,true);
            for(int i=0;i<3;i++)
            {
                var option=(Hero)i;
                float y=155+i*60;
                if(Button(GameData.HeroName(option),73,y,382,50,option==hero))App.SelectedHero=option;
                Icon(GameData.Weapons[(int)GameData.StarterWeapon(option)].icon,107,y+8,34);
            }
            Text(I18n.P("PLAYER NAME","ИМЯ ИГРОКА"),73,348,382,24,14,Sage,true);
            App.PlayerName=Field(App.PlayerName,73,378,382,18);
            Text(I18n.P("RELIC   ·   PRESS R","АРТЕФАКТ   ·   КЛАВИША R"),73,447,382,22,14,Sage,true);
            for(int i=0;i<3;i++)
            {
                float x=73+i*130;
                if(Button("",x,480,122,82,(int)App.SelectedRelic==i))App.SelectedRelic=(Relic)i;
                Icon(GameData.RelicIcon((Relic)i),x+44,486,34);
                Text(GameData.RelicName((Relic)i),x+4,519,114,39,14,Ink,true,TextAnchor.MiddleCenter);
            }
            Text(GameData.RelicDescription(App.SelectedRelic),73,572,382,56,16,Muted);
            bool chooseSeed = App.State==null && App.Mode!=SessionMode.Join;
            if(chooseSeed)
            {
                App.RunSeed=Field(App.RunSeed,259,630,196,10);
                Text(App.ValidSeed?I18n.P("Seed · optional","Код мира по желанию"):I18n.P("0 to 2147483647","0 – 2147483647"),
                    73,630,181,46,15,App.ValidSeed?Sage:Legible(Red),true,TextAnchor.MiddleLeft);
            }
            if(Button(App.State!=null?"Confirm loadout":App.Mode==SessionMode.Solo?"Begin the journey":"Enter the lobby",73,699,382,58,true,!chooseSeed||App.ValidSeed))App.ConfirmCharacter();
            if(Button("Back",73,771,382,45)){if(App.State!=null)App.Page=MenuPage.Home;else App.Page=App.Mode==SessionMode.Solo?MenuPage.Home:App.Mode==SessionMode.Host?MenuPage.HostLobby:MenuPage.JoinLobby;}
            Box(1044,100,514,710,Panel);
            Text(GameData.HeroName(hero),1077,128,379,53,35,Ink,true);
            Stamp(treeSeal,1456,116,69,69,Sage);
            Text(I18n.P("Starting health  ","Здоровье  ")+(hero==Hero.Echo?115:hero==Hero.Lumen?110:100)+I18n.P(" HP   ·   Two weapon slots"," ХП   ·   Два слота оружия"),1077,183,448,27,15,Jade,true);
            Ruling(1077,225,448,Brass);
            Icon(GameData.Weapons[weapon].icon,1077,247,49);
            Text(GameData.Weapons[weapon].name,1141,243,383,31,21,Ink,true);
            Text(I18n.P("Base damage  ","Базовый урон  ")+GameData.WeaponBaseDamage(hero,(WeaponKind)weapon),1141,275,382,26,15,Sage,true);
            Text(GameData.Weapons[weapon].description,1077,312,448,65,17,Muted);
            Text(I18n.P("PASSIVE ABILITY","ПАССИВНОЕ УМЕНИЕ"),1077,393,448,26,14,Sage,true);
            Text(GameData.PassiveDescription(hero),1077,424,448,89,17,Ink);
            AbilityInfo(GameData.QIcon(hero),GameData.Q(hero),GameData.QDescription(hero),1077,528,448,"Q");
            AbilityInfo(GameData.EIcon(hero),GameData.E(hero),GameData.EDescription(hero),1077,655,448,"E");
        }
        void AbilityInfo(string key,string name,string description,float x,float y,float width,string binding)
        {
            Plate(x,y,width,113,Soft,24);
            Icon(key,x+18,y+28,44);Text(binding,x+17,y+75,46,24,14,Sage,true,TextAnchor.MiddleCenter);
            Text(name,x+81,y+12,width-98,31,19,Ink,true);
            Text(description,x+81,y+48,width-98,55,15,Muted);
        }
        void Connection()
        {
            Box(80,72,720,756,Panel,28);Text(I18n.P("NETWORK PLAY","СЕТЕВАЯ ИГРА"),120,112,640,44,35,Ink,true);
            Text(I18n.P("Choose how you want to meet your companion.","Выберите, как встретиться с напарником."),122,174,620,38,20,Muted);
            Box(120,252,640,176,Soft,20);Text(I18n.P("CREATE A LOBBY","СОЗДАТЬ ЛОББИ"),150,278,580,29,18,Sage,true);
            Text(I18n.P("Your computer becomes the host. Share its IP address with your companion.","Ваш компьютер станет хостом. Передайте напарнику его IP-адрес."),150,320,580,51,17,Muted);
            if(Button(I18n.P("Set up a new lobby","Настроить новое лобби"),150,373,580,44,true))App.Page=MenuPage.HostLobby;
            Box(120,458,640,176,Soft,20);Text(I18n.P("JOIN A LOBBY","ПОДКЛЮЧИТЬСЯ"),150,484,580,29,18,Sage,true);
            Text(I18n.P("Enter the host IP address and connect over LAN or a shared VPN.","Введите IP хоста и подключитесь через локальную сеть или общую VPN."),150,526,580,51,17,Muted);
            if(Button(I18n.P("Connect to a lobby","Подключиться к лобби"),150,579,580,44))App.Page=MenuPage.JoinLobby;
            if(Button("Back",120,744,640,45))App.Page=MenuPage.Home;
            Box(1010,665,500,130,Panel,22);Text(I18n.P("UP TO THREE PLAYERS · TCP 7777","ДО ТРЁХ ИГРОКОВ · TCP 7777"),1038,688,444,26,14,Sage,true);
            Text(I18n.P("Everyone needs the same build.\nThe run begins when all joined players are ready.","Всем нужна одинаковая сборка.\nЗабег начнётся, когда все подключённые готовы."),1038,729,444,54,18,Muted);
        }
        void HostLobby()
        {
            Box(80,72,720,756,Panel,28);Text(I18n.P("CREATE A LOBBY","СОЗДАТЬ ЛОББИ"),120,112,640,44,34,Ink,true);
            Text(I18n.P("Choose your name, then select a hero. The lobby opens on TCP port 7777.","Введите имя, затем выберите героя. Лобби откроется на TCP-порту 7777."),122,174,620,62,19,Muted);
            Text(I18n.P("PLAYER NAME","ИМЯ ИГРОКА"),122,275,620,25,13,Sage,true);App.PlayerName=Field(App.PlayerName,120,308,640,18);
            Box(120,390,640,160,Soft,18);Text(I18n.P("ADDRESS FOR YOUR COMPANION","АДРЕС ДЛЯ НАПАРНИКА"),150,416,580,25,13,Sage,true);
            Text(App.HostAddresses+"  :7777",150,457,580,34,21,Ink,true);
            Text(I18n.P("Use the address from the same LAN or VPN as your companion.","Используйте адрес из общей с напарником локальной сети или VPN."),150,503,580,36,15,Muted);
            if(Button(I18n.P("Choose hero and create lobby","Выбрать героя и создать лобби"),120,606,640,60,true))App.BeginSelection(SessionMode.Host);
            if(Button("Back",120,744,640,45))App.Page=MenuPage.Connection;
            Box(1015,596,495,199,Panel,22);Text(I18n.P("HOW IT WORKS","КАК ЭТО РАБОТАЕТ"),1044,620,435,26,14,Sage,true);
            Text(I18n.P("1. Create the lobby.\n2. Share your IP with up to two friends.\n3. All joined players press Ready.","1. Создайте лобби.\n2. Передайте IP одному или двум друзьям.\n3. Все подключённые нажимают «Готов»."),1044,661,435,116,18,Muted);
            if(App.Status.Length>0)Text(App.Status,850,92,650,80,18,Ink);
        }
        void JoinLobby()
        {
            Box(80,72,720,756,Panel,28);Text(I18n.P("JOIN A LOBBY","ПОДКЛЮЧИТЬСЯ"),120,112,640,44,34,Ink,true);
            Text(I18n.P("Enter the address sent by the host. Both computers must use the same build.","Введите адрес, который прислал хост. На обоих компьютерах должна быть одна сборка."),122,174,620,62,19,Muted);
            Text(I18n.P("PLAYER NAME","ИМЯ ИГРОКА"),122,268,620,25,13,Sage,true);App.PlayerName=Field(App.PlayerName,120,301,640,18);
            Text(I18n.P("HOST IP ADDRESS","IP-АДРЕС ХОСТА"),122,385,620,25,13,Sage,true);App.Address=Field(App.Address,120,418,640);
            Text(I18n.P("Examples: 192.168.1.25 for LAN, or the host VPN address.","Например: 192.168.1.25 в локальной сети или VPN-адрес хоста."),122,480,620,44,15,Muted);
            if(Button(I18n.P("Choose hero and connect","Выбрать героя и подключиться"),120,580,640,60,true))App.BeginSelection(SessionMode.Join);
            if(App.CanResume&&Button(I18n.P("Rejoin the run","Вернуться в забег"),120,656,640,60,true))App.ResumeRun();
            if(Button("Back",120,744,640,45))App.Page=MenuPage.Connection;
            Box(1015,617,495,178,Panel,22);Text(I18n.P("CONNECTION CHECK","ПЕРЕД ПОДКЛЮЧЕНИЕМ"),1044,641,435,26,14,Sage,true);
            Text(I18n.P("The host must keep the lobby open.\nAllow ERA through Windows Firewall.","Хост должен держать лобби открытым.\nРазрешите ERA доступ в брандмауэре Windows."),1044,682,435,92,18,Muted);
            if(App.Status.Length>0){Box(840,86,690,105,Panel);Text(App.Status,870,113,630,64,18,Ink);}
        }
        void Lobby()
        {
            Box(36,63,526,775,Panel,28);Text("A COMPANION AWAITS",65,100,468,29,15,Sage,true);
            Text(App.Connecting?"Finding your way...":"Better together.",65,148,468,75,35,Ink,true);
            Text(App.IsHost?I18n.P("YOUR IP  /  ","ВАШ IP  /  ")+App.HostAddresses+"  :7777":I18n.T("Let your companion know you made it."),65,237,468,53,17,Muted);
            for(int i=0;i<GameData.MaxPlayers;i++)
            {
                float y=299+i*96;Box(65,y,468,88,Soft,18);
                var p=App.State!=null&&App.State.players.Count>i?App.State.players[i]:null;
                Jewel(106,y+46,27,p==null?Seam:Brass);Jewel(106,y+46,25,p==null?Panel:Pressed);
                if(p!=null)Icon(GameData.Weapons[(int)GameData.StarterWeapon(p.hero)].icon,91,y+31,30);
                else Text((i+1).ToString(),84,y+24,44,44,20,Muted,true,TextAnchor.MiddleCenter);
                Text(p?.name??"A little room for a friend",145,y+12,252,31,20,Ink,true);
                Text(p!=null?GameData.HeroName(p.hero)+"  /  "+GameData.RelicName(p.relic):"Waiting for a companion...",145,y+47,376,33,15,Muted);
                Text(p==null?"...":p.ready?"READY":"NOT READY",398,y+12,119,31,14,p?.ready==true?Sage:Muted,true,TextAnchor.MiddleRight);
            }
            var me=App.LocalPlayer;bool ready=me?.ready==true;
            Text(App.State?.readyCountdown>=0?I18n.P("Your journey begins in ","Начинаем через ")+Mathf.CeilToInt(App.State.readyCountdown)+"...":I18n.P("2–3 players · Ready when everyone is here","2–3 игрока · Нажмите «Готов», когда все в сборе"),65,600,468,45,18,Sage,true);
            if(Button(ready?"Not ready yet":"I'm ready",65,654,468,61,true,me!=null))App.ToggleReady();
            if(Button("Change character",65,736,228,49,false,me!=null&&!ready))App.Page=MenuPage.Characters;
            if(Button("Leave lobby",305,736,228,49))App.ReturnToMenu();
            Box(1068,337,464,226,Panel,22);Stamp(treeSeal,1266,355,68,68,Sage);Text("SHARED GOLD. SHARED EXPERIENCE.",1092,439,416,30,15,Sage,true,TextAnchor.MiddleCenter);Text("Your build is your own.\nYour companion always has your back.",1092,478,416,65,17,Muted,false,TextAnchor.MiddleCenter);
        }
        void HUD()
        {
            var s=App.State;var p=App.LocalPlayer;if(p==null)return;
            ReservedLabels(s,p);
            Vitals(s,p);
            Chronicle(s);
            PartyAndMap(s,p);
            bool holdPrompt=p.downed||p.eliminated||App.UpgradeSelection;
            foreach(var other in s.players)
            {
                if(other.eliminated)continue;PlayerHealth(other);
                if(!holdPrompt&&other.id!=p.id&&other.downed&&Vector3.Distance(p.position,other.position)<3.5f)
                {holdPrompt=true;Box(548,610,504,64,Panel);Text("Hold F to revive your companion",570,621,460,27,18,Sage,true,TextAnchor.UpperCenter);Bar(570,660,460,5,other.reviveProgress/2.5f,Sage);}
            }
            ChestState nearest=null;float dist=3.2f;
            foreach(var chest in s.chests)
            {
                if(chest.opened)continue;float d=Vector3.Distance(p.position,chest.position);if(d<dist){dist=d;nearest=chest;}
                if(d<14)WorldLabel(chest.position+Vector3.up*1.55f,chest.free?I18n.P("FREE CHEST","БЕСПЛАТНЫЙ СУНДУК"):I18n.T(chest.tier>0?"Moon chest":"Chest")+" · "+chest.cost,Panel);
            }
            foreach(var shrine in s.shrines)
            {
                float d=Vector3.Distance(p.position,shrine.position);if(d>18)continue;
                if(!shrine.spent)WorldLabel(shrine.position+Vector3.up*3.1f,I18n.P("BLESSING SHRINE","СВЯТИЛИЩЕ"),Panel);
                if(!holdPrompt&&d<3&&!shrine.spent)
                {
                    holdPrompt=true;bool mine=shrine.owner==p.id;Box(595,606,410,82,Panel);Text(shrine.owner>=0&&!mine?I18n.P("A companion is channeling","Напарник заряжает святилище"):I18n.P("HOLD [F] · CHANNEL BLESSING","УДЕРЖИВАЙТЕ [F] ДЛЯ БЛАГОСЛОВЕНИЯ"),612,618,376,25,16,Sage,true,TextAnchor.UpperCenter);
                    Bar(618,656,364,7,shrine.charge/5,Blue);Text(shrine.charge.ToString("0.0")+" / 5 "+I18n.P("s","с"),620,666,360,18,12,Muted,false,TextAnchor.UpperCenter);
                }
            }
            foreach(var e in s.enemies)if(e.kind==EnemyKind.Warden)
            {
                string title=CampaignData.BossName(e.bossStage).ToUpperInvariant();
                string hint=I18n.P("IMMUNE TO STATUS EFFECTS","ИММУНИТЕТ К ЭФФЕКТАМ");
                if(e.bossStage==1)
                {
                    int phase=Simulation.GrovePhase(e);
                    title+=I18n.P("  ·  PHASE ","  ·  ФАЗА ")+phase+" / 3";
                    if(e.windup>0 || s.hazards.Exists(h=>h.style==1&&!h.triggered))
                        hint=I18n.P("LEAVE THE MARKED AREA","ВЫЙДИТЕ ИЗ ЗОНЫ УДАРА");
                    else if(Simulation.GroveOpening(s,e))
                        hint=!s.multiplayer && p.hero==Hero.Lumen
                            ? I18n.P("KEEP THE WARDEN IN YOUR AURA  ×","ДЕРЖИТЕ СТРАЖА В АУРЕ  ×")+Simulation.GroveAuraCounter
                            : I18n.P("COUNTERATTACK","КОНТРАТАКУЙТЕ");
                    else if(phase==2)hint=I18n.P("ROOTS  ·  SIDESTEP","КОРНИ  ·  УХОДИТЕ ВБОК");
                    else if(phase==3)hint=I18n.P("KEEP CLEAR OF THE WARDEN AND ALLIES","ДЕРЖИТЕ ДИСТАНЦИЮ ОТ СТРАЖА И СОЮЗНИКОВ");
                }
                Plate(537,67,526,85,Panel,31);
                Text(title,559,71,326,26,16,Ink,true,TextAnchor.MiddleLeft);
                Text(Mathf.CeilToInt(e.hp)+" / "+Mathf.CeilToInt(e.maxHp),884,71,154,26,15,Sage,true,TextAnchor.MiddleRight);
                Bar(560,102,480,9,e.hp/e.maxHp,Red);
                if(e.bossStage==1)
                {
                    Jewel(560+480*.3f,106,5,Ink);
                    Jewel(560+480*.65f,106,5,Ink);
                }
                Text(hint,551,114,498,30,15,e.windup>0?new Color(1,.70f,.42f):Jade,true,TextAnchor.MiddleCenter);
            }
            if(s.portal.active)
            {
                WorldLabel(s.portal.position+Vector3.up*4.2f,I18n.P("NEXT REALM","СЛЕДУЮЩИЙ МИР"),Panel);
            }
            Plate(648,790,304,94,Panel,34);
            EncounterHud(s,p);AuraHud(p);DamageNumbers(s);InteractionPrompt(s,p,nearest);
            Ability("Q",GameData.QIcon(p.hero),GameData.Q(p.hero),p.qCooldown,p.hero==Hero.Echo?10:8,665);
            Ability("E",GameData.EIcon(p.hero),GameData.E(p.hero),p.eCooldown,p.hero==Hero.Echo?16:18,737);
            Ability("R",GameData.RelicIcon(p.relic),GameData.RelicName(p.relic),p.relicCooldown,GameData.RelicDuration(p.relic),809);
            Ability("SHIFT","dash",p.grounded && (p.slideTime>0 || p.velocity.sqrMagnitude>.01f) ? I18n.P("Slide","Подкат") : I18n.T("Dash"),p.dashCooldown,3,881);
            Plate(1110,844,462,40,Panel);
            KeyHint(1126,"Ctrl",I18n.P("Crouch","Присед"),82);
            KeyHint(1266,"Tab",I18n.P("Map & gear","Карта и вещи"),111);
            KeyHint(1435,"Esc",I18n.P("Menu","Меню"),68);
            if(p.downed||p.eliminated)
            {Box(470,320,660,130,Panel,24);Text(p.eliminated?"Keep a little hope.":"You need a helping hand.",500,345,600,42,30,Ink,true,TextAnchor.UpperCenter);Text(p.eliminated?I18n.T("Your companion can still close the rift."):I18n.P("Ask your companion to hold F nearby. ","Напарник должен удерживать F рядом. ")+Mathf.CeilToInt(p.bleedout)+I18n.P(" s left."," с осталось."),500,403,600,40,18,Muted,false,TextAnchor.UpperCenter);}
            if(s.noticeTime>0&&s.noticeKind==1&&!App.UpgradeSelection)
            {Box(500,167,600,42,Panel,12);Text(Notice(s),512,176,576,29,17,Sage,true,TextAnchor.MiddleCenter);}
            if(App.Status.Length>0)Text(App.Status,450,751,700,40,15,Ink,false,TextAnchor.UpperCenter);
        }
        void RewardToast()
        {
            if(rewardQueue.Count==0)return;var n=rewardQueue.Peek();
            string icon=n.kind==RewardKind.Aura?GameData.AuraIcons[n.content]:n.kind==RewardKind.Accessory?GameData.AccessoryIcons[n.content]:n.kind==RewardKind.Weapon?GameData.Weapons[n.content].icon:n.kind==RewardKind.Blessing?GameData.BlessingIcons[n.content]:"";
            string title=n.kind==RewardKind.Aura?GameData.AuraName(n.content):n.kind==RewardKind.Accessory?GameData.AccessoryName(n.content):n.kind==RewardKind.Weapon?GameData.Weapons[n.content].name:n.kind==RewardKind.Blessing?GameData.BlessingName(n.content):GameData.Items[n.content].name;
            string description=n.kind==RewardKind.Aura?GameData.AuraDescription(n.content,App.LocalPlayer.auraLevels[n.content]):n.kind==RewardKind.Accessory?GameData.AccessoryDescription(n.content,n.rarity):n.kind==RewardKind.Weapon?GameData.Weapons[n.content].description:n.kind==RewardKind.Blessing?GameData.BlessingDescription(n.content):GameData.Items[n.content].description;
            float oldAlpha=drawAlpha;
            float ease=capturing?1:HudMotion.Envelope(4.5f-rewardClock,4.5f,.25f,.3f);
            drawAlpha*=ease;
            float y=634+(1-ease)*18;
            Box(26,y,452,130,Panel);
            var accent=n.kind==RewardKind.Item?Legible(GameData.Items[n.content].color):Sage;
            Jewel(79,y+64,44,Color.Lerp(Soft,accent,.35f));
            Jewel(79,y+64,42,Soft);
            if(n.kind==RewardKind.Item)ItemIcon(n.content,51,y+35,56);else Icon(icon,54,y+39,50);
            Text(n.kind==RewardKind.Aura?GameData.AuraProgress(App.LocalPlayer,n.content):n.kind==RewardKind.Weapon?I18n.P("WEAPON ACQUIRED","ОРУЖИЕ ПОЛУЧЕНО"):n.kind==RewardKind.Blessing?I18n.P("BLESSING RECEIVED","БЛАГОСЛОВЕНИЕ"):n.kind==RewardKind.Accessory?I18n.P("ACCESSORY","БИЖУТЕРИЯ"):I18n.P("ITEM ACQUIRED","ПРЕДМЕТ ПОЛУЧЕН"),134,y+9,324,20,13,accent,true);
            Text(title+(n.kind==RewardKind.Item&&n.quantity>1?" ×"+n.quantity:""),134,y+29,324,33,21,Ink,true);
            Text(description,134,y+65,322,52,15,Muted);
            Flat(46,y+126,410*rewardClock/4.5f,2,accent);drawAlpha=oldAlpha;
        }
        string Notice(WorldState s)
        {
            if(s.noticeKind==1)return I18n.P("Need ","Нужно ")+s.noticeContent+I18n.P(" gold"," золота");
            if(s.noticeKind==2||s.noticeKind==3)
            {string title=s.noticeKind==3?GameData.Weapons[s.noticeContent].name:GameData.Items[s.noticeContent].name;return (s.Player(s.noticeOwner)?.name??"")+" · "+title+(s.noticeQuantity>1?" ×"+s.noticeQuantity:"");}
            return I18n.T(s.notice);
        }
        Vector3 Project(Vector3 position)
        {
            var v=App.View.Camera.WorldToViewportPoint(position);
            if(capturing)return new Vector3(v.x*1600,(1-v.y)*900,v.z);
            var safe=Screen.safeArea;
            if(safe.width<1||safe.height<1)safe=new Rect(0,0,Screen.width,Screen.height);
            return new Vector3((v.x*Screen.width-safe.center.x)/scale+800,(safe.center.y-v.y*Screen.height)/scale+450,v.z);
        }
        void PlayerHealth(PlayerState p)
        {
            if(p.id==App.LocalId||(!capturing&&Event.current.type!=EventType.Repaint))return;
            var point=Project(App.View.PlayerHealthAnchor(p));if(point.z<=0||point.x<70||point.x>1530||point.y<130||point.y>735)return;
            Rect nameplate=new Rect(point.x-87,point.y-29,174,42);
            if(!PlaceWorldTag(ref nameplate))return;
            Plate(nameplate.x,nameplate.y,nameplate.width,nameplate.height,Panel);
            Text(p.downed?"[F] "+p.name:p.name,nameplate.x+6,nameplate.y+4,162,22,13,Ink,true,TextAnchor.MiddleCenter);
            Flat(nameplate.x+15,nameplate.y+29,144,5,Seam);
            Flat(nameplate.x+15,nameplate.y+29,144*Mathf.Clamp01(p.hp/Mathf.Max(1,p.maxHp)),5,Red);
        }
        void WorldLabel(Vector3 position,string title,Color color)
        {
            if(!capturing&&Event.current.type!=EventType.Repaint)return;
            var p=Project(position);if(p.z<=0||p.x<112||p.x>1488||p.y<174||p.y>658)return;
            Rect labelRect=new Rect(p.x-97,p.y-2,194,30);
            if(!PlaceWorldTag(ref labelRect))return;
            Plate(labelRect.x,labelRect.y,labelRect.width,labelRect.height,color,15);
            Text(title,labelRect.x+7,labelRect.y,180,30,13,Ink,true,TextAnchor.MiddleCenter);
        }
        void WeaponSlot(PlayerState p,int slot,float x,float y)
        {
            int type=p.weapons[slot];
            Plate(x,y,45,43,Soft);
            if(type>=0)
            {
                Icon(GameData.Weapons[type].icon,x+4,y+3,35);
                Dot(x+28,y+25,19,Pressed);
                Text(p.weaponLevels[slot].ToString(),x+28,y+25,19,18,12,Ink,true,TextAnchor.MiddleCenter);
            }
            else Text(I18n.P("Lv.25","Ур.25"),x+3,y,39,43,12,Muted,true,TextAnchor.MiddleCenter);
            if(!capturing&&new Rect(x,y,45,43).Contains(Event.current.mousePosition))Tooltip(type>=0?GameData.Weapons[type].name+" · "+I18n.P("Lv. ","Ур. ")+p.weaponLevels[slot]:I18n.P("Choose your second weapon at level 25","Выберите второе оружие на 25-м уровне"),214,y+58);
        }
        void KeyHint(float x,string key,string title,float width)
        {
            Plate(x,851,40,26,Pressed,13);
            Text(key,x,851,40,26,14,Jade,true,TextAnchor.MiddleCenter);
            Text(title,x+48,844,width,40,15,Ink,false,TextAnchor.MiddleLeft);
        }
        // Match the order of edge-triggered actions in Simulation.TickPlayer.
        // Held actions (revive and channel) have their own progress strip.
        void InteractionPrompt(WorldState s,PlayerState p,ChestState chest)
        {
            if(p.downed||p.eliminated||App.UpgradeSelection||(!capturing&&Event.current.type!=EventType.Repaint))return;
            void Prompt(string title,string hint,Color tone,int item=-1)
            {
                Plate(534,699,532,70,Panel,31);
                Plate(552,714,40,40,Pressed,19);
                Text("F",552,714,40,40,21,Jade,true,TextAnchor.MiddleCenter);
                if(item>=0)ItemIcon(item,609,712,44);
                float left=item>=0?667:610;
                Text(title,left,705,1046-left,30,17,tone,true,TextAnchor.MiddleLeft);
                Text(hint,left,735,1046-left,26,14,Muted,false,TextAnchor.MiddleLeft);
            }
            if(s.portal.active && s.stage<CampaignData.StageCount && Vector3.Distance(p.position,s.portal.position)<=3.5f)
            {
                Prompt(I18n.P("Enter portal","Войти в портал"),CampaignData.Name(s.stage+1)+I18n.P(" · The entire party travels"," · Переходит весь отряд"),Sage);
                return;
            }
            LootState loot=null;
            float range=2.5f;
            foreach(var drop in s.loot)
            {
                if(drop.collecting)continue;
                float distance=Vector3.Distance(p.position,drop.position);
                if(distance<range){loot=drop;range=distance;}
            }
            if(loot!=null)
            {
                var item=GameData.Items[loot.content];
                Prompt(item.name,I18n.P("Pick up item","Подобрать предмет"),Legible(item.color),loot.content);
                return;
            }
            if(!s.bossSpawned&&!s.portal.active)
            {
                if(Vector3.Distance(p.position,s.bossStatuePosition)<=4)
                {
                    bool blocked=s.eliteShrines.Exists(shrine=>shrine.active&&!shrine.completed);
                    Prompt(CampaignData.BossName(s.stage),blocked?I18n.P("Complete the elite trial first","Сначала завершите испытание элиты"):I18n.P("Touch the statue to summon the boss","Коснитесь статуи, чтобы призвать босса"),blocked?Muted:Sage);
                    return;
                }
                foreach(var shrine in s.eliteShrines)
                    if(!shrine.active&&!shrine.completed && Vector3.Distance(p.position,shrine.position)<=3.8f)
                    {
                        Prompt(I18n.P("Summon five elite guardians","Призвать пять элитных стражей"),I18n.P("Defeat all five to earn a free chest","Победите всех пятерых и получите бесплатный сундук"),Sage);
                        return;
                    }
            }
            foreach(var node in s.resourceNodes)
                if(!node.broken&&Vector3.Distance(p.position,node.position)<2.7f)
                {
                    Prompt(I18n.P("Scatter leaves","Разворошить листья"),I18n.P("Find gold or experience","Можно найти золото или опыт"),Sage);
                    return;
                }
            if(chest==null)return;
            bool affordable=s.coins>=chest.cost;
            string action=chest.free?I18n.P("Open free chest","Открыть бесплатно"):I18n.P("Open chest · ","Открыть сундук · ")+chest.cost+I18n.P(" gold"," золота");
            string cost=affordable?I18n.P("Next price ×5/3 · Opened this run ","Следующая цена ×5/3 · Открыто за забег ")+s.openedChests:I18n.P("Missing gold · ","Не хватает золота · ")+(chest.cost-s.coins);
            Prompt(action,cost,affordable?Sage:Legible(Red));
        }
        void EncounterHud(WorldState s,PlayerState p)
        {
            if(!s.bossSpawned&&!s.portal.active)
            {
                float distance=Vector3.Distance(p.position,s.bossStatuePosition);
                if(distance<65)WorldLabel(s.bossStatuePosition+Vector3.up*5.2f,I18n.P("BOSS STATUE","СТАТУЯ БОССА"),Panel);
            }
            foreach(var shrine in s.eliteShrines)
            {
                float distance=Vector3.Distance(p.position,shrine.position);
                if(distance>=50)continue;
                int remaining=0;if(shrine.active)foreach(var e in s.enemies)if(e.eliteShrine==shrine.id)remaining++;
                if(distance<50)WorldLabel(shrine.position+Vector3.up*3.1f,shrine.completed?I18n.P("TRIAL COMPLETE","ИСПЫТАНИЕ ПРОЙДЕНО"):shrine.active?I18n.P("ELITES LEFT: ","ОСТАЛОСЬ ЭЛИТЫ: ")+remaining:I18n.P("ELITE SHRINE","СВЯТИЛИЩЕ ЭЛИТЫ"),Panel);
            }
            foreach(var node in s.resourceNodes)if(!node.broken)
            {
                float distance=Vector3.Distance(p.position,node.position);if(distance<13)WorldLabel(node.position+Vector3.up*1.1f,I18n.P("AUTUMN LEAVES","ОСЕННИЕ ЛИСТЬЯ"),Panel);
            }
        }
        void AuraHud(PlayerState p)
        {
            int index=0;for(int a=0;a<p.auraBonuses.Length;a++)if(p.auraBonuses[a]>0)
            {
                float x=26+index++*35;
                Plate(x,566,33,34,Panel);Icon(GameData.AuraIcons[a],x+3,569,27);
                if(!capturing&&new Rect(x,566,33,34).Contains(Event.current.mousePosition))Tooltip(GameData.AuraName(a)+" +"+Mathf.RoundToInt(p.auraBonuses[a]*100)+"%",215,605);
            }
            if(p.hero!=Hero.Lumen)return;
            int owned=0;foreach(int rank in p.auraLevels)if(rank>0)owned++;
            Box(24,320,294,84+owned*52,Panel,16);
            Text(I18n.P("LUMEN · AURAS ","ЛЮМЕН · АУРЫ ")+owned+" / "+GameData.MaxAuras,40,330,260,22,13,Sage,true);
            Text(I18n.P("Current: ","Текущая: ")+GameData.AuraName(p.currentAura),40,354,260,20,12,Ink);
            Text(Simulation.AuraRadius(p).ToString("0.00")+I18n.P(" m · Conduit Lv."," м · Проводник ур.")+p.weaponLevels[0],40,376,260,19,11,Muted);
            int row=0;for(int a=0;a<p.auraLevels.Length;a++)if(p.auraLevels[a]>0)
            {
                float y=404+row++*52;
                if(a==p.currentAura){Flat(31,y-3,3,43,GameData.AuraColors[a]);Box(38,y-3,267,44,Soft);}
                Icon(GameData.AuraIcons[a],43,y+2,31);
                Text(GameData.AuraName(a),84,y-2,216,22,13,Ink,true);
                Text(GameData.AuraProgress(p,a),84,y+21,216,19,11,GameData.AuraColors[a]);
            }
        }
        void DamageNumbers(WorldState state)
        {
            int drawn=0;
            // Preserve critical/player feedback first; cap clutter in dense aura/chain damage.
            for(int priority=0;priority<2;priority++)for(int i=state.hits.Count-1;i>=0&&drawn<40;i--)
            {
                var hit=state.hits[i];bool important=hit.player||hit.critical||hit.evaded;if(important!=(priority==0))continue;
                var point=Project(hit.position);if(point.z<=0||point.x<30||point.x>1570||point.y<50||point.y>790)continue;
                drawn++;
                float age=1-hit.life/.9f,x=point.x+((hit.id%5)-2)*12,y=point.y-HudMotion.EaseOut(age)*62;
                bool shieldHit=hit.player&&hit.absorbed>=hit.damage&&hit.damage>0;
                string value=hit.evaded?I18n.P("Evade!","Уклонился!"):(shieldHit?"◇":"")+Mathf.Max(1,Mathf.RoundToInt(shieldHit?hit.absorbed:hit.damage-(hit.player?hit.absorbed:0))).ToString()+(hit.critical?"!":"");
                Color c=hit.evaded?GameData.Mint:shieldHit?new Color(.4f,.78f,1):hit.player?new Color(1,.34f,.31f):hit.critical?new Color(1,.84f,.25f):Color.white;c.a=HudMotion.Envelope(.9f-hit.life,.9f,.04f,.25f);
                int size=hit.critical?28:21;Text(value,x-61,y+2,124,39,size,new Color(.03f,.04f,.06f,c.a),true,TextAnchor.UpperCenter);Text(value,x-62,y,124,39,size,c,true,TextAnchor.UpperCenter);
            }
        }
        void Ability(string key,string icon,string title,float cd,float duration,float x)
        {
            const float y=798;
            float ready=capturing?1:hudMotion.Value("ready/"+key,cd<=0?1:0,9,cd<=0?1:0);
            float pulse=cd<=0?Mathf.Sin(ready*Mathf.PI):0;
            Plate(x,y,54,54,Color.Lerp(cd>0?Seam:Brass,Jade,pulse));
            Plate(x+1.5f,y+1.5f,51,51,Color.Lerp(Soft,Pressed,pulse),16);
            Icon(icon,x+7-pulse*2,y+7-pulse*2,40+pulse*4);
            if(cd>0)
            {
                Plate(x+1,y+1,52,52,new Color(.025f,.04f,.06f,.87f));
                Text(cd<=1?cd.ToString("0.0"):Mathf.CeilToInt(cd).ToString(),x,y+5,54,36,22,Ink,true,TextAnchor.MiddleCenter);
                Flat(x+7,y+45,40*Mathf.Clamp01(1-cd/duration),3,Jade);
            }
            Text(key,x-3,y+55,60,25,14,cd>0?Muted:Ink,true,TextAnchor.MiddleCenter);
            if(!capturing&&new Rect(x,y,54,54).Contains(Event.current.mousePosition))Tooltip(title,x+27,y-68);
        }
        void Tooltip(string title,float x,float y){tooltipRequested=true;pendingTooltip=title;tooltipPoint=new Vector2(x,y);}
        void DrawTooltip(){float h=pendingTooltip.Length>100?152:pendingTooltip.Length>55?100:54,x=Mathf.Clamp(tooltipPoint.x-190,20,1190),y=Mathf.Clamp(tooltipPoint.y,20,880-h);Box(x,y,390,h,Panel);Flat(x+2,y+2,3,h-4,Sage);Text(pendingTooltip,x+15,y+10,360,h-20,15,Ink,true);}
        void Upgrades()
        {
            var p=App.LocalPlayer;bool solo=!App.Online;
            bool aura=p.offerKind==RewardKind.Aura,weapon=p.offerKind==RewardKind.Weapon;
            string title=weapon?I18n.P("LEVEL 25 · CHOOSE YOUR SECOND WEAPON","УРОВЕНЬ 25 · ВЫБЕРИТЕ ВТОРОЕ ОРУЖИЕ"):aura?I18n.P("LUMEN · CHOOSE ONE OF THREE AURAS","ЛЮМЕН · ВЫБЕРИТЕ ОДНУ ИЗ ТРЁХ АУР"):I18n.P("CHOOSE AN ACCESSORY","ВЫБЕРИТЕ АКСЕССУАР");
            var layout=UpgradeLayout.Create(p.offers.Length,!solo);
            if(solo)
            {
                Curtain();Box(layout.panel.x,layout.panel.y,layout.panel.width,layout.panel.height,Panel,26);
                Text(title,layout.title.x,layout.title.y,layout.title.width,layout.title.height,25,Ink,true,TextAnchor.UpperCenter);
                Text(aura?I18n.P("Three random new auras or upgrades. Up to three aura types.","Три случайные новые ауры или улучшения. До трёх типов аур."):weapon?I18n.P("The world is paused until you choose.","Мир на паузе до выбора."):I18n.P("Four permanent slots this run. Once full, only equipped accessories can improve.","Четыре слота до конца забега. После заполнения улучшается только выбранная бижутерия."),layout.subtitle.x,layout.subtitle.y,layout.subtitle.width,layout.subtitle.height,16,Muted,false,TextAnchor.UpperCenter);
                for(int i=0;i<p.offers.Length;i++){var r=layout.cards[i];UpgradeCard(p,i,r.x,r.y,r.width,r.height,true);}
                Text(I18n.P("Mouse or keys 1–","Мышь или клавиши 1–")+p.offers.Length+I18n.P(" · Level "," · Уровень ")+(p.completedLevel+1),layout.footer.x,layout.footer.y,layout.footer.width,layout.footer.height,15,Muted,false,TextAnchor.UpperCenter);
            }
            else
            {
                Box(layout.panel.x,layout.panel.y,layout.panel.width,layout.panel.height,Panel,20);Text(title,1232,248,326,49,16,Sage,true);
                Text(I18n.P("1–","1–")+p.offers.Length+I18n.P(" · ALT for cursor"," · ALT для курсора"),1232,298,326,22,13,Muted);
                for(int i=0;i<p.offers.Length;i++){var r=layout.cards[i];UpgradeCard(p,i,r.x,r.y,r.width,r.height,false);}
            }
        }
        void UpgradeCard(PlayerState p,int i,float x,float y,float w,float h,bool large)
        {
            int attribute=p.offers[i],rarity=i<p.offerRarities.Length?p.offerRarities[i]:0;
            bool aura=p.offerKind==RewardKind.Aura,weapon=p.offerKind==RewardKind.Weapon;
            Color rarityColor=aura?GameData.AuraColors[attribute]:weapon?Sage:GameData.RarityColors[rarity];
            string name=aura?GameData.AuraName(attribute):weapon?GameData.Weapons[attribute].name:GameData.AccessoryName(attribute);
            string gain=aura?GameData.AuraDescription(attribute,p.auraLevels[attribute]+1):weapon?GameData.Weapons[attribute].description:GameData.AccessoryDescription(attribute,rarity);
            int accessoryLevel=GameData.AccessoryLevel(p,attribute);
            string tag=aura?(p.auraLevels[attribute]>0?I18n.P("RANK ","РАНГ ")+p.auraLevels[attribute]+" -> "+(p.auraLevels[attribute]+1)+I18n.P(" · UPGRADES "," · УЛУЧШЕНИЙ ")+p.auraLevels[attribute]:I18n.P("NEW · RANK 1 · UPGRADES 0","НОВАЯ · РАНГ 1 · УЛУЧШЕНИЙ 0")):weapon?I18n.P("SECOND SLOT","ВТОРОЙ СЛОТ"):GameData.RarityName(rarity)+" · "+(accessoryLevel==0?I18n.P("NEW · LV. 1","НОВОЕ · УР. 1"):I18n.P("LV. ","УР. ")+accessoryLevel+" -> "+(accessoryLevel+1));
            rarityColor=Legible(rarityColor);
            float focus=capturing?0:hudMotion.Value("offer/"+i,new Rect(x,y,w,h).Contains(Event.current.mousePosition)?1:0,16,0);
            float lift=large?6*focus:0;
            Plate(x,y-lift,w,h,Color.Lerp(Soft,Pressed,focus),27);
            Flat(x+14,y-lift,w-28,3,rarityColor);
            y-=lift;
            string icon=aura?GameData.AuraIcons[attribute]:weapon?GameData.Weapons[attribute].icon:GameData.AccessoryIcons[attribute];
            if(large)
            {
                Jewel(x+w/2,y+41,35,Color.Lerp(Panel,rarityColor,.55f));
                Jewel(x+w/2,y+41,33,Panel);
                Icon(icon,x+w/2-21,y+20,42);
                Plate(x+16,y+15,31,29,Panel,11);Text((i+1).ToString(),x+16,y+15,31,29,15,Sage,true,TextAnchor.MiddleCenter);
                Text(tag,x+12,y+81,w-24,22,13,rarityColor,true,TextAnchor.MiddleCenter);
                Text(name,x+14,y+105,w-28,39,20,Ink,true,TextAnchor.MiddleCenter);
                Text(gain,x+18,y+151,w-36,h-167,17,Color.Lerp(Muted,Ink,.45f),false,TextAnchor.UpperCenter);
            }
            else
            {
                Icon(icon,x+7,y+12,40);Text((i+1)+" · "+name,x+57,y+5,w-66,30,13,Ink,true);
                Text(tag,x+57,y+34,w-66,15,11,Muted);Text(gain,x+57,y+51,w-68,h-54,12,rarityColor,true);
            }
            if(!capturing&&GUI.Button(new Rect(x,y+lift,w,h),GUIContent.none,GUIStyle.none)){App.Choose(i);SynthAudio.Instance?.Play(10);}
        }
        void ItemHover(int item,Rect rect)
        {if(!capturing&&rect.Contains(Event.current.mousePosition))hoveredItem=item;}
        void ItemTooltip(int item)
        {
            var definition=GameData.Items[item];var mouse=capturing?new Vector2(1000,460):Event.current.mousePosition;
            float x=Mathf.Clamp(mouse.x+20,45,1100),y=Mathf.Clamp(mouse.y-30,45,520);
            Box(x,y,455,330,Panel);Flat(x+2,y+2,4,326,definition.color);ItemIcon(item,x+15,y+14,46);
            Text(definition.name,x+75,y+13,365,49,21,definition.color,true);
            Text(GameData.RarityName((int)definition.rarity)+" · ×"+(App.LocalPlayer?.items[item]??0),x+75,y+60,365,22,12,Muted,true);
            Text(definition.description,x+17,y+93,421,110,17,Ink);
            Text(I18n.P("STACKING: ","ПОВТОРЫ: ")+(string.IsNullOrEmpty(definition.stacking)?I18n.P("Each copy adds its stated effect.","Каждая копия суммирует указанный эффект."):definition.stacking),x+17,y+207,421,49,13,Sage);
            if(!string.IsNullOrEmpty(definition.synergy))Text(I18n.P("SYNERGY: ","СИНЕРГИЯ: ")+definition.synergy,x+17,y+267,421,51,13,GameData.Mint);
        }
        void ItemCatalogue(PlayerState p)
        {
            Text(I18n.P("Hover an item for effects, stacking and synergies","Наведите курсор: эффект, повторы и синергии"),490,107,1038,27,16,Muted);
            if(Button(ownedOnly?I18n.P("Owned only","Только собранные"):I18n.P("All items","Все предметы"),490,143,230,34,false,p!=null)){ownedOnly=!ownedOnly;cataloguePage=0;}
            var items=new List<int>();foreach(int rarity in ItemCatalog.RarityOrder)for(int n=0;n<GameData.Items.Length;n++)if(ItemCatalog.IsAvailable(n)&&(int)GameData.Items[n].rarity==rarity&&(!ownedOnly||p==null||p.items[n]>0))items.Add(n);
            const int size=30;int pages=Mathf.Max(1,(items.Count+size-1)/size);cataloguePage=Mathf.Clamp(cataloguePage,0,pages-1);
            for(int n=cataloguePage*size;n<items.Count&&n<(cataloguePage+1)*size;n++)
            {
                int item=items[n],cell=n-cataloguePage*size;float x=490+cell%5*207,y=195+cell/5*98;var d=GameData.Items[item];
                bool hover=!capturing&&new Rect(x,y,195,88).Contains(Event.current.mousePosition);
                Plate(x,y,195,88,hover?Pressed:Soft);
                Flat(x+8,y+12,2,64,Legible(d.color));ItemIcon(item,x+15,y+16,50);
                Text(d.name,x+72,y+7,113,48,15,Ink,true,TextAnchor.MiddleLeft);
                Text(p==null?GameData.RarityName((int)d.rarity):"×"+p.items[item],x+72,y+57,114,23,13,Legible(d.color),true);
                if(hover)hoveredItem=item;
            }
            if(Button("‹",490,806,65,34))cataloguePage=Mathf.Max(0,cataloguePage-1);
            Text((cataloguePage+1)+" / "+pages+" · "+items.Count+I18n.P(" items"," предметов"),580,812,835,24,14,Muted,false,TextAnchor.UpperCenter);
            if(Button("›",1460,806,65,34))cataloguePage=Mathf.Min(pages-1,cataloguePage+1);
        }
        void MenuCatalogue()
        {
            Curtain();Box(34,58,1532,804,Panel);
            Flat(458,94,1,740,Seam);
            Stamp(treeSeal,167,108,148,148,Sage);
            Text(I18n.P("Field guide","Каталог предметов"),62,265,366,52,29,Ink,true,TextAnchor.MiddleCenter);
            Text(ItemCatalog.ActiveCount+I18n.P(" items"," предметов"),68,320,350,28,17,Jade,true,TextAnchor.MiddleCenter);
            Ruling(86,373,316,Brass);
            for(int n=0;n<5;n++)
            {
                int r=ItemCatalog.RarityOrder[n];var tint=Legible(GameData.RarityColors[r]);
                Jewel(112,427+n*54,11,tint);Jewel(112,427+n*54,7,Panel);
                Text(GameData.RarityName(r),147,410+n*54,256,32,18,tint,true,TextAnchor.MiddleLeft);
            }
            if(Button(I18n.P("Back to menu","Назад в меню"),70,785,350,52))App.Page=MenuPage.Home;

            ItemCatalogue(null);
        }
        void Inventory()
        {
            Curtain();Box(34,38,1532,824,Panel,20);var p=App.LocalPlayer;var s=App.State;
            Flat(456,73,1,746,Seam);
            Text(I18n.P("Run journal","Дневник похода"),70,51,363,41,27,Ink,true);
            Text(GameData.HeroName(p.hero)+" · "+p.name+" · "+I18n.P("LEVEL ","УРОВЕНЬ ")+s.level,70,94,360,24,15,Sage,true);
            Text(GameData.PassiveProgress(p),70,118,360,20,13,Jade);
            Minimap(s,70,140,360);MapLegend(70,503);
            Text(WorldMap.Region(p.position),70,524,360,21,13,Sage,true,TextAnchor.MiddleCenter);
            Text(I18n.P("HEALTH","ЗДОРОВЬЕ")+(p.shield>0?I18n.P(" · SHIELD "," · ЩИТ ")+Mathf.CeilToInt(p.shield):""),70,545,228,20,13,p.shield>0?Blue:Muted,true);Text(Mathf.CeilToInt(p.hp)+" / "+p.maxHp.ToString("0"),300,542,130,24,16,Ink,true,TextAnchor.UpperRight);Bar(70,570,360,9,p.hp/p.maxHp,Red);if(p.shield>0)Bar(70,582,360,4,p.shield/Mathf.Max(p.maxHp,p.shield),Blue);
            var odds=ItemCatalog.RarityProbabilities(p.luck,0,1+p.auraBonuses[0]);
            Text(I18n.P("DROP CHANCES · LUCK ","ШАНСЫ НАХОДОК · УДАЧА ")+p.luck.ToString("0.#"),70,594,360,20,13,Muted,true);
            for(int rank=0;rank<5;rank++){int r=ItemCatalog.RarityOrder[rank];Text((odds[r]*100).ToString("0.0")+"%",70+rank*72,618,70,23,14,Legible(GameData.RarityColors[r]),true,TextAnchor.UpperCenter);Flat(74+rank*72,646,64,3,GameData.RarityColors[r]);}
            Text(I18n.P("CHEST ITEMS","ПРЕДМЕТЫ ИЗ СУНДУКОВ"),70,665,360,22,13,Sage,true);
            var owned=new List<int>();for(int item=0;item<p.items.Length;item++)if(p.items[item]>0)owned.Add(item);
            itemPage=Mathf.Clamp(itemPage,0,Mathf.Max(0,(owned.Count-1)/10));
            int shown=0;for(int at=itemPage*10;at<owned.Count&&shown<10;at++){int item=owned[at],col=shown%5,row=shown/5;float x=70+col*72,y=692+row*65;Flat(x-2,y-2,58,58,GameData.Items[item].color);Flat(x,y,54,54,Soft);ItemIcon(item,x,y,54);Text("×"+p.items[item],x+33,y+39,23,15,11,Ink,true,TextAnchor.UpperRight);ItemHover(item,new Rect(x-2,y-2,58,58));shown++;}
            if(shown==0)Text(I18n.P("Open a chest to find your first item.","Откройте сундук, чтобы найти первый предмет."),70,710,360,42,13,Muted);
            if(owned.Count>10){if(Button("‹",70,820,45,27))itemPage=Mathf.Max(0,itemPage-1);Text((itemPage+1)+" / "+((owned.Count+9)/10),130,824,230,21,12,Muted,false,TextAnchor.UpperCenter);if(Button("›",385,820,45,27))itemPage=Mathf.Min((owned.Count-1)/10,itemPage+1);}
            if(Button(catalogue?I18n.P("Attributes","Атрибуты"):I18n.P("Item catalogue · ","Каталог · ")+ItemCatalog.ActiveCount,1190,62,340,35)){catalogue=!catalogue;cataloguePage=0;}
            if(catalogue){ItemCatalogue(p);return;}
            int equipped=0;foreach(int a in p.accessorySlots)if(a>=0)equipped++;
            Text(I18n.P("Equipment","Снаряжение"),490,51,638,43,27,Ink,true);
            Text(I18n.P("ACCESSORIES   ","БИЖУТЕРИЯ   ")+equipped+" / "+GameData.AccessorySlots+I18n.P("   ·   LOCKED FOR THIS RUN","   ·   ДО КОНЦА ЗАБЕГА"),490,105,1040,24,15,Sage,true);
            for(int i=0;i<GameData.AccessorySlots;i++)AccessorySlotCard(p,i,490+i*260,140,248,96,false);
            for(int attribute=0;attribute<GameData.Attributes.Length;attribute++)AttributeTile(p,attribute,490+(attribute%5)*207,252+(attribute/5)*105,194,96);
            if(p.hero==Hero.Lumen)
            {
                int index=0;for(int a=0;a<p.auraLevels.Length;a++)if(p.auraLevels[a]>0)
                {
                    float x=697+index++*276;Box(x,672,263,96,Soft);Icon(GameData.AuraIcons[a],x+10,682,30);
                    Text(I18n.P("RANK ","РАНГ ")+p.auraLevels[a],x+48,684,201,22,14,GameData.AuraColors[a],true);
                    Text(GameData.AuraName(a),x+10,717,243,22,12,Ink,true);
                    Text(I18n.P("Upgrades: ","Улучшений: ")+GameData.AuraUpgradeCount(p,a),x+10,745,243,18,11,Muted);
                }
            }
            Text(App.WorldPaused?I18n.P("TAB to return · Choose an upgrade to resume","TAB — вернуться · Выберите улучшение для продолжения"):I18n.P("TAB to return · The world keeps moving","TAB — вернуться · Мир продолжает двигаться"),490,817,1035,25,13,Muted,false,TextAnchor.UpperRight);
        }
        void AttributeTile(PlayerState p,int attribute,float x,float y,float w,float h)
        {
            bool focused=!capturing&&new Rect(x,y,w,h).Contains(Event.current.mousePosition);
            int level=GameData.AccessoryLevel(p,attribute);
            if(focused)Plate(x,y,w,h,Soft);
            Flat(x+6,y+h-1,w-12,1,focused?Jade:Seam);
            AttributeIcon(attribute,x+6,y+21,39);
            Text(GameData.Attributes[attribute].name,x+55,y+7,w-58,39,14,Muted,true,TextAnchor.MiddleLeft);
            Text(AttributeStat(p,attribute),x+55,y+45,w-58,28,19,level>0?Jade:Ink,true);
            if(level>0)Text(I18n.P("Equipped · level ","Бижутерия · ур. ")+level,x+55,y+72,w-58,20,12,Jade);
            if(!capturing&&new Rect(x,y,w,h).Contains(Event.current.mousePosition))Tooltip(GameData.Attributes[attribute].name+"\n"+StatHelp(attribute),x+w/2,y+h);
        }
        void AccessorySlotCard(PlayerState p,int slot,float x,float y,float w,float h,bool compact)
        {
            int stat=p.accessorySlots[slot],level=p.accessoryLevels[slot];bool owned=stat>=0;
            Color color=owned?GameData.RarityColors[p.accessoryRarities[slot]]:Muted;
            if(compact)
            {
                Plate(x,y,w,h,Soft);
                if(owned)
                {
                    Icon(GameData.AccessoryIcons[stat],x+5,y+4,33);
                    Flat(x+8,y+40,w-16,2,color);
                    Dot(x+27,y+24,19,Panel);Text(level.ToString(),x+27,y+24,19,18,12,Legible(color),true,TextAnchor.MiddleCenter);
                }
                else{Jewel(x+22,y+21,7,Seam);Jewel(x+22,y+21,5,Soft);}
                if(!owned&&!capturing&&new Rect(x,y,w,h).Contains(Event.current.mousePosition))Tooltip(I18n.P("Choose an accessory when you level up","Выберите бижутерию при повышении уровня"),213,y+h+9);
            }
            else
            {
                Plate(x,y,w,h,Soft,24);
                Jewel(x+36,y+33,25,owned?Legible(color):Seam);Jewel(x+36,y+33,23,Panel);
                if(owned)Icon(GameData.AccessoryIcons[stat],x+21,y+18,30);
                else Text((slot+1).ToString(),x+20,y+17,32,31,16,Muted,true,TextAnchor.MiddleCenter);
                Text(owned?GameData.AccessoryName(stat):I18n.P("Empty slot","Пустой слот"),x+71,y+11,w-82,45,16,owned?Ink:Muted,true,TextAnchor.MiddleLeft);
                Text(owned?I18n.P("LEVEL ","УРОВЕНЬ ")+level:I18n.P("Choose on level-up","Выберите при повышении уровня"),x+12,y+70,w-24,18,11,color,true);
            }
            if(owned&&!capturing&&new Rect(x,y,w,h).Contains(Event.current.mousePosition))Tooltip(GameData.AccessoryName(stat)+I18n.P(" · level "," · уровень ")+level+"\n"+GameData.Attributes[stat].name+": "+AttributeStat(p,stat)+I18n.P("\nStays equipped until the run ends.","\nОстаётся в слоте до конца забега."),x+w/2,y+h+5);
        }
        string AttributeStat(PlayerState p,int a)
        {
            switch(a)
            {
                case 0:return "×"+(p.damage*(1+p.auraBonuses[1])).ToString("0.00");case 1:return "×"+(p.attackSpeed*(1+p.auraBonuses[2])).ToString("0.00");case 2:return Mathf.RoundToInt(p.critChance*100)+"%";case 3:return Mathf.RoundToInt(p.critDamage*100)+"%";
                case 4:return p.maxHp.ToString("0");case 5:return "×"+p.healingPower.ToString("0.00");case 6:return p.hpRegen.ToString("0.##")+I18n.P(" HP/s"," ХП/с");case 7:return p.shield.ToString("0");
                case 8:return Mathf.RoundToInt(Mathf.Min(.75f,p.armor)*100)+"%";case 9:return Mathf.RoundToInt(p.lifeSteal*100)+"% · "+GameData.LifestealHealth(p.lifeSteal)+I18n.P(" HP"," ХП");case 10:return "×"+(p.moveSpeed*(1+p.auraBonuses[4])).ToString("0.00");case 11:return (GameData.EvasionChance(p.dodge)*100).ToString("0.#")+"%";
                case 12:return "+"+Mathf.RoundToInt((p.cooldownRate*(1+p.auraBonuses[6])-1)*100)+"%";case 13:return p.weaponRange.ToString("0.#")+I18n.P(" m"," м");case 14:return "×"+p.areaSize.ToString("0.00");case 15:return p.projectileCount.ToString();
                case 16:return "×"+p.projectileSpeed.ToString("0.00");case 17:return p.pickupRange.ToString("0.#")+I18n.P(" m"," м");case 18:return p.luck.ToString("0.#");case 19:return "×"+(p.xpGain*(1+p.auraBonuses[7])).ToString("0.00");default:return "×"+p.goldGain.ToString("0.00");
            }
        }
        static string StatHelp(int a)=>I18n.P(new[]{
            "Multiplies direct weapon and ability damage.","Speeds up automatic weapon volleys; queued shots retain their own interval.","Chance for a direct hit to deal critical damage.","Damage multiplier of a critical hit.","Maximum health. Reaching zero downs the character.","Multiplies healing received, including a successful lifesteal proc.","Health restored each second.","Current shield absorbs incoming damage before health and decays slowly.","Reduces incoming damage, up to 75%.","Chance to heal on a direct weapon hit. Up to 100%: 1 base HP. Above 100%: 2 HP, then +1 per further 50 percentage points. Status damage cannot trigger it.","Multiplies running speed.","Chance to evade an attack. Gain x adds (1-current chance) × x. Maximum 95%; complete immunity is impossible.","Abilities recover faster. This is recharge speed, not a direct percentage reduction of duration.","Extra weapon targeting distance in metres.","Multiplies the radius of area effects.","Projectiles or strikes in each volley. Each base shot hits one enemy; ricochet requires its item.","Multiplies arrow travel speed.","Distance at which gold and experience are attracted.","Improves rarity odds using the logarithmic luck formula.","Multiplies experience earned from enemies.","Multiplies gold earned from enemies."}[a],new[]{
            "Множитель прямого урона оружия и способностей.","Ускоряет автоатаки оружия. Удары внутри очереди сохраняют собственный интервал.","Вероятность критического удара при прямом попадании.","Множитель урона критического удара.","Максимальное здоровье. При нуле персонаж падает.","Усиливает получаемое лечение, включая успешное срабатывание вампиризма.","Здоровье, восстанавливаемое каждую секунду.","Текущий щит поглощает урон раньше здоровья и медленно убывает.","Снижает входящий урон, максимум на 75%.","Шанс лечения за прямое попадание оружием. До 100% — 1 базовый ХП. Выше 100% — 2 ХП, затем +1 за следующие 50 процентных пунктов. Урон статусов не запускает лечение.","Множитель скорости бега.","Шанс избежать атаки. Прибавка x даёт (1−текущий шанс) × x. Предел 95%; полной неуязвимости нет.","Ускоряет восстановление способностей. Это темп восстановления, а не прямое уменьшение времени на указанный процент.","Дополнительная дальность выбора целей оружием в метрах.","Множитель радиуса эффектов по площади.","Снаряды или удары за атаку. Базовый снаряд поражает одну цель; рикошет требует предмета.","Множитель скорости полёта стрел.","Дальность притягивания золота и опыта.","Повышает шансы редкостей по логарифмической формуле удачи.","Множитель опыта, получаемого за врагов.","Множитель золота, получаемого за врагов."}[a]);
        void StatLine(string name,string value,float x,float y)
        {Text(name,x,y,310,26,16,Muted);Text(value,x+315,y,140,26,18,Ink,true,TextAnchor.UpperRight);Flat(x,y+35,455,1,new Color(.55f,.66f,.62f,.16f));}
        void Settings(bool paused)
        {
            Curtain();Box(470,90,660,760,Panel,28);Text(paused?I18n.P("Pause","Пауза"):I18n.P("Settings","Настройки"),510,135,580,53,36,Ink,true);Stamp(treeSeal,1012,119,76,76,Sage);Ruling(512,274,576,Brass);
            Text(paused?(App.Online?"Your companion's world keeps moving.":"Your solo adventure is paused."):I18n.P("Sound, controls and display","Звук, управление и экран"),512,205,576,51,18,Muted);
            App.MusicVolume=Adjust("Music",304,574,App.MusicVolume,0,.7f);
            Text(I18n.P("Now playing: ","Сейчас: ")+MusicCatalog.Title(SynthAudio.Instance!=null?SynthAudio.Instance.CurrentMusicIndex:0),513,376,574,18,12,Sage);
            App.Volume=Adjust("Sound effects",402,574,App.Volume,0,1);
            App.MouseSensitivity=Adjust("Mouse sensitivity",498,574,App.MouseSensitivity,.5f,5);
            Text(I18n.P("Display mode","Режим экрана"),513,577,280,25,18,Ink,true);
            if(Button(I18n.P("Windowed","Окно"),806,570,120,35,!Screen.fullScreen))App.SetFullscreen(false);
            if(Button(I18n.P("Fullscreen","Полный экран"),934,570,153,35,Screen.fullScreen))App.SetFullscreen(true);
            Text("Language",513,619,360,28,18,Ink,true);LanguageToggle(950,614);
            float intensity=Adjust(I18n.P("Effects","Эффекты"),659,275,PresentationMotion.Intensity,0,1);
            if(!Mathf.Approximately(intensity,PresentationMotion.Intensity))PresentationMotion.Intensity=intensity;
            string frameLabel=App.FrameLimit==0?I18n.P("FPS: Unlimited","FPS: Без лимита"):"FPS: "+App.FrameLimit;
            if(Button(frameLabel,814,668,273,40)){int next=(System.Array.IndexOf(GameApp.FrameLimits,App.FrameLimit)+1)%GameApp.FrameLimits.Length;App.SetFrameLimit(GameApp.FrameLimits[next]);}
            if(Button(paused?"Keep wandering":"Save & return",512,739,576,42,true)){App.SavePreferences();if(paused)App.Paused=false;else App.Page=MenuPage.Home;}
            if(paused&&Button("Return to main menu",512,792,576,36))App.ReturnToMenu();
        }
        static string FinalBlow(WorldState s)
        {
            switch(s.defeatCause)
            {
                case DamageCause.Elite: return I18n.P("Elite guardian","Элитный страж");
                case DamageCause.BossStrike: return CampaignData.BossName(s.stage)+I18n.P(" · direct hit"," · прямой удар");
                case DamageCause.BossZone: return CampaignData.BossName(s.stage)+I18n.P(" · area attack"," · удар по площади");
                case DamageCause.TemporalDebt: return GameData.Items[(int)ItemId.TemporalDebt].name;
                default: return I18n.P("Enemy attack","Атака противника");
            }
        }

        void Results()
        {
            var s=App.State;bool won=s.phase==RunPhase.Victory;
            Curtain();Box(344,99,912,702,Panel,30);
            Stamp(treeSeal,744,130,112,112,won?Jade:Sage);
            Text(won?I18n.P("Seven realms restored","Семь миров спасены"):I18n.P("Run ended","Забег окончен"),395,245,810,68,43,Ink,true,TextAnchor.MiddleCenter);
            Text(s.stage+" / "+CampaignData.StageCount+"   ·   "+CampaignData.Name(s.stage),415,317,770,42,23,Sage,true,TextAnchor.MiddleCenter);
            Journey(s.stage,588,385,424,won);
            Text(won?I18n.P("The Rift has closed.","Разлом закрыт."):I18n.P("Final blow — ","Последний удар — ")+FinalBlow(s),410,410,780,48,19,Muted,false,TextAnchor.MiddleCenter);
            string[] values={Clock(s.elapsed),s.kills.ToString(),s.earnedCoins.ToString(),s.openedChests.ToString()};string[] names={"TIME","KILLS","GOLD FOUND","CHESTS"};
            Plate(391,483,818,113,Soft,26);
            for(int i=0;i<4;i++)
            {
                float x=395+i*204;
                if(i>0)Flat(x,500,1,79,Seam);
                Text(values[i],x,490,197,58,34,Ink,true,TextAnchor.MiddleCenter);
                Text(names[i],x,551,197,29,14,Sage,true,TextAnchor.UpperCenter);
            }
            Text(I18n.P("WORLD SEED   ","КОД МИРА   ")+s.seed,415,616,770,40,17,Jade,true,TextAnchor.MiddleCenter);
            if(Button("Return to the sanctuary",397,689,390,63))App.ReturnToMenu();
            if(Button(I18n.P("Replay solo","Повторить соло"),812,689,390,63,true))
            {
                App.RunSeed=s.seed.ToString();
                App.ReturnToMenu();
                App.BeginSelection(SessionMode.Solo);
            }
        }
        static string Clock(float seconds)=>Mathf.FloorToInt(seconds/60).ToString("00")+":"+Mathf.FloorToInt(seconds%60).ToString("00");
        void OnDestroy(){ReleaseAtlas();capture?.Dispose();if(disc!=null)Destroy(disc);if(mapTexture!=null)Destroy(mapTexture);if(font!=null)Destroy(font);}
    }
}

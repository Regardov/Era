using System;
using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp Instance {get;private set;}
        public WorldState State {get;private set;}
        public Simulation Simulation {get;private set;}
        public bool IsHost {get;private set;}
        public bool Online {get;private set;}
        public bool Connecting {get;private set;}
        public bool Automated {get;private set;}
        public bool Paused,Inventory;
        public int LocalId {get;private set;}
        public string Status="",PlayerName="Wanderer",Address="127.0.0.1";
        public Hero SelectedHero;
        public Relic SelectedRelic;
        public MenuPage Page;
        public SessionMode Mode;
        public string HostAddresses {get;private set;}
        public ArenaView View {get;private set;}
        public float MouseSensitivity=2.2f,CameraYaw=30,CameraPitch=25,Volume=0.5f,MusicVolume=0.30f;
        public const float MinCameraPitch=-75,MaxCameraPitch=65;
        public void ApplyMouseLook(float x,float y)
        {
            CameraYaw+=x*MouseSensitivity;
            CameraPitch=Mathf.Clamp(CameraPitch-y*MouseSensitivity,MinCameraPitch,MaxCameraPitch);
        }
        public int FrameLimit {get;private set;}
        public static readonly int[] FrameLimits={0,60,120,144,165,240};
        public void SetFrameLimit(int limit)
        {
            FrameLimit=Array.IndexOf(FrameLimits,limit)>=0?limit:0;
            QualitySettings.vSyncCount=0;Application.targetFrameRate=FrameLimit==0?-1:FrameLimit;
        }
        public PlayerState LocalPlayer=>State?.Player(LocalId);
        public InputFrame LocalInput=>local;
        internal InputFrame OfflineTestInput(int id)
        {
            if(!Automated || Online || !IsHost || State?.Player(id)==null)
                throw new InvalidOperationException("Requires an offline diagnostic party");
            if(id==0)return local;
            if(!inputs.TryGetValue(id,out var input))inputs[id]=input=new InputFrame();
            return input;
        }
        public bool InRun=>State!=null && State.phase!=RunPhase.Lobby;
        public bool UpgradeSelection=>LocalPlayer!=null&&LocalPlayer.pendingLevels>0&&!LocalPlayer.downed&&!LocalPlayer.eliminated;
        public bool WorldPaused=>!Online&&(Paused||(Simulation?.UpgradePaused??false));
        public bool CapturingMouse=>InRun && State.phase==RunPhase.Playing && !Paused && !Inventory && !(UpgradeSelection&&!Online) && !Input.GetKey(KeyCode.LeftAlt);
        CoopTransport transport;
        readonly Dictionary<int,InputFrame> inputs=new Dictionary<int,InputFrame>();
        CoopParty party;
        string returnTicket, returnAddress;
        float returnDeadline;
        public bool CanResume => !Online && !string.IsNullOrEmpty(returnTicket) &&
            Time.realtimeSinceStartup < returnDeadline && returnAddress == Address?.Trim();
        InputFrame local=new InputFrame();
        float accumulator,networkTimer,lastSnapshot;
        const float SimulationStep=1f/30;
        PlayerState visualSamplePlayer;
        Vector3 visualPrevious,visualCurrent;
        int visualSampleStage;

        // Follow the host simulation one fixed tick behind. The remainder is a
        // render-time fraction, not a second simulation or a velocity prediction.
        // Teleports, new sessions and externally driven diagnostic poses snap.
        public Vector3 LocalPresentationPosition(PlayerState player)
        {
            if(!IsHost||!ReferenceEquals(player,visualSamplePlayer)||State.stageSerial!=visualSampleStage||
                player.position!=visualCurrent||(visualCurrent-visualPrevious).sqrMagnitude>9)
                return player.position;
            return Vector3.Lerp(visualPrevious,visualCurrent,Mathf.Clamp01(accumulator/SimulationStep));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){if(Instance==null)new GameObject("ERA / Game systems").AddComponent<GameApp>();}
        void Awake()
        {
            Instance=this;Time.timeScale=1;I18n.Load();
            var args=Environment.GetCommandLineArgs();
            Automated=Array.Exists(args,a=>a.StartsWith("--smoke-") || a.StartsWith("--capture-"));
            SetFrameLimit(PlayerPrefs.GetInt("era.fps-limit",0));Application.runInBackground=true;
            QualitySettings.antiAliasing=4;QualitySettings.shadowDistance=110;QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowResolution=ShadowResolution.VeryHigh;QualitySettings.shadowCascades=4;QualitySettings.anisotropicFiltering=AnisotropicFiltering.Enable;
            if(Automated){Application.targetFrameRate=20;QualitySettings.antiAliasing=0;QualitySettings.shadowDistance=35;QualitySettings.shadowResolution=ShadowResolution.Low;QualitySettings.shadowCascades=0;}
            PlayerName=PlayerPrefs.GetString("era.name","Wanderer");if(PlayerName=="Странник")PlayerName="Wanderer";
            Address=PlayerPrefs.GetString("era.address","127.0.0.1");
            SelectedHero=(Hero)Mathf.Clamp(PlayerPrefs.GetInt("era.hero",0),0,2);
            SelectedRelic=(Relic)Mathf.Clamp(PlayerPrefs.GetInt("era.relic",0),0,2);
            if(!Automated)SetFullscreen(PlayerPrefs.GetInt("era.fullscreen",0)==1);
            MouseSensitivity=PlayerPrefs.GetFloat("era.sensitivity",2.2f);Volume=PlayerPrefs.GetFloat("era.volume",0.5f);MusicVolume=PlayerPrefs.GetFloat("era.music",0.30f);
            HostAddresses=CoopTransport.LocalAddresses();
            View=gameObject.AddComponent<ArenaView>();gameObject.AddComponent<GameHud>();gameObject.AddComponent<SynthAudio>();
        }
        void Start()
        {
            var args=Environment.GetCommandLineArgs();
            if(Automated&&Array.IndexOf(args,"--smoke-bestiary")>=0){gameObject.AddComponent<BestiaryDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-craft")>=0){gameObject.AddComponent<CraftDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-tailoring")>=0){gameObject.AddComponent<OutfitDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-grove")>=0){gameObject.AddComponent<GroveDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-update29")>=0){gameObject.AddComponent<Update29Diagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-creature-library")>=0){gameObject.AddComponent<CreatureLibraryDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-golem-tree")>=0){gameObject.AddComponent<GolemTreeDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-world-tree")>=0){gameObject.AddComponent<WorldTreeDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-polish")>=0){gameObject.AddComponent<PolishDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-accessories")>=0){gameObject.AddComponent<AccessoryDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-item-art")>=0){gameObject.AddComponent<ItemArtDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-camera-motion")>=0){gameObject.AddComponent<CameraMotionDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-lumen")>=0){gameObject.AddComponent<LumenDiagnostics>();return;}
            if(Automated&&Array.IndexOf(args,"--smoke-lumen-motion")>=0){gameObject.AddComponent<LumenMotionDiagnostics>();return;}
            if(Automated){if(Array.IndexOf(args,"--smoke-ensemble")>=0)gameObject.AddComponent<EnsembleAnimationDiagnostics>();else if(Array.IndexOf(args,"--smoke-archer-refinement")>=0)gameObject.AddComponent<ArcherRefinementDiagnostics>();else if(Array.IndexOf(args,"--smoke-archer-motion")>=0)gameObject.AddComponent<ArcherMotionDiagnostics>();else if(Array.IndexOf(args,"--smoke-archer")>=0)gameObject.AddComponent<ArcherRuntimeDiagnostics>();else if(Array.IndexOf(args,"--smoke-feedback")>=0)gameObject.AddComponent<FeedbackDiagnostics>();else if(Array.IndexOf(args,"--smoke-music")>=0)gameObject.AddComponent<MusicDiagnostics>();else if(Array.IndexOf(args,"--smoke-environment")>=0)gameObject.AddComponent<EnvironmentDiagnostics>();else if(Array.IndexOf(args,"--smoke-rig")>=0)gameObject.AddComponent<RigDiagnostics>();else if(Array.IndexOf(args,"--smoke-animation")>=0)gameObject.AddComponent<AnimationDiagnostics>();else if(Array.IndexOf(args,"--smoke-characters")>=0)gameObject.AddComponent<CharacterDiagnostics>();else if(Array.IndexOf(args,"--smoke-meadow")>=0)gameObject.AddComponent<MeadowDiagnostics>();else if(Array.IndexOf(args,"--smoke-balance")>=0)gameObject.AddComponent<BalanceDiagnostics>();else if(Array.IndexOf(args,"--smoke-roguelike")>=0)gameObject.AddComponent<RoguelikeDiagnostics>();else if(Array.IndexOf(args,"--smoke-update")>=0)gameObject.AddComponent<UpdateDiagnostics>();else if(Array.IndexOf(args,"--smoke-chests")>=0)gameObject.AddComponent<ChestDiagnostics>();else if(Array.IndexOf(args,"--smoke-campaign")>=0)gameObject.AddComponent<CampaignDiagnostics>();else if(Array.IndexOf(args,"--smoke-art")>=0)gameObject.AddComponent<ArtDiagnostics>();else if(Array.IndexOf(args,"--smoke-solo")>=0)gameObject.AddComponent<SoloDiagnostics>();else gameObject.AddComponent<RuntimeDiagnostics>();return;}
            if(Array.IndexOf(args,"--solo")>=0)Solo();
            else if(Array.IndexOf(args,"--host")>=0)Host();
            else if(Array.IndexOf(args,"--join")>=0)Join();
        }
        public void BeginSelection(SessionMode mode){Mode=mode;Page=MenuPage.Characters;Status="";}
        public void ConfirmCharacter()
        {
            SavePreferences();
            if(State!=null && State.phase==RunPhase.Lobby)
            {
                if(IsHost)Simulation.SetLoadout(LocalId,SelectedHero,SelectedRelic,PlayerName);
                else SendLoadout("loadout");
                Page=MenuPage.Home;return;
            }
            Page=MenuPage.Home;
            if(Mode==SessionMode.Solo)Solo();else if(Mode==SessionMode.Host)Host();else Join();
        }
        public string RunSeed = "";
        public bool ValidSeed => string.IsNullOrWhiteSpace(RunSeed) || (int.TryParse(RunSeed,out var seed) && seed >= 0);
        int NextSeed() => int.TryParse(RunSeed,out var seed) && seed >= 0 ? seed : Environment.TickCount & int.MaxValue;

        public void Solo()
        {
            ResetSession();IsHost=true;LocalId=0;
            Simulation=new Simulation(NextSeed());Simulation.AddPlayer(0,PlayerName,SelectedHero,SelectedRelic);
            State=Simulation.State;Simulation.Start();SavePreferences();
        }
        public void Host()
        {
            ResetSession();
            try
            {
                transport=new CoopTransport();transport.Host(GameData.Port,Automated);IsHost=true;Online=true;LocalId=0;
                Simulation=new Simulation(NextSeed(),true);Simulation.AddPlayer(0,PlayerName,SelectedHero,SelectedRelic);State=Simulation.State;
                party=new CoopParty(Simulation);
                Status="Share your local IP with your companion.";SavePreferences();
            }
            catch(Exception){ResetSession();Status="Port 7777 is in use. Close the other lobby and try again.";Page=MenuPage.HostLobby;}
        }
        public void Join()=>Connect(false);
        public void ResumeRun(){if(CanResume)Connect(true);}
        void Connect(bool resume)
        {
            ResetSession(resume);
            if(string.IsNullOrWhiteSpace(Address)){Status="Enter the host computer's IP address.";Page=MenuPage.JoinLobby;return;}
            transport=new CoopTransport();Online=true;Connecting=true;LocalId=-1;
            Status="Finding your companion...";lastSnapshot=Time.realtimeSinceStartup;transport.Join(Address.Trim(),GameData.Port);SavePreferences();
        }
        public void ToggleReady()
        {
            if(LocalPlayer==null || State.phase!=RunPhase.Lobby)return;
            bool ready=!LocalPlayer.ready;
            if(IsHost)Simulation.SetReady(LocalId,ready);else transport?.Send(JsonUtility.ToJson(new WireMessage{kind="ready",ready=ready}));
            SynthAudio.Instance?.Play(12);
        }
        public void Choose(int slot){if(LocalPlayer?.pendingLevels>0)local.choice=slot;}
        public void ReturnToMenu(){ResetSession();Status="";Page=MenuPage.Home;}
        void ResetSession(bool keepTicket=false)
        {
            visualSamplePlayer=null;
            transport?.Dispose();transport=null;State=null;Simulation=null;Online=Connecting=IsHost=Paused=Inventory=false;
            inputs.Clear();party=null;local=new InputFrame();accumulator=networkTimer=0;View?.ClearActors();Time.timeScale=1;
            if(!keepTicket){returnTicket=returnAddress=null;returnDeadline=0;}
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void Update()
        {
            PumpNetwork();bool running=State?.phase==RunPhase.Playing;Time.timeScale=WorldPaused?0:1;
            party?.Update(Time.realtimeSinceStartup,inputs);
            if(running && Input.GetKeyDown(KeyCode.Escape)){Paused=!Paused;Inventory=false;}
            if(running && Input.GetKeyDown(KeyCode.Tab)){Inventory=!Inventory;Paused=false;}
            if(CapturingMouse && !Automated)
            {ApplyMouseLook(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));}
            bool capture=CapturingMouse&&!Automated;
            Cursor.lockState=capture?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!capture;
            if(!Automated)ReadInput(running);
            if((Paused||Inventory||UpgradeSelection)&&LocalPlayer!=null)LocalPlayer.actions=default;
            if(IsHost && Simulation!=null && !(Paused&&!Online))
            {
                accumulator+=Mathf.Min(Time.unscaledDeltaTime,0.15f);inputs[0]=local;
                while(accumulator>=SimulationStep)
                {
                    var player=LocalPlayer;var before=player!=null?player.position:Vector3.zero;int stage=State.stageSerial;
                    Simulation.Step(SimulationStep,inputs);
                    visualSamplePlayer=ReferenceEquals(player,LocalPlayer)&&stage==State.stageSerial?player:null;
                    visualPrevious=before;visualCurrent=LocalPlayer!=null?LocalPlayer.position:Vector3.zero;visualSampleStage=State.stageSerial;
                    foreach(var frame in inputs.Values)frame.ConsumeEdges();accumulator-=SimulationStep;
                }
            }
            networkTimer+=Time.unscaledDeltaTime;
            if(Online && transport!=null && networkTimer>=1f/20)
            {
                networkTimer=0;
                if(IsHost && transport.Connected && State!=null)
                    party.SendSnapshot(transport,JsonUtility.ToJson(new WireMessage{kind="world",payload=JsonUtility.ToJson(State)}));
                // Stop queuing old-world movement while the host is loading the next realm.
                else if(!IsHost && transport.Connected && LocalPlayer!=null && Time.realtimeSinceStartup-lastSnapshot<.75f)
                {
                    transport.Send(JsonUtility.ToJson(new WireMessage{kind="input",payload=JsonUtility.ToJson(local),
                        stageSerial=State.stageSerial,completedLevel=LocalPlayer.completedLevel,upgradeStage=LocalPlayer.upgradeStage}));
                    local.ConsumeEdges();
                }
            }
            if(Online && !IsHost && Time.realtimeSinceStartup-lastSnapshot>12)FailConnection("The host is not responding. Connection closed.");
        }
        void ReadInput(bool running)
        {
            if(running&&UpgradeSelection&&!Paused&&!Inventory)
            {for(int i=0;i<LocalPlayer.offers.Length&&i<8;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))){Choose(i);break;}}
            if(!running || Paused || Inventory || (UpgradeSelection&&!Online))
            {int choice=local.choice;local.x=local.z=0;local.crouch=local.jumpHeld=false;local.revive=running&&UpgradeSelection&&!Paused&&!Inventory&&Input.GetKey(KeyCode.F);local.ConsumeEdges();if(running&&!Paused&&!Inventory)local.choice=choice;return;}
            var raw=new Vector3(Input.GetKey(KeyCode.D)?1:Input.GetKey(KeyCode.A)?-1:0,0,Input.GetKey(KeyCode.W)?1:Input.GetKey(KeyCode.S)?-1:0);
            var move=Quaternion.Euler(0,CameraYaw,0)*raw.normalized;local.x=move.x;local.z=move.z;local.yaw=CameraYaw;
            local.jump|=Input.GetKeyDown(KeyCode.Space);local.jumpHeld=Input.GetKey(KeyCode.Space);local.crouch=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.C);
            local.dash|=Input.GetKeyDown(KeyCode.LeftShift);local.primary|=Input.GetKeyDown(KeyCode.Q);local.secondary|=Input.GetKeyDown(KeyCode.E);local.relic|=Input.GetKeyDown(KeyCode.R);
            local.revive=Input.GetKey(KeyCode.F);local.interact|=Input.GetKeyDown(KeyCode.F);
            if(Input.GetMouseButtonDown(0)&&LocalPlayer!=null&&Physics.Raycast(View.Camera.ScreenPointToRay(Input.mousePosition),out var hit,20,~((1<<ActorBodyCollider.PlayerLayer)|(1<<ActorBodyCollider.EnemyLayer))))
            {var target=hit.collider.GetComponentInParent<ClickInteractable>();if(target!=null&&Vector3.Distance(LocalPlayer.position,target.transform.position)<target.radius)local.interact=true;}
        }
        void Reject(int peer,string reason)=>transport?.SendTo(peer,JsonUtility.ToJson(new WireMessage{kind="reject",payload=reason}));
        void SendLoadout(string kind)=>transport?.Send(JsonUtility.ToJson(new WireMessage{kind=kind,name=PlayerName,hero=SelectedHero,relic=SelectedRelic,payload=kind=="hello"?returnTicket:null}));
        void PumpNetwork()
        {
            if(transport==null)return;int budget=64;
            while(transport!=null && budget-->0 && transport.TryDequeue(out var evt))
            {
                if(evt.kind=="connected"){if(!IsHost)SendLoadout("hello");continue;}
                if(evt.kind=="disconnected" || evt.kind=="error")
                {
                    if(Automated)Debug.Log("ERA_NET "+Time.realtimeSinceStartup+" peer "+evt.peer+" "+evt.text);
                    if(IsHost && State!=null)
                    {
                        if(party.PlayerFor(evt.peer)<0)continue;
                        party.Disconnect(evt.peer,Time.realtimeSinceStartup,inputs);
                        Status=I18n.P("A companion disconnected. The remaining party can continue.","Напарник отключился. Остальные могут продолжить.");
                    }
                    else FailConnection(evt.text);continue;
                }
                try
                {
                    var message=JsonUtility.FromJson<WireMessage>(evt.text);
                    if(message==null || message.version!=GameData.Protocol)
                    {if(IsHost)Reject(evt.peer,"Game versions do not match.");else FailConnection("Game versions do not match.",false);continue;}
                    int sender=party?.PlayerFor(evt.peer)??-1;
                    switch(message.kind)
                    {
                        case "hello" when IsHost:
                            if(sender>=0)break;
                            var welcome=party.Welcome(evt.peer,message,Time.realtimeSinceStartup);
                            if(welcome==null)
                            {
                                Reject(evt.peer,!string.IsNullOrEmpty(message.payload)?
                                    I18n.P("This seat is no longer available.","Вернуться в этот забег уже нельзя."):
                                    I18n.P("The lobby is full or the run has started.","Лобби заполнено или игра уже началась."));
                                break;
                            }
                            transport.SendTo(evt.peer,JsonUtility.ToJson(welcome));
                            if(State.phase==RunPhase.Lobby)Status=I18n.P("Every connected player must press Ready.","Все подключённые игроки должны нажать «Готов».");
                            break;
                        case "welcome" when !IsHost && Connecting:
                            LocalId=message.playerId;returnTicket=message.payload;returnAddress=Address.Trim();break;
                        case "ready" when IsHost:if(sender>=0)Simulation.SetReady(sender,message.ready);break;
                        case "loadout" when IsHost:if(sender>=0)Simulation.SetLoadout(sender,message.hero,message.relic,message.name);break;
                        case "input" when IsHost:
                            if(sender<0||State.Player(sender)==null)break;var next=JsonUtility.FromJson<InputFrame>(message.payload);if(next==null)break;
                            party.StoreInput(sender,next,message,Time.realtimeSinceStartup,inputs);break;
                        case "world" when !IsHost && LocalId>0:
                            State=JsonUtility.FromJson<WorldState>(message.payload);
                            if(State!=null)
                            {
                                if(Automated && WorldMap.Stage!=State.stage)Debug.Log("ERA_NET switching realm "+State.stage);
                                WorldMap.SetStage(State.stage);
                            }
                            if(State?.phase==RunPhase.Defeat||State?.phase==RunPhase.Victory)returnTicket=returnAddress=null;
                            if(State?.Player(LocalId)!=null){Connecting=false;Status=State.phase==RunPhase.Lobby?I18n.P("Every connected player must press Ready.","Все подключённые игроки должны нажать «Готов»."):"";}
                            lastSnapshot=Time.realtimeSinceStartup;break;
                        case "reject" when !IsHost:FailConnection(message.payload,false);break;
                    }
                }
                catch(Exception e)when(e is ArgumentException || e is NullReferenceException)
                {if(IsHost){transport?.DropPeer(evt.peer);party.Disconnect(evt.peer,Time.realtimeSinceStartup,inputs);}else FailConnection("Invalid game data. Use the same game version on both computers.",false);}
            }
            if(State?.phase==RunPhase.Playing && State.players.Count>=2)Status="";
        }
        internal void SimulateLostConnection()
        {
            if(Automated && Online && !IsHost && State?.phase==RunPhase.Playing)FailConnection("Smoke disconnect");
        }
        void FailConnection(string reason,bool allowReturn=true)
        {
            if(State?.phase==RunPhase.Defeat || State?.phase==RunPhase.Victory)
            {
                transport?.Dispose();transport=null;Online=Connecting=false;
                return;
            }
            if(Automated)Debug.Log("ERA_NET "+Time.realtimeSinceStartup+" "+reason);
            if(State?.phase==RunPhase.Playing)returnDeadline=Time.realtimeSinceStartup+CoopParty.ReturnSeconds;
            ResetSession(allowReturn && returnDeadline>Time.realtimeSinceStartup);
            Status=CanResume?I18n.P("Connection lost. Rejoin within 90 seconds to keep your build.",
                "Связь прервалась. Вернитесь за 90 секунд, чтобы сохранить сборку героя."):reason;
            Page=MenuPage.JoinLobby;
        }
        public void SavePreferences()
        {
            if(Automated)return;
            PlayerPrefs.SetInt("era.fullscreen",Screen.fullScreen?1:0);
            PlayerPrefs.SetInt("era.fps-limit",FrameLimit);
            PlayerPrefs.SetInt("era.language",(int)I18n.Language);PlayerPrefs.SetString("era.name",PlayerName);PlayerPrefs.SetString("era.address",Address);PlayerPrefs.SetInt("era.hero",(int)SelectedHero);PlayerPrefs.SetInt("era.relic",(int)SelectedRelic);
            PlayerPrefs.SetFloat("era.sensitivity",MouseSensitivity);PlayerPrefs.SetFloat("era.volume",Volume);PlayerPrefs.SetFloat("era.music",MusicVolume);PlayerPrefs.Save();
        }
        void OnApplicationQuit(){SavePreferences();transport?.Dispose();}
        public void SetLanguage(GameLanguage language){I18n.Language=language;SavePreferences();}
        public void SetFullscreen(bool enabled)
        {
            if(enabled)Screen.SetResolution(Display.main.systemWidth,Display.main.systemHeight,FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        }
        void OnDestroy(){Time.timeScale=1;transport?.Dispose();if(Instance==this)Instance=null;}
    }
}

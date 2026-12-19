using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Era
{
    // Deterministic visual fixture. Combat balance is measured separately in GroveTrials.
    public sealed class GroveDiagnostics : MonoBehaviour
    {
        static readonly ItemId[] Pilot = {
            ItemId.DoubleShot, ItemId.ChalkCircle, ItemId.HiveMind, ItemId.WalkingCathedral,
            ItemId.Chronicle, ItemId.LastPilgrim, ItemId.VoidShepherd, ItemId.SingularityTestament
        };
        [Serializable] sealed class Report
        {
            public int seed, icons, stagesShown, errors, motionSets;
            public string device, version;
            public bool ok, defeat;
            public float normalMs, reducedMs;
        }
        readonly Report report = new Report();
        GameApp app;
        string folder;
        void OnDestroy() => Application.logMessageReceived -= OnMessage;
        void OnMessage(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) report.errors++;
        }
        void Shot(string name) => app.GetComponent<GameHud>().RequestCapture(Path.Combine(folder,name+".png"));

        IEnumerator Start()
        {
            Application.logMessageReceived += OnMessage;
            var args=Environment.GetCommandLineArgs();
            int at=Array.IndexOf(args,"--capture-folder");
            folder=at>=0 && at+1<args.Length ? args[at+1] : "Artifacts/Grove";
            Directory.CreateDirectory(folder);
            report.version=Application.version;
            report.device=SystemInfo.graphicsDeviceName;
            app=GameApp.Instance;
            app.SelectedHero=Hero.Ember;
            app.RunSeed="7341";
            app.PlayerName="Ember";
            I18n.Language=GameLanguage.Russian;
            app.Solo();
            var state=app.State;
            var hero=app.LocalPlayer;
            report.seed=state.seed;
            state.spawnTimer=999;
            state.resourceNodes.Clear();
            hero.invulnerability=999;
            hero.position=WorldMap.OnGround(105,76);
            app.CameraYaw=0;app.CameraPitch=22;
            yield return new WaitForSecondsRealtime(1.5f);
            // Measure a forced camera pass with GPU readback, even for a hidden player.
            // Keep simulation, view and output size fixed across the two quality settings.
            var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
            var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);
            var camera=app.View.Camera;
            var oldTarget=camera.targetTexture;
            var active=RenderTexture.active;
            foreach(bool reduced in new[]{false,true})
            {
                QualitySettings.shadowDistance=reduced?35:110;
                QualitySettings.shadowResolution=reduced?ShadowResolution.Low:ShadowResolution.VeryHigh;
                QualitySettings.shadowCascades=reduced?0:4;
                var times=new List<float>();
                camera.targetTexture=target;
                for(int frame=0;frame<35;frame++)
                {
                    double before=Time.realtimeSinceStartupAsDouble;
                    camera.Render();
                    RenderTexture.active=target;
                    pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);
                    if(frame>=5)times.Add((float)((Time.realtimeSinceStartupAsDouble-before)*1000));
                }
                times.Sort();
                if(reduced)report.reducedMs=times[15];else report.normalMs=times[15];
            }
            camera.targetTexture=oldTarget;RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(target);Destroy(pixel);
            for (int i=0;i<Pilot.Length;i++)
            {
                var point=WorldMap.OnGround(105+(i%4-1.5f)*2.8f,80+(i/4)*3);
                state.loot.Add(new LootState{id=state.nextId++,kind=RewardKind.Item,owner=-1,
                    content=(int)Pilot[i],origin=point,position=point,age=2});
                app.Simulation.ApplyItem(hero,(int)Pilot[i]);
            }
            yield return new WaitForSecondsRealtime(.8f);
            report.icons=FindObjectsByType<LootPresentation>(FindObjectsSortMode.None).Length;
            app.Inventory=true;
            yield return new WaitForSecondsRealtime(.4f);
            Shot("inventory");
            yield return new WaitForSecondsRealtime(.4f);
            app.Inventory=false;
            state.bossStatuePosition=hero.position;
            app.Simulation.TrySummonBoss(hero);
            var boss=state.enemies.Find(e=>e.kind==EnemyKind.Warden);
            boss.position=WorldMap.OnGround(105,86);
            boss.spawnGrace=0;boss.specialTimer=.25f;
            for (int i=0;i<3;i++)
            {
                boss.hp=boss.maxHp*(i==0?1:i==1?.58f:.28f);
                boss.windup=boss.meleeWindup=boss.recovery=0;
                boss.specialTimer=.25f;
                yield return new WaitForSecondsRealtime(.75f);
                if(state.hazards.Count>0)report.stagesShown++;
                Shot("phase-"+(i+1));
                yield return new WaitForSecondsRealtime(1.4f);
                if(i==0)state.loot.Clear();
            }
            hero.invulnerability=0;
            app.Simulation.DamagePlayer(hero,99999,cause:DamageCause.BossStrike);
            yield return new WaitForSecondsRealtime(.7f);
            report.defeat=state.phase==RunPhase.Defeat;
            Shot("defeat");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Motion(false);
            yield return Motion(true);
            report.ok=report.icons==8 && report.stagesShown==3 && report.defeat && report.motionSets==2 && report.errors==0;
            File.WriteAllText(Path.Combine(folder,"grove.json"),JsonUtility.ToJson(report,true));
            Application.Quit(report.ok?0:2);
        }

        // Real simulation input and actor drivers, with fixed initial spacing.
        // Leave the host standing for the last frame so the result panel cannot
        // hide the two downed companions.
        IEnumerator Motion(bool reduced)
        {
            QualitySettings.shadowDistance=reduced?35:110;
            QualitySettings.shadowResolution=reduced?ShadowResolution.Low:ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades=reduced?0:4;
            string label=reduced?"low-":"normal-";
            app.Solo();
            var state=app.State;
            state.multiplayer=true;
            state.resourceNodes.Clear();
            state.spawnTimer=999;
            app.Simulation.AddPlayer(1,"Echo",Hero.Echo);
            app.Simulation.AddPlayer(2,"Lumen",Hero.Lumen);
            var input=new InputFrame[3];
            for(int id=0;id<3;id++)
            {
                var player=state.Player(id);
                player.position=WorldMap.OnGround(105+(id==0?0:id==1?-2.6f:2.6f),76);
                input[id]=app.OfflineTestInput(id);
                input[id].z=1;
            }
            app.CameraYaw=0;app.CameraPitch=17;
            yield return new WaitForSecondsRealtime(1.2f);
            Shot(label+"run");
            yield return new WaitForSecondsRealtime(.25f);
            foreach(var f in input){f.x=1;f.z=0;f.yaw=90;}
            yield return new WaitForSecondsRealtime(.25f);
            Shot(label+"turn");
            yield return new WaitForSecondsRealtime(.2f);
            foreach(var f in input){f.x=0;f.z=-1;f.jump=f.jumpHeld=true;f.yaw=180;}
            yield return new WaitForSecondsRealtime(.32f);
            bool jump=state.players.TrueForAll(p=>!p.grounded);
            Shot(label+"jump");
            yield return new WaitForSecondsRealtime(.7f);
            foreach(var f in input){f.z=0;f.jumpHeld=false;f.primary=true;}
            yield return new WaitForSecondsRealtime(.18f);
            Shot(label+"cast");
            yield return new WaitForSecondsRealtime(.65f);
            foreach(var player in state.players)
            {
                player.invulnerability=player.dodge=0;
                app.Simulation.DamagePlayer(player,25,player.position+Vector3.back);
            }
            yield return new WaitForSecondsRealtime(.10f);
            Shot(label+"hit");
            yield return new WaitForSecondsRealtime(.8f);
            for(int id=1;id<=2;id++)
            {
                var player=state.Player(id);player.invulnerability=player.dodge=0;
                app.Simulation.DamagePlayer(player,99999);
            }
            yield return new WaitForSecondsRealtime(.65f);
            if(jump && state.Player(1).downed && state.Player(2).downed)report.motionSets++;
            Shot(label+"down");
            yield return new WaitForSecondsRealtime(.5f);
        }
    }
}

using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Era
{
    [DefaultExecutionOrder(110)]
    public sealed class CraftDiagnostics : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public bool ok, outside, slide, released;
            public float distance, restored;
            public int marks, errors;
            public string version;
        }

        readonly Report report=new Report();
        void Observe(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)report.errors++;
        }

        IEnumerator Start()
        {
            Application.logMessageReceived+=Observe;
            var args=Environment.GetCommandLineArgs();
            string folder=args[Array.IndexOf(args,"--capture-folder")+1];
            Directory.CreateDirectory(folder);
            report.version=Application.version;
            var app=GameApp.Instance;
            app.SelectedHero=Hero.Ember;
            app.RunSeed="7341";
            app.PlayerName="Ember";
            I18n.Language=GameLanguage.Russian;
            app.Solo();
            var state=app.State;
            var hero=app.LocalPlayer;
            state.enemies.Clear();
            state.resourceNodes.Clear();
            state.spawnTimer=999;
            hero.weapons=new[]{-1,-1};
            hero.invulnerability=999;
            var house=WorldMap.Buildings.Find(b=>!b.ruined);
            var away=Quaternion.Euler(0,house.angle,0)*Vector3.back;
            var spot=house.position+away*(house.HalfSize.y+.92f);
            hero.position=WorldMap.OnGround(spot.x,spot.z);
            app.CameraYaw=house.angle+180;
            app.CameraPitch=12;
            yield return new WaitForSecondsRealtime(1.2f);
            var lens=app.View.Camera.transform.position;
            report.distance=app.View.CameraDistance;
            report.outside=!WorldMap.BuildingContains(house,lens,.12f) || lens.y>house.PlatformTop(lens)+.1f;
            var hud=app.GetComponent<GameHud>();
            hud.RequestCapture(Path.Combine(folder,"camera.png"));
            yield return new WaitForSecondsRealtime(.35f);
            hero.position=WorldMap.OnGround(105,76);
            app.CameraYaw=0;
            app.CameraPitch=23;
            yield return new WaitForSecondsRealtime(1.1f);
            report.restored=app.View.CameraDistance;
            report.released=report.restored>7;
            hero.dashCooldown=.11f;
            app.LocalInput.x=1;
            app.LocalInput.dash=true;
            float until=Time.realtimeSinceStartup+.85f;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                if(hero.slideTime>0 && hero.dashDirection.x>.9f)report.slide=true;
            }
            app.LocalInput.x=0;
            hero.position=WorldMap.OnGround(105,67);
            state.enemies.Add(new EnemyState{id=state.nextId++,kind=EnemyKind.Skeleton,position=WorldMap.OnGround(103,70),
                facing=166,hp=100,maxHp=100,meleeWindup=4,attackDuration=4,attackDirection=new Vector3(.25f,0,-1).normalized});
            state.enemies.Add(new EnemyState{id=state.nextId++,kind=EnemyKind.Ogre,position=WorldMap.OnGround(108,71),
                facing=200,hp=100,maxHp=100,meleeWindup=4,attackDuration=4,attackDirection=Vector3.back,
                attackStyle=3,attackPosition=WorldMap.OnGround(107.45f,68)});
            yield return new WaitForSecondsRealtime(1.35f);
            foreach(var line in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))
                if(line.name=="Attack hitbox warning" && line.enabled && line.loop && line.positionCount>=32)report.marks++;
            hud.RequestCapture(Path.Combine(folder,"strikes.png"));
            yield return new WaitForSecondsRealtime(.65f);
            report.ok=report.errors==0&&report.outside&&report.distance>=2.5f&&report.released&&report.marks==2&&report.slide;
            File.WriteAllText(Path.Combine(folder,"craft.json"),JsonUtility.ToJson(report,true));
            Application.logMessageReceived-=Observe;
            Application.Quit(report.ok?0:2);
        }
    }
}

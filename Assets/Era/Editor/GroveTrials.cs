using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Era.Editor
{
    // Controlled boss-only trials. This class uses the public v0.32 simulation
    // API so the very same driver can measure the unmodified baseline.
    public static partial class GroveTrials
    {
        const float Tick=1f/30;
        [Serializable] sealed class Report
        {
            public string unity=Application.unityVersion;
            public List<Trial> trials=new List<Trial>();
        }
        [Serializable] sealed class Trial
        {
            public int seed,peakEnemies,specials,healingRelics,healingSkills;
            public float seconds,bossMaxHp,bossHp,positiveHpChanges;
            public string heroes,build,outcome;
            public bool reachedAmberwood;
        }

        public static void Run()
        {
            var report=new Report();
            foreach(int count in new[]{1,2,3})
            {
                var group=new Hero[count];
                for(int i=0;i<count;i++)group[i]=(Hero)i;
                report.trials.Add(Fight(7341,"starter",group));
                report.trials.Add(Fight(7341,"chain",group));
                report.trials.Add(Fight(7341,"blood",group));
            }
            report.trials.Add(Fight(7341,"chain",new[]{Hero.Echo}));
            report.trials.Add(Fight(7341,"aura",new[]{Hero.Lumen}));
            report.trials.Add(Fight(321,"stationary",new[]{Hero.Ember}));
            string path=Path.GetFullPath(Path.Combine(Application.dataPath,"../Artifacts/grove-trials.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            Debug.Log("ERA_GROVE_TRIALS "+path);
            WorldMap.SetStage(1);
        }

        static Trial Fight(int seed,string build,Hero[] group)
        {
            var sim=new Simulation(seed,group.Length>1);var world=sim.State;
            var inputs=new Dictionary<int,InputFrame>();
            var result=new Trial{seed=seed,heroes=string.Join("+",group),build=build};
            for(int i=0;i<group.Length;i++)
            {
                var hero=sim.AddPlayer(i,group[i].ToString(),group[i],Relic.HomeShard);
                hero.position=world.bossStatuePosition+Vector3.right*(i==2?-2:i*2);
                hero.position.y=WorldMap.Ground(hero.position);
                if(build=="chain")Equip(sim,hero,ItemId.RicochetSeed,ItemId.CopperSpring,ItemId.SharpBlade);
                if(build=="blood")Equip(sim,hero,ItemId.BloodMoon,ItemId.HeartyMeal,ItemId.SpikedGloves);
                if(build=="aura")Equip(sim,hero,ItemId.ChalkCircle,ItemId.SharpBlade,ItemId.Hourglass);
                inputs[i]=new InputFrame();
            }
            foreach(var p in world.players)sim.SetReady(p.id,true);
            sim.Start();
            if(!sim.TrySummonBoss(world.Player(0)))throw new Exception("Grove trial could not start");
            var boss=world.enemies.Find(e=>e.kind==EnemyKind.Warden);
            result.bossMaxHp=boss.maxHp;
            var previousHp=new float[group.Length];var previousRelic=new float[group.Length];var previousSkill=new float[group.Length];
            // After setup all attacks, damage, healing, movement and rewards use
            // normal game inputs. End the sample at defeat, a kill or 240 seconds.
            for(int i=0;i<7200&&world.phase==RunPhase.Playing&&!world.portal.active;i++)
            {
                foreach(var p in world.players)
                {
                    previousHp[p.id]=p.hp;previousRelic[p.id]=p.relicCooldown;
                    previousSkill[p.id]=p.hero==Hero.Lumen?p.qCooldown:p.eCooldown;
                    if(build!="stationary")Drive(inputs[p.id],p,boss,world);
                    else inputs[p.id].choice=0;
                }
                sim.Step(Tick,inputs);
                result.peakEnemies=Mathf.Max(result.peakEnemies,world.enemies.Count);
                if(world.phase==RunPhase.Defeat)break;
                foreach(var p in world.players)
                {
                    result.positiveHpChanges+=Mathf.Max(0,p.hp-previousHp[p.id]);
                    if(p.relicCooldown>previousRelic[p.id])result.healingRelics++;
                    if(p.hero!=Hero.Ember&&(p.hero==Hero.Lumen?p.qCooldown:p.eCooldown)>previousSkill[p.id])result.healingSkills++;
                }
            }
            result.seconds=world.elapsed;result.bossHp=Mathf.Max(0,boss.hp);result.specials=boss.attackCycle;
            if(world.portal.active)
            {
                result.outcome="kill";
                for(int i=0;i<300&&world.stage==1&&world.phase==RunPhase.Playing;i++)
                {
                    foreach(var p in world.players)
                    {
                        Vector3 toPortal=(world.portal.position-p.position).normalized;
                        inputs[p.id]=new InputFrame{x=toPortal.x,z=toPortal.z,interact=true,choice=0};
                    }
                    sim.Step(Tick,inputs);
                }
                result.reachedAmberwood=world.stage==2;
            }
            else if(world.phase==RunPhase.Defeat)
                result.outcome="defeat:"+(typeof(WorldState).GetField("defeatCause")?.GetValue(world)??"unknown");
            else result.outcome="timeout";
            Debug.Log("GROVE "+result.heroes+" "+build+" "+result.outcome+" "+result.seconds);
            return result;
        }

        static void Equip(Simulation sim,PlayerState p,params ItemId[] items)
        {
            foreach(var item in items)
            {
                if(!ItemCatalog.IsAvailable((int)item))throw new Exception("Trial item retired: "+item);
                sim.ApplyItem(p,(int)item);
            }
        }

        static void Drive(InputFrame input,PlayerState p,EnemyState boss,WorldState world)
        {
            var radial=Vector3.ProjectOnPlane(p.position-boss.position,Vector3.up);
            float range=radial.magnitude;
            var tangent=Vector3.Cross(Vector3.up,radial.normalized)*(p.id==1?-1:1);
            var move=tangent*.8f+radial.normalized*Mathf.Clamp(6-range,-1,1);
            input.dash=false;
            foreach(var h in world.hazards)
            {
                var away=Vector3.ProjectOnPlane(p.position-h.position,Vector3.up);
                if(away.sqrMagnitude>h.radius*h.radius)continue;
                move=away.sqrMagnitude>.04f?away.normalized:tangent;
                input.dash=h.delay<.4f;
                break;
            }
            input.x=move.x;input.z=move.z;input.choice=0;
            input.primary=range<(p.hero==Hero.Ember?7:8);
            input.secondary=p.hero!=Hero.Echo||world.players.Exists(a=>a.hp<a.maxHp-20);
            input.relic=p.hp<p.maxHp-40;input.revive=true;
        }
    }
}

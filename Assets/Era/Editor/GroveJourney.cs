using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Era.Editor
{
    // Full first-realm input replay. The controller reads the world, constructs
    // InputFrames and steps the simulation. No warps, stat edits or granted items.
    public static partial class GroveTrials
    {
        [Serializable] sealed class JourneyReport { public List<Journey> runs = new List<Journey>(); }
        [Serializable] sealed class Journey
        {
            public int seed, kills, levels, chests, items, choices, relicUses, healingSkills;
            public string heroes, outcome, inventory;
            public float seconds, trialAt, chestAt, summonAt, bossSeconds;
            public bool elite, portal, amberwood;
        }

        public static void Journeys()
        {
            var report = new JourneyReport();
            foreach (int seed in new[]{7341,321,42})
                foreach (var group in new[]{ new[]{Hero.Ember}, new[]{Hero.Echo}, new[]{Hero.Lumen},
                    new[]{Hero.Ember,Hero.Echo,Hero.Lumen} })
                    report.runs.Add(Travel(seed,group));
            WorldMap.SetStage(1);
            string path=Path.GetFullPath(Path.Combine(Application.dataPath,"../Artifacts/grove-journeys.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            Debug.Log("ERA_GROVE_JOURNEYS "+report.runs.FindAll(r=>r.amberwood).Count+"/"+report.runs.Count);
        }

        static Journey Travel(int seed,Hero[] group)
        {
            var sim=new Simulation(seed,group.Length>1);
            var world=sim.State;
            var inputs=new Dictionary<int,InputFrame>();
            var result=new Journey{seed=seed,heroes=string.Join("+",group)};
            for(int i=0;i<group.Length;i++) sim.AddPlayer(i,group[i].ToString(),group[i],Relic.HomeShard);
            foreach(var p in world.players)sim.SetReady(p.id,true);
            sim.Start();
            var trial=world.eliteShrines[0];
            float[] relic=new float[group.Length],skill=new float[group.Length];
            int[] level=new int[group.Length];
            var history=new Vector3[group.Length];
            int[] detour=new int[group.Length];
            for(int frame=0;frame<30*300 && world.phase==RunPhase.Playing && world.stage==1;frame++)
            {
                var boss=world.enemies.Find(e=>e.kind==EnemyKind.Warden);
                var prize=world.chests.Find(c=>c.free);
                if(trial.active && result.trialAt==0)result.trialAt=world.elapsed;
                if(trial.completed)result.elite=true;
                if(prize!=null && prize.opened && result.chestAt==0)result.chestAt=world.elapsed;
                if(boss!=null && result.summonAt==0)result.summonAt=world.elapsed;
                if(world.portal.active && !result.portal)
                {
                    result.portal=true;
                    result.bossSeconds=world.elapsed-result.summonAt;
                }
                foreach(var p in world.players)
                {
                    var input=inputs[p.id]=new InputFrame{choice=0,revive=true};
                    relic[p.id]=p.relicCooldown;
                    skill[p.id]=p.hero==Hero.Lumen?p.qCooldown:p.eCooldown;
                    level[p.id]=p.completedLevel;
                    if(boss!=null){Drive(input,p,boss,world);continue;}
                    var target=trial.position;
                    bool interact=!trial.active;
                    if(world.portal.active){target=world.portal.position;interact=true;}
                    else if(trial.active && !trial.completed)
                    {
                        float angle=world.elapsed*1.1f+2*p.id;
                        target+=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*5.5f;
                    }
                    else if(trial.completed && prize!=null)
                    {
                        var loot=world.loot.Find(d=>d.fromChest&&!d.collecting);
                        target=!prize.opened?prize.position:loot!=null?loot.position:
                            world.elapsed-result.chestAt<2?prize.position:world.bossStatuePosition;
                        interact=true;
                    }
                    var delta=Vector3.ProjectOnPlane(target-p.position,Vector3.up);
                    if(frame%27==0)
                    {
                        if(frame>0 && delta.magnitude>3 && Vector3.Distance(p.position,history[p.id])<1.6f)
                            detour[p.id]=16;
                        history[p.id]=p.position;
                    }
                    var move=delta.normalized;
                    if(detour[p.id]>0)
                    {
                        input.jump=detour[p.id]==16;input.jumpHeld=true;
                        move=Quaternion.Euler(0,95,0)*move;
                        detour[p.id]--;
                    }
                    input.x=move.x;input.z=move.z;input.interact=interact&&delta.magnitude<3;
                    input.primary=world.enemies.Exists(e=>Vector3.Distance(e.position,p.position)<8);
                    input.secondary=p.hero!=Hero.Echo || world.players.Exists(a=>a.hp<a.maxHp-20);
                    input.relic=p.hp<p.maxHp-40;
                }
                sim.Step(Tick,inputs);
                if(world.phase!=RunPhase.Defeat)
                {
                    foreach(var p in world.players)
                    {
                        if(p.relicCooldown>relic[p.id])result.relicUses++;
                        if(p.hero!=Hero.Ember && (p.hero==Hero.Lumen?p.qCooldown:p.eCooldown)>skill[p.id])result.healingSkills++;
                        if(p.completedLevel>level[p.id])result.choices++;
                    }
                    result.items=world.players.Sum(p=>p.items.Sum());
                    result.levels=world.level;
                }
            }
            result.kills=world.kills;result.chests=world.openedChests;result.seconds=world.elapsed;
            result.amberwood=world.stage==2;
            result.outcome=result.amberwood?"clear":world.phase==RunPhase.Defeat?world.defeatCause.ToString():"timeout";
            result.inventory=string.Join("+",world.players.SelectMany(p=>Enumerable.Range(0,p.items.Length)
                .Where(i=>p.items[i]>0).Select(i=>((ItemId)i).ToString())));
            return result;
        }
    }
}

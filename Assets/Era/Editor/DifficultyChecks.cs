using System;
using System.Collections.Generic;
using UnityEngine;
namespace Era.Editor
{
    public static class DifficultyChecks
    {
        static int count;
        static void Check(bool value,string message){count++;if(!value)throw new Exception("ERA difficulty check failed: "+message);}
        static Simulation New(int players)
        {
            var sim=new Simulation(321,players>1);
            for(int i=0;i<players;i++){var p=sim.AddPlayer(i,"Player "+i,Hero.Ember);p.position=WorldMap.OnGround((i-1)*3,0);p.weapons=new[]{-1,-1};p.invulnerability=1000;}
            foreach(var p in sim.State.players)sim.SetReady(p.id,true);
            sim.Start();sim.State.spawnTimer=1000;sim.State.resourceNodes.Clear();Step(sim,1);return sim;
        }
        static void Step(Simulation sim,int ticks,float dt=1f/30)
        {for(int i=0;i<ticks;i++)sim.Step(dt,new Dictionary<int,InputFrame>());}
        static int Spawns(int players,bool aftermath=false)
        {
            var sim=New(players);sim.State.postBossActive=aftermath;sim.State.portal.active=aftermath;
            sim.State.spawnTimer=sim.SpawnInterval;
            for(int i=0;i<330;i++){sim.State.enemies.Clear();Step(sim,1);}
            return sim.State.waveSpawned;
        }
        public static int Run()
        {
            count=0;
            int solo=Spawns(1);
            for(int n=1;n<=3;n++)
            {
                var sim=New(n);
                float health=new[]{1f,1.125f,1.25f}[n-1],bossHealth=new[]{1f,1.8f,2.6f}[n-1];
                float damageScale=new[]{1f,1.08f,1.16f}[n-1],density=new[]{1f,1.35f,1.7f}[n-1];
                var enemy=sim.SpawnEnemy(EnemyKind.Skeleton);var boss=sim.SpawnEnemy(EnemyKind.Warden);
                Check(Mathf.Approximately(enemy.maxHp,EnemyCatalog.Health(enemy.kind)*health)&&Mathf.Approximately(enemy.damage,10*damageScale),"ordinary HP and damage for party "+n);
                Check(Mathf.Approximately(boss.maxHp,CampaignData.BossHealth(1)*bossHealth)&&Mathf.Approximately(boss.damage,28*damageScale),"boss HP and melee damage for party "+n);
                Check(Mathf.Abs(sim.SpawnInterval-1.21f/density)<.0001f,"ambient spawn interval for party "+n);
                Check(Mathf.Abs(Spawns(n)-solo*density)<=2,"actual spawned total scales with party size "+n);
                Check(Mathf.Abs(Spawns(n,true)-solo*density*2.2f)<=3,"aftermath doubles horde frequency for party "+n);
                boss.spawnGrace=0;boss.specialTimer=0;boss.position=WorldMap.OnGround(0,10);Step(sim,1);
                Check(sim.State.hazards.Count==1&&Mathf.Approximately(sim.State.hazards[0].damage,26*damageScale),"boss special damage includes party scale "+n);
                Check(Mathf.Approximately(boss.specialTimer,5.15f/(1+.05f*(n-1)))&&Mathf.Approximately(boss.windup,1.45f),"tempo never shortens a warning "+n);
            }
            CheckGrove();
            var run=New(3);var p=run.State.Player(0);var mob=run.SpawnEnemy(EnemyKind.Skeleton);
            mob.position=WorldMap.OnGround(0,8);mob.speed=0;mob.spawnGrace=1000;mob.hp=mob.maxHp*.5f;
            float hp=mob.maxHp,damage=mob.damage;var guardian=run.SpawnEnemy(EnemyKind.Warden);
            guardian.position=WorldMap.OnGround(0,12);run.DamageEnemy(guardian,p,1000000);
            Check(run.State.postBossActive&&run.State.portal.active&&run.State.enemies.Contains(mob),"defeating the boss preserves living mobs and opens the portal");
            Check(Mathf.Abs(run.SpawnInterval-1.1f/3.4f)<.0001f,"three players and defeated boss give x3.4 rate");
            run.State.spawnTimer=1000;Step(run,299);
            Check(run.State.postBossGrowthSteps==0&&Mathf.Approximately(mob.maxHp,hp),"no growth before ten seconds");
            Step(run,2);Check(run.State.postBossGrowthSteps==1&&Mathf.Abs(mob.maxHp-hp*1.1f)<.001f&&Mathf.Abs(mob.hp-mob.maxHp*.5f)<.001f&&Mathf.Abs(mob.damage-damage*1.1f)<.001f,"ten seconds grows current/max HP and damage without healing percentage");
            Step(run,300);Check(run.State.postBossGrowthSteps==2&&Mathf.Abs(mob.maxHp-hp*1.21f)<.001f,"growth compounds at twenty seconds");
            var fresh=run.SpawnEnemy(EnemyKind.Skeleton);Check(Mathf.Abs(fresh.maxHp-mob.maxHp)<.001f&&Mathf.Abs(fresh.damage-mob.damage)<.001f,"fresh mobs inherit accumulated growth");
            var copy=JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(run.State));
            Check(copy.postBossActive&&copy.postBossGrowthSteps==2&&copy.enemyPartyScale==1.25f&&Mathf.Approximately(copy.enemies[0].maxHp,mob.maxHp),"clients receive aftermath time, growth and enemy stats");
            run.State.players.RemoveAt(2);Step(run,1);
            Check(Mathf.Approximately(run.State.enemyPartyScale,1.125f)&&Mathf.Abs(mob.maxHp-hp*1.21f*.9f)<.001f,"disconnect rescales living enemies to actual connected party");
            p.position=run.State.portal.position;Check(run.TryUsePortal(p)&&!run.State.postBossActive&&run.State.postBossGrowthSteps==0&&run.State.postBossElapsed==0,"next realm resets aftermath escalation");
            fresh=run.SpawnEnemy(EnemyKind.Skeleton);Check(Mathf.Abs(fresh.maxHp-EnemyCatalog.Health(fresh.kind)*1.5f*1.125f)<.001f,"new realm retains party scaling and realm scaling only");
            run=New(3);run.State.stageElapsed=600;run.State.wave=11;run.State.postBossActive=true;run.State.portal.active=true;run.State.spawnTimer=0;
            Step(run,200,.05f);Check(run.State.enemies.Count<=GameData.MaxEnemies&&run.State.phase==RunPhase.Playing,"max-rate late aftermath respects enemy cap and remains playable");
            WorldMap.SetStage(1);return count;
        }
        static void CheckGrove()
        {
            var run=New(3);var state=run.State;var lead=state.Player(0);
            state.spawnTimer=0;Step(run,72);
            Check(state.enemies.Count>=8&&state.enemies[0].kind==EnemyKind.Stalker&&state.enemies[2].kind==EnemyKind.AcidSlime&&
                state.enemies[4].kind==EnemyKind.Brute&&state.enemies[5].kind==EnemyKind.Bat&&state.enemies[6].kind==EnemyKind.Stalker,
                "first trio pack mixes flankers, delayed attacks and space denial");
            lead.position=state.bossStatuePosition;
            Check(run.TrySummonBoss(lead)&&state.enemies.Count==1,"summoning clears the horde");
            var boss=state.enemies[0];
            // Use an open patch and put the lead inside melee range as the special comes due.
            lead.position=WorldMap.OnGround(105,80);lead.invulnerability=0;
            boss.position=WorldMap.OnGround(105,82.5f);boss.spawnGrace=boss.specialTimer=boss.attackTimer=0;
            state.stageElapsed=59.99f;state.spawnTimer=0;Step(run,1);
            Check(state.enemies.Count==1&&!state.waveActive&&state.hazards.Count==1&&boss.meleeWindup==0,
                "minute rollover and melee cannot overlap a special");
            var marked=state.hazards[0].position;
            lead.position=WorldMap.OnGround(99,80);Step(run,32);
            Check(state.hazards[0].position==marked&&boss.windup>0&&boss.meleeWindup==0,"target remains locked after a sidestep");
            Step(run,19);
            Check(lead.hp==lead.maxHp&&boss.recovery>1&&boss.meleeWindup==0,"sidestep grants a counterattack window");
            Check(Simulation.GroveOpening(state,boss),"aura counter starts after the last strike");
            var pending=new HazardState{style=1,delay=.2f};
            state.hazards.Add(pending);
            Check(!Simulation.GroveOpening(state,boss),"delayed strike still threatens during recovery");
            state.hazards.Remove(pending);
            boss.hp=boss.maxHp*.65f;boss.recovery=boss.specialTimer=0;Step(run,1);
            Check(Simulation.GrovePhase(boss)==2&&state.hazards.Count==3&&state.hazards[0].delay<state.hazards[1].delay&&
                state.hazards[1].delay<state.hazards[2].delay&&state.enemies.Count==4,"second phase has a travelling line and bounded guards");
            state.players.RemoveAt(2);Step(run,1);
            Check(Mathf.Approximately(boss.maxHp,6750)&&Mathf.Approximately(boss.hp,6750*.65f)&&
                Mathf.Approximately(state.hazards[1].damage,26*1.08f),"disconnect preserves boss ratio and scales pending hazards");
            Step(run,54);
            Check(Mathf.Approximately(lead.hp,lead.maxHp-26*1.08f),"staying on a marked root takes one hit");
            boss.hp=boss.maxHp*30/100;boss.recovery=boss.specialTimer=0;state.Player(1).downed=true;Step(run,1);
            Check(Simulation.GrovePhase(boss)==3&&state.hazards.Count==2&&state.hazards[1].radius>state.hazards[0].radius,
                "final phase targets only standing heroes and the boss footprint");
            run.DamageEnemy(boss,lead,100000);
            Check(state.hazards.Count==0&&state.portal.active,"defeat cancels pending casts");

            run=New(2);state=run.State;lead=state.Player(0);
            lead.position=WorldMap.OnGround(105,80);lead.invulnerability=0;
            state.Player(1).position=WorldMap.OnGround(108,80);
            run.ApplyItem(lead,(int)ItemId.RetaliationSeal);
            boss=run.SpawnEnemy(EnemyKind.Warden);boss.hp=1;boss.position=WorldMap.OnGround(105,83);
            boss.spawnGrace=boss.specialTimer=0;state.bossSpawned=true;
            Step(run,1);
            Check(state.hazards.Count==3,"two targets and a delayed stomp are queued");
            Step(run,36);
            Check(state.portal.active&&state.hazards.Count==0&&!state.enemies.Contains(boss),
                "retaliation during a multi-zone cast kills the boss and cancels all remaining hits");
        }
    }
}

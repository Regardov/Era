using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    public sealed partial class Simulation
    {
        void DefeatBoss(EnemyState boss)
        {
            foreach(var p in State.players)if(Has(p,ItemId.SevenfoldOath)){int n=Stack(p,ItemId.SevenfoldOath);p.projectileCount=Mathf.Min(48,p.projectileCount+n);p.damage+=.10f*Power(p,ItemId.SevenfoldOath);p.itemCounters[I(ItemId.SevenfoldOath)]++;}
            State.bossSpawned=true;
            State.hazards.Clear();
            State.coins+=60+State.stage*20;State.earnedCoins+=60+State.stage*20;
            GrantExperience(60+State.stage*45);
            if(State.stage>=CampaignData.StageCount){State.phase=RunPhase.Victory;return;}
            State.postBossActive=true;State.postBossElapsed=0;State.postBossGrowthSteps=0;
            State.spawnTimer=0;State.waveActive=true;State.nextWave=0;
            var position=WorldMap.Resolve(boss.position,Vector3.zero,2);position.y=WorldMap.Ground(position);
            State.portal.position=RealmRoutes.CanReach(position,2) ? position : State.bossStatuePosition;
            State.portal.active=true;
            State.notice=I18n.P("Portal open. Horde x2; enemies gain 10% HP and damage every 10 s!","Портал открыт. Спавн ×2; ОЗ и урон врагов +10% каждые 10 с!");State.noticeKind=0;State.noticeTime=8;
        }

        public bool TryUsePortal(PlayerState p)
        {
            if(State.phase!=RunPhase.Playing||!State.portal.active||p.downed||p.eliminated||Vector3.Distance(p.position,State.portal.position)>3.5f||State.stage>=CampaignData.StageCount)return false;
            State.stage++;State.stageSerial++;WorldMap.SetStage(State.stage);State.stageElapsed=0;State.wave=1;State.nextWave=60;State.waveQuota=State.waveSpawned=0;State.waveActive=false;State.spawnCursor=0;
            State.portal.active=false;State.bossSpawned=false;State.spawnTimer=0;State.chestsOpenedInStage=0;
            State.postBossActive=false;State.postBossElapsed=0;State.postBossGrowthSteps=0;
            State.enemies.Clear();State.projectiles.Clear();State.pickups.Clear();State.effects.Clear();State.hits.Clear();State.hazards.Clear();State.chests.Clear();State.loot.Clear();State.shrines.Clear();State.itemFields.Clear();
            PrepareRealm();
            foreach(var player in State.players) EnterStage(player);
            RefreshAuras();return true;
        }

        internal void EnterStage(PlayerState player)
        {
            player.position=PartySpawn(player.id);player.velocity=Vector3.zero;player.verticalSpeed=0;
            player.downed=player.eliminated=false;player.grounded=true;player.crouching=false;player.bleedout=25;player.reviveProgress=0;player.chargingShrine=-1;
            player.hp=player.maxHp;player.invulnerability=3;player.auraDamageTimer=0;
            player.actions=default;player.knockback=Vector3.zero;player.hitSlide=player.slideTime=player.dashTime=0;
            player.bursts.Clear();player.stillTime=0;player.itemCounters[I(ItemId.PhoenixAsh)]=0;
            if(Has(player,ItemId.SevenfoldOath))Field(player,ItemId.EndlessRefrain,player.position,2,25,150*Stack(player,ItemId.SevenfoldOath)*player.itemCounters[I(ItemId.SevenfoldOath)],visual:FeedbackStyle.Holy);
        }

        public static int GrovePhase(EnemyState boss) =>
            boss.hp*100>boss.maxHp*65?1:boss.hp*100>boss.maxHp*30?2:3;

        void GroveAttack(EnemyState boss,Vector3 direction,float damage)
        {
            int phase=GrovePhase(boss);
            boss.specialTimer=(phase==1?5.15f:phase==2?4.5f:4f)/Party.tempo;
            if(phase==1)
            {
                // First teach the fixed target. Backpedalling is safe here.
                boss.windup=1.45f;
                Hazard(boss.attackPosition,4.5f,boss.windup,damage,1);
                return;
            }
            if(phase==2)
            {
                // Roots travel along the cast axis. A sidestep avoids all three.
                boss.windup=1.15f;
                for(int i=0;i<3;i++)
                    Hazard(boss.attackPosition+direction*((i-1)*3.6f),2.4f,boss.windup+.18f*i,damage,1);
            }
            else
            {
                // The group must spread out and avoid retreating through the boss.
                boss.windup=1.1f;
                foreach(var player in State.players)
                    if(!player.downed&&!player.eliminated)Hazard(player.position,2.7f,boss.windup,damage,1);
                Hazard(boss.position,4.2f,boss.windup+.4f,damage,1);
            }
            // Guards are bounded even if the group ignores them. Use the same
            // safe spawn search and arrival grace as ordinary encounters.
            if(boss.attackCycle%2==0)
            {
                int limit=1+State.players.Count;
                while(State.enemies.Count<limit)
                    SpawnEnemy(State.enemies.Count==2?EnemyKind.AcidSlime:EnemyKind.Stalker);
            }
        }

        void BossAttack(EnemyState boss,PlayerState target)
        {
            int stage=Mathf.Max(1,boss.bossStage);boss.attackCycle++;
            float damage=26*(1+(stage-1)*.20f)*Party.damage,delay=Mathf.Max(.8f,1.5f-stage*.07f);
            boss.windup=delay;boss.attackPosition=target.position;boss.specialTimer=Mathf.Max(2.6f,5.5f-stage*.35f);
            var towards=(target.position-boss.position);towards.y=0;if(towards.sqrMagnitude<.01f)towards=Vector3.forward;towards.Normalize();
            boss.facing=Mathf.Atan2(towards.x,towards.z)*Mathf.Rad2Deg;
            switch(stage)
            {
                case 1:GroveAttack(boss,towards,damage);break;
                case 2:
                    for(int i=0;i<4;i++)Hazard(target.position+towards*(i-1)*4,2.5f,delay+i*.16f,damage,stage);break;
                case 3:
                    Hazard(boss.position,5.5f,delay,damage,stage);
                    foreach(var player in State.players)if(!player.downed&&!player.eliminated)Hazard(player.position+player.velocity*.3f,2.8f,delay+.3f,damage*.8f,stage);break;
                case 4:
                    Hazard(boss.position,3.5f,delay,damage,stage);
                    for(int i=0;i<4;i++){float a=i*Mathf.PI/2;Hazard(target.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*5,3.2f,delay+.2f,damage,stage);}break;
                case 5:
                    for(int i=0;i<3;i++){float a=i*Mathf.PI*2/3;Hazard(target.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*3.5f,3.3f,delay,damage*.23f,stage,5);}break;
                case 6:
                    foreach(var player in State.players)if(!player.downed&&!player.eliminated)
                        for(int i=0;i<3;i++)Hazard(player.position+player.velocity*(.3f+i*.2f),2.4f,delay+i*.38f,damage,stage);break;
                default:
                    for(int i=0;i<8;i++){float a=i*Mathf.PI/4+boss.attackCycle*.32f;Hazard(boss.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*8,2.7f,delay+(i%2)*.25f,damage,stage);}
                    Hazard(target.position,3.1f,delay+.4f,damage,stage);
                    if(boss.attackCycle%2==0&&State.enemies.Count<GameData.MaxEnemies-3)for(int i=0;i<3;i++)SpawnEnemy(EnemyKind.Stalker);break;
            }
        }
        void Hazard(Vector3 position,float radius,float delay,float damage,int style,float duration=.2f,DamageCause cause=DamageCause.BossZone)
        {
            position.y=WorldMap.Ground(position);
            State.hazards.Add(new HazardState{id=State.nextId++,position=position,radius=radius,delay=delay,damage=damage,style=style,life=duration,cause=cause});
        }
        void TickHazards(float dt)
        {
            for(int i=State.hazards.Count-1;i>=0;i--)
            {
                var h=State.hazards[i];h.delay-=dt;if(h.delay>0)continue;
                h.life-=dt;h.tick-=dt;
                if(h.tick<=0)
                {
                    h.tick=.65f;h.triggered=true;
                    // The warning follows the terrain. Test its horizontal footprint
                    // and jump clearance independently, including on steep slopes.
                    foreach(var p in State.players)
                    {
                        if(p.downed||p.eliminated||Vector3.ProjectOnPlane(p.position-h.position,Vector3.up).sqrMagnitude>=h.radius*h.radius||
                            p.position.y-WorldMap.Ground(p.position)>=1.3f)continue;
                        DamagePlayer(p,h.damage,cause:h.cause);
                        // Retaliation or Phoenix Ash can kill the boss in DamagePlayer.
                        // DefeatBoss invalidates this zone and the rest of the cast.
                        if(i>=State.hazards.Count||State.hazards[i]!=h)return;
                        if(h.style==3)p.slowed=1.5f;
                    }
                    Effect(h.style==3?1:5,h.position,h.radius,MechanicFeedback.Hazard(h.style));
                }
                if(h.life<=0)State.hazards.RemoveAt(i);
            }
        }
    }
}

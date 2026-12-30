using System;
using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    // Only the host runs this simulation. Clients send intent, never damage or positions.
    public sealed partial class Simulation
    {
        public WorldState State { get; private set; }
        System.Random random, encounterRandom, spawnRandom, lootRandom, upgradeRandom, routeRandom;
        public Simulation(int seed = 7341, bool multiplayer = false)
        {
            State = new WorldState { seed = seed, phase = RunPhase.Lobby, multiplayer = multiplayer };
            PrepareRealm();
        }
        // Streams are restarted per realm. Combat rolls, spawn retries, upgrades and
        // decorative placement cannot consume the next chest or change the next map.
        void PrepareRealm()
        {
            WorldMap.SetStage(State.stage);
            int root = unchecked(State.seed * 1000003 + State.stage * 9176);
            System.Random Stream(int salt) => new System.Random(unchecked(root ^ salt));
            routeRandom = Stream(0x51371);
            encounterRandom = Stream(0x173AF);
            spawnRandom = Stream(0x53129);
            lootRandom = Stream(0x3461B);
            upgradeRandom = Stream(0x76293);
            random = Stream(0x194B7);
            State.playerSpawnPosition = RealmRoutes.Find(routeRandom,5,Vector3.zero,30);
            WorldMap.PopulateChests(State);
            PopulateShrines();
            PopulateEncounters();
        }

        void EndDefeatedRun()
        {
            State.phase = RunPhase.Defeat;
            State.portal.active = State.postBossActive = State.waveActive = false;
            State.itemFields.Clear();
            State.projectiles.Clear();
            State.rewards.Clear();
            State.loot.Clear();
            State.hazards.Clear();
            State.noticeTime = 0;
            for (int i = 0; i < State.players.Count; i++)
            {
                var previous = State.players[i];
                // Preserve identity, final pose and score only. No lost run's
                // passive, item timers or pending choices may reappear on a peer.
                var player = new PlayerState
                {
                    id = previous.id, name = previous.name, hero = previous.hero, relic = previous.relic,
                    kills = previous.kills, position = previous.position, yaw = previous.yaw,
                    maxHp = previous.hero == Hero.Echo ? 115 : previous.hero == Hero.Lumen ? 110 : 100,
                    hp = 0, eliminated = true
                };
                GiveStarterWeapon(player);
                State.players[i] = player;
            }
        }

        public PlayerState AddPlayer(int id, string name, Hero hero, Relic relic = Relic.StormCompass)
        {
            if (State.players.Count >= GameData.MaxPlayers || id<0 || id>=GameData.MaxPlayers || State.Player(id) != null) return null;
            var p = new PlayerState { id = id, name = string.IsNullOrWhiteSpace(name) ? "Wanderer" : name.Substring(0, Math.Min(18, name.Length)),
                hero = (Hero)Mathf.Clamp((int)hero,0,2), relic = relic, position = PartySpawn(id) };
            if (hero == Hero.Echo) { p.maxHp = p.hp = 115; p.damage = 0.9f; }
            if (hero == Hero.Lumen) { p.maxHp=p.hp=110;p.auraLevels[0]=1; }
            GiveStarterWeapon(p);
            p.projectileSpeed=hero==Hero.Ember?1.15f:1;
            State.players.Add(p);
            ResetReadiness();
            return p;
        }
        Vector3 PartySpawn(int id)
        {var p=WorldMap.Resolve(State.playerSpawnPosition,Vector3.right*((id-1)*2.5f),.45f);p.y=WorldMap.Ground(p);return p;}
        public void Start()
        {
            if (State.phase == RunPhase.Lobby && (State.players.Count == 1&&!State.multiplayer || State.players.Count >= 2 && State.players.TrueForAll(p=>p.ready)))
                State.phase = RunPhase.Playing;
        }
        public void ResetReadiness()
        { if(State.phase!=RunPhase.Lobby)return; State.readyCountdown=-1; foreach(var p in State.players)p.ready=false; }
        public bool SetReady(int id,bool value)
        {
            var p=State.Player(id); if(p==null || State.phase!=RunPhase.Lobby)return false;
            p.ready=value; if(!value)State.readyCountdown=-1; return true;
        }
        public bool SetLoadout(int id,Hero hero,Relic relic,string name)
        {
            var p=State.Player(id); if(p==null || State.phase!=RunPhase.Lobby || p.ready)return false;
            p.hero=(Hero)Mathf.Clamp((int)hero,0,2); p.relic=(Relic)Mathf.Clamp((int)relic,0,2);
            p.name=string.IsNullOrWhiteSpace(name)?"Wanderer":name.Substring(0,Math.Min(18,name.Length));
            p.damage=p.hero==Hero.Echo?0.9f:1; p.maxHp=p.hp=p.hero==Hero.Echo?115:p.hero==Hero.Lumen?110:100;
            p.projectileSpeed=p.hero==Hero.Ember?1.15f:1;
            Array.Clear(p.auraLevels,0,p.auraLevels.Length);p.currentAura=0;if(p.hero==Hero.Lumen)p.auraLevels[0]=1;
            GiveStarterWeapon(p);
            return true;
        }
        public void Tick(float dt, IDictionary<int, InputFrame> inputs)
        {
            WorldMap.SetStage(State.stage);
            dt = Mathf.Clamp(dt, 0, 0.05f);
            if(State.phase==RunPhase.Lobby)
            {
                bool both=State.players.Count>=2 && State.players.TrueForAll(p=>p.ready);
                if(!both) { State.readyCountdown=-1; return; }
                if(State.readyCountdown<0)State.readyCountdown=3;
                State.readyCountdown=Mathf.Max(0,State.readyCountdown-dt);
                if(State.readyCountdown<=0)Start(); return;
            }
            if (State.phase != RunPhase.Playing) return;
            foreach(var player in State.players)
                if(inputs.TryGetValue(player.id,out var choice)&&choice.choice>=0)ChooseItem(player,choice.choice);
            if(UpgradePaused){foreach(var player in State.players)player.actions=default;return;}
            TickDifficulty(dt);
            RefreshAuras();
            State.elapsed += dt;
            if(!State.portal.active)State.stageElapsed=Mathf.Min(CampaignData.StageDuration,State.stageElapsed+dt);
            State.noticeTime=Mathf.Max(0,State.noticeTime-dt);
            foreach (var p in State.players)
            {
                inputs.TryGetValue(p.id, out var input);
                if(input==null)p.actions=default;
                TickPlayer(p, input ?? emptyInput, dt);
            }
            TickShrines(dt,inputs);TickAfflictions(dt);TickEnemies(dt);TickHazards(dt);TickItemFields(dt);
            SettleBodies(dt);
            TickProjectiles(dt);
            TickLoot(dt);
            CollectPickups(dt);
            State.effects.RemoveAll(e => (e.life -= dt) <= 0);
            State.hits.RemoveAll(e => (e.life -= dt) <= 0);
            TickEliteShrines();TickWaves(dt);
            if (State.phase == RunPhase.Playing && State.players.TrueForAll(p => p.downed || p.eliminated))
                EndDefeatedRun();
        }
        readonly InputFrame emptyInput=new InputFrame();
        void TickPlayer(PlayerState p, InputFrame input, float dt)
        {
            p.slowed=Mathf.Max(0,p.slowed-dt);
            p.auraSurge=Mathf.Max(0,p.auraSurge-dt);
            p.realityBoost=Mathf.Max(0,p.realityBoost-dt);
            float reality=1;
            float recharge=p.cooldownRate*(1+p.auraBonuses[6])*reality;
            p.qCooldown = Mathf.Max(0, p.qCooldown - dt * recharge);
            p.eCooldown = Mathf.Max(0, p.eCooldown - dt * recharge);
            p.relicCooldown = Mathf.Max(0, p.relicCooldown - dt * recharge);
            p.dashCooldown = Mathf.Max(0, p.dashCooldown - dt * recharge);
            p.slideTime = Mathf.Max(0, p.slideTime - dt);
            p.invulnerability = Mathf.Max(0, p.invulnerability - dt);
            p.boost = Mathf.Max(0, p.boost - dt);
            p.castTime=Mathf.Max(0,p.castTime-dt);
            p.weaponPoseTime=Mathf.Max(0,p.weaponPoseTime-dt);
            p.shield = Mathf.Max(0, p.shield - dt * 0.55f);
            if(p.hpRegen>0&&!p.downed)Heal(p,p.hpRegen*dt);
            if (p.eliminated) return;
            if (p.downed)
            {
                p.bleedout -= dt;
                bool reviving = false;
                foreach (var other in State.players)
                {
                    if (other.id == p.id || other.downed || other.eliminated) continue;
                    if (inputsForRevive != null && inputsForRevive.TryGetValue(other.id, out var assist) && assist.revive &&
                        Vector3.Distance(other.position, p.position) < 3.5f) reviving = true;
                }
                p.reviveProgress = reviving ? p.reviveProgress + dt : Mathf.Max(0, p.reviveProgress - dt * 0.5f);
                if (p.reviveProgress >= 2.5f)
                {
                    p.downed = false; p.hp = p.maxHp * 0.5f; p.invulnerability = 3; p.reviveProgress = 0; p.bleedout = 25;
                    Effect(3, p.position, 3);
                }
                else if (p.bleedout <= 0) { p.eliminated = true; p.downed = false; }
                return;
            }
            p.crouching=input.crouch&&p.grounded&&p.dashTime<=0;
            if(input.interact&&!TryUsePortal(p)&&!TryCollectLoot(p)&&!TrySummonBoss(p)&&!TryActivateEliteShrine(p)&&!TryBreakResource(p))TryOpenChest(p);
            Vector3 before=p.position;
            var move = Vector3.ClampMagnitude(new Vector3(Safe(input.x), 0, Safe(input.z)), 1);
            float facing=move.sqrMagnitude>0.02f?Mathf.Atan2(move.x,move.z)*Mathf.Rad2Deg:Safe(input.yaw);
            if(move.sqrMagnitude<=.02f&&p.weaponPoseTime>0)facing=p.weaponAimYaw;
            if(p.slideTime>0&&p.dashTime>0)facing=Mathf.Atan2(p.dashDirection.x,p.dashDirection.z)*Mathf.Rad2Deg;
            p.yaw = Mathf.MoveTowardsAngle(p.yaw,facing,720*dt);
            if (p.actions.Dodge(input.dash,p.dashCooldown,recharge,dt,move,out var intent))
            {
                p.dashDirection = intent.sqrMagnitude > 0.01f ? intent : Quaternion.Euler(0, p.yaw, 0) * Vector3.forward;
                p.crouching=false;
                p.slideTime=p.grounded&&intent.sqrMagnitude>.01f?GameData.SlideDuration:0;
                p.dashTime = 0.19f; p.dashCooldown = 3; p.invulnerability = 0.28f;
                Effect(2, p.position + Vector3.up * 0.2f, 2);
                OnItemDash(p,p.position);
            }
            if (p.dashTime > 0) { p.position=MovePlayerBody(p,p.dashDirection*24*dt); p.dashTime=Mathf.Max(0,p.dashTime-dt); }
            else p.position=MovePlayerBody(p,move*(GameData.BaseMoveSpeed*p.moveSpeed*(1+p.auraBonuses[4])*reality*(p.boost>0?1.3f:1)*(p.crouching?.43f:1)*(p.slowed>0?.6f:1)*(p.hitSlide>0?.2f:1))*dt);
            if(p.hitSlide>0){p.position=MovePlayerBody(p,p.knockback*dt);p.knockback*=Mathf.Exp(-11*dt);p.hitSlide=Mathf.Max(0,p.hitSlide-dt);}
            float ground=ActorBodies.Support(State,p,p.position,p.position.y);
            if(p.grounded){if(ground-p.position.y>=-.14f&&ground-p.position.y<.5f)p.position.y=ground;else if(p.position.y>ground+.14f){p.grounded=false;p.verticalSpeed=Mathf.Min(0,p.verticalSpeed);}}
            p.coyoteTime=p.grounded?0.12f:Mathf.Max(0,p.coyoteTime-dt);
            p.jumpBuffer=input.jump?0.14f:Mathf.Max(0,p.jumpBuffer-dt);
            if(p.grounded)p.airJumpsUsed=0;
            bool airJump=input.jump&&!p.grounded&&p.coyoteTime<=0&&p.airJumpsUsed<p.extraJumps;
            if((p.jumpBuffer>0 && p.coyoteTime>0)||airJump)
            { if(airJump){p.airJumpsUsed++;Effect(2,p.position,1.4f);}p.verticalSpeed=10.8f;p.grounded=false;p.crouching=false;p.jumpBuffer=p.coyoteTime=0;p.jumpSerial++; }
            if(!p.grounded)
            {
                p.slideTime=0;
                if(!input.jumpHeld && p.verticalSpeed>4.5f)p.verticalSpeed=4.5f;
                p.verticalSpeed-=(p.verticalSpeed>0?24:36)*dt;
                float nextFeet=p.position.y+p.verticalSpeed*dt;
                if(p.verticalSpeed>0){float ceiling=ActorBodies.Ceiling(State,p,nextFeet);if(ceiling<nextFeet){nextFeet=ceiling;p.verticalSpeed=0;}}
                ground=ActorBodies.Support(State,p,p.position,p.position.y);
                p.position.y=nextFeet;
                if(p.position.y<=ground) { p.position.y=ground;p.verticalSpeed=0;p.grounded=true;p.landSerial++; }
            }
            p.velocity=(p.position-before)/Mathf.Max(0.001f,dt);
            if (p.actions.Primary(input,p,recharge,dt)) CastQ(p);
            if (p.actions.Secondary(input,p,recharge,dt)) CastE(p);
            if (p.actions.Relic(input,p,recharge,dt)) CastRelic(p);
            TickWeapons(p,dt);
            TickAuraDamage(p,dt);
            TickItems(p,dt);
        }
        IDictionary<int, InputFrame> inputsForRevive;
        public void Step(float dt, IDictionary<int, InputFrame> inputs)
        { inputsForRevive = inputs; Tick(dt, inputs); }
        public bool UpgradePaused=>State.phase==RunPhase.Playing&&!State.multiplayer&&State.players.Exists(p=>!p.downed&&!p.eliminated&&p.pendingLevels>0);
        static float Safe(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : value;

        void CastQ(PlayerState p)
        {
            OnItemCast(p,0);
            CastPose(p,0);
            if(p.hero==Hero.Lumen)
            {
                p.qCooldown=8;AreaDamage(p,8,GameData.QBaseDamage(p.hero)*DamageMultiplier(p),0);
                foreach(var ally in State.players)if(!ally.downed&&!ally.eliminated&&Vector3.Distance(p.position,ally.position)<=8*p.areaSize)Heal(ally,20*p.healingPower/Mathf.Max(.01f,ally.healingPower));
                Effect(3,p.position,8*p.areaSize,FeedbackStyle.Holy);return;
            }
            bool ember = p.hero == Hero.Ember;
            p.qCooldown = ember ? 8 : 10;
            AreaDamage(p, ember ? 7 : 8, GameData.QBaseDamage(p.hero) * DamageMultiplier(p), ember ? 0 : 3);
            Effect(ember ? 0 : 1, p.position, ember ? 7 : 8);
        }
        void CastE(PlayerState p)
        {
            OnItemCast(p,1);
            CastPose(p,1);
            if(p.hero==Hero.Lumen){p.auraSurge=6;p.eCooldown=18;RefreshAuras();Effect(3,p.position,AuraRadius(p),FeedbackStyle.Holy);return;}
            if (p.hero == Hero.Ember) { p.boost = 6; p.eCooldown = 18; Effect(0, p.position, .7f,FeedbackStyle.Speed); }
            else
            {
                p.eCooldown = 16;
                foreach (var other in State.players)
                    if (!other.downed && !other.eliminated && Vector3.Distance(p.position, other.position) <= 12)
                    { Heal(other,35*p.healingPower/Mathf.Max(.01f,other.healingPower)); other.shield = Mathf.Min(800, other.shield + 25*p.healingPower); }
                Effect(3, p.position, 12);
            }
        }
        void AreaDamage(PlayerState p, float radius, float damage, float frozen)
        {
            foreach(var e in new List<EnemyState>(State.enemies))
            {
                if (Vector3.Distance(p.position, e.position) > radius*p.areaSize) continue;
                FreezeEnemy(e,frozen);
                DamageEnemy(e, p, damage);
            }
        }
        void CastRelic(PlayerState p)
        {
            OnItemCast(p,2);
            CastPose(p,2);
            p.relicCooldown = GameData.RelicDuration(p.relic);
            if (p.relic == Relic.StormCompass) { AreaDamage(p, 9, 90 * DamageMultiplier(p), 0); Effect(0, p.position, 9,FeedbackStyle.Lightning); }
            else if (p.relic == Relic.Hourglass)
            { AreaDamage(p, 12, 0, 4); p.dashCooldown = 0; Effect(1, p.position, 12); }
            else
            {
                Heal(p,50);
                GatherExperience(); Effect(3, p.position, 5);
            }
        }
        void CastPose(PlayerState p,int kind) { p.castSerial++;p.castKind=kind;p.castTime=0.65f; }
        public bool TryOpenChest(PlayerState p)
        {
            if(State.phase!=RunPhase.Playing || p.downed || p.eliminated)return false;
            ChestState nearest=null;float distance=3.2f;
            foreach(var chest in State.chests)
            { float d=Vector3.Distance(p.position,chest.position);if(!chest.opened && d<distance){nearest=chest;distance=d;} }
            if(nearest==null)return false;
            if(State.coins<nearest.cost)
            { State.noticeKind=1;State.noticeContent=nearest.cost;State.noticeTime=2;return false; }
            State.coins-=nearest.cost;nearest.opened=true;nearest.owner=p.id;State.openedChests++;State.chestsOpenedInStage++;
            foreach(var chest in State.chests)if(!chest.opened&&!chest.free)chest.cost=GameData.ChestPrice(chest.baseCost,State.openedChests);
            RollChestReward(nearest,p);
            Effect(7,nearest.position+Vector3.up*0.7f,3);return true;
        }
        public EnemyState SpawnEnemy(EnemyKind? forced = null)
        {
            RefreshPartyDifficulty();
            var kind = forced ?? RollEnemyKind();
            var alive = State.players.FindAll(p => !p.downed && !p.eliminated);
            Vector3 origin = alive.Count > 0 ? alive[State.spawnCursor++ % alive.Count].position : Vector3.zero;
            Vector3 pos=origin;float best=-1;
            // Resolve against terrain and walls first, then check every living player.
            for(int attempt=0;attempt<48;attempt++)
            {
                float angle=(float)spawnRandom.NextDouble()*Mathf.PI*2;
                float radius=Mathf.Lerp(CampaignData.SpawnMinDistance,CampaignData.SpawnMaxDistance,(float)spawnRandom.NextDouble());
                var candidate=WorldMap.Resolve(origin,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius,.7f);candidate.y=WorldMap.Ground(candidate);
                float nearest=float.MaxValue;foreach(var player in alive){var delta=player.position-candidate;delta.y=0;nearest=Mathf.Min(nearest,delta.magnitude);}
                if(nearest>best){best=nearest;pos=candidate;}
                if(nearest>=CampaignData.SpawnMinDistance)break;
            }
            float scaling = (1 + (State.wave - 1) * 0.14f)*CampaignData.EnemyScale(State.stage);
            var tuning=Party;
            float growth=Mathf.Pow(1.1f,State.postBossGrowthSteps);
            float hp=(kind==EnemyKind.Warden?CampaignData.BossHealth(State.stage)*tuning.bossHealth:
                EnemyCatalog.Health(kind)*scaling*tuning.health)*growth;
            var e = new EnemyState { id = State.nextId++, kind = kind, position = pos, hp = hp, maxHp = hp,
                speed = kind == EnemyKind.Warden ? 1.9f : EnemyCatalog.Speed(kind),
                damage = (kind == EnemyKind.Warden ? 28 : kind == EnemyKind.Brute || kind==EnemyKind.Ogre || kind==EnemyKind.StoneGolem ? 22 : 10)*(1+.18f*(State.stage-1))*tuning.damage*growth, spawnGrace=.65f,attackTimer=1,specialTimer = 4,bossStage=kind==EnemyKind.Warden?State.stage:0 };
            if(IsFlying(kind))e.position.y+=1.8f;
            e.position=ActorBodies.Recover(State,e.position,ActorBodies.Enemy(e),e.id,true,5);
            e.position.y=WorldMap.Ground(e.position)+(IsFlying(kind)?1.8f:0);
            State.enemies.Add(e);
            return e;
        }
        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            var d = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
            return Vector3.Distance(a + d * t, p);
        }
        public void DamageEnemy(EnemyState e, PlayerState owner, float damage, bool proc = true, bool weaponHit=false)
        {
            if(e==null||e.hp<=0||damage<=0||!State.enemies.Contains(e))return;
            if(EnemyCatalog.EffectImmune(e.kind)){e.frozen=0;e.ailments.Clear();}
            bool critical=false;
            if(owner!=null&&proc)
            {
                bool guaranteed=Has(owner,ItemId.FateLoom)&&++owner.itemCounters[I(ItemId.FateLoom)]%Mathf.Max(2,5-Stack(owner,ItemId.FateLoom))==0;
                critical=guaranteed||random.NextDouble()<owner.critChance;
                if(critical)damage*=owner.critDamage;
                damage*=ItemHitMultiplier(owner,e);
            }
            if(e.kind==EnemyKind.StoneGolem||e.kind==EnemyKind.CrystalGolem)damage*=.72f;
            float dealt=Mathf.Min(e.hp,damage);e.hp -= damage;e.hitSerial++;
            AddHit(e.id,EnemyAim(e),damage,critical,false);
            if(owner!=null&&proc){if(weaponHit&&random.NextDouble()<Mathf.Clamp01(owner.lifeSteal))Heal(owner,GameData.LifestealHealth(owner.lifeSteal),true);OnItemHit(owner,e,dealt,critical,weaponHit);}
            if (e.hp > 0||!State.enemies.Contains(e)) return;
            State.enemies.Remove(e);
            State.kills++;
            if (owner != null) owner.kills++;
            Effect(6, e.position + Vector3.up * 0.5f, 0.8f);
            OnItemKill(owner,e);OnEnemyDeath(e);
            if (e.kind == EnemyKind.Warden) { DefeatBoss(e); return; }
            float xp=(e.kind==EnemyKind.Brute?15:e.kind==EnemyKind.Stalker?9:6)*(e.eliteShrine>=0?3:1)*(owner?.xpGain??1)*(1+(owner?.auraBonuses[7]??0))+(owner?.xpRemainder??0);
            int earnedXp=Mathf.Max(1,Mathf.FloorToInt(xp));if(owner!=null)owner.xpRemainder=xp-earnedXp;
            var pickup = new PickupState { id = State.nextId++, position = e.position, value = earnedXp };
            if (State.pickups.Count < 180) State.pickups.Add(pickup);
            else { var merge=State.pickups.Find(d=>d.kind==PickupKind.Experience);if(merge!=null)merge.value+=pickup.value;else GrantExperience(pickup.value); }
            float gold=(e.kind==EnemyKind.Brute?12:4)*(owner?.goldGain??1)+(owner?.goldRemainder??0);
            int earnedGold=Mathf.Max(1,Mathf.FloorToInt(gold));if(owner!=null)owner.goldRemainder=gold-earnedGold;
            GrantGold(earnedGold,owner);
        }
        public void DamagePlayer(PlayerState p, float damage,Vector3? source=null,DamageCause cause=DamageCause.Enemy)
        {
            if (p.downed || p.eliminated || p.invulnerability > 0) return;
            if(random.NextDouble()<GameData.EvasionChance(p.dodge)){AddHit(p.id,p.position+Vector3.up*2.3f,0,false,true,true);if(Has(p,ItemId.DuelistClock)){p.dashCooldown=0;p.qCooldown=Mathf.Max(0,p.qCooldown-2*Stack(p,ItemId.DuelistClock));p.eCooldown=Mathf.Max(0,p.eCooldown-2*Stack(p,ItemId.DuelistClock));}return;}
            damage*=1-Mathf.Clamp(p.armor,0,.75f);
            damage*=1-Mathf.Clamp(p.auraBonuses[5],0,.65f);
            damage*=1+.2f*Stack(p,ItemId.CrownOfGreed);
            AddHit(p.id,p.position+Vector3.up*1.8f,damage,false,true,false,Mathf.Min(p.shield,damage));
            float absorb = Mathf.Min(p.shield, damage); p.shield -= absorb; damage -= absorb;
            if(Has(p,ItemId.TemporalDebt)&&damage>0)
            {float delayed=damage*Mathf.Min(.85f,.5f+.1f*(Stack(p,ItemId.TemporalDebt)-1));if(p.itemValues[I(ItemId.TemporalDebt)]<=0)p.itemTimers[I(ItemId.TemporalDebt)]=3;p.itemValues[I(ItemId.TemporalDebt)]+=delayed;damage-=delayed;}
            ApplyHealthDamage(p,damage,cause); p.invulnerability = Mathf.Max(p.invulnerability,0.5f);
            OnItemHurt(p,damage+absorb);
            if(p.downed)return;
            var push=source.HasValue?p.position-source.Value:-(Quaternion.Euler(0,p.yaw,0)*Vector3.forward);push.y=0;if(push.sqrMagnitude<.001f)push=Vector3.back;
            p.knockback=push.normalized*4;p.hitSlide=.24f;
            if(p.grounded)Effect(2,p.position+Vector3.up*.05f,.9f,FeedbackStyle.Dust);
            Effect(5, p.position + Vector3.up, 0.7f);
        }
        void CollectPickups(float dt)
        {
            for (int i = State.pickups.Count - 1; i >= 0; i--)
            {
                var pickup = State.pickups[i];
                if(pickup.kind==PickupKind.Gold)
                {State.pickups.RemoveAt(i);GrantGold(pickup.value);continue;}
                pickup.age+=dt;
                if(pickup.age<.25f)continue;
                foreach (var p in State.players)
                {
                    if (p.downed || p.eliminated) continue;
                    float d = Vector3.Distance(p.position, pickup.position);
                    if (d < 1.15f)
                    { State.pickups.RemoveAt(i);OnItemPickup(p,pickup);GrantExperience(pickup.value);break; }
                    if (d < p.pickupRange) pickup.position = Vector3.MoveTowards(pickup.position, p.position, dt * 16);
                }
            }
        }
        public void GrantExperience(int amount)
        {
            State.xp += Mathf.Max(0, amount);
            while (State.xp >= State.xpRequired)
            {
                State.xp -= State.xpRequired; State.level++; State.xpRequired = GameData.ExperienceRequired(State.level);
                foreach (var p in State.players) GrantPlayerLevel(p);
            }
        }
        internal void GrantPlayerLevel(PlayerState p)
        {
            p.levelUps++;
            if(p.hero==Hero.Ember)p.critChance+=.03f;
            p.pendingLevels++;
            if (!p.downed && !p.eliminated) Heal(p,12/Mathf.Max(.01f,p.healingPower));
            if (p.offers.Length == 0) RollOffers(p);
        }
        void RollOffers(PlayerState p)
        {
            var choices = new List<int>();
            int nextLevel=p.completedLevel+1;
            if(nextLevel>=GameData.SecondWeaponLevel&&p.weapons[1]<0&&p.upgradeStage==0)
            {
                p.offerKind=RewardKind.Weapon;
                for(int i=0;i<GameData.Weapons.Length;i++)if(i!=(int)WeaponKind.Aura&&Array.IndexOf(p.weapons,i)<0)choices.Add(i);
                p.offers=choices.ToArray();p.offerRarities=new int[p.offers.Length];return;
            }
            if(p.hero==Hero.Lumen&&p.upgradeStage==2)
            {
                p.offerKind=RewardKind.Aura;int count=Array.FindAll(p.auraLevels,a=>a>0).Length;
                for(int i=0;i<p.auraLevels.Length;i++)if(count<GameData.MaxAuras||p.auraLevels[i]>0)choices.Add(i);
                for(int i=choices.Count-1;i>0;i--){int j=upgradeRandom.Next(i+1);int value=choices[i];choices[i]=choices[j];choices[j]=value;}
                p.offers=choices.GetRange(0,Mathf.Min(3,choices.Count)).ToArray();p.offerRarities=new int[p.offers.Length];return;
            }
            p.offerKind=RewardKind.Accessory;
            for (int i = 0; i < GameData.Attributes.Length; i++) if(GameData.CanReceiveAccessory(p,i))choices.Add(i);
            for (int i = choices.Count - 1; i > 0; i--) { int j = upgradeRandom.Next(i + 1); int v = choices[i]; choices[i] = choices[j]; choices[j] = v; }
            p.offers = choices.GetRange(0, 3).ToArray();
            p.offerRarities=new int[3];for(int i=0;i<3;i++)p.offerRarities[i]=RollRarity(p,0,false);
        }
        public bool ChooseItem(PlayerState p, int slot)
        {
            if (p.pendingLevels <= 0 || slot < 0 || slot >= p.offers.Length || p.downed || p.eliminated) return false;
            int content=p.offers[slot];
            if(p.offerKind==RewardKind.Weapon)
            {if(GiveWeapon(p,(WeaponKind)content)<0)return false;p.upgradeStage=1;RollOffers(p);return true;}
            if(p.offerKind==RewardKind.Aura)
            {if(!LearnAura(p,content))return false;}
            else
            {
                int rarity=slot<p.offerRarities.Length?p.offerRarities[slot]:0;
                if(!ApplyAccessory(p,content,rarity))return false;
                if(p.hero==Hero.Lumen){p.upgradeStage=2;RollOffers(p);return true;}
            }
            p.pendingLevels--;p.completedLevel++;p.upgradeStage=0;
            if (p.pendingLevels > 0) RollOffers(p); else {p.offers = Array.Empty<int>();p.offerRarities=Array.Empty<int>();}
            return true;
        }
        public int RollRarity(PlayerState p,int chestTier,bool mythic=true)
        {
            var odds=ItemCatalog.RarityProbabilities(p?.luck??0,chestTier,1+(p?.auraBonuses[0]??0),mythic);
            double roll=(mythic?lootRandom:upgradeRandom).NextDouble();foreach(int rarity in ItemCatalog.RarityOrder)if((roll-=odds[rarity])<0)return rarity;return 3;
        }
        public void ApplyAttribute(PlayerState p,int attribute,int rarity)
        {
            if(attribute<0||attribute>=GameData.Attributes.Length)return;rarity=Mathf.Clamp(rarity,0,3);float v=GameData.Attributes[attribute].values[rarity];p.attributes[attribute]++;
            switch(attribute)
            {
                case 0:p.damage+=v;break;case 1:p.attackSpeed+=v;break;case 2:p.critChance+=v;break;case 3:p.critDamage+=v;break;
                case 4:p.maxHp+=v;Heal(p,v/Mathf.Max(.01f,p.healingPower));break;case 5:p.healingPower+=v;break;case 6:p.hpRegen+=v;break;
                case 7:p.shield+=v;break;case 8:p.armor+=v;break;case 9:p.lifeSteal+=v;break;case 10:p.moveSpeed+=v;break;
                case 11:p.dodge=GameData.CombineEvasion(p.dodge,v);break;case 12:p.cooldownRate+=v;break;case 13:p.weaponRange+=v;break;case 14:p.areaSize+=v;break;
                case 15:p.projectileCount=Mathf.Min(48,p.projectileCount+Mathf.RoundToInt(v));break;case 16:p.projectileSpeed+=v;break;
                case 17:p.pickupRange+=v;break;case 18:p.luck+=v;break;case 19:p.xpGain+=v;break;case 20:p.goldGain+=v;break;
            }Effect(7,p.position,1,FeedbackStyle.Pickup);
        }
        float DamageMultiplier(PlayerState p)
        {return p.damage*(1+p.auraBonuses[1]);}
        void Effect(int kind, Vector3 position, float radius,FeedbackStyle style=FeedbackStyle.None,Vector3 end=default)
        { if(State.effects.Count>=GameData.MaxEffects)State.effects.RemoveAt(0);State.effects.Add(new EffectState { id = State.nextId++, kind = kind, position = position, radius = radius,style=style,end=end }); }
        void GatherExperience()
        {
            int xp=0;for(int i=State.pickups.Count-1;i>=0;i--)if(State.pickups[i].kind==PickupKind.Experience)
            {xp+=State.pickups[i].value;State.pickups.RemoveAt(i);}GrantExperience(xp);
        }
    }
}

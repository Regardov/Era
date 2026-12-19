using UnityEngine;

namespace Era
{
    public sealed partial class Simulation
    {
        // More players can cover different angles. Scale the pressure on the team
        // separately from the damage a single hero can reasonably survive.
        readonly struct PartyTuning
        {
            public readonly float health, bossHealth, damage, density, tempo;
            public PartyTuning(int players)
            {
                int allies=Mathf.Clamp(players-1,0,2);
                health=1+.125f*allies;
                bossHealth=1+.8f*allies;
                damage=1+.08f*allies;
                density=1+.35f*allies;
                tempo=1+.05f*allies;
            }
        }
        int scaledPlayers=1;
        PartyTuning Party=>new PartyTuning(State.players.Count);
        public float PartyMultiplier=>Party.health;
        public float SpawnInterval => Mathf.Max(.32f,1.1f-Mathf.Min(10,Mathf.FloorToInt(State.stageElapsed/60))*.075f)
            /Party.density/(State.postBossActive?2:1)*(State.waveQuota<=0&&!State.postBossActive?1.10f:1);

        void ScaleLivingEnemies(float health,float bossHealth,float damage)
        {
            // A disconnect must not undo damage or move the boss into another phase.
            foreach(var enemy in State.enemies)
            {
                float ratio=enemy.kind==EnemyKind.Warden?bossHealth:health;
                enemy.hp*=ratio;enemy.maxHp*=ratio;enemy.damage*=damage;
            }
            foreach(var hazard in State.hazards)hazard.damage*=damage;
        }
        void RefreshPartyDifficulty()
        {
            if(scaledPlayers==State.players.Count)return;
            var old=new PartyTuning(scaledPlayers);var next=Party;
            ScaleLivingEnemies(next.health/old.health,next.bossHealth/old.bossHealth,next.damage/old.damage);
            State.spawnTimer*=old.density/next.density;
            State.waveQuota=Mathf.RoundToInt(State.waveQuota*next.density/old.density);
            State.enemyPartyScale=next.health;
            scaledPlayers=State.players.Count;
        }
        void TickDifficulty(float dt)
        {
            RefreshPartyDifficulty();
            if(!State.postBossActive)return;
            State.postBossElapsed+=dt;
            int steps=Mathf.FloorToInt((State.postBossElapsed+.0001f)/10);
            while(State.postBossGrowthSteps<steps){State.postBossGrowthSteps++;ScaleLivingEnemies(1.1f,1.1f,1.1f);}
        }
    }
}

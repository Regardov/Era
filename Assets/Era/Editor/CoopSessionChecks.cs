using System;
using System.Collections.Generic;
using UnityEngine;

namespace Era.Editor
{
    public static class CoopSessionChecks
    {
        public static int Run()
        {
            int count = 0;
            void Check(bool ok, string description)
            {
                if (!ok) throw new Exception("Co-op check failed: " + description);
                count++;
            }
            const float dt = 1f / 30;
            var sim = new Simulation(7341, true);
            var host = sim.AddPlayer(0, "Ember", Hero.Ember);
            var party = new CoopParty(sim);
            var inputs = new Dictionary<int, InputFrame>();
            var s = sim.State;
            WireMessage Join(int peer, Hero hero, string ticket = null, float now = 0) =>
                party.Welcome(peer, new WireMessage { kind = "hello", hero = hero, name = hero.ToString(), payload = ticket }, now);
            var a = Join(11, Hero.Echo);
            var b = Join(22, Hero.Lumen);
            Check(a.playerId == 1 && b.playerId == 2 && a.payload != b.payload, "separate seats");
            Check(!JsonUtility.ToJson(s).Contains(a.payload), "private tickets stay outside the snapshot");
            Check(Join(33, Hero.Ember) == null, "no fourth player");
            for (int id = 0; id < 3; id++) sim.SetReady(id, true);
            for (int i = 0; i < 95; i++) sim.Step(dt, inputs);
            Check(s.phase == RunPhase.Playing, "three ready players finish the countdown");
            var echo = s.Player(1);
            var lumen = s.Player(2);
            var message = new WireMessage { stageSerial = s.stageSerial, completedLevel = 1 };
            party.StoreInput(1, new InputFrame { x = 1, revive = true }, message, 4, inputs);
            party.Update(4.4f, inputs);
            Check(!inputs.ContainsKey(1), "movement and held interaction expire during a stall");

            var point = s.playerSpawnPosition;
            echo.position = point + Vector3.right;
            lumen.position = point - Vector3.right;
            int item = (int)ItemId.BeginnersLuck;
            s.loot.Add(new LootState { id = s.nextId++, origin = point, position = point, owner = -1, content = item });
            for (int id = 1; id <= 2; id++)
                party.StoreInput(id, new InputFrame { interact = true }, message, 5, inputs);
            sim.Step(dt, inputs);
            inputs.Clear();
            Check(s.loot.Count == 1 && s.loot[0].collecting && s.loot[0].owner == 1, "same-tick claims reserve once");
            for (int i = 0; i < 15; i++) sim.Step(dt, inputs);
            Check(s.loot.Count == 0 && echo.items[item] == 1 && lumen.items[item] == 0, "only the winner receives the item");

            host.position = s.bossStatuePosition;
            Check(sim.TrySummonBoss(host), "host starts boss encounter");
            var boss = s.enemies.Find(e => e.kind == EnemyKind.Warden);
            party.Disconnect(11, 6, inputs);
            sim.Step(dt, inputs);
            Check(s.players.Count == 2 && party.PlayerFor(11) == -1 && s.enemies.Contains(boss), "boss survives disconnection");
            Check(Join(33, Hero.Echo, null, 7) == null && Join(33, Hero.Echo, b.payload, 7) == null, "name or active ticket cannot take over");
            var resumed = Join(33, Hero.Ember, a.payload, 8);
            Check(resumed?.playerId == 1 && s.Player(1) == echo && echo.hero == Hero.Echo && echo.items[item] == 1,
                "return restores the host's character and build");
            Check(Join(44, Hero.Echo, a.payload, 9) == null, "one active connection per ticket");
            party.Disconnect(33, 10, inputs);
            sim.DamageEnemy(boss, host, boss.hp * 2, false);
            host.position = s.portal.position;
            Check(sim.TryUsePortal(host) && s.stage == 2, "remaining players advance");
            Check(Join(44, Hero.Ember, a.payload, 11) != null && echo.pendingLevels == host.pendingLevels &&
                echo.pendingLevels > 0 && Vector3.Distance(echo.position, s.playerSpawnPosition) < 5,
                "missed levels and current world spawn restored");
            party.StoreInput(1, new InputFrame { interact = true }, message, 12, inputs);
            Check(!inputs.ContainsKey(1), "delayed input from previous world ignored");
            message.stageSerial = s.stageSerial;
            message.completedLevel = echo.completedLevel - 1;
            party.StoreInput(1, new InputFrame { choice = 0 }, message, 13, inputs);
            Check(inputs[1].choice < 0, "repeated decision cannot select a later offer");
            party.Disconnect(44, 14, inputs);
            party.Update(14 + CoopParty.ReturnSeconds, inputs);
            Check(Join(55, Hero.Echo, a.payload, 105) == null, "expired ticket rejected");
            party.Disconnect(22, 106, inputs);
            s.phase = RunPhase.Defeat;
            party.Update(107, inputs);
            Check(Join(66, Hero.Lumen, b.payload, 108) == null && s.players.Count == 1, "no rejoin after defeat");
            WorldMap.SetStage(1);
            return count;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Era
{
    // Host-only. No connection IDs, return tickets or absent heroes in the world snapshot.
    public sealed class CoopParty
    {
        public const int ReturnSeconds = 90;
        const float InputTimeout = .35f;
        readonly Simulation simulation;
        readonly Seat[] seats = new Seat[GameData.MaxPlayers];
        WorldState State => simulation.State;

        sealed class Seat
        {
            public PlayerState player;
            public int peer, level, stageSerial;
            public string ticket;
            public float expiry, lastInput, disconnectedAt;
        }

        public CoopParty(Simulation simulation) { this.simulation = simulation; }

        public int PlayerFor(int peer)
        {
            if (peer > 0)
                for (int id = 1; id < seats.Length; id++)
                    if (seats[id]?.peer == peer) return id;
            return -1;
        }

        static string NewTicket()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        // Only a private hello/welcome pair carries a ticket. Never trust a client playerId.
        public WireMessage Welcome(int peer, WireMessage hello, float now)
        {
            if (peer <= 0 || PlayerFor(peer) >= 0 || hello.kind != "hello" || hello.version != GameData.Protocol) return null;
            if (State.phase == RunPhase.Lobby && string.IsNullOrEmpty(hello.payload))
            {
                for (int id = 1; id < seats.Length; id++)
                {
                    if (seats[id] != null) continue;
                    var hero = (Hero)Math.Min(2, Math.Max(0, (int)hello.hero));
                    var player = simulation.AddPlayer(id, hello.name, hero, (Relic)Math.Min(2, Math.Max(0, (int)hello.relic)));
                    if (player == null) continue;
                    var seat = seats[id] = new Seat { player = player, peer = peer, ticket = NewTicket() };
                    return new WireMessage { kind = "welcome", playerId = id, payload = seat.ticket };
                }
            }
            else if (State.phase == RunPhase.Playing && !string.IsNullOrEmpty(hello.payload))
            {
                foreach (var seat in seats)
                {
                    if (seat == null || seat.peer != 0 || now >= seat.expiry || seat.ticket != hello.payload) continue;
                    var player = seat.player;
                    if (State.Player(player.id) != null) return null;
                    seat.peer = peer;
                    State.players.Add(player);
                    State.players.Sort((a, b) => a.id.CompareTo(b.id));
                    if (seat.stageSerial != State.stageSerial) simulation.EnterStage(player);
                    else if (player.downed)
                    {
                        player.reviveProgress = 0;
                        player.bleedout -= State.elapsed - seat.disconnectedAt;
                        if (player.bleedout <= 0) { player.eliminated = true; player.downed = false; }
                    }
                    simulation.RefreshAuras();
                    for (int level = seat.level; level < State.level; level++) simulation.GrantPlayerLevel(player);
                    return new WireMessage { kind = "welcome", playerId = player.id, payload = seat.ticket };
                }
            }
            return null;
        }

        public void Disconnect(int peer, float now, IDictionary<int, InputFrame> inputs)
        {
            int id = PlayerFor(peer);
            if (id < 0) return;
            inputs.Remove(id);
            var seat = seats[id];
            if (State.phase == RunPhase.Playing)
            {
                seat.peer = 0;
                seat.expiry = now + ReturnSeconds;
                seat.disconnectedAt = State.elapsed;
                seat.level = State.level;
                seat.stageSerial = State.stageSerial;
            }
            else seats[id] = null;
            // Preserve the results screen if a companion exits after victory or defeat.
            if (State.phase != RunPhase.Lobby && State.phase != RunPhase.Playing) return;
            State.players.Remove(seat.player);
            simulation.ResetReadiness();
            simulation.RefreshAuras();
        }

        public void StoreInput(int id, InputFrame next, WireMessage message, float now, IDictionary<int, InputFrame> inputs)
        {
            if (id < 1 || id >= seats.Length || seats[id] == null || seats[id].peer <= 0 ||
                State.phase != RunPhase.Playing || message.stageSerial != State.stageSerial) return;
            var seat = seats[id];
            seat.lastInput = now;
            if (message.completedLevel != seat.player.completedLevel || message.upgradeStage != seat.player.upgradeStage)
                next.choice = -1;
            if (inputs.TryGetValue(id, out var old))
            {
                next.jump |= old.jump; next.dash |= old.dash; next.primary |= old.primary;
                next.secondary |= old.secondary; next.relic |= old.relic; next.interact |= old.interact;
                if (next.choice < 0) next.choice = old.choice;
            }
            inputs[id] = next;
        }

        public void Update(float now, IDictionary<int, InputFrame> inputs)
        {
            bool ended = State.phase == RunPhase.Victory || State.phase == RunPhase.Defeat;
            for (int id = 1; id < seats.Length; id++)
            {
                var seat = seats[id];
                if (seat == null) continue;
                if (ended) seat.ticket = null;
                if (seat.peer == 0 && (ended || now >= seat.expiry)) seats[id] = null;
                if (ended || now - seat.lastInput >= InputTimeout) inputs.Remove(id);
            }
        }

        public void SendSnapshot(CoopTransport transport, string json)
        {
            foreach (var seat in seats)
                if (seat != null && seat.peer > 0) transport.SendTo(seat.peer, json, true);
        }
    }
}

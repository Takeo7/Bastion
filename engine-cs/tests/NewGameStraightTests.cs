using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bastion.Net;
using Newtonsoft.Json.Linq;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// 0.14.18 (nota 14 del 28/11, cuadro 202): «Nueva partida» goes straight into the first node, without «Elegir soldados»
    /// nor «Partir» (Runs.Begin, NewCampaignMessage.Straight); alone, always one soldier (two before); of two, one each, as
    /// before. A partner who comes once it is under way, with no half of a squad of one to be handed, has one of theirs in it.
    /// </summary>
    public class NewGameStraightTests
    {
        private static RunNode At(CampaignState c) => RunMap.Node(c.Run!, c.Run!.At!)!;

        private static List<Unit> Out(GameState s) => s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null).ToList();

        [Fact(DisplayName = "nota 14: alone, out at once with one soldier, at the row-1 node with the most ways on, a fight")]
        public void AloneOneSoldierStraightIn()
        {
            foreach (var seed in Enumerable.Range(1, 12))
            {
                var c = Campaign.CreateRunsCampaign(Zero, new Rng(seed));
                Assert.True(Runs.Begin(c, Zero, new Rng(seed + 50)));
                Assert.Single(c.Run!.Squad);
                Assert.Equal((RunPhases.Fight, 1), (c.Run.Phase, At(c).Row));
                var row1 = c.Run.Nodes.Where((n) => n.Row == 1).ToList();
                Assert.Equal(row1.Max((n) => n.Next.Count), At(c).Next.Count);
                Assert.Equal(row1.Where((n) => n.Next.Count == At(c).Next.Count).Min((n) => n.Col), At(c).Col);
                // The rest of the four at home.
                Assert.Equal(4, c.Soldiers.Count((s) => s.Alive));
                var s0 = new EngineCampaignRules().LaunchMission(c, new Rng(seed))!.Value.state;
                Assert.Single(Out(s0));
                // Begun already: nothing more.
                Assert.False(Runs.Begin(c, Zero, new Rng(1)));
            }
        }

        [Fact(DisplayName = "nota 14: of two, one each, as before")]
        public void OfTwoOneEach()
        {
            var c = Campaign.CreateRunsCampaign(Both, new Rng(3));
            Assert.True(Runs.Begin(c, Both, new Rng(4)));
            Assert.Equal(new[] { 0, 1 }, c.Run!.Squad.Select((id) => c.Soldiers.Single((s) => s.Id == id).Owner).OrderBy((o) => o));
            var s = new EngineCampaignRules().LaunchMission(c, new Rng(5))!.Value.state;
            Assert.Equal(new int?[] { 0, 1 }, Out(s).Select((u) => u.Owner).OrderBy((o) => o));
        }

        [Fact(DisplayName = "nota 14: a partner who comes once it is under way has one of theirs in the squad, from its next fight")]
        public void APartnerLateJoinsIt()
        {
            var c = Campaign.CreateRunsCampaign(Zero, new Rng(3));
            Assert.True(Runs.Begin(c, Zero, new Rng(4)));
            Campaign.AddPlayer(c, 1, new Rng(5));
            Assert.Equal(2, c.Run!.Squad.Count);
            var theirs = c.Run.Squad.Select((id) => c.Soldiers.Single((s) => s.Id == id)).Single((s) => s.Owner == 1);
            Assert.Equal(Runs.MaxHp(theirs), c.Run.Hp[theirs.Id]);
            // Nothing to hand over: one of their own is in it.
            Assert.Equal(0, Runs.HandOver(c, 1, Both));
            Assert.Null(c.Run.Hands);
        }

        // ------------------------------------------------------------- the room

        /// <summary>A room with the engine's rules and campaign on a save of its own (NetEngineCampaignTests' Host).</summary>
        private sealed class Host : IDisposable
        {
            private readonly string dir = Path.Combine(Path.GetTempPath(), "bastion-nueva-partida-" + Guid.NewGuid().ToString("N"));
            public readonly Room Room;
            private int peers;

            public Host()
            {
                var rules = new EngineCampaignRules();
                Room = new Room(new SaveStore(Path.Combine(dir, "save.json"), null, rules), new EngineRules(), "1.0.0", null, new FakeClock(), new Rng(11), null, rules);
            }

            public CampaignState Saved() => new SaveStore(Path.Combine(dir, "save.json"), null, new EngineCampaignRules()).Load()!.Campaign!;

            public MemoryEnd Join(string name)
            {
                var (player, host) = MemoryEnd.Pair("jugador", $"10.0.0.{++peers}:5000");
                Room.Connect(host);
                Room.Pump();
                Say(player, new { t = "hello", name, version = "1.0.0" });
                return player;
            }

            public void Say(MemoryEnd player, object message)
            {
                player.Send(JObject.FromObject(message).ToString());
                Room.Pump();
            }

            public void Dispose()
            {
                try
                {
                    Directory.Delete(dir, true);
                }
                catch (Exception)
                {
                    /* a temporary folder */
                }
            }
        }

        [Fact(DisplayName = "nota 14: the room's new game, straight, is in the first node's fight; without it, in the base as before")]
        public void TheRoomGoesStraightIn()
        {
            using (var host = new Host())
            {
                var ana = host.Join("Ana");
                host.Say(ana, new { t = "newCampaign", straight = true });
                Assert.Equal("mission", host.Room.Summary().phase);
                var c = host.Saved();
                Assert.Equal((RunPhases.Fight, 1), (c.Run!.Phase, c.Run.Squad.Count));
                Assert.NotEmpty(ana.Take("snapshot"));
            }
            using (var host = new Host())
            {
                var ana = host.Join("Ana");
                var pepe = host.Join("Pepe");
                host.Say(ana, new { t = "newCampaign", straight = true });
                Assert.Equal("mission", host.Room.Summary().phase);
                Assert.Equal(2, host.Saved().Run!.Squad.Count);
            }
            using (var host = new Host())
            {
                var ana = host.Join("Ana");
                host.Say(ana, new { t = "newCampaign" });
                Assert.Equal("base", host.Room.Summary().phase);
                Assert.Null(host.Saved().Run);
            }
        }
    }
}

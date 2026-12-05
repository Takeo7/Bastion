using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Bastion.Net;
using Xunit;
using Xunit.Abstractions;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// La Lata near the squad on an expedition's normal node (Gameplay, 16/11; GenOptions.EvacNear, Mapgen.NearWalk), some 30
    /// steps (Arturo, 17/11); since N19 (Arturo, 5/12), where the squad comes in (GenOptions.EvacAtEntry, Mapgen.EntryWalk;
    /// RunLataArrivalTests). Measured on every place; and MissionBot's Saqueo on each, with knives only (BASTION_BANCO=1).
    /// </summary>
    public class RunNearEvacTests
    {
        private readonly ITestOutputHelper output;

        public RunNearEvacTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Steps on foot on the ground (every way, as the generator counts them) from the squad to La Lata's nearest tile; -1 if none.</summary>
        public static int Walk(GameState s)
        {
            var steps = Enumerable.Repeat(-1, s.Width * s.Height).ToArray();
            var queue = new Queue<int>();
            foreach (var u in s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null))
            {
                var i = u.Pos.Y * s.Width + u.Pos.X;
                if (steps[i] >= 0) continue;
                steps[i] = 0;
                queue.Enqueue(i);
            }
            var zone = new HashSet<int>(s.Mission.EvacZone.Select((z) => (int)z.Y * s.Width + (int)z.X));
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                if (zone.Contains(i)) return steps[i];
                int x = i % s.Width, y = i / s.Width;
                foreach (var d in Grid.Dirs8)
                {
                    if (Paths.StepCost(s, x, y, d.X, d.Y) == null) continue;
                    var j = (y + d.Y) * s.Width + x + d.X;
                    if (steps[j] >= 0) continue;
                    steps[j] = steps[i] + 1;
                    queue.Enqueue(j);
                }
            }
            return -1;
        }

        /// <summary>The places a normal node is drawn in, with map seeds that give each (a town or a city by its seed: Places.OldTownSeed).</summary>
        public static readonly IReadOnlyList<(string Site, int[] Seeds)> Sites = new[]
        {
            (Places.Town, new[] { 0, 1, 2, 6, 7, 8, 12, 13 }),
            (Places.City, new[] { 3, 4, 5, 9, 10, 11, 15, 16 }),
            (Places.Estate, new[] { 101, 102, 103, 104, 105, 106, 107, 108 }),
            (Places.Factory, new[] { 201, 202, 203, 204, 205, 206, 207, 208 }),
            (Places.Roadside, new[] { 301, 302, 303, 304, 305, 306, 307, 308 }),
            (Places.Country, new[] { 401, 402, 403, 404, 405, 406, 407, 408 }),
        };

        [Fact]
        public void LaLataAtTheEntryOnANormalNode()
        {
            var all = new List<int>();
            foreach (var (site, seeds) in Sites)
            {
                var walks = new List<int>();
                foreach (var seed in seeds)
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    Assert.Equal(MissionKinds.Scavenge, s.Mission.Kind);
                    Assert.NotEmpty(s.Mission.EvacZone);
                    // Its bus parked by it.
                    Assert.True(s.Mission.EvacBus != null && s.Mission.EvacBus.Tiles.Count > 0, $"{site} {seed}: no bus");
                    var w = Walk(s);
                    Assert.True(w >= 0, $"{site} {seed}: La Lata out of reach");
                    walks.Add(w);
                }
                all.AddRange(walks);
                output.WriteLine($"{site}: {string.Join(", ", walks)} (media {walks.Average():0.#})");
            }
            // Most a few steps off; where nothing fits so near, near as before (Mapgen.NearWalk).
            Assert.True(all.Count((w) => w <= Mapgen.EntryWalk[1] + 6) >= all.Count * 3 / 4, string.Join(", ", all));
            Assert.All(all, (w) => Assert.True(w <= Mapgen.NearWalk[1] + 12, string.Join(", ", all)));
        }

        // ----------------------------------------------------------- the bots' bench

        /// <summary>A mission played by MissionBot for the one seat, as Networking's bench does it (NetRunMissionBotTests.Play).</summary>
        private static (int Orders, int Refused) Play(GameState state, int seed)
        {
            var rng = new Rng(seed * 7919 + 13);
            int orders = 0, refused = 0, idle = 0;
            while (state.Outcome == null && orders < 3000 && idle < 3)
            {
                var cmd = MissionBot.Next(state, 0, Zero);
                if (cmd != null)
                {
                    orders++;
                    if (Rules.ExecuteCommand(state, cmd, 0, Zero, rng).Ok) idle = 0;
                    else
                    {
                        refused++;
                        idle++;
                    }
                }
                else idle++;
            }
            return (orders, refused);
        }

        /// <summary>
        /// MissionBot's Saqueo on each place, with the knife the campaign starts with: how many it wins of 8, and La Lata's walk
        /// (BASTION_BANCO=1: a few minutes; numbers for Gameplay and Arturo, not a rule).
        /// </summary>
        [Fact]
        public void TheBotsSaqueoOnEachPlace()
        {
            if (Environment.GetEnvironmentVariable("BASTION_BANCO") != "1") return;
            var places = Sites.Concat(new[] { (Places.Hospital, new[] { 501, 502, 503, 504, 505, 506, 507, 508 }) }).ToList();
            foreach (var (site, seeds) in places)
            {
                var won = 0;
                var walks = new List<int>();
                var ends = new List<string>();
                for (var k = 0; k < seeds.Length; k++)
                {
                    var seed = seeds[k];
                    var (_, s) = LaunchAt(NodeKinds.Normal, k + 1, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    walks.Add(Walk(s));
                    var played = Play(s, seed);
                    Assert.Equal(0, played.Refused);
                    if (s.Outcome == Outcomes.Victory) won++;
                    ends.Add($"{s.Outcome ?? "-"}/{s.OutcomeReason ?? "-"} t{s.Turn}");
                }
                output.WriteLine($"{site}: {won} de {seeds.Length}; La Lata a {string.Join(", ", walks)} (media {walks.Average():0.#}); {string.Join("; ", ends)}");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Bastion.Engine;
using Xunit;
using Xunit.Abstractions;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// RunMap.CountryHouses (0.14.32, Arturo 7/12: a country fight's icon, a weather vane with a house standing and a flower
    /// without) against the map really generated for the node, laid out as RunFights.Launch asks for it: a house standing is
    /// a home's rooms (MissionLayout.Homes: the farmhouse, the cabin left whole; GameState.Homes once launched). A ruin's
    /// tiles (MissionLayout.Ruins: a farmhouse's ruins, a cabin in ruins) are no house. The barn only ever stands beside the
    /// farmhouse.
    /// </summary>
    public class RunCountryHousesTests
    {
        private const int Seeds = 200;

        /// <summary>A node kind of each layout Launch asks for: indoor (a Saqueo's, a Rescate's), open, and with the camp.</summary>
        private static readonly string[] Kinds = { NodeKinds.Normal, NodeKinds.Rescue, NodeKinds.Elimination, NodeKinds.Sabotage, NodeKinds.Raiders, NodeKinds.Evacuation };

        private readonly ITestOutputHelper output;

        public RunCountryHousesTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>The node's map as Launch's first try lays it out (Setup.CreateMission's MissionLayout, same options).</summary>
        internal static MissionLayout Generated(RunNode n)
        {
            var kind = Runs.MissionKindOf(n.Kind);
            var near = n.Kind == NodeKinds.Normal || n.Kind == NodeKinds.Split || n.Kind == NodeKinds.Raiders || n.Kind == NodeKinds.Evacuation || n.Kind == NodeKinds.Charges;
            var entry = n.Kind != NodeKinds.Crossing && n.Kind != NodeKinds.Split;
            return Setup.MissionLayout(RunMap.MapOf(n)!, kind, new List<int> { 4, 4, 3 }, false, false, false, kind == MissionKinds.Sabotage ? Runs.AlarmOf(n) : null,
                near, n.Kind == NodeKinds.Raiders, true, entry);
        }

        internal static bool Houses(List<HomeSite>? homes) => (homes?.Count ?? 0) > 0;

        private static RunNode Node(string kind, int seed) => new RunNode { Kind = kind, Site = Places.Country, Seed = seed };

        [Fact]
        public void MatchesTheGeneratedMap()
        {
            int with = 0, ruinsOnly = 0, without = 0, wrong = 0;
            var gen = new Stopwatch();
            var probe = new Stopwatch();
            var cached = new Stopwatch();
            var misses = new List<string>();
            var shapes = new SortedDictionary<string, int>();
            foreach (var kind in Kinds)
            {
                for (var k = 0; k < Seeds; k++)
                {
                    // Seeds as RunMap gives them, and negative ones too.
                    var seed = unchecked((int)((uint)k * 2654435761u));
                    var n = Node(kind, seed);
                    gen.Start();
                    var layout = Generated(n);
                    gen.Stop();
                    var real = Houses(layout.Homes);
                    var homes = layout.Homes?.Count ?? 0;
                    var ruined = (layout.Ruins?.Count ?? 0) > 0;
                    shapes[$"{homes} homes{(ruined ? " + ruins" : "")}"] = shapes.TryGetValue($"{homes} homes{(ruined ? " + ruins" : "")}", out var m) ? m + 1 : 1;
                    probe.Start();
                    var said = RunMap.CountryHouses(n);
                    probe.Stop();
                    cached.Start();
                    Assert.Equal(said, RunMap.CountryHouses(n));
                    cached.Stop();
                    if (real) with++;
                    else if (ruined) ruinsOnly++;
                    else without++;
                    if (said != real)
                    {
                        wrong++;
                        misses.Add($"{kind} {seed}: said {said}, map {real}");
                    }
                }
            }
            var total = Kinds.Length * Seeds;
            output.WriteLine($"{total} maps: {with} with a house standing, {ruinsOnly} with ruins only, {without} with neither, {wrong} wrong; full map {gen.Elapsed.TotalMilliseconds / total:F2} ms, CountryHouses {probe.Elapsed.TotalMilliseconds * 1000 / total:F0} µs the first time, {cached.Elapsed.TotalMilliseconds * 1000 / total:F1} µs after");
            output.WriteLine(string.Join(", ", shapes.Select((e) => $"{e.Key}: {e.Value}")));
            foreach (var m in misses.Take(20)) output.WriteLine(m);
            Assert.Empty(misses);
            Assert.True(with > 0);
            Assert.True(ruinsOnly > 0);
        }

        [Fact]
        public void FalseOffTheCountry()
        {
            Assert.False(RunMap.CountryHouses(new RunNode { Kind = NodeKinds.Normal, Site = Places.Camping, Seed = 5 }));
            Assert.False(RunMap.CountryHouses(new RunNode { Kind = NodeKinds.Normal, Site = Places.Country, Seed = null }));
            Assert.False(RunMap.CountryHouses(new RunNode { Kind = NodeKinds.Trade, Site = Places.Country, Seed = 5 }));
        }

        /// <summary>
        /// Launch played for real at a country node (RunsHelpers.LaunchAt): the map it settles on (its id carries its seed)
        /// against the node's own, and the houses on it against CountryHouses. A retry (MapRetries) plays another seed's map.
        /// </summary>
        [Fact]
        public void LaunchedMaps()
        {
            int launches = 0, retried = 0, wrong = 0;
            var lines = new List<string>();
            foreach (var kind in new[] { NodeKinds.Normal, NodeKinds.Elimination, NodeKinds.Rescue, NodeKinds.Raiders, NodeKinds.Evacuation })
            {
                for (var k = 0; k < 24; k++)
                {
                    var seed = 1000 + k * 37;
                    RunNode? at = null;
                    var (_, s) = RunsHelpers.LaunchAt(kind, 1 + k, null, (n) =>
                    {
                        n.Site = Places.Country;
                        n.Seed = seed;
                        at = n;
                    });
                    launches++;
                    var again = s.MapId != $"gen-{Biomes.Wilds}-{seed}";
                    if (again) retried++;
                    var real = Houses(s.Homes);
                    if (RunMap.CountryHouses(at!) != real)
                    {
                        wrong++;
                        lines.Add($"{kind} {seed}: map {s.MapId}, houses {real}");
                    }
                }
            }
            output.WriteLine($"{launches} launches: {retried} on a retry's map, {wrong} wrong");
            foreach (var l in lines) output.WriteLine(l);
            Assert.Equal(0, wrong);
        }
    }
}

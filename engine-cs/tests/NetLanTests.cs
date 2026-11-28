using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Net;
using Xunit;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Games on the local network (Net/LanBeacon.cs) and the host's addresses (Net/HostAddresses.cs). On a free UDP port,
    /// not 41390: a test must not show a game in the list of an app that is open.
    /// </summary>
    public class NetLanTests
    {
        private static int FreeUdpPort()
        {
            using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
        }

        /// <summary>
        /// Waits for what is heard. The ceiling is only reached when nothing comes: with the whole suite running, the
        /// threads that listen and announce can wait seconds for their turn (5 s fell short on 23/11).
        /// </summary>
        private static async Task<IReadOnlyList<LanGame>> Heard(TaskCompletionSource<IReadOnlyList<LanGame>> heard)
        {
            var done = await Task.WhenAny(heard.Task, Task.Delay(60000));
            Assert.True(done == heard.Task, "nothing heard in 60 s");
            return await heard.Task;
        }

        [Fact]
        public async Task AnAnnouncedGameIsHeard()
        {
            int udp = FreeUdpPort();
            var heard = new TaskCompletionSource<IReadOnlyList<LanGame>>();
            using var listen = LanBeacon.Listen((games) => { if (games.Count > 0) heard.TrySetResult(games); }, null, udp);
            using var announce = LanBeacon.Announce(3999, "mac-de-arturo", "1.0.0", () => (new[] { "Arturo", "Ana" }, "mission"), udp);
            var game = (await Heard(heard)).Single();
            Assert.Equal("Arturo", game.Name);
            Assert.EndsWith(":3999", game.Address);
            Assert.Equal(new[] { "Arturo", "Ana" }, game.Players);
            Assert.Equal("mission", game.Phase);
            Assert.Equal("1.0.0", game.Version);
        }

        [Fact]
        public async Task TheAppsOwnGameIsLeftOut()
        {
            int udp = FreeUdpPort();
            var lists = new List<IReadOnlyList<LanGame>>();
            using var listen = LanBeacon.Listen((games) => { lock (lists) lists.Add(games); }, (port) => port == 3999, udp);
            using var announce = LanBeacon.Announce(3999, "mac-de-arturo", "1.0.0", () => (Array.Empty<string>(), "lobby"), udp);
            await Task.Delay(1500);
            lock (lists) Assert.All(lists, (games) => Assert.Empty(games));
        }

        [Fact]
        public void AnAnnouncementSaysNoKey()
        {
            // Since the 0.14.17 (Arturo, 28/11: «Todo en local») the room asks none.
            var beacon = Encoding.UTF8.GetString(LanBeacon.Beacon(3999, "mac-de-arturo", "1.0.0", new[] { "Arturo" }, "lobby"));
            Assert.DoesNotContain("key", beacon);
            Assert.Equal("192.168.1.20:3999", LanBeacon.Read(Encoding.UTF8.GetBytes(beacon), IPAddress.Parse("192.168.1.20"))!.Address);
        }

        [Fact]
        public async Task AnnouncingSaysAfterEachRoundWhetherItWentOut()
        {
            // For the room's notice (NetLink.HostNotice): a Mac without «Red local» sends it nowhere. Here, whatever this
            // machine's networks let through: each round says.
            int udp = FreeUdpPort();
            int rounds = 0;
            using (LanBeacon.Announce(3999, "mac-de-arturo", "1.0.0", () => (new[] { "Arturo" }, "lobby"), udp, (_) => Interlocked.Increment(ref rounds)))
                await Wait.Until(() => Volatile.Read(ref rounds) >= 2, ms: 6000);
        }

        [Fact]
        public void WithoutPlayersTheComputerNamesTheGame()
        {
            var game = LanBeacon.Read(Encoding.UTF8.GetBytes("{\"game\":\"bastion-tcp\",\"port\":3000,\"name\":\"mac-de-arturo\",\"players\":[],\"phase\":\"lobby\"}"), IPAddress.Parse("192.168.1.20"));
            Assert.NotNull(game);
            Assert.Equal("mac-de-arturo", game!.Name);
            Assert.Equal("192.168.1.20:3000", game.Address);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("{\"game\":\"other\",\"port\":3000}")]
        // The TypeScript app's (lan.ts): over WebSocket, it can't be joined from here.
        [InlineData("{\"game\":\"bastion\",\"port\":3000,\"name\":\"mac-de-arturo\",\"players\":[],\"phase\":\"lobby\"}")]
        [InlineData("{\"game\":\"bastion-tcp\",\"port\":\"3000\"}")]
        [InlineData("{\"game\":\"bastion-tcp\",\"port\":70000}")]
        [InlineData("{\"game\":\"bastion-tcp\",\"port\":0}")]
        // Once these threw, and listening stopped until the app was opened again.
        [InlineData("{\"game\":{\"a\":1},\"port\":3000}")]
        [InlineData("{\"game\":[\"bastion-tcp\"],\"port\":3000}")]
        [InlineData("{\"game\":\"bastion-tcp\",\"port\":123456789012345678901234567890}")]
        [InlineData("[1,2,3]")]
        public void AnythingElseOnThePortIsIgnored(string text)
        {
            Assert.Null(LanBeacon.Read(Encoding.UTF8.GetBytes(text), IPAddress.Loopback));
        }

        [Fact]
        public async Task AStrangePacketDoesNotStopTheListening()
        {
            // A packet of another program, or one made by hand, then a game: the game is heard. All three from one socket,
            // in that order, to the listening one, bound before Listen returns: they wait there, in order, for however long
            // the listening thread takes to start, and no timer of Announce comes into it.
            int udp = FreeUdpPort();
            var heard = new TaskCompletionSource<IReadOnlyList<LanGame>>();
            using var listen = LanBeacon.Listen((games) => { if (games.Count > 0) heard.TrySetResult(games); }, null, udp);
            using (var other = new UdpClient(AddressFamily.InterNetwork))
            {
                foreach (var text in new[] { "{\"game\":{\"a\":1},\"port\":3000}", "{\"game\":\"bastion-tcp\",\"port\":123456789012345678901234567890}", "{\"game\":\"bastion-tcp\",\"port\":3999,\"name\":\"Arturo\",\"players\":[\"Arturo\"],\"phase\":\"lobby\",\"version\":\"1.0.0\"}" })
                {
                    var data = Encoding.UTF8.GetBytes(text);
                    await other.SendAsync(data, data.Length, new IPEndPoint(IPAddress.Loopback, udp));
                }
            }
            var game = (await Heard(heard)).Single();
            Assert.Equal("Arturo", game.Name);
            Assert.EndsWith(":3999", game.Address);
        }

        [Fact]
        public void NamesAndListsAreCut()
        {
            var game = LanBeacon.Read(Encoding.UTF8.GetBytes("{\"game\":\"bastion-tcp\",\"port\":3000,\"name\":\"" + new string('x', 80) + "\",\"players\":[\"a\",\"b\",\"c\"],\"phase\":\"" + new string('p', 40) + "\"}"), IPAddress.Loopback);
            Assert.Equal(32, game!.Name.Length);
            Assert.Equal(2, game.Players.Count);
            Assert.Equal(16, game.Phase.Length);
        }

        [Theory]
        [InlineData("192.168.1.20", true)]
        [InlineData("10.4.0.9", true)]
        [InlineData("172.31.255.1", true)]
        [InlineData("169.254.3.4", true)]
        [InlineData("127.0.0.1", true)]
        [InlineData("::1", true)]
        [InlineData("fe80::1", true)]
        [InlineData("172.32.0.1", false)]
        [InlineData("100.116.6.72", false)]
        [InlineData("83.45.12.7", false)]
        [InlineData("fd7a:115c:a1e0::1", false)]
        [InlineData("::ffff:83.45.12.7", false)]
        [InlineData("::ffff:192.168.1.20", true)]
        public void TheHouseIsThePrivateNetworks(string address, bool home)
        {
            Assert.Equal(home, HostAddresses.IsHome(IPAddress.Parse(address)));
        }

        [Fact]
        public void TailscalesRangeIsATunnelWhateverItsName()
        {
            Assert.True(HostAddresses.IsShared(IPAddress.Parse("100.116.6.72")));
            Assert.False(HostAddresses.IsShared(IPAddress.Parse("100.20.0.1")));
            Assert.False(Net("en5", "100.116.6.72", "255.255.255.255").Home);
        }

        private static LocalNetwork Net(string name, string address, string mask, bool tunnel = false)
        {
            return new LocalNetwork { Interface = name, Address = IPAddress.Parse(address), Mask = IPAddress.Parse(mask), Tunnel = tunnel || HostAddresses.IsShared(IPAddress.Parse(address)) };
        }

        [Fact]
        public void ATunnelOnTheWayIsSeenByTheRoute()
        {
            // Contract 0.14.17 §3, cause 1: a VPN or Tailscale that takes the house's traffic.
            var home = Net("en0", "192.168.1.30", "255.255.255.0");
            var networks = new[] { home, Net("utun4", "100.101.1.2", "255.255.255.255") };
            var target = IPAddress.Parse("192.168.1.20");
            Assert.False(HostAddresses.TunnelOnTheWay(target, IPAddress.Parse("192.168.1.30"), networks));
            Assert.True(HostAddresses.TunnelOnTheWay(target, IPAddress.Parse("100.101.1.2"), networks));
            // From an address that is no network of this machine's (a VPN's not listed): not the way to the house.
            Assert.True(HostAddresses.TunnelOnTheWay(target, IPAddress.Parse("10.8.0.2"), networks));
            Assert.False(HostAddresses.TunnelOnTheWay(target, null, networks));
            // Not on any network of this machine's: the route can't say.
            Assert.False(HostAddresses.TunnelOnTheWay(IPAddress.Parse("192.168.0.5"), IPAddress.Parse("192.168.1.30"), networks));
            // Cable and wifi on the same network: either is the house.
            var both = new[] { home, Net("en7", "192.168.1.31", "255.255.255.0") };
            Assert.False(HostAddresses.TunnelOnTheWay(target, IPAddress.Parse("192.168.1.31"), both));
            Assert.True(HostAddresses.TunnelUp(networks));
            Assert.False(HostAddresses.TunnelUp(both));
        }

        [Fact]
        public void TheHostSeesATunnelOverItsOwnNetwork()
        {
            var networks = new[] { Net("en0", "192.168.1.30", "255.255.255.0"), Net("utun4", "100.101.1.2", "255.255.255.255") };
            Assert.True(HostAddresses.TunnelOverHome(networks, (_) => IPAddress.Parse("100.101.1.2")));
            Assert.False(HostAddresses.TunnelOverHome(networks, (_) => IPAddress.Parse("192.168.1.30")));
        }

        [Fact]
        public void WithOnlyATunnelThereIsNoHome()
        {
            Assert.True(HostAddresses.NoHome(new[] { Net("utun4", "100.101.1.2", "255.255.255.255") }));
            Assert.True(HostAddresses.NoHome(new LocalNetwork[0]));
            Assert.False(HostAddresses.NoHome(new[] { Net("en0", "192.168.1.30", "255.255.255.0") }));
        }

        [Fact]
        public void TheSweepAsksTheSlash24AroundAtMost()
        {
            var house = HostAddresses.SweepTargets(new[] { Net("en0", "192.168.1.30", "255.255.255.0") });
            Assert.Equal(253, house.Count);
            Assert.DoesNotContain(IPAddress.Parse("192.168.1.30"), house);
            Assert.DoesNotContain(IPAddress.Parse("192.168.1.0"), house);
            Assert.DoesNotContain(IPAddress.Parse("192.168.1.255"), house);
            Assert.Equal(IPAddress.Parse("192.168.1.1"), house[0]);
            // A big network: the /24 around this machine alone.
            var big = HostAddresses.SweepTargets(new[] { Net("en0", "10.1.2.3", "255.0.0.0") });
            Assert.Equal(253, big.Count);
            Assert.All(big, (a) => Assert.StartsWith("10.1.2.", a.ToString()));
            Assert.Equal(253, HostAddresses.SweepTargets(new[] { Net("en0", "169.254.7.9", "255.255.0.0") }).Count);
            // Cable and wifi on one network, once; a tunnel, a /30's other end, and a /32, as they are.
            Assert.Equal(252, HostAddresses.SweepTargets(new[] { Net("en0", "192.168.1.30", "255.255.255.0"), Net("en7", "192.168.1.31", "255.255.255.0") }).Count);
            Assert.Empty(HostAddresses.SweepTargets(new[] { Net("utun4", "100.101.1.2", "255.255.255.255"), Net("utun5", "10.8.0.2", "255.255.255.0", tunnel: true) }));
            Assert.Equal(new[] { IPAddress.Parse("192.168.5.2") }, HostAddresses.SweepTargets(new[] { Net("en0", "192.168.5.1", "255.255.255.252") }));
            Assert.Empty(HostAddresses.SweepTargets(new[] { Net("en0", "192.168.5.1", "255.255.255.255") }));
        }

        [Fact]
        public void TheDefaultRoutesAddressGoesFirst()
        {
            var list = HostAddresses.List();
            var main = HostAddresses.Outbound();
            Assert.All(list, (h) => Assert.False(h.Address.StartsWith("127.")));
            if (main != null && list.Any((h) => h.Address == main)) Assert.Equal(main, list[0].Address);
        }
    }
}

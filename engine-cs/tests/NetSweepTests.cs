using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Net;
using Xunit;
using Xunit.Abstractions;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Finding a game by asking each address (LanSweep; cuadro 199, Arturo 28/11: «Sí, buscar en la red»): a room answers
    /// `who` with what its beacon says. On this machine only: the house's network is not for the tests (macOS would ask).
    /// Alone, after the rest (TimeBudgets): each address has ConnectMs, and with every test at once a connection to this
    /// machine took longer (Producto's clean copy, 28/11).
    /// </summary>
    [Collection(TimeBudgets.Name)]
    public class NetSweepTests
    {
        private readonly ITestOutputHelper output;

        public NetSweepTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public async Task TheSweepFindsTheRoomAndTellsTheRestApart()
        {
            var dir = Path.Combine(Path.GetTempPath(), "bastion-busqueda-" + Guid.NewGuid().ToString("N"));
            // Held but not listening: a refusal (NetTcpTests: a port only «freed» may be anyone's).
            using var shut = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            shut.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            // Takes the connection and says nothing: another program on the port.
            var mute = new TcpListener(IPAddress.Loopback, 0);
            mute.Start();
            try
            {
                var room = new Room(new SaveStore(Path.Combine(dir, "save.json")), new FakeRules(), "1.0.0");
                using var host = RoomHost.StartFree(room, 0, 1, IPAddress.Loopback);
                var (ana, end) = MemoryEnd.Pair("Ana", "127.0.0.1:6000");
                room.Connect(end);
                ana.Send("{\"t\":\"hello\",\"name\":\"Ana\",\"version\":\"1.0.0\"}");
                await Wait.Until(() => room.Summary().players.Count == 1, ms: 5000);
                var targets = new[]
                {
                    new IPEndPoint(IPAddress.Loopback, host.Port),
                    new IPEndPoint(IPAddress.Loopback, ((IPEndPoint)shut.LocalEndPoint!).Port),
                    new IPEndPoint(IPAddress.Loopback, ((IPEndPoint)mute.LocalEndpoint).Port),
                };
                var told = new List<LanGame>();
                var result = await LanSweep.Run(targets, CancellationToken.None, (g) => { lock (told) told.Add(g); });
                output.WriteLine(result.ToString());
                var game = Assert.Single(result.Games);
                Assert.Equal("Ana", game.Name);
                Assert.Equal($"127.0.0.1:{host.Port}", game.Address);
                Assert.Equal(new[] { "Ana" }, game.Players);
                Assert.Equal("lobby", game.Phase);
                Assert.Equal("1.0.0", game.Version);
                Assert.True(game.Swept);
                lock (told) Assert.Single(told);
                // The other two are no game, whichever way they count: the port held but not listening is refused, or on
                // macOS no answer at all (NetTcpTests); the one that says nothing is «otras», or, with the machine busy and
                // the connection slower than ConnectMs, no answer too (Producto's clean copy, 28/11).
                Assert.Equal((3, 2, 0), (result.Asked, result.Refused + result.Silent + result.Strange, result.NoRoute));
                Assert.False(result.Blocked);
                // Ana is still in, alone.
                Assert.Equal(new[] { "Ana" }, room.Summary().players);
            }
            finally
            {
                mute.Stop();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public async Task EveryAddressWithNoWayIsAnAppThatMayNotLook()
        {
            // A Mac, an iPhone or an iPad without «Red local»: no route, at once, to every address.
            var targets = Enumerable.Range(1, 20).Select((i) => new IPEndPoint(IPAddress.Parse($"192.168.1.{i}"), RoomHost.FirstPort)).ToList();
            var result = await LanSweep.Run(targets, CancellationToken.None, open: (_, _) => throw new SocketException((int)SocketError.HostUnreachable));
            Assert.Equal(20, result.NoRoute);
            Assert.True(result.Blocked);
            // One machine that answers (the router refuses the port): it may.
            var router = await LanSweep.Run(targets, CancellationToken.None, open: (at, _) => at.Address.Equals(IPAddress.Parse("192.168.1.1"))
                ? throw new SocketException((int)SocketError.ConnectionRefused) : throw new SocketException((int)SocketError.HostUnreachable));
            Assert.False(router.Blocked);
        }

        /// <summary>
        /// What a house's sweep takes (Producto, 0.14.17: «Mide lo que tarda»): 253 addresses, one game, a few machines that
        /// refuse, and the rest nobody (ConnectMs each). Measured here with connections made up to behave so; between two
        /// real machines, red.log says it on each sweep («[lan] búsqueda: … en N s»).
        /// </summary>
        [Collection(TimeBudgets.Name)]
        public class Alone
        {
            private readonly ITestOutputHelper output;

            public Alone(ITestOutputHelper output)
            {
                this.output = output;
            }

            [Fact]
            public async Task AHousesSweepTakesFourRoundsAtMost()
            {
                var targets = Enumerable.Range(1, 254).Where((i) => i != 30).Select((i) => new IPEndPoint(IPAddress.Parse($"192.168.1.{i}"), RoomHost.FirstPort)).ToList();
                var here = Frame.Encode(Json.Write(new HereMessage { Name = "Ana", Players = new List<string> { "Ana" }, Phase = "lobby", Version = "1.0.0" }));
                long foundAt = -1;
                var watch = Stopwatch.StartNew();
                var result = await LanSweep.Run(targets, CancellationToken.None, (_) => Interlocked.CompareExchange(ref foundAt, watch.ElapsedMilliseconds, -1), async (at, cancel) =>
                {
                    var last = at.Address.GetAddressBytes()[3];
                    if (last == 147) return new Answering(here);
                    if (last == 1 || last == 12 || last == 60) throw new SocketException((int)SocketError.ConnectionRefused);
                    await Task.Delay(LanSweep.ConnectMs, cancel);
                    throw new TimeoutException();
                });
                output.WriteLine($"{result} · la partida, a los {foundAt} ms");
                Assert.Single(result.Games);
                Assert.Equal((253, 3, 249), (result.Asked, result.Refused, result.Silent));
                // ceil(253 / AtOnce) rounds of ConnectMs: 4 × 600 ms. Under the whole suite, room to spare.
                Assert.InRange(result.Ms, 3 * LanSweep.ConnectMs, 8000);
                Assert.InRange(foundAt, 0, result.Ms);
            }
        }

        /// <summary>A connection that takes anything written and gives `answer` to read.</summary>
        private sealed class Answering : Stream
        {
            private readonly MemoryStream answer;

            public Answering(byte[] answer)
            {
                this.answer = new MemoryStream(answer);
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => answer.Read(buffer, offset, count);
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) { }
        }
    }
}

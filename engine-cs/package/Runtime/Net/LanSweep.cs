using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Bastion.Net
{
    /// <summary>What a sweep found, and how the addresses answered: for red.log and the start screen's notices.</summary>
    public sealed class SweepResult
    {
        public List<LanGame> Games { get; } = new List<LanGame>();

        /// <summary>Addresses asked.</summary>
        public int Asked { get; set; }

        /// <summary>Nobody listening on the game's port: a machine there, at once.</summary>
        public int Refused { get; set; }

        /// <summary>No way there: on a Mac, an iPhone or an iPad without «Red local», all of them, at once.</summary>
        public int NoRoute { get; set; }

        /// <summary>No answer in ConnectMs: nobody at that address, mostly.</summary>
        public int Silent { get; set; }

        /// <summary>Something took the connection but didn't answer as a room (another program, an older Bastion).</summary>
        public int Strange { get; set; }

        public long Ms { get; set; }

        /// <summary>
        /// Most addresses with no way to them, and none that answered at all: this app may not use the local network (on a
        /// Mac, an iPhone or an iPad, «Red local»). A house has someone who answers: the router, if nobody else, refuses the
        /// game's port.
        /// </summary>
        public bool Blocked => Asked > 0 && Games.Count == 0 && Refused == 0 && Strange == 0 && NoRoute * 2 > Asked;

        /// <summary>«254 direcciones en 2,1 s: 1 partida (Ana 192.168.1.20:41391 0.14.17); 3 cerradas, 0 sin camino, 250 sin respuesta, 0 otras»</summary>
        public override string ToString()
        {
            var games = Games.Count == 0 ? "ninguna partida" : $"{Games.Count} {(Games.Count == 1 ? "partida" : "partidas")} ({string.Join(", ", Games.Select((g) => $"{g.Name} {g.Address} {g.Version}"))})";
            return $"{Asked} direcciones en {Ms / 1000.0:0.0} s: {games}; {Refused} cerradas, {NoRoute} sin camino, {Silent} sin respuesta, {Strange} otras";
        }
    }

    /// <summary>
    /// Finding a game without the beacon (cuadro 199, Arturo 28/11: «Sí, buscar en la red»): on iOS, which may neither send
    /// nor hear broadcasts without Apple's paid entitlement, and on networks that let no broadcast through. Each address
    /// around this machine (HostAddresses.SweepTargets) is asked on the game's first port, by TCP, whether there is a game
    /// (`who`): a room answers `here`, what its beacon would say, and closes. On iOS this needs only «Red local».
    /// </summary>
    public static class LanSweep
    {
        /// <summary>Connecting to one address gives up after this: at home a machine answers in a few ms, one that isn't there never.</summary>
        public const int ConnectMs = 600;

        /// <summary>Connected, the room's answer within this.</summary>
        public const int AnswerMs = 1500;

        /// <summary>Addresses asked at once: a /24 in four rounds of ConnectMs at most. More would near the 256 files a Mac app may open.</summary>
        public const int AtOnce = 64;

        /// <summary>
        /// Asks each of `targets`, AtOnce at a time; `found` is told each game as it answers (on a network thread), before
        /// the rest are done. `open`: the tests' own connection; by default TCP, giving up after ConnectMs.
        /// </summary>
        public static async Task<SweepResult> Run(IReadOnlyList<IPEndPoint> targets, CancellationToken cancel, Action<LanGame>? found = null, Func<IPEndPoint, CancellationToken, Task<Stream>>? open = null)
        {
            var watch = Stopwatch.StartNew();
            var result = new SweepResult { Asked = targets.Count };
            var gate = new object();
            using (var slots = new SemaphoreSlim(AtOnce))
            {
                var asks = targets.Select(async (at) =>
                {
                    await slots.WaitAsync(cancel).ConfigureAwait(false);
                    try
                    {
                        await Ask(at, open ?? Open, result, gate, found, cancel).ConfigureAwait(false);
                    }
                    finally
                    {
                        slots.Release();
                    }
                }).ToList();
                try
                {
                    await Task.WhenAll(asks).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    /* stopped: what was found so far */
                }
            }
            result.Ms = watch.ElapsedMilliseconds;
            lock (gate) result.Games.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        private static async Task Ask(IPEndPoint at, Func<IPEndPoint, CancellationToken, Task<Stream>> open, SweepResult result, object gate, Action<LanGame>? found, CancellationToken cancel)
        {
            Stream stream;
            try
            {
                stream = await open(at, cancel).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (cancel.IsCancellationRequested) return;
                var why = e is TimeoutException ? Unreach.NoAnswer : ClientSession.Why(ClientSession.SocketErrorOf(e));
                lock (gate)
                {
                    if (why == Unreach.Refused) result.Refused++;
                    else if (why == Unreach.NoRoute) result.NoRoute++;
                    else result.Silent++;
                }
                return;
            }
            LanGame? game = null;
            using (stream)
            {
                try
                {
                    var who = Frame.Encode(Json.Write(new WhoMessage()));
                    await stream.WriteAsync(who, 0, who.Length, cancel).ConfigureAwait(false);
                    var read = Frame.ReadAsync(stream, 64 * 1024, cancel);
                    // A stream may not heed the token (Mono's): the wait is ours, and closing it ends the read.
                    if (await Task.WhenAny(read, Task.Delay(AnswerMs, cancel)).ConfigureAwait(false) == read && await read.ConfigureAwait(false) is Packet packet
                        && Json.Read<ServerMessage>(Frame.Decode(packet, 256 * 1024)) is HereMessage here)
                    {
                        var name = here.Name.Trim();
                        game = new LanGame
                        {
                            Name = name.Length > 0 ? (name.Length > 32 ? name.Substring(0, 32) : name) : at.Address.ToString(),
                            Address = $"{at.Address}:{at.Port}",
                            Players = (here.Players ?? new List<string>()).Take(2).ToList(),
                            Phase = here.Phase ?? "",
                            Version = here.Version ?? "",
                            Swept = true,
                        };
                    }
                    else
                    {
                        _ = read.ContinueWith((t) => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    }
                }
                catch (Exception)
                {
                    /* not a room, or one that went: below */
                }
            }
            lock (gate)
            {
                if (game == null)
                {
                    if (!cancel.IsCancellationRequested) result.Strange++;
                    return;
                }
                result.Games.Add(game);
            }
            found?.Invoke(game);
        }

        /// <summary>A TCP connection to `at`, or TimeoutException after ConnectMs (the attempt left to fail on its own).</summary>
        private static async Task<Stream> Open(IPEndPoint at, CancellationToken cancel)
        {
            var client = new TcpClient(AddressFamily.InterNetwork);
            var connect = client.ConnectAsync(at.Address, at.Port);
            try
            {
                if (await Task.WhenAny(connect, Task.Delay(ConnectMs, cancel)).ConfigureAwait(false) != connect)
                {
                    _ = connect.ContinueWith((t) => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    throw new TimeoutException();
                }
                await connect.ConfigureAwait(false);
                client.NoDelay = true;
                return new NetworkStream(client.Client, true);
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }
    }
}

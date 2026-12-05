using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Engine;
using Bastion.Net;
using Unity.Profiling;
using UnityEngine;

namespace Bastion.Client.Net
{
    /// <summary>
    /// The network in the game (docs/UNITY.md, Red), one for the app: the host's room when this app hosts, and the
    /// player's connection to a room in every app (the host's own, by 127.0.0.1). The start screen (UI) calls Host or Join
    /// and hears how it goes; the game sends its commands and messages through it and hears the host's. All it says, it
    /// says in Update, on Unity's thread. Its files (the save, red.log, conexion.json) go in the app's data folder, or in
    /// BASTION_DATOS if set (two apps on one computer, for tests). BASTION_MISION, for tests, names a recorded mission (a
    /// save, or a game of engine-cs/golden/) that every game hosted here plays instead of a new one.
    ///
    /// For tests with two apps, without clicking: BASTION_ANFITRION=&lt;name&gt; hosts as it starts, BASTION_UNIRSE=&lt;address&gt;
    /// with BASTION_NOMBRE=&lt;name&gt; joins, and BASTION_EMPEZAR=1 starts the skirmish once both are in (hosting).
    /// BASTION_PUERTO: the first port to host on, instead of RoomHost.FirstPort. BASTION_CAMPANA=1: a campaign from a new
    /// one to its missions, played by MissionBot, and back instead (CampaignRun). BASTION_MEDIR=&lt;case&gt;: a case played
    /// alone while the telemetry measures it (Measure).
    ///
    /// Of its own: the seat's token at each host (back after a drop, the same seat), `away` when the window loses or gets
    /// the focus, and what Net's ServerFeed does: a gap in the events (a `seq` missed) answered with a `sync`, and what
    /// comes while nobody listens kept for the first who does.
    /// </summary>
    public sealed class NetLink : MonoBehaviour
    {
        /// <summary>Connecting gives up after this: «No responde nadie».</summary>
        public const int ConnectTimeoutMs = 4000;

        /// <summary>Frames this far apart: the computer slept or the app was held (the clock of a sleeping Mac stops).</summary>
        private const double SleptSeconds = 10;

        /// <summary>The app's errors sent to the host's red.log, at most this many a minute.</summary>
        private const int ErrorsPerMinute = 20;


        private const string NameProblem = "Escribe tu nombre: de 1 a 20 letras.";

        /// <summary>A saved address that isn't one (conexion.json by hand): nothing typed reaches here since the 0.14.17.</summary>
        private const string AddressProblem = "No se puede volver a esa partida. Búscala otra vez en «Multijugador».";

        /// <summary>
        /// Joining, the host never reached (Arturo, cuadro 172: the cause and what to do; 0.14.17, the card alone, contract
        /// §3): `where`, the address and port tried; `name`, whose game the card said. With it, the reason for red.log.
        /// Lore's texts (Lore.JoinText).
        /// </summary>
        private (string text, string reason) NotReached(Unreach? why, string where, string? name)
        {
            var at = where.LastIndexOf(':');
            System.Net.IPAddress.TryParse(at > 0 ? where.Substring(0, at) : where, out var ip);
            var networks = HostAddresses.Networks();
            // A VPN on the way (cause 1): by the route, or, with no answer at all, any tunnel up (one that takes everything
            // whatever the routes say).
            var vpn = ip != null && (HostAddresses.TunnelOnTheWay(ip, HostAddresses.RouteFrom(ip), networks) || why != Unreach.Refused && why != Unreach.NoRoute && HostAddresses.TunnelUp(networks));
            if (vpn) return (Lore.JoinText.Vpn, "una VPN o Tailscale en el camino");
            switch (why)
            {
                case Unreach.NoRoute:
                    if (Application.platform == RuntimePlatform.IPhonePlayer) return (Lore.JoinText.NoLocalNetworkIos(Device), "sin el permiso de «Red local»");
                    if (Mac) return (Lore.JoinText.NoLocalNetworkMac(Version), "sin el permiso de «Red local»");
                    return (Lore.JoinText.NoRouteTo(name), "sin camino");
                case Unreach.Refused:
                    return (Lore.JoinText.GameClosed(name), "la partida ya no está abierta");
                default:
                    return (Lore.JoinText.NoAnswerFrom(name), "se oye pero no deja entrar: el cortafuegos o una VPN de quien aloja");
            }
        }

        /// <summary>A Mac's app or the editor on one: «Red local» and the firewall are macOS's.</summary>
        private static bool Mac => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;

        /// <summary>What Lore's texts call this device: «iPhone», «iPad» or «ordenador».</summary>
        private static string Device => Application.platform != RuntimePlatform.IPhonePlayer ? "ordenador" : SystemInfo.deviceModel.StartsWith("iPad", StringComparison.Ordinal) ? "iPad" : "iPhone";

        private static NetLink? instance;

        /// <summary>The app's, made the first time it is asked for if no scene has one; it lives across scenes.</summary>
        public static NetLink Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("Red");
                    instance = go.AddComponent<NetLink>();
                }
                return instance;
            }
        }

        /// <summary>The rules the room plays by: the engine's (Setup and Rules), or a recorded mission's (BASTION_MISION). Set before Host.</summary>
        public IRules Rules { get; set; } = new EngineRules();

        /// <summary>The campaign's (Campaign/, campaign.ts in C#): its save brought up to date, its base and its missions. Set before Host.</summary>
        public ICampaignRules CampaignRules { get; set; } = new EngineCampaignRules();

        /// <summary>Where the save, red.log and conexion.json are (conexion.prueba.json for a test driver).</summary>
        public string DataDir { get; private set; } = "";

        /// <summary>This build's: a host and a player of different ones can't play together (the hello says so).</summary>
        public string Version => Application.version;

        private NetLog log = new NetLog("red.log");
        private NetSettings settings = new NetSettings();
        private Room? room;
        private volatile RoomHost? host;
        private IDisposable? announce;
        /// <summary>Hosting, why the beacon's last round went out on no network (LanBeacon.Announce's `sent`); null, it went.</summary>
        private volatile System.Net.Sockets.SocketException? beaconRefused;
        /// <summary>Hosting, the Mac's firewall: 0 not known, 1 lets the game in, 2 shuts it (MacFirewallShut).</summary>
        private volatile int firewall;
        private IDisposable? listen;
        /// <summary>Looking, the sweep's loop (LanSweep): stopped with the looking.</summary>
        private CancellationTokenSource? sweeping;
        /// <summary>The beacon heard a game of this version: no sweep needed (read on the sweep's thread).</summary>
        private volatile bool heardOurs;
        /// <summary>The games the beacon hears, and the ones the sweep found (by address), merged into LanGames.</summary>
        private IReadOnlyList<LanGame> beaconGames = new LanGame[0];
        private readonly Dictionary<string, LanGame> sweptGames = new Dictionary<string, LanGame>();
        private readonly ConcurrentQueue<LanGame> sweptOne = new ConcurrentQueue<LanGame>();
        private readonly ConcurrentQueue<SweepResult> sweptAll = new ConcurrentQueue<SweepResult>();
        /// <summary>The last sweep done since looking started; null before the first.</summary>
        private SweepResult? lastSweep;
        /// <summary>red.log's last line about the sweeps: one is written when it says something else.</summary>
        private string sweepSaid = "";
        /// <summary>When the notices were last worked out (Time.realtimeSinceStartup), and the firewall last asked.</summary>
        private float noticesAt = -100;
        private float firewallAt = -100;
        private ClientSession? session;
        /// <summary>Where the session connects, address:port.</summary>
        private string target = "";
        /// <summary>Joining, whose game the card said (null by address), and when the try began (for red.log).</summary>
        private string? targetName;
        private DateTime targetSince;
        /// <summary>Asked for a seat, no welcome yet.</summary>
        private bool joining;
        /// <summary>The hello was refused (a name taken, a full game, another version): a close then is no «nobody there».</summary>
        private bool refused;

        /// <summary>Why the last try to reach the host failed (ClientSession.Unreached): the kind, for the notice, and the error, for red.log.</summary>
        private Unreach? unreachedKind;
        private string? unreached;
        private DateTime lastFrame;
        /// <summary>BASTION_EMPEZAR: hosting, the skirmish starts once both are in.</summary>
        private bool startWhenBoth;
        /// <summary>Continue's or NewGame's message (the start screen's menu, 0.12.24), for the room once in; null when done.</summary>
        private ClientMessage? carry;
        /// <summary>`carry` sent: what is left is the room leaving the lobby.</summary>
        private bool carried;
        /// <summary>Saved, as last read, and the save's and its backup's size and time then.</summary>
        private SavedCampaign? saved;
        private string? savedStamp;
        /// <summary>OldCampaign, read with Saved.</summary>
        private string? oldCampaign;
        /// <summary>BASTION_CAMPANA: a campaign to its missions and back, by itself.</summary>
        private CampaignRun? campaignRun;
        /// <summary>BASTION_MEDIR: a case played alone while the telemetry measures it.</summary>
        private Measure? measure;
        private readonly ConcurrentQueue<IReadOnlyList<LanGame>> lanHeard = new ConcurrentQueue<IReadOnlyList<LanGame>>();
        private readonly ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
        private int errorsThisMinute;
        private DateTime errorMinute;
        private readonly ServerFeed feed = new ServerFeed();

        /// <summary>
        /// The profiler's names for what this does on the main thread (Gameplay and Arte, 7/11: where the battle's long frames
        /// go, RendimientoLab.Parones): the session's pump, each message handed on by its kind, and within it what the test
        /// players and the screens (ServerFeed's listeners, UI's) do with it; and the test players' turns. The room is on a
        /// thread of its own (RoomHost), not here.
        /// </summary>
        private static readonly ProfilerMarker PumpMarker = new ProfilerMarker("Bastion.Net.Pump");
        private static readonly ProfilerMarker CampaignRunMarker = new ProfilerMarker("Bastion.Net.CampaignRun");
        private static readonly ProfilerMarker MeasureMarker = new ProfilerMarker("Bastion.Net.Measure");
        private static readonly ProfilerMarker TestPlayersMarker = new ProfilerMarker("Bastion.Net.Heard.TestPlayers");
        private static readonly ProfilerMarker ScreensMarker = new ProfilerMarker("Bastion.Net.Heard.Screens");
        private static readonly Dictionary<Type, ProfilerMarker> HeardMarkers = new Dictionary<Type, ProfilerMarker>();

        private static ProfilerMarker HeardMarker(ServerMessage msg)
        {
            var kind = msg.GetType();
            if (!HeardMarkers.TryGetValue(kind, out var marker)) HeardMarkers[kind] = marker = new ProfilerMarker("Bastion.Net.Heard." + kind.Name);
            return marker;
        }

        /// <summary>
        /// A message from the host (Net/Protocol.cs ServerMessage), the welcome among them. What comes while nobody
        /// listens (the scene changing after Joined) waits, and goes to the first who does, in order: the room, the
        /// snapshot and the events since. The start screen, then, doesn't listen to it; it has Joined and Failed.
        /// </summary>
        public event Action<ServerMessage>? Message
        {
            add
            {
                feed.Message += value;
            }
            remove
            {
                feed.Message -= value;
            }
        }

        /// <summary>The seat given (the first welcome of a Join): `slot` is this player's. Back after a drop it says Rejoining instead.</summary>
        public event Action<int>? Joined;

        /// <summary>Connecting, open or closed: the connection's light.</summary>
        public event Action<NetStatus>? Status;

        /// <summary>«Volviendo a la partida…» while on: back from sleep, a new connection to the same seat.</summary>
        public event Action<bool>? Rejoining;

        /// <summary>
        /// Joining didn't go through, and why, said for the player: nobody there, a name taken (another may be tried with
        /// Join), a full game, another version.
        /// </summary>
        public event Action<string>? Failed;

        /// <summary>The host closed the game (its app quit): it is saved; there's nothing to wait for.</summary>
        public event Action? HostClosed;

        /// <summary>This seat was opened in another window: this one gives it up.</summary>
        public event Action? Replaced;

        /// <summary>The games heard on the network changed (StartLooking).</summary>
        public event Action<IReadOnlyList<LanGame>>? LanGamesChanged;

        /// <summary>SearchNotice or HostNotice changed.</summary>
        public event Action? NoticesChanged;

        /// <summary>
        /// A test app of ours, never a player's: BASTION_SOLO_LOCAL=1, or any of the tests' drivers (BASTION_MEDIR,
        /// BASTION_CAMPANA, BASTION_ANFITRION, BASTION_UNIRSE, BASTION_PASOS_COMBATE, BASTION_SONIDO_GUION, -shotOut). Its
        /// room listens on 127.0.0.1 only, and nothing is announced or listened for on the network: every build is signed
        /// anew, and macOS asks again (firewall, local network) for each one that opens a port to the network or broadcasts.
        /// Those questions were landing on Arturo (26/10).
        /// </summary>
        public bool LocalOnly { get; private set; }

        /// <summary>
        /// iOS (Arturo, 7/11: Apple's free account): neither multicast nor broadcast without Apple's entitlement, which only
        /// a paid account gets. So no beacon and no listening for it: the start screen finds games by asking each address
        /// around (LanSweep, cuadro 199), and the others find this one's the same way. BASTION_RED_CIEGA=1 makes a desktop
        /// app or the editor blind too, to test those screens (UI, 7/11).
        /// </summary>
        public static bool LanBlind => Application.platform == RuntimePlatform.IPhonePlayer || Environment.GetEnvironmentVariable("BASTION_RED_CIEGA") == "1";

        /// <summary>This app hosts the game.</summary>
        public bool Hosting => host != null;

        /// <summary>
        /// Continue or NewGame under way (the start screen's menu, 0.12.24): from the call until the room leaves the lobby
        /// for the base or the mission, or turns out to have nothing to go on with. Meanwhile the room's menu isn't for
        /// showing: it would flash before the base.
        /// </summary>
        public bool Opening => carry != null;

        /// <summary>
        /// SaveStore.RecoverSetAside on this computer's save (Producto, 27/11: Arturo and Ana opened the 0.12.26 and the
        /// 0.12.27 over their expedition). What it did goes to red.log; if it fails, the files stay as they are.
        /// </summary>
        private void RecoverSetAside()
        {
            try
            {
                new SaveStore(Path.Combine(DataDir, "save.json"), log.Write, CampaignRules).RecoverSetAside();
            }
            catch (Exception e)
            {
                log.Write($"[save] no se pudo recuperar la partida apartada: {e.GetType().Name}: {e.Message}");
            }
        }

        // ------------------------------------------------------- saved games

        /// <summary>The lists of games (SavedGames, 0.14.18); null in a test driver, which keeps save.json in its own folder.</summary>
        private SavedGames? games;

        /// <summary>Hosting, the game of a list this room writes (to keep who played its session); null otherwise.</summary>
        private SavedGame? hosted;

        /// <summary>Hosting a game alone: on 127.0.0.1 only, unannounced, no notices.</summary>
        private bool hostingAlone;

        /// <summary>Who came into the hosted game this session, in order (its default name, SavedGames.Played).</summary>
        private readonly List<string> sessionPlayers = new List<string>();

        /// <summary>A list changed: a game made, renamed, deleted, or its players or its save written.</summary>
        public event Action? GamesChanged;

        /// <summary>
        /// The games saved alone (`together` false) or in Multijugador (true), the last played first, at most GamesCap
        /// (cuadro 202). Each read from disk now, its campaign too: once when the picker opens, not every frame. Empty in a
        /// test driver.
        /// </summary>
        public IReadOnlyList<SavedGame> Games(bool together)
        {
            if (games == null) return new SavedGame[0];
            try
            {
                return games.List(together);
            }
            catch (Exception e)
            {
                log.Write($"[partidas] no se pudo leer la lista: {e.GetType().Name}: {e.Message}");
                return new SavedGame[0];
            }
        }

        /// <summary>A list's most: «Nueva partida» with that many asks for one to be deleted first (Lore.SavesText.Full).</summary>
        public const int GamesCap = SavedGames.Cap;

        /// <summary>The list has GamesCap games: «Nueva partida» would be refused.</summary>
        public bool GamesFull(bool together) => Games(together).Count >= GamesCap;

        private SavedGame? Newest(bool together) => Games(together).FirstOrDefault();

        /// <summary>
        /// The name of whoever plays alone (note 7: asked only in Multijugador): the one last played with, or SoloName. The
        /// room needs one for the seat; nobody else sees it.
        /// </summary>
        public string AloneName => settings.Name is string n && n.Trim().Length >= 1 && n.Trim().Length <= 20 ? n.Trim() : SoloName;

        /// <summary>Another game asked for while the partner is in this one's room (HostGame).</summary>
        private const string PartnerInProblem = "El otro jugador ya está en la sala. Para abrir otra partida, cerrad esta antes.";

        /// <summary>The seat's name alone with none ever given (Lore may change it: nobody sees it in a game alone).</summary>
        public const string SoloName = "Jugador";

        /// <summary>
        /// «Continuar» on a game of a list (the picker): hosted (alone: on this computer only; together: announced, as
        /// `name`) and gone on with, to the base or the mission left half played; Opening until there. The problem, said
        /// for the player, or null.
        /// </summary>
        public string? Continue(SavedGame game, string? name = null)
        {
            var problem = HostGame(game, name);
            if (problem == null) Carry(new ContinueCampaignMessage());
            return problem;
        }

        /// <summary>
        /// «Nueva partida» in a list: a game added to it (refused with GamesCap: Lore.SavesText.Full), hosted as Continue
        /// and begun straight in its first node (note 14: NewCampaignMessage.Straight, Gameplay's Runs.Begin), this
        /// player's alone until the partner comes. `level`: the game's (N9), null for Difícil.
        /// </summary>
        public string? NewGame(bool together, string? name, string? level = null)
        {
            if (games == null) return NewGameHere(name ?? AloneName, level);
            if (together && (name == null || name.Trim().Length < 1 || name.Trim().Length > 20)) return NameProblem;
            // The partner in this room's lobby: the same room goes on in the new game (Room.WriteTo), the two kept in
            // their seats. Out of the lobby, not under them.
            bool keep = together && host != null && room != null && !hostingAlone && PartnerConnected && LastRoom?.Phase == RoomPhases.Lobby;
            if (host != null && PartnerConnected && !keep) return PartnerInProblem;
            if (host != null && !keep) Leave();
            SavedGame? game;
            try
            {
                game = games.New(together);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log.Write($"[partidas] no se pudo hacer la partida nueva: {e.Message}");
                return "No se pudo abrir la partida: no se puede escribir en la carpeta de datos del juego.";
            }
            if (game == null) return Lore.SavesText.Full(together);
            GamesChanged?.Invoke();
            if (keep)
            {
                room!.WriteTo(new SaveStore(game.SavePath, log.Write, CampaignRules));
                hosted = game;
                sessionPlayers.Clear();
                if (LastRoom != null) KeepPlayers(LastRoom);
                log.Write($"[partidas] dos/{game.Id}: nueva, en la misma sala");
                Carry(new NewCampaignMessage { Level = level, Straight = true });
                return null;
            }
            var problem = HostGame(game, name, true);
            if (problem == null) Carry(new NewCampaignMessage { Level = level, Straight = true });
            return problem;
        }

        /// <summary>«Renombrar»: empty, back to the default name. The problem, or null.</summary>
        public string? Rename(SavedGame game, string? name)
        {
            if (games == null) return null;
            try
            {
                games.Rename(game, name);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log.Write($"[partidas] no se pudo renombrar: {e.Message}");
                return "No se pudo cambiar el nombre: no se puede escribir en la carpeta de datos del juego.";
            }
            GamesChanged?.Invoke();
            return null;
        }

        /// <summary>«Borrar», for good: the game hosted now is closed first. The problem, or null.</summary>
        public string? Delete(SavedGame game)
        {
            if (games == null) return null;
            if (hosted != null && hosted.Together == game.Together && hosted.Id == game.Id) Leave();
            try
            {
                games.Delete(game);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log.Write($"[partidas] no se pudo borrar: {e.Message}");
                return "No se pudo borrar la partida: no se puede escribir en la carpeta de datos del juego.";
            }
            GamesChanged?.Invoke();
            return null;
        }

        /// <summary>A game of a list hosted: alone on this computer, together announced and named. `afresh`: a new one.</summary>
        private string? HostGame(SavedGame game, string? name, bool afresh = false)
        {
            if (game.Together && (name == null || name.Trim().Length < 1 || name.Trim().Length > 20)) return NameProblem;
            // The same game open already (back on the start screen with its room): the same room, the partner still in.
            bool same = host != null && !afresh && hosted != null && hosted.Together == game.Together && hosted.Id == game.Id;
            // Another game would close this room and the partner's way into it: not while they are in (the room can't
            // change its game under a seat; the game is chosen before «Alojar» or before they come).
            if (host != null && !same && PartnerConnected) return PartnerInProblem;
            if (host != null && !same) Leave();
            var problem = Host(game.Together ? name! : AloneName, afresh, game.SavePath, !game.Together);
            if (problem != null) return problem;
            if (same) return null;
            hosted = game;
            sessionPlayers.Clear();
            log.Write($"[partidas] {(game.Together ? "dos" : "solo")}/{game.Id}: «{game.Shown}»{(afresh ? ", nueva" : "")}");
            return null;
        }

        /// <summary>The room's players heard hosting a game of two: who came this session, kept as its default name.</summary>
        private void KeepPlayers(RoomMessage now)
        {
            if (games == null || hosted == null || !hosted.Together) return;
            bool more = false;
            foreach (var p in now.Players.Where((p) => p.Connected).OrderBy((p) => p.Slot))
                if (!sessionPlayers.Contains(p.Name))
                {
                    sessionPlayers.Add(p.Name);
                    more = true;
                }
            if (!more) return;
            try
            {
                games.Played(hosted, sessionPlayers);
                GamesChanged?.Invoke();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log.Write($"[partidas] no se pudo apuntar quién juega: {e.Message}");
            }
        }

        /// <summary>This player's slot, -1 before the welcome.</summary>
        public int Slot => session?.Slot ?? -1;

        /// <summary>The name last played with, for the start screen.</summary>
        public string? LastName => settings.Name;

        /// <summary>The address last joined (address:port), to go back in after the host closed or the connection went (AppFlow).</summary>
        public string? LastAddress => settings.Last;

        /// <summary>Who is in the game and which screen it is on: the last `room` heard.</summary>
        public RoomMessage? LastRoom => feed.LastRoom;

        /// <summary>The partner is in (the last `room`): a host leaving is asked first.</summary>
        public bool PartnerConnected => LastRoom != null && LastRoom.Players.Any((p) => p.Slot != Slot && p.Connected);

        /// <summary>The other seat's name (the last `room`): for a player, whoever hosts (Lore.HostClosedLine, when they close it).</summary>
        public string? PartnerName => LastRoom?.Players.FirstOrDefault((p) => p.Slot != Slot)?.Name;

        /// <summary>The games heard on the network, last told by LanGamesChanged.</summary>
        public IReadOnlyList<LanGame> LanGames { get; private set; } = new LanGame[0];

        /// <summary>
        /// Looking for games (StartLooking), why this app may not find the partner's, as far as it can tell (contract
        /// 0.14.17 §3), in Lore's words: no network, «Red local» refused (Mac, iOS), a VPN on the way, only games of
        /// another version, or nothing found after a sweep. Null otherwise. NoticesChanged says when it changes.
        /// </summary>
        public string? SearchNotice { get; private set; }

        /// <summary>
        /// Hosting while the partner isn't in, why they may not find or reach this game, in Lore's words: no network,
        /// «Red local» refused (Mac), a VPN on the way, the Mac's firewall shut. Null otherwise. NoticesChanged says when.
        /// </summary>
        public string? HostNotice { get; private set; }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            // A game out of sight goes on: the partner plays, and the host's room answers (TypeScript's app ran in the background too).
            Application.runInBackground = true;
            // A test driver (it names the player itself) keeps the name and the seats' tokens in a file of its own: run on
            // a player's data (8/11, BASTION_MEDIR on Arturo's iPhone), it left «Medida» in their conexion.json, and their
            // own campaign then took them in as another player.
            var driven = new[] { "BASTION_MEDIR", "BASTION_CAMPANA", "BASTION_ANFITRION", "BASTION_UNIRSE", "BASTION_PASOS_COMBATE", "BASTION_SONIDO_GUION" }.Any((v) => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(v)))
                || Environment.GetCommandLineArgs().Contains("-shotOut");
            LocalOnly = Environment.GetEnvironmentVariable("BASTION_SOLO_LOCAL") == "1" || driven;
            // A test app without BASTION_DATOS: never the player's folder nor inside it (Producto, 0.14.17: its «[prueba]»
            // lines were in Arturo's red.log), but one beside it, «Bastion-pruebas» (TestDataDir).
            var dir = Environment.GetEnvironmentVariable("BASTION_DATOS");
            DataDir = !string.IsNullOrEmpty(dir) ? dir! : LocalOnly ? TestDataDir() : Application.persistentDataPath;
            log = new NetLog(Path.Combine(DataDir, "red.log"));
            // Each stage's load, where it went (Arte's StageLoad, M2, 23/11): this app's red.log.
            Bastion.Client.StageLoad.Said += (line) => log.Write(line);
            settings = NetSettings.Load(Path.Combine(DataDir, driven ? "conexion.prueba.json" : "conexion.json"));
            if (LocalOnly) log.Write("[prueba] app de prueba: la sala solo en 127.0.0.1, sin anunciarse ni escuchar la red");
            // An expedition the 0.12 line set aside (27/11), back as the save before the start screen looks; a driver's save is its own.
            if (!driven)
            {
                RecoverSetAside();
                // The lists of games (0.14.18), with the 0.14.17's save.json as the first of its list, once.
                games = new SavedGames(DataDir, log.Write, CampaignRules);
                try
                {
                    games.Migrate(DataDir);
                }
                catch (Exception e)
                {
                    log.Write($"[partidas] la partida de antes no ha pasado a la lista: {e.GetType().Name}: {e.Message}");
                }
            }
            var mission = Environment.GetEnvironmentVariable("BASTION_MISION");
            if (!string.IsNullOrEmpty(mission)) Rules = EngineRules.Recorded(mission!);
            Application.logMessageReceivedThreaded += OnLog;
            feed.Resync += (why) =>
            {
                Report(why);
                Send(new SyncMessage());
            };
        }

        /// <summary>
        /// Where a test app keeps its data without BASTION_DATOS: beside the player's folder, not in it (on the Mac
        /// «…/Bastion-Unity/Bastion-pruebas»); on iOS, whose app may only write in its own container, in its caches.
        /// </summary>
        private static string TestDataDir()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer) return Path.Combine(Application.temporaryCachePath, "Bastion-pruebas");
            var players = Application.persistentDataPath.TrimEnd('/', '\\');
            var parent = Path.GetDirectoryName(players);
            return string.IsNullOrEmpty(parent) ? Path.Combine(Path.GetTempPath(), "Bastion-pruebas") : Path.Combine(parent!, Path.GetFileName(players) + "-pruebas");
        }

        private void Start()
        {
            // The tests' drivers first: hosting asks whether one measures (Host).
            campaignRun = CampaignRun.FromEnvironment(log.Write);
            measure = Measure.FromEnvironment(log.Write);
            var hostAs = Environment.GetEnvironmentVariable("BASTION_ANFITRION");
            var joinAt = Environment.GetEnvironmentVariable("BASTION_UNIRSE");
            string? problem = null;
            if (!string.IsNullOrEmpty(hostAs)) problem = Host(hostAs!);
            else if (!string.IsNullOrEmpty(joinAt)) problem = Join(joinAt!, Environment.GetEnvironmentVariable("BASTION_NOMBRE") ?? "Prueba");
            if (problem != null) log.Write($"[prueba] {problem}");
            startWhenBoth = Environment.GetEnvironmentVariable("BASTION_EMPEZAR") == "1";
        }

        // ---------------------------------------------------------- start screen

        /// <summary>
        /// Opens a game on this computer and joins it as `name`: the room (from its save, if there is one), its port and its
        /// announcement on the network (Arturo, 28/11: «Todo en local»). The problem, said for the player, or null; how
        /// joining goes, by the events. A player's app (0.14.18) hosts the last played game of Multijugador's list (a new
        /// one with none), and the room's own «Nueva partida» starts over in it: the list's is NewGame(true, …). A test
        /// driver, save.json in its folder, as ever.
        /// </summary>
        public string? Host(string name)
        {
            if (games == null) return Host(name, false);
            var game = Newest(true);
            if (game != null) return HostGame(game, name);
            if (name.Trim().Length < 1 || name.Trim().Length > 20) return NameProblem;
            game = games.New(true);
            if (game == null) return Lore.SavesText.Full(true);
            GamesChanged?.Invoke();
            return HostGame(game, name, true);
        }

        /// <summary>
        /// A test driver's «Nueva partida» (it has no lists): hosts a room that starts with nothing on save.json
        /// (SaveStore.StartAfresh: what was saved stays next to it), and once in begins a campaign; Opening until the base.
        /// </summary>
        private string? NewGameHere(string name, string? level)
        {
            if (name.Trim().Length < 1 || name.Trim().Length > 20) return NameProblem;
            // A room still open from before (leaving the start screen closes it): closed and saved first.
            if (host != null) Leave();
            var problem = Host(name, true);
            if (problem == null) Carry(new NewCampaignMessage { Level = level, Straight = true });
            return problem;
        }

        private void Carry(ClientMessage msg)
        {
            carry = msg;
            carried = false;
        }

        /// <summary>
        /// `afresh`: NewGame's, the room from nothing. `file`: the save (a list's game); by default save.json, or medida.json
        /// measuring. `alone`: a game alone, its room on 127.0.0.1 only and unannounced (nobody else comes into it, and macOS
        /// asks nothing about the network).
        /// </summary>
        private string? Host(string name, bool afresh, string? file = null, bool alone = false)
        {
            name = name.Trim();
            if (name.Length < 1 || name.Length > 20) return NameProblem;
            if (host == null)
            {
                hosted = null;
                hostingAlone = alone;
                var first = int.TryParse(Environment.GetEnvironmentVariable("BASTION_PUERTO"), out var port) ? port : RoomHost.FirstPort;
                try
                {
                    // Measuring (BASTION_MEDIR) plays each case from nothing, on a save of its own emptied first: with the
                    // players' one, or the last case's, the room would go on with that game instead (26/10: every case
                    // after the first measured the city again).
                    file ??= Path.Combine(DataDir, measure != null ? "medida.json" : "save.json");
                    if (measure != null)
                        foreach (var old in new[] { file, file + ".tmp", Path.Combine(DataDir, "medida.anterior.json") })
                            if (File.Exists(old)) File.Delete(old);
                    var store = new SaveStore(file, log.Write, CampaignRules);
                    if (afresh) store.StartAfresh();
                    // BASTION_SEMILLA, only in the tests' campaign (CampaignRun): the room's dice, as CampaignAutoRun's.
                    var seed = CampaignRun.Seed();
                    var made = new Room(store, Rules, Version, LocalOnly || alone ? new List<HostAddress>() : HostAddresses.List(), rng: seed != null ? new Rng(seed.Value) : null, say: (line) => Debug.Log(line), campaignRules: CampaignRules);
                    if (seed != null) log.Write($"[prueba] sala con la semilla {seed}");
                    // A test app (LocalOnly; measuring among them), on 127.0.0.1 only: no firewall asking, whose window would
                    // also take the focus from the telemetry.
                    host = RoomHost.StartFree(made, first, 10, LocalOnly || alone ? System.Net.IPAddress.Loopback : null);
                    room = made;
                }
                catch (Exception e)
                {
                    // .NET's reason, in English, to red.log; on the screen, one in Spanish.
                    log.Write($"no arranca: {e.GetType().Name}: {e.Message}");
                    if (e is SocketException s && s.SocketErrorCode == SocketError.AddressAlreadyInUse) return $"Los puertos del {first} al {first + 9} están ocupados por otras apps. Cierra alguna y vuelve a intentarlo.";
                    if (e is IOException || e is UnauthorizedAccessException) return "No se pudo abrir la partida: no se puede escribir en la carpeta de datos del juego.";
                    return "No se pudo abrir la partida. El motivo queda en red.log.";
                }
                log.Write($"anfitrión arrancado: tcp {host.Port} · {(LocalOnly ? "solo 127.0.0.1 (prueba)" : alone ? "solo 127.0.0.1 (en solitario)" : $"redes: {Networks()}")} · versión {Version}");
                // iOS: no beacon (LanBlind); the others find it by LanSweep.
                beaconRefused = null;
                firewall = 0;
                firewallAt = -100;
                // Each game hosted says the firewall's answers once in red.log, whatever the last one said.
                firewallSaid = "";
                if (!LocalOnly && !alone && !LanBlind) announce = LanBeacon.Announce(host.Port, SystemInfo.deviceName, Version, room.Summary, sent: (e) =>
                {
                    var before = beaconRefused;
                    beaconRefused = e;
                    if ((before == null) != (e == null)) log.Write(e == null ? "[lan] la baliza vuelve a salir" : $"[lan] la baliza no sale por ninguna red: {e.SocketErrorCode}: {e.Message}");
                });
            }
            return Open("127.0.0.1", host.Port, name, false);
        }

        /// <summary>
        /// Joins the game at `address` as `name`: the tests' drivers (BASTION_UNIRSE) and going back in to the last one
        /// (AppFlow, LastAddress); nothing is typed since the 0.14.17. The problem, said for the player, or null.
        /// </summary>
        public string? Join(string address, string name)
        {
            name = name.Trim();
            if (name.Length < 1 || name.Length > 20) return NameProblem;
            if (!GameAddress.TryParse(address, out var h, out var p)) return AddressProblem;
            return Open(h, p, name, true, null, address == settings.Last ? "la dirección guardada" : "por dirección");
        }

        /// <summary>A game on the network, heard by its beacon or found by the sweep (LanGame.Swept): the start screen's card.</summary>
        public string? Join(LanGame game, string name)
        {
            name = name.Trim();
            if (name.Length < 1 || name.Length > 20) return NameProblem;
            if (!GameAddress.TryParse(game.Address, out var h, out var p)) return AddressProblem;
            return Open(h, p, name, true, game.Name, game.Swept ? "hallada buscando" : "oída por la baliza");
        }

        /// <summary>`who`: whose game (the card's name), for the notices; `how`: how it was found, for red.log.</summary>
        private string? Open(string address, int port, string name, bool remember, string? who = null, string how = "en este ordenador")
        {
            var key = $"{address}:{port}";
            settings.Name = name;
            if (remember) settings.Last = key;
            settings.Save();
            // The same host and not in yet (a name taken): the same connection, another name.
            if (session != null && joining && target == key)
            {
                refused = false;
                session.Connect(name);
                return null;
            }
            Drop();
            target = key;
            targetName = who;
            targetSince = DateTime.UtcNow;
            joining = true;
            refused = false;
            unreachedKind = null;
            unreached = null;
            feed.Reset();
            // Each try with where it goes and this machine's networks (Producto, 0.14.17: both red.logs side by side say why).
            if (remember && !LocalOnly && System.Net.IPAddress.TryParse(address, out var ip)) log.Write($"[red] intento: {who ?? "?"} en {key} ({how}) · aquí: {Networks()} · sale por {HostAddresses.RouteFrom(ip)?.ToString() ?? "ningún sitio"}");
            var s = new ClientSession((cancel) => Dial(address, port, cancel), settings.TokensFor(key), Version);
            session = s;
            s.Message += (msg) => { if (s == session) Heard(msg); };
            s.Unreadable += (why) => { if (s == session) Report($"[red] mensaje del anfitrión que no se entiende: {why}"); };
            s.Unreached += (kind, why) =>
            {
                if (s != session) return;
                unreachedKind = kind;
                unreached = why;
            };
            s.Status += (status) => { if (s == session) OnStatus(status); };
            s.Rejoining += (on) => { if (s == session) Rejoining?.Invoke(on); };
            s.HostClosed += () =>
            {
                if (s != session) return;
                log.Write($"[red] {target}: el anfitrión ha cerrado la partida");
                HostClosed?.Invoke();
            };
            s.Replaced += () =>
            {
                if (s != session) return;
                log.Write($"[red] {target}: el puesto se ha abierto en otra ventana");
                Replaced?.Invoke();
            };
            s.Refused += (why) =>
            {
                if (s != session) return;
                refused = true;
                carry = null;
                log.Write($"[red] {target}: no deja entrar ({why})");
                Failed?.Invoke(why);
            };
            s.Connect(name);
            return null;
        }

        /// <summary>This machine's networks for red.log: «en0 192.168.1.30/24, utun4 100.101.1.2/32 (túnel)».</summary>
        private static string Networks()
        {
            var networks = HostAddresses.Networks();
            return networks.Count == 0 ? "ninguna" : string.Join(", ", networks);
        }

        private static async Task<IConnection> Dial(string address, int port, CancellationToken cancel)
        {
            return await TcpConnection.ConnectAsync(address, port, ConnectTimeoutMs, cancel).ConfigureAwait(false);
        }

        private void OnStatus(NetStatus status)
        {
            Status?.Invoke(status);
            if (status != NetStatus.Closed || !joining) return;
            // Never in: nobody there (or the host closed it on a refusal, already said). Another try is another Join.
            var nobody = !refused;
            var where = target;
            var who = targetName;
            var ms = (int)(DateTime.UtcNow - targetSince).TotalMilliseconds;
            Drop();
            if (!nobody) return;
            var (text, reason) = NotReached(unreachedKind, where, who);
            var kind = unreachedKind == Unreach.Refused ? "cerrada" : unreachedKind == Unreach.NoRoute ? "sin camino" : "sin respuesta";
            log.Write($"[red] {where}: no entra a los {ms} ms: {kind} ({unreached ?? "?"}) → {reason}");
            Failed?.Invoke(text);
        }

        /// <summary>A message from the host, already read on the network thread (ClientSession): a whole mission never costs a frame.</summary>
        private void Heard(ServerMessage msg)
        {
            if (msg is WelcomeMessage welcome && joining)
            {
                joining = false;
                log.Write($"[red] {target}: dentro, en el puesto {welcome.Slot + 1} (anfitrión {welcome.Version}) a los {(int)(DateTime.UtcNow - targetSince).TotalMilliseconds} ms");
                Joined?.Invoke(welcome.Slot);
            }
            if (startWhenBoth && Hosting && msg is RoomMessage inRoom && inRoom.Phase == RoomPhases.Lobby && inRoom.Players.Count((p) => p.Connected) == 2)
            {
                startWhenBoth = false;
                Send(new StartMessage());
            }
            // A run's stage over: the room's line in the partner's red.log too (the host's has it from the room), so either
            // player's game says how each stage went (Producto, 23/11).
            if (msg is CampaignMessage { Line: string stageLine } && !Hosting) log.Write(stageLine);
            if (msg is RoomMessage players && Hosting) KeepPlayers(players);
            if (carry != null && Hosting)
            {
                if (msg is RoomMessage now) CarryOn(now);
                // Refused (a copy of the campaign that couldn't be kept): the room's menu, with what the room said.
                else if (carried && msg is ErrorMessage) carry = null;
            }
            using (HeardMarker(msg).Auto())
            {
                // BASTION_CAMPANA's player reads it too, before it goes on as it is.
                if (campaignRun != null || measure != null)
                    using (TestPlayersMarker.Auto())
                    {
                        campaignRun?.Observe(msg);
                        measure?.Observe(msg);
                    }
                using (ScreensMarker.Auto()) feed.Take(msg);
            }
        }

        /// <summary>
        /// Looks for games on the network while the start screen shows: the beacon (not on iOS), and, while it brings none
        /// of this version, a sweep of the addresses around (LanSweep; cuadro 199, Arturo 28/11), every SweepEverySeconds.
        /// LanGamesChanged says what is found; SearchNotice, why nothing may be.
        /// </summary>
        public void StartLooking()
        {
            // A test app hears no network: listening on UDP is one more of macOS's questions.
            if (LocalOnly || sweeping != null) return;
            if (!LanBlind && listen == null)
            {
                try
                {
                    listen = LanBeacon.Listen((games) => lanHeard.Enqueue(games), (port) => host?.Port == port);
                }
                catch (Exception e)
                {
                    log.Write($"[lan] no se oyen las partidas de la red: {e.Message}");
                }
            }
            lastSweep = null;
            noticesAt = -100;
            var stop = sweeping = new CancellationTokenSource();
            var blind = LanBlind;
            _ = Task.Run(() => Sweep(blind, stop.Token));
        }

        /// <summary>The first sweep this long after looking starts, if the beacon brought nothing of this version (on iOS, at once).</summary>
        public const float SweepAfterSeconds = 4;

        /// <summary>Another sweep this long after the last, while looking and nothing of this version is heard.</summary>
        public const float SweepEverySeconds = 15;

        /// <summary>The sweeps' loop, on a thread of its own: what each finds goes to Update by sweptOne and sweptAll.</summary>
        private async Task Sweep(bool blind, CancellationToken stop)
        {
            try
            {
                await Task.Delay(blind ? 300 : (int)(SweepAfterSeconds * 1000), stop).ConfigureAwait(false);
                while (!stop.IsCancellationRequested)
                {
                    if (blind || !heardOurs)
                    {
                        try
                        {
                            var port = RoomHost.FirstPort;
                            var targets = HostAddresses.SweepTargets(HostAddresses.Networks()).Select((a) => new System.Net.IPEndPoint(a, port)).ToList();
                            var result = await LanSweep.Run(targets, stop, (game) => sweptOne.Enqueue(game)).ConfigureAwait(false);
                            if (stop.IsCancellationRequested) return;
                            sweptAll.Enqueue(result);
                        }
                        catch (Exception e) when (!(e is OperationCanceledException))
                        {
                            // That round's: the next one tries again.
                            log.Write($"[lan] la búsqueda falla: {e.GetType().Name}: {e.Message}");
                        }
                    }
                    await Task.Delay((int)(SweepEverySeconds * 1000), stop).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                /* stopped */
            }
        }

        public void StopLooking()
        {
            listen?.Dispose();
            listen = null;
            sweeping?.Cancel();
            sweeping = null;
            heardOurs = false;
            beaconGames = new LanGame[0];
            sweptGames.Clear();
            lastSweep = null;
            if (SearchNotice != null)
            {
                SearchNotice = null;
                NoticesChanged?.Invoke();
            }
        }

        /// <summary>The beacon's games and the sweep's, one per address (the beacon's first), into LanGames when they change.</summary>
        private void MergeGames()
        {
            var merged = beaconGames.ToList();
            foreach (var g in sweptGames.Values)
                if (!merged.Any((m) => m.Address == g.Address)) merged.Add(g);
            merged.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            heardOurs = beaconGames.Any((g) => g.Version == Version);
            string Sign(IEnumerable<LanGame> list) => string.Join("|", list.Select((g) => $"{g.Name}/{g.Address}/{string.Join(",", g.Players)}/{g.Phase}/{g.Version}"));
            if (Sign(merged) == Sign(LanGames)) return;
            LanGames = merged;
            LanGamesChanged?.Invoke(merged);
        }

        /// <summary>What this machine's networks said when last read (Facts), for the notices: read off the main thread.</summary>
        private sealed class NetFacts
        {
            public bool NoHome;
            /// <summary>The way to this machine's own home network goes through a tunnel (HostAddresses.TunnelOverHome).</summary>
            public bool TunnelOverHome;
            /// <summary>The games' addresses (LanGame.Address) the way to which goes through a tunnel.</summary>
            public HashSet<string> TunnelTo = new HashSet<string>();
        }

        private volatile NetFacts? facts;
        private volatile bool factsReading;

        /// <summary>
        /// SearchNotice and HostNotice worked out again, every NoticeSeconds while looking, or hosting in the lobby with the
        /// partner not in (never in a mission: nothing of this costs a frame there). The networks are read on a thread of
        /// their own (Facts), and the Mac's firewall every FirewallSeconds; the texts use the last ones read.
        /// </summary>
        private void Notices(float now)
        {
            if (now - noticesAt < NoticeSeconds) return;
            noticesAt = now;
            bool looking = sweeping != null && !Hosting;
            bool waiting = Hosting && !LocalOnly && !hostingAlone && !PartnerConnected && LastRoom?.Phase == RoomPhases.Lobby;
            if (!looking && !waiting) facts = null;
            else if (!factsReading)
            {
                factsReading = true;
                var addresses = looking ? LanGames.Select((g) => g.Address).ToList() : new List<string>();
                _ = Task.Run(() =>
                {
                    try
                    {
                        facts = Facts(addresses);
                    }
                    catch (Exception e)
                    {
                        log.Write($"[lan] no se pueden leer las redes de este equipo: {e.GetType().Name}: {e.Message}");
                    }
                    finally
                    {
                        factsReading = false;
                    }
                });
            }
            if (waiting && Mac && now - firewallAt >= FirewallSeconds)
            {
                firewallAt = now;
                _ = Task.Run(() => firewall = MacFirewallShut() is bool shut ? (shut ? 2 : 1) : 0);
            }
            string? search = null, hosting = null, searchWhy = null, hostWhy = null;
            var known = facts;
            if (looking)
            {
                var ours = LanGames.Where((g) => g.Version == Version).ToList();
                bool tunnel = known != null && (known.TunnelOverHome || LanGames.Any((g) => known.TunnelTo.Contains(g.Address)));
                if (known != null && known.NoHome) (search, searchWhy) = (Lore.JoinText.NoNetwork(Device), "sin red");
                else if ((Mac || LanBlind) && lastSweep != null && lastSweep.Blocked) (search, searchWhy) = (Application.platform == RuntimePlatform.IPhonePlayer ? Lore.JoinText.NoLocalNetworkIos(Device) : Lore.JoinText.NoLocalNetworkMac(Version), "sin el permiso de «Red local»");
                else if (tunnel) (search, searchWhy) = (Lore.JoinText.Vpn, "una VPN o Tailscale en el camino");
                else if (ours.Count == 0 && LanGames.Count > 0) (search, searchWhy) = (Lore.JoinText.OtherVersion(LanGames[0].Name, LanGames[0].Version, Version), $"solo partidas de otra versión ({LanGames[0].Name} {LanGames[0].Version})");
                else if (LanGames.Count == 0 && lastSweep != null) (search, searchWhy) = (Lore.JoinText.NoneHeard, "ninguna partida");
            }
            if (waiting)
            {
                var refusedBy = beaconRefused;
                if (known != null && known.NoHome) (hosting, hostWhy) = (Lore.JoinText.NoNetwork(Device), "sin red");
                else if (Mac && refusedBy != null && ClientSession.Why(refusedBy) == Unreach.NoRoute) (hosting, hostWhy) = (Lore.JoinText.NoLocalNetworkMac(Version), "sin el permiso de «Red local»");
                else if (known != null && known.TunnelOverHome) (hosting, hostWhy) = (Lore.JoinText.Vpn, "una VPN o Tailscale en el camino");
                else if (firewall == 2) (hosting, hostWhy) = (Lore.JoinText.FirewallMac(Version), "el cortafuegos del Mac no deja entrar");
            }
            if (search == SearchNotice && hosting == HostNotice) return;
            if (search != SearchNotice) log.Write($"[lan] aviso al buscar: {searchWhy ?? "ninguno"}");
            if (hosting != HostNotice) log.Write($"[lan] aviso en la sala: {hostWhy ?? "ninguno"}");
            SearchNotice = search;
            HostNotice = hosting;
            NoticesChanged?.Invoke();
        }

        /// <summary>This machine's networks, and the way to each of `games` (address:port), read now: for Notices.</summary>
        private static NetFacts Facts(IReadOnlyList<string> games)
        {
            var networks = HostAddresses.Networks();
            var read = new NetFacts { NoHome = HostAddresses.NoHome(networks) };
            if (read.NoHome) return read;
            read.TunnelOverHome = HostAddresses.TunnelOverHome(networks, HostAddresses.RouteFrom);
            foreach (var game in games)
            {
                var at = game.LastIndexOf(':');
                if (at > 0 && System.Net.IPAddress.TryParse(game.Substring(0, at), out var ip) && HostAddresses.TunnelOnTheWay(ip, HostAddresses.RouteFrom(ip), networks)) read.TunnelTo.Add(game);
            }
            return read;
        }

        /// <summary>How often the notices are worked out, and the Mac's firewall asked.</summary>
        private const float NoticeSeconds = 2;
        private const float FirewallSeconds = 30;

        /// <summary>What socketfilterfw last answered, as red.log has it: a line only when it changes.</summary>
        private string firewallSaid = "";

        /// <summary>
        /// Whether the Mac's firewall keeps everyone out of this app (cause 5 as the host sees it): on, and blocking all or
        /// this app. Read with socketfilterfw, which answers without being an administrator. The app is asked for by its
        /// bundle and by the program inside it: the firewall lists Unity's apps by the program (Contents/MacOS/Bastion), and
        /// says «permitted» of whatever it doesn't list, so a «Denegar» to this version was missed asking by the bundle
        /// alone (Red, 28/11). What it answers goes to red.log when it changes. Null when it can't be told.
        /// </summary>
        private bool? MacFirewallShut()
        {
            const string tool = "/usr/libexec/ApplicationFirewall/socketfilterfw";
            if (Application.platform != RuntimePlatform.OSXPlayer || !File.Exists(tool)) return null;
            string? Ask(string arguments)
            {
                try
                {
                    var start = new System.Diagnostics.ProcessStartInfo(tool, arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                    using var process = System.Diagnostics.Process.Start(start);
                    if (process == null) return null;
                    var said = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(3000);
                    return said;
                }
                catch (Exception)
                {
                    return null;
                }
            }
            var state = Ask("--getglobalstate")?.Trim();
            if (state == null) return null;
            var said = new List<string> { state };
            bool? shut = null;
            if (!state.Contains("enabled")) shut = false;
            else
            {
                var all = Ask("--getblockall")?.Trim();
                said.Add(all ?? "--getblockall: sin respuesta");
                if (all?.Contains("set to enabled") == true) shut = true;
                else
                {
                    // Application.dataPath is the bundle's Contents; the program is the one file in Contents/MacOS.
                    var app = Directory.GetParent(Application.dataPath)?.FullName;
                    var programs = Path.Combine(Application.dataPath, "MacOS");
                    var program = Directory.Exists(programs) ? Directory.GetFiles(programs).FirstOrDefault() : null;
                    shut = false;
                    foreach (var asked in new[] { app, program })
                    {
                        if (asked == null) continue;
                        var answer = Ask($"--getappblocked \"{asked}\"")?.Trim();
                        said.Add(answer ?? $"--getappblocked {asked}: sin respuesta");
                        if (answer?.Contains("is blocked") == true) shut = true;
                    }
                }
            }
            var line = string.Join(" · ", said);
            if (line != firewallSaid)
            {
                firewallSaid = line;
                log.Write($"[lan] cortafuegos del Mac: {line}{(shut == true ? " → no deja entrar" : "")}");
            }
            return shut;
        }

        /// <summary>
        /// Back to the start screen: the connection given up and, if this app hosts, the game closed (saved, and the partner
        /// told). The start screen warns a host whose partner is in first.
        /// </summary>
        public void Leave()
        {
            CloseHost();
            Drop();
        }

        /// <summary>Continue's or NewGame's message, once, from the lobby; done when the room leaves it.</summary>
        private void CarryOn(RoomMessage now)
        {
            if (now.Phase != RoomPhases.Lobby)
            {
                carry = null;
                return;
            }
            if (carried) return;
            // Nothing to go on with after all (the save didn't start, and the copy it went on from has no campaign): the
            // room's menu, which says why.
            if (carry is ContinueCampaignMessage && now.SavedCampaign == null)
            {
                carry = null;
                return;
            }
            carried = true;
            Send(carry!);
        }

        private void Drop()
        {
            carry = null;
            var old = session;
            session = null;
            joining = false;
            feed.Reset();
            old?.Stop();
        }

        /// <summary>The game closed. `quitting`: the app is going (Shut).</summary>
        private void CloseHost(bool quitting = false)
        {
            if (host != null) log.Write("anfitrión cerrado: se avisa a los jugadores");
            announce?.Dispose();
            announce = null;
            beaconRefused = null;
            host?.Stop();
            host = null;
            room = null;
            hostingAlone = false;
            // Its save written last now: the list's time changes.
            if (hosted != null)
            {
                hosted = null;
                if (!quitting) GamesChanged?.Invoke();
            }
            if (HostNotice != null && !quitting)
            {
                HostNotice = null;
                NoticesChanged?.Invoke();
            }
        }

        // ------------------------------------------------------------- the game

        /// <summary>A message to the host (Net/Protocol.cs ClientMessage); dropped while not connected.</summary>
        public void Send(ClientMessage msg)
        {
            campaignRun?.Sent(msg);
            measure?.Sent(msg);
            session?.Send(Json.Write(msg));
        }

        /// <summary>
        /// The game's menu opened or closed in a mission (Arturo, 28/10): the host holds the mission for both while either
        /// player has it open, and each room's players say who (PlayerInfo.Paused). Through here, not Send: the session
        /// keeps it and says it again if the connection comes back with the menu open.
        /// </summary>
        public void Pause(bool on)
        {
            session?.Pause(on);
        }

        /// <summary>
        /// N4 (Arturo, 5/12): «Pedir que siga», to the partner who holds the mission paused (they hear ResumeAskedMessage).
        /// A request only; the host passes on one every Room.ResumeAskMs at most.
        /// </summary>
        public void AskResume()
        {
            Send(new ResumeAskMessage());
        }

        /// <summary>
        /// N10 (Arturo, 5/12): the stop this player picked on the run's map (its RunNode.Id), or null for none, for the
        /// partner's map: the room says it in their PlayerInfo.Picked while on the base. No order; nothing changes.
        /// </summary>
        public void Pick(string? node)
        {
            Send(new MapPickMessage { Node = node });
        }

        /// <summary>An order of the engine's for the host to play (in a `cmd`).</summary>
        public void Send(Command cmd)
        {
            Send(new CmdMessage { Cmd = cmd });
        }

        /// <summary>A line for red.log: the host's, through the connection; this app's own while it has none.</summary>
        public void Report(string line)
        {
            if (session != null && !joining) Send(new ReportMessage { Line = line.Length > Room.ReportMax ? line.Substring(0, Room.ReportMax) : line });
            else log.Write($"[app] {line}");
        }

        // ---------------------------------------------------------------- Unity

        private void Update()
        {
            var now = DateTime.UtcNow;
            // Back from sleep: the session makes sure its connection is alive, or opens another to the same seat.
            if (lastFrame != default && (now - lastFrame).TotalSeconds > SleptSeconds) session?.Awake();
            lastFrame = now;
            bool changed = false;
            while (lanHeard.TryDequeue(out var games))
            {
                beaconGames = games;
                changed = true;
            }
            while (sweptOne.TryDequeue(out var game))
            {
                if (sweeping == null) continue;
                sweptGames[game.Address] = game;
                changed = true;
            }
            while (sweptAll.TryDequeue(out var result))
            {
                if (sweeping == null) continue;
                // The sweep's whole answer: games gone since the last one go.
                sweptGames.Clear();
                foreach (var game in result.Games) sweptGames[game.Address] = game;
                lastSweep = result;
                changed = true;
                noticesAt = -100;
                var said = $"{string.Join(",", result.Games.Select((g) => g.Address))}|{result.Blocked}|{result.Refused > 0}";
                if (said != sweepSaid) log.Write($"[lan] búsqueda: {result}");
                sweepSaid = said;
            }
            if (changed) MergeGames();
            Notices(Time.realtimeSinceStartup);
            if (now - errorMinute > TimeSpan.FromMinutes(1))
            {
                errorMinute = now;
                errorsThisMinute = 0;
            }
            while (errors.TryDequeue(out var line))
                if (errorsThisMinute++ < ErrorsPerMinute) Report(line);
            using (PumpMarker.Auto()) session?.Pump();
            if (campaignRun != null) using (CampaignRunMarker.Auto()) campaignRun.Tick(this, Time.realtimeSinceStartup);
            if (measure != null) using (MeasureMarker.Auto()) measure.Tick(this, Time.realtimeSinceStartup);
        }

        /// <summary>The window lost or got the focus: the game out of sight, or back (the `away` message).</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (session == null) return;
            if (focused) session.Awake();
            else session.Asleep();
        }

        private void OnApplicationPause(bool paused)
        {
            OnApplicationFocus(!paused);
        }

        /// <summary>Quitting: the partner hears the host is gone (the game saved), then the connection goes.</summary>
        private void OnApplicationQuit()
        {
            Shut();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            Shut();
            Application.logMessageReceivedThreaded -= OnLog;
            instance = null;
        }

        private void Shut()
        {
            StopLooking();
            CloseHost(true);
            Drop();
        }

        /// <summary>The app's errors and exceptions (any thread), for red.log: whoever hosts sees what went wrong on the partner's screen.</summary>
        private void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            var at = stack.Split('\n').FirstOrDefault((l) => l.Trim().Length > 0)?.Trim();
            errors.Enqueue(at != null ? $"[error] {condition} · {at}" : $"[error] {condition}");
        }
    }
}

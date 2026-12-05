using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bastion.Net;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// The engine's campaign as the room asks for it (Net/EngineCampaignRules.cs) against TypeScript's: missions of
    /// the campaign launched as room.ts launchCampaignMission does, with the same seed, must come out the same, to the
    /// last field and the Rng after (golden/net/launch.json, record-launch.ts).
    /// </summary>
    public class NetEngineCampaignTests
    {
        private static readonly string Golden = Path.Combine(AppContext.BaseDirectory, "golden");

        private static readonly JArray Launched = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(Golden, "net", "launch.json")))["missions"]!;

        public static IEnumerable<object[]> Sources() => Launched.Select((m) => new object[] { (string)m["source"]! });

        /// <summary>A campaign of golden/campaign/ by record-launch.ts's name for it: states.json#name or saves/file.</summary>
        private static JToken CampaignOf(string source)
        {
            if (source.StartsWith("states.json#"))
            {
                var name = source.Substring("states.json#".Length);
                var states = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(Golden, "campaign", "states.json")))["states"]!;
                return states.Single((s) => (string)s["name"]! == name)["campaign"]!;
            }
            return JObject.Parse(File.ReadAllText(Path.Combine(Golden, "campaign", source)))["campaign"]!;
        }

        [Theory]
        [MemberData(nameof(Sources))]
        public void AMissionIsLaunchedAsTheTypeScriptHostDoes(string source)
        {
            var recorded = Launched.Single((m) => (string)m["source"]! == source);
            var c = CampaignOf(source).ToObject<CampaignState>(Json.Serializer)!;
            var before = Json.Write(c);
            var rng = new Rng((int)recorded["seed"]!);
            var made = new EngineCampaignRules().LaunchMission(c, rng);
            Assert.NotNull(made);
            Assert.Equal(Campaign.ActiveOffer(c)!.Name, made!.Value.name);
            var difference = Json2.FirstDifference(Json2.Clean(recorded["state"]!), Json2.Clean(JObject.Parse(Json.Write(made.Value.state))));
            Assert.True(difference == null, $"{source}: {difference}");
            Assert.Equal(recorded["rng"]!.Select((x) => (long)x), rng.State);
            // It only reads the campaign: the room broadcasts it as it was.
            Assert.Equal(before, Json.Write(c));
        }

        [Fact]
        public void WithoutAnOperationChosenNothingIsLaunched()
        {
            var c = CampaignOf("states.json#mission-2").ToObject<CampaignState>(Json.Serializer)!;
            Assert.Null(c.ActiveMission);
            Assert.Null(new EngineCampaignRules().LaunchMission(c, new Rng(1)));
        }

        /// <summary>A room with the engine's rules and campaign, on a save of its own: what the game's host runs.</summary>
        private sealed class Host : IDisposable
        {
            public readonly string Dir = Path.Combine(Path.GetTempPath(), "bastion-campana-motor-" + Guid.NewGuid().ToString("N"));
            public readonly List<string> Log = new List<string>();
            public readonly FakeClock Clock = new FakeClock();
            public Room Room;

            /// <summary>Told each stage's line by the room (Room's stageNoted): one that throws stands for a failing line.</summary>
            public Action<string>? StageNoted;
            private int peers;

            public Host()
            {
                Room = Make();
            }

            public string SavePath => Path.Combine(Dir, "save.json");

            public Room Make()
            {
                var rules = new EngineCampaignRules();
                return new Room(new SaveStore(SavePath, Log.Add, rules), new EngineRules(), "1.0.0", null, Clock, new Rng(11), null, rules, stageNoted: StageNoted);
            }

            /// <summary>The campaign as the room last saved it.</summary>
            public CampaignState Saved()
            {
                return new SaveStore(SavePath, null, new EngineCampaignRules()).Load()!.Campaign!;
            }

            public void Advance(long ms)
            {
                Clock.Advance(ms);
                Room.Pump();
            }

            public MemoryEnd Join(string name, string? token = null)
            {
                var (player, host) = MemoryEnd.Pair("jugador", $"10.0.0.{++peers}:5000");
                Room.Connect(host);
                Room.Pump();
                Say(player, new { t = "hello", name, token, version = "1.0.0" });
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
                    Directory.Delete(Dir, true);
                }
                catch (Exception)
                {
                    /* a temporary folder */
                }
            }
        }

        private static JToken CampaignSent(MemoryEnd player) => player.Take("campaign").Last()["state"]!;


        private static object Ccmd(object cmd) => new { t = "ccmd", cmd };

        /// <summary>The ids of the run's nodes in `row`, as both heard them.</summary>
        private static List<string> RowOf(JToken campaign, int row) => campaign["run"]!["nodes"]!.Where((n) => (int)n["row"]! == row).Select((n) => (string)n["id"]!).ToList();

        /// <summary>Ana and Pepe out on a run, by Ana's proposals and Pepe's yes, and into the fight of the first row's first node.</summary>
        private static void GoOut(Host host, MemoryEnd ana, MemoryEnd pepe)
        {
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            var node = RowOf(CampaignSent(ana), 1).First();
            host.Say(ana, Ccmd(new { type = "chooseNode", node }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal("mission", host.Room.Summary().phase);
        }

        [Fact]
        public void TwoCommandersGoOutOnARunAndChooseTheirWay()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            host.Say(ana, new { t = "newCampaign" });
            // A campaign of runs (16/11): two soldiers each, with their knives; one each going out, on the motorbike's two seats (N4).
            var c = CampaignSent(pepe);
            Assert.Equal(Campaign.RunsCampaignVersion, (int)c["version"]!);
            Assert.Equal(new[] { 0, 1 }, c["players"]!.Select((x) => (int)x));
            Assert.Equal(2, c["squad"]!.Count());
            Assert.All(c["soldiers"]!, (s) => Assert.Equal(FoundWeaponIds.Knife, (string?)s["kit"]!["melee"]!["type"]));
            // Out, by Ana's proposal and Pepe's yes.
            host.Say(ana, Ccmd(new { type = "startRun" }));
            Assert.Equal("startRun", (string?)CampaignSent(pepe)["proposal"]!["action"]!["type"]);
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            c = CampaignSent(ana);
            Assert.Equal(RunPhases.Choose, (string?)c["run"]!["phase"]);
            // The way, by Pepe's proposal and Ana's yes: a node of the first row, a fight.
            var node = RowOf(c, 1).First();
            host.Say(pepe, Ccmd(new { type = "chooseNode", node }));
            host.Say(ana, Ccmd(new { type = "vote", accept = true }));
            var after = host.Saved();
            Assert.Equal((node, RunPhases.Fight, 1), (after.Run!.At, after.Run.Phase, after.NodesPlayed ?? 0));
            Assert.Null(after.Proposal);
            Assert.NotEmpty(pepe.Take("campaign"));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo"));
        }

        /// <summary>Ana and Pepe out on a run, on the map: the first row's nodes, as both heard them.</summary>
        private static List<string> OnTheMap(Host host, MemoryEnd ana, MemoryEnd pepe)
        {
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            var row = RowOf(CampaignSent(ana), 1);
            Assert.True(row.Count >= 2);
            return row;
        }

        /// <summary>
        /// 0.14.23: a way each (SecondProposal): each has answered the other's with their own, so the room says yes for nobody
        /// when the 30 s go by, and both hear the wait is over. One taken back, the other's is alone: its 30 s again, whole.
        /// </summary>
        [Fact]
        public void TwoWaysPendingWaitForTheirPlayers()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var row = OnTheMap(host, ana, pepe);
            host.Say(ana, Ccmd(new { type = "chooseNode", node = row[0] }));
            Assert.Equal(30_000, (long)pepe.Take("deadline").Last()["ms"]!);
            host.Advance(20_000);
            host.Say(pepe, Ccmd(new { type = "chooseNode", node = row[1] }));
            Assert.Null(ana.Take("deadline").Last()["ms"]);
            host.Advance(60_000);
            var c = host.Saved();
            Assert.Equal((RunPhases.Choose, 0, 1), (c.Run!.Phase, c.Proposal!.By, c.SecondProposal!.By));
            host.Say(pepe, Ccmd(new { type = "withdraw" }));
            Assert.Equal(30_000, (long)pepe.Take("deadline").Last()["ms"]!);
            host.Advance(29_999);
            Assert.Equal(RunPhases.Choose, host.Saved().Run!.Phase);
            host.Advance(1);
            c = host.Saved();
            Assert.Equal((row[0], RunPhases.Fight), (c.Run!.At, c.Run.Phase));
            Assert.Contains(host.Log, (l) => l.StartsWith("[campaña] Propuesta sin respuesta de Pepe"));
        }

        /// <summary>0.14.23: with a way each, the one who goes doesn't answer: 30 s after, the way of whoever stays goes.</summary>
        [Fact]
        public void WithAWayEachTheOneWhoStaysHasTheirs()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var row = OnTheMap(host, ana, pepe);
            host.Say(ana, Ccmd(new { type = "chooseNode", node = row[0] }));
            host.Say(pepe, Ccmd(new { type = "chooseNode", node = row[1] }));
            ana.Close("dormido");
            host.Room.Pump();
            Assert.Equal(30_000, (long)pepe.Take("deadline").Last()["ms"]!);
            host.Advance(29_999);
            Assert.Equal(RunPhases.Choose, host.Saved().Run!.Phase);
            host.Advance(1);
            var c = host.Saved();
            Assert.Equal((row[1], RunPhases.Fight), (c.Run!.At, c.Run.Phase));
            Assert.Null(c.Proposal);
            Assert.Null(c.SecondProposal);
            Assert.Contains(host.Log, (l) => l.StartsWith("[campaña] Propuesta sin respuesta de Ana"));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo"));
        }

        [Fact]
        public void ARunGoesHomeFromARefugeOnly()
        {
            // G22 (Arturo, 18/11, cuadro 72): from the map, the room says no and the run goes on (home from a Refuge: the
            // engine's RunHomeTests); the room on the base, as before, once one does (RunsCampaignTests, the old runs).
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            Assert.NotNull(host.Saved().Run);
            host.Say(ana, Ccmd(new { type = "endRun" }));
            Assert.Equal(RunTexts.EndFromRefuge, (string?)ana.Take("rejected").Single()["message"]);
            Assert.NotNull(host.Saved().Run);
            Assert.NotNull(CampaignSent(ana)["run"]);
        }

        /// <summary>Ana and Pepe at a Refuge of a run (RunsHelpers.GoTo), from a save: the room opened on it, both in their seats.</summary>
        private static (MemoryEnd ana, MemoryEnd pepe) AtARefuge(Host host)
        {
            var c = RunsHelpers.Two();
            RunsHelpers.GoTo(c, NodeKinds.Refuge);
            Assert.Null(Runs.Refusal(c, new EndRunAction(), RunsHelpers.Both));
            Directory.CreateDirectory(host.Dir);
            var save = new JObject
            {
                ["version"] = 6,
                ["seats"] = new JArray(new JObject { ["slot"] = 0, ["name"] = "Ana", ["token"] = "ficha-0" }, new JObject { ["slot"] = 1, ["name"] = "Pepe", ["token"] = "ficha-1" }),
                ["phase"] = "base",
                ["mode"] = "campaign",
                ["campaign"] = JObject.Parse(Json.Write(c)),
                ["resultApplied"] = false,
                ["rng"] = new JArray(1, 2, 3, 4),
            };
            File.WriteAllText(host.SavePath, save.ToString());
            host.Room = host.Make();
            var ana = host.Join("Ana", "ficha-0");
            var pepe = host.Join("Pepe", "ficha-1");
            Assert.NotNull(CampaignSent(pepe)["run"]);
            return (ana, pepe);
        }

        /// <summary>
        /// J02 (cuadro 232, 5/12): «volver a la base» nobody answers is a no, the expedition goes on: the proposal taken back
        /// (no «Propuesta rechazada»), both told the wait ran out with a no, and red.log says so.
        /// </summary>
        [Fact]
        public void AReturnHomeNobodyAnswersLeavesTheRunGoingOn()
        {
            using var host = new Host();
            var (ana, pepe) = AtARefuge(host);
            host.Say(ana, Ccmd(new { type = "endRun" }));
            Assert.Equal("endRun", (string?)CampaignSent(pepe)["proposal"]!["action"]!["type"]);
            Assert.Equal(30_000, (long)pepe.Take("deadline").Last()["ms"]!);
            host.Advance(29_999);
            Assert.NotNull(host.Saved().Proposal);
            foreach (var p in new[] { ana, pepe }) while (p.Heard.TryDequeue(out _)) { }
            host.Advance(1);
            // The wait's end first, then the campaign without the proposal: a screen knows why it went as it goes (UI).
            var heard = pepe.Heard.Select((m) => (string?)JObject.Parse(m)["t"]).Where((t) => t == "deadline" || t == "campaign").ToList();
            Assert.Equal(new[] { "deadline", "campaign" }, heard);
            var c = host.Saved();
            Assert.NotNull(c.Run);
            Assert.Null(c.Proposal);
            Assert.DoesNotContain(c.Log, (l) => l.Text.StartsWith("Propuesta rechazada"));
            foreach (var p in new[] { ana, pepe })
            {
                var told = CampaignSent(p);
                Assert.Null(told["proposal"]);
                Assert.NotNull(told["run"]);
                var over = Assert.Single(p.Take("deadline"));
                Assert.Equal(("proposal", true, false), ((string?)over["kind"], (bool?)over["expired"], (bool?)over["accepted"]));
                Assert.Null(over["ms"]);
            }
            Assert.Contains($"[campaña] Propuesta sin respuesta de Pepe: {RunTexts.EndRunText}, sigue la expedición", host.Log);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo"));
            // Asked again, it waits its 30 s again, whole.
            host.Say(pepe, Ccmd(new { type = "endRun" }));
            Assert.Equal(30_000, (long)ana.Take("deadline").Last()["ms"]!);
        }

        /// <summary>
        /// J02 (cuadro 232): both press «volver» at once, both orders in before the room reads either: the second is a yes
        /// to the first (RunCommands.Propose), the squad goes home once and both hear the same campaign; nobody turned away.
        /// </summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void BothGoingHomeAtOnceGoHomeOnce(int first)
        {
            using var host = new Host();
            var (ana, pepe) = AtARefuge(host);
            var players = new[] { ana, pepe };
            var order = new JObject { ["t"] = "ccmd", ["cmd"] = new JObject { ["type"] = "endRun" } }.ToString();
            players[first].Send(order);
            players[1 - first].Send(order);
            host.Room.Pump();
            var c = host.Saved();
            Assert.Null(c.Run);
            Assert.Null(c.Proposal);
            Assert.Single(c.Log, (l) => l.Text == RunTexts.RunEnded || l.Text == RunTexts.RunEndedHurt);
            Assert.Empty(ana.Take("rejected"));
            Assert.Empty(pepe.Take("rejected"));
            var (hers, his) = (CampaignSent(ana), CampaignSent(pepe));
            Assert.True(JToken.DeepEquals(hers, his));
            Assert.Null(hers["run"]);
            // No wait left running: nothing more said in 30 s.
            host.Advance(30_000);
            Assert.Empty(ana.Take("campaign"));
            Assert.Null(host.Saved().Run);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.Contains("sin respuesta"));
        }

        [Fact]
        public void OnTheBaseTheSquadIsForWhoIsIn()
        {
            // Gameplay, 16/11: with no run under way, the seats are shared out again whenever one comes or goes, so nobody
            // has to take soldiers out for the other's (StartRunRefusal, the most each player takes).
            // Two each (the start before the 0.14.19), so Ana alone has one of her own for the seat Pepe leaves.
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var token = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            (ana, pepe) = TwoEach(host, anaToken, token);
            int Theirs(CampaignState c, int slot) => c.Squad.Count((id) => c.Soldiers.Single((s) => s.Id == id).Owner == slot);
            Assert.Equal((1, 1), (Theirs(host.Saved(), 0), Theirs(host.Saved(), 1)));
            pepe.Close("se va");
            host.Room.Pump();
            Assert.Equal((2, 0), (Theirs(host.Saved(), 0), Theirs(host.Saved(), 1)));
            Assert.Equal(2, CampaignSent(ana)["squad"]!.Count());
            pepe = host.Join("Pepe", token);
            Assert.Equal((1, 1), (Theirs(host.Saved(), 0), Theirs(host.Saved(), 1)));
            // Out, the squad stays as it went.
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.NotNull(host.Saved().Run);
        }

        [Fact]
        public void APartnerJoiningARunUnderWayIsHandedHalfTheSquad()
        {
            // Runs.AddPlayer (16/11; note 9, 28/11; cuadro 206, 0.14.19): Ana went out alone with her one soldier; Pepe,
            // coming, gets one of his own, and with nothing to lend it joins the run: nothing lent (RunState.hands).
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            var squad = host.Saved().Run!.Squad;
            Assert.Single(squad);
            var pepe = host.Join("Pepe");
            var c = CampaignSent(pepe);
            Assert.Null((c["run"]!["hands"] as JObject)?.Properties().FirstOrDefault());
            var his = c["soldiers"]!.Where((s) => (int)s["owner"]! == 1).Select((s) => (string)s["id"]!).ToList();
            var mine = Assert.Single(his);
            Assert.Contains(mine, c["run"]!["squad"]!.Select((id) => (string)id!));
            Assert.Contains(squad.Single(), c["run"]!["squad"]!.Select((id) => (string)id!));
            Assert.NotEmpty(ana.Take("campaign"));
        }

        [Fact]
        public void APartnerArrivingLateGetsSoldiersOfTheirOwnInTheSquad()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            Assert.Equal(new[] { 0 }, CampaignSent(ana)["players"]!.Select((x) => (int)x));
            var pepe = host.Join("Pepe");
            var c = CampaignSent(pepe);
            Assert.Equal(new[] { 0, 1 }, c["players"]!.Select((x) => (int)x));
            var theirs = c["soldiers"]!.Where((s) => (int)s["owner"]! == 1).Select((s) => (string)s["id"]!).ToList();
            Assert.NotEmpty(theirs);
            Assert.Contains(c["squad"]!.Select((x) => (string)x!), (id) => theirs.Contains(id));
        }

        /// <summary>
        /// A vote of the runs (going out) goes ahead with nobody answering, as the base's proposals did (Ana's notes of 2/11,
        /// #4: «Un desertor», that the players saw reach nought and not go ahead). Whoever proposes it, host or guest, the
        /// room says yes for the other after 30 s; with their window out of sight, after 5 min; dropped, as when here or away.
        /// </summary>
        [Theory]
        [InlineData(0, "here", 30_000L)]
        [InlineData(1, "here", 30_000L)]
        [InlineData(0, "away", Room.AwayGraceMs)]
        [InlineData(1, "away", Room.AwayGraceMs)]
        [InlineData(0, "gone", 30_000L)]
        [InlineData(1, "away and gone", Room.AwayGraceMs)]
        public void AVoteNobodyAnswersGoesAhead(int by, string other, long wait)
        {
            using var host = new Host();
            var players = new[] { host.Join("Ana"), host.Join("Pepe") };
            host.Say(players[0], new { t = "newCampaign" });
            var (proposer, answerer) = (players[by], players[1 - by]);
            host.Say(proposer, Ccmd(new { type = "startRun" }));
            Assert.Equal("startRun", (string?)CampaignSent(answerer)["proposal"]!["action"]!["type"]);
            if (other.StartsWith("away")) host.Say(answerer, new { t = "away", away = true });
            if (other.EndsWith("gone"))
            {
                answerer.Close("dormido");
                host.Room.Pump();
            }
            if (wait > 30_000)
            {
                // Away: at 30 s the wait goes on, and both see what is left of the five minutes («se acepta sola en 4:30»).
                host.Advance(30_000);
                Assert.Equal(wait - 30_000, (long)proposer.Take("deadline").Last()["ms"]!);
                host.Advance(wait - 30_000 - 1);
            }
            else host.Advance(wait - 1);
            Assert.Null(host.Saved().Run);
            host.Advance(1);
            // Out: and both hear it is over.
            var c = host.Saved();
            Assert.NotNull(c.Run);
            Assert.Null(c.Proposal);
            var told = CampaignSent(proposer);
            Assert.Null(told["proposal"]);
            Assert.NotNull(told["run"]);
            var over = proposer.Take("deadline").Last();
            Assert.Null(over["ms"]);
            // J02: both told it ran out, and the room's answer (a yes, but to going home).
            Assert.Equal((true, true), ((bool?)over["expired"], (bool?)over["accepted"]));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo"));
            // red.log says so, and, away, that it waited for them.
            var name = by == 0 ? "Pepe" : "Ana";
            Assert.Contains($"[campaña] Propuesta sin respuesta de {name}: {RunTexts.StartRunText(1)}, sigue adelante", host.Log);
            Assert.Equal(wait > 30_000, host.Log.Contains($"[campaña] {name} no tiene el juego a la vista: la propuesta espera 270 s más"));
        }

        [Fact]
        public void AnOrderTheCampaignRefusesSaysWhyAndIsLogged()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            var first = CampaignSent(ana)["soldiers"]![0]!;
            var soldier = (string)first["id"]!;
            // A new campaign has no supplies for the stash's first upgrade.
            var price = Content.UpgradePrices[UpgradeIds.Stash][0];
            host.Say(ana, Ccmd(new { type = "upgrade", upgrade = UpgradeIds.Stash }));
            Assert.Equal(RunTexts.Missing(price), (string?)ana.Take("rejected").Single()["message"]);
            Assert.Empty(ana.Take("campaign"));
            Assert.Contains($"[campaña] Ana (puesto 1): «upgrade» rechazada: {RunTexts.Missing(price)}", host.Log);
            // A medicine that isn't there, for her own soldier: red.log says whose soldier it was, and how it stood.
            host.Say(ana, Ccmd(new { type = "useGear", gear = "g999", soldier }));
            Assert.NotEmpty((string?)ana.Take("rejected").Single()["message"]!);
            Assert.Contains(host.Log, (l) => l.StartsWith("[campaña] Ana (puesto 1): «useGear» rechazada: ") && l.Contains($" · {(string)first["name"]!} ({soldier}), de 1, vivo,"));
        }

        /// <summary>
        /// 0.14.23: a characteristic point through the room, to one of the characteristics only; the soldier's line in red.log
        /// says the skill points as Characteristics counts them.
        /// </summary>
        [Fact]
        public void APointGoesOnlyToACharacteristic()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            var soldier = (string)CampaignSent(ana)["soldiers"]![0]!["id"]!;
            host.Say(ana, Ccmd(new { type = "spendStat", soldier, stat = "vuelo" }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            Assert.Single(host.Log, "[sala] Ana: mensaje no válido (ccmd spendStat)");
            host.Say(ana, Ccmd(new { type = "unlock", soldier, cell = Board.BoardCells.Keys.First() }));
            var s = host.Saved().Soldiers.Single((x) => x.Id == soldier);
            Assert.Contains(host.Log, (l) => l.Contains($"{s.Name} ({soldier}), de 1, vivo, {Characteristics.SkillPointsLeft(s)} puntos"));
        }

        /// <summary>
        /// M10 (cuadro 141): a sale at the Trade through the room, checked as a purchase. Without its soldier's or its gear's
        /// id it is turned away («Mensaje no válido.», red.log once); well formed, the campaign's rules say why not away from
        /// a Trade, and nothing is sold.
        /// </summary>
        [Fact]
        public void ASaleIsCheckedAsAPurchaseIs()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            var first = CampaignSent(ana)["soldiers"]![0]!;
            var soldier = (string)first["id"]!;
            var gear = (string)first["kit"]!["melee"]!["id"]!;
            host.Say(ana, Ccmd(new { type = "sellGear", soldier = "", gear }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            host.Say(ana, Ccmd(new { type = "sellGear", soldier, gear = new string('g', 40) }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            Assert.Single(host.Log, "[sala] Ana: mensaje no válido (ccmd sellGear)");
            host.Say(ana, Ccmd(new { type = "sellGear", soldier, gear }));
            Assert.Equal(RunTexts.NotAtStop, (string?)ana.Take("rejected").Single()["message"]);
            Assert.Empty(ana.Take("campaign"));
            Assert.Equal(gear, host.Saved().Soldiers.Single((s) => s.Id == soldier).Kit!.Melee!.Id);
        }

        /// <summary>
        /// The base's Taller and Chatarrero (0.14.10, Gameplay's): a ware the workshop doesn't have, or a gear's id out of
        /// size, is a malformed message the room turns away with its line, before the engine; the trunk as a gear's place
        /// passes the room's check.
        /// </summary>
        [Fact]
        public void TheWorkshopAndTheScrapAreCheckedByTheRoom()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            host.Say(ana, new { t = "newCampaign" });
            CampaignSent(ana);
            host.Say(ana, Ccmd(new { type = "workshop", ware = "noEsUnaMercancia" }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            host.Say(ana, Ccmd(new { type = "scrapGear", gear = "" }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            host.Say(ana, Ccmd(new { type = "scrapGear", gear = new string('g', 40) }));
            Assert.Equal("Mensaje no válido.", (string?)ana.Take("error").Single()["message"]);
            Assert.Single(host.Log, "[sala] Ana: mensaje no válido (ccmd workshop)");
            // (One line for each kind: the second malformed scrapGear is turned away without another.)
            Assert.Single(host.Log, "[sala] Ana: mensaje no válido (ccmd scrapGear)");
            // Well formed, they reach the engine (whatever it answers, not the room's «no válido»).
            host.Say(ana, Ccmd(new { type = "workshop", ware = Content.WorkshopWares.Keys.First() }));
            host.Say(ana, Ccmd(new { type = "scrapGear", gear = "g1" }));
            host.Say(ana, Ccmd(new { type = "moveGear", gear = "g1", to = "trunk", slot = "pack", x = 0, y = 0 }));
            Assert.Empty(ana.Take("error"));
        }

        [Fact]
        public void ACampaignOfBeforeTheRunsIsKeptAsideWhenTheHostOpens()
        {
            using var host = new Host();
            Directory.CreateDirectory(host.Dir);
            var save = new JObject
            {
                ["version"] = 6,
                ["seats"] = new JArray(new JObject { ["slot"] = 0, ["name"] = "Ana", ["token"] = "ficha-0" }),
                ["phase"] = "base",
                ["mode"] = "campaign",
                ["campaign"] = CampaignOf("saves/v24.json"),
                ["resultApplied"] = false,
                ["rng"] = new JArray(1, 2, 3, 4),
                ["missionKind"] = "elimination",
                ["skirmishMap"] = "city",
                ["skirmishVeterans"] = true,
            };
            File.WriteAllText(host.SavePath, save.ToString());
            host.Room = host.Make();
            Assert.Equal("lobby", host.Room.Summary().phase);
            var ana = host.Join("Ana", "ficha-0");
            Assert.Equal($"save.{SaveStore.OutdatedLabel}.json", (string?)ana.Take("room").Last()["setAside"]);
            Assert.Empty(ana.Take("campaign"));
            // A new one is of runs.
            host.Say(ana, new { t = "newCampaign" });
            Assert.Equal(Campaign.RunsCampaignVersion, (int)CampaignSent(ana)["version"]!);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.Contains("ilegible"));
        }

        /// <summary>
        /// A campaign mission opened again with the partner not here yet (UI's test of the 0.11.7: the host's soldiers all
        /// down, a bad mission left and «Continuar campaña»): the squad's turn waits for them as for one whose laptop went to
        /// sleep (AwayGraceMs), and both hear how long; past that, it ends as after any drop.
        /// </summary>
        [Theory]
        [InlineData("save")]
        [InlineData("continue")]
        public void AMissionOpenedAgainLeavesThePartnersSoldiersToTheOneHere(string how)
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            // Ana's soldiers all down, as the save keeps it.
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom && u.Owner == 0))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            var turn = save.State.Turn;
            Assert.Equal(Teams.Xcom, save.State.ActiveTeam);
            Assert.Contains(save.State.Units, (u) => u.Team == Teams.Xcom && u.Owner == 1 && u.Alive && u.Ap > 0);
            if (how == "save") save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.Room = host.Make();
            ana = host.Join("Ana");
            if (how == "continue") host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal("mission", host.Room.Summary().phase);
            var s = new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!;
            Assert.Equal((turn, Teams.Xcom), (s.Turn, s.ActiveTeam));
            // Nobody waited for (Arturo, 7/11: «no esperar nunca»; since the 0.11.8 it was AwayGraceMs): Pepe's soldiers are
            // Ana's at once, and the squad's turn waits for them as for her own (Rules.MaybeEndXcomTurn), however long.
            Assert.Equal(0, s.Command);
            var partner = Players(ana.Take("room").Last()).Single((p) => (int)p["slot"]! == 1);
            Assert.False((bool)partner["connected"]!);
            Assert.Null(partner["graceMs"]);
            host.Advance(Room.AwayGraceMs + 2000);
            s = new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!;
            Assert.Equal((turn, Teams.Xcom, 0), (s.Turn, s.ActiveTeam, s.Command));
            Assert.DoesNotContain(ana.Take("events").SelectMany((m) => m["events"]!), (e) => (string?)e["t"] == "turnBegan");
            if (how == "continue")
            {
                // Pepe comes: the turn is still the squad's, and the command goes to Pepe, from Ana with nobody of Ana's own to move
                // (Rules.SyncTurn, AutoPassCommand).
                pepe = host.Join("Pepe");
                host.Advance(2000);
                s = new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!;
                Assert.Equal((turn, Teams.Xcom), (s.Turn, s.ActiveTeam));
                Assert.Equal(1, s.Command);
            }
            else
            {
                // Pepe doesn't: it ends when Ana says so.
                host.Say(ana, new { t = "cmd", cmd = new { type = "endTurn", ready = true } });
                host.Advance(2000);
                s = new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!;
                Assert.True(s.Turn > turn || s.Outcome != null);
            }
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo"));
        }

        /// <summary>
        /// R22 (Red, 23/11): the stage going on is in the room's message (savedCampaign.inMission) in the mission as in the
        /// lobby, whether the save opens straight into it or is continued from the lobby: whoever comes in from the start
        /// screen gets its name on the window (AppFlow.WindowFor), which without it said «ESCARAMUZA».
        /// </summary>
        [Theory]
        [InlineData("save")]
        [InlineData("continue")]
        public void TheStageGoingOnIsNamedInTheRoomsMessage(string how)
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            var name = SaveStore.MissionName(SavedState(host));
            Assert.False(string.IsNullOrEmpty(name));
            Assert.Equal(name, InMissionHeard(ana));
            host.Say(ana, new { t = "backToMenu" });
            Assert.Equal(name, InMissionHeard(ana));
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            if (how == "save") save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.Room = host.Make();
            ana = host.Join("Ana");
            if (how == "continue")
            {
                Assert.Equal(name, InMissionHeard(ana));
                host.Say(ana, new { t = "continueCampaign" });
            }
            Assert.Equal("mission", host.Room.Summary().phase);
            Assert.Equal(name, InMissionHeard(ana));
            pepe = host.Join("Pepe");
            Assert.Equal(name, InMissionHeard(pepe));
        }

        /// <summary>
        /// R22: a stage over (its squad down as the room opens it, over as soon as Ana is in) is no longer named: who comes in
        /// after, Pepe, hears nothing going on.
        /// </summary>
        [Fact]
        public void AStageOverIsNotNamedInTheRoomsMessage()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.Room = host.Make();
            host.Join("Ana", anaToken);
            host.Advance(2000);
            Assert.NotNull(SavedState(host).Outcome);
            pepe = host.Join("Pepe", pepeToken);
            Assert.Null(InMissionHeard(pepe));
        }

        /// <summary>The stage going on or left half played as `player` last heard the room name it; null, none.</summary>
        private static string? InMissionHeard(MemoryEnd player)
        {
            var saved = player.Take("room").Last()["savedCampaign"];
            return saved is JObject o ? (string?)o["inMission"] : null;
        }

        private static List<JObject> Players(JObject room) => ((JArray)room["players"]!).Cast<JObject>().ToList();

        [Theory]
        [InlineData(MissionKinds.Recovery, null)]
        [InlineData(MissionKinds.Sabotage, 7)]
        public void AMissionSavedBeforeIsBroughtUpToDate(string kind, int? clock)
        {
            // A mission saved half played in the 0.11.9, with a clock and no movement spent (Unit.moves null): the clock only
            // where there is one now, the sabotage's alarm (Arturo, 5/11 #1), and the whole turn's movement (#14).
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            save.State!.Mission.Kind = kind;
            save.State.Mission.TurnsLeft = 7;
            foreach (var u in save.State.Units) u.Moves = null;
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.Room = host.Make();
            ana = host.Join("Ana");
            var s = ana.Take("snapshot").Last()["state"]!.ToObject<GameState>(Json.Serializer)!;
            Assert.Equal(clock, s.Mission.TurnsLeft);
            Assert.All(Grid.Combatants(s, Teams.Xcom), (u) => Assert.Equal(Paths.FullMoves(u), Paths.MoveBudget(u)));
        }

        /// <summary>The state of the mission as `player` last heard it whole.</summary>
        private static GameState SnapshotOf(MemoryEnd player) => player.Take("snapshot").Last()["state"]!.ToObject<GameState>(Json.Serializer)!;

        /// <summary>The room opened again on its save (the host closed and continued), both back in by their tokens.</summary>
        private static (MemoryEnd ana, MemoryEnd pepe) Reopen(Host host, string anaToken, string pepeToken)
        {
            host.Room = host.Make();
            return (host.Join("Ana", anaToken), host.Join("Pepe", pepeToken));
        }

        /// <summary>
        /// Another soldier for each player, at the base: the start of before the 0.14.19 (two each; Runs.StartSoldiers is one
        /// since, cuadro 206), for what is measured with someone left at the base besides the one going out.
        /// </summary>
        private static void OneMoreEach(CampaignState c)
        {
            foreach (var p in c.Players.ToList()) Runs.NewSoldier(c, p, new Rng(40 + p));
        }

        /// <summary>OneMoreEach saved, the room opened again on it and gone on with, as after a restart: the two back in.</summary>
        private static (MemoryEnd ana, MemoryEnd pepe) TwoEach(Host host, string anaToken, string pepeToken)
        {
            Rewrite(host, OneMoreEach);
            var (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            return (ana, pepe);
        }

        /// <summary>
        /// N9 (Red, 17/11): a survivor (N2) through the room, two players and the motorbike's two seats: a Rescate's, and one
        /// loose in a Saqueo (RunMap.LooseSurvivor). Nobody's till talked to; then the talker's on both screens, the
        /// partner's orders for them turned away; theirs still after the partner comes back and after the host closes and
        /// continues; the partner's to order with the talker gone.
        /// </summary>
        [Theory]
        [InlineData(NodeKinds.Rescue)]
        [InlineData(NodeKinds.Normal)]
        public void TheSurvivorIsTheTalkersOnBothScreensAndStaysSo(string kind)
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal(2, host.Saved().Run!.Squad.Count);
            // The first row's first node made that kind (as RunsHelpers.GoTo) in the save, a Saqueo on a map with a survivor
            // loose (its seed), and the host opens it again.
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            var n = RunMap.Choices(save.Campaign!.Run!)[0];
            n.Kind = kind;
            n.Modifier = null;
            if (n.Seed == null)
            {
                n.Seed = 4242 + n.Row;
                n.Site = Places.Country;
            }
            if (kind != NodeKinds.Rescue)
            {
                while (!RunMap.LooseSurvivor(n)) n.Seed++;
            }
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            host.Say(ana, Ccmd(new { type = "chooseNode", node = n.Id }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal("mission", host.Room.Summary().phase);
            var s = SnapshotOf(pepe);
            Assert.Equal(kind == NodeKinds.Rescue ? MissionKinds.Rescue : MissionKinds.Scavenge, s.Mission.Kind);
            var id = s.Mission.Survivor!;
            Assert.Equal(kind == NodeKinds.Rescue ? id : null, s.Mission.ObjectiveUnit);
            var vip = s.Units.Single((u) => u.Id == id);
            Assert.True(vip.Captive);
            Assert.Null(vip.Owner);
            Assert.Equal(new[] { 0, 1 }, s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null).Select((u) => u.Owner ?? -1).OrderBy((o) => o));
            // Whoever has the command, their soldier beside the survivor (as the save keeps it), and the host opens it again.
            var talker = s.Command ?? 0;
            var partner = 1 - talker;
            Assert.Equal(id, SnapshotOf(ana).Mission.Survivor);
            save = store.Load()!;
            var by = save.State!.Units.First((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Owner == talker);
            by.Pos = Beside(save.State, save.State.Units.Single((u) => u.Id == id));
            // A seat free on La Lata: with it full the survivor offers a trade and goes (note 2 of the 0.14.19, cuadro 205;
            // Gameplay's Rules.NoSeatFor), and what is measured here is one who joins.
            save.State.Mission.Seats = save.State.Units.Count((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Alive) + 1;
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            var players = new[] { ana, pepe };
            foreach (var p in players) p.Take("events");
            host.Say(players[talker], new { t = "cmd", cmd = new { type = "ability", unit = by.Id, ability = AbilityIds.Talk } });
            Assert.Empty(players[talker].Take("rejected"));
            // Both hear it: the survivor is the talker's.
            foreach (var p in players)
            {
                var rescued = p.Take("events").SelectMany((m) => m["events"]!).Single((e) => (string?)e["t"] == "vipRescued");
                Assert.Equal((id, by.Id, talker), ((string?)rescued["unit"], (string?)rescued["by"], (int?)rescued["owner"]));
            }
            // The partner, given the command, can't order them.
            host.Say(players[talker], new { t = "cmd", cmd = new { type = "pass" } });
            var to = Beside(new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!, vip);
            host.Say(players[partner], new { t = "cmd", cmd = new { type = "move", unit = id, to } });
            Assert.Equal("Es de la escuadra del otro jugador.", (string?)players[partner].Take("rejected").Single()["message"]);
            // The partner back: the survivor the talker's.
            players[partner].Close("se va");
            host.Room.Pump();
            players[partner] = host.Join(partner == 0 ? "Ana" : "Pepe", partner == 0 ? anaToken : pepeToken);
            var back = SnapshotOf(players[partner]).Units.Single((u) => u.Id == id);
            Assert.Equal((false, (int?)talker), (back.Captive, back.Owner));
            // The host closed and continued: the same.
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            players = new[] { ana, pepe };
            foreach (var p in players)
            {
                var again = SnapshotOf(p).Units.Single((u) => u.Id == id);
                Assert.Equal((false, (int?)talker), (again.Captive, again.Owner));
            }
            // The talker gone, the partner orders them.
            players[talker].Close("se va");
            host.Room.Pump();
            host.Advance(Room.ReconnectGraceMs + 2000);
            players[partner].Take("rejected");
            host.Say(players[partner], new { t = "cmd", cmd = new { type = "move", unit = id, to } });
            Assert.Empty(players[partner].Take("rejected"));
            var moved = new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!.Units.Single((u) => u.Id == id);
            Assert.Equal((to.X, to.Y, to.Z), (moved.Pos.X, moved.Pos.Y, moved.Pos.Z));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>The campaign as `player` last heard it whole.</summary>
        private static CampaignState CampaignOf(MemoryEnd player) => CampaignSent(player).ToObject<CampaignState>(Json.Serializer)!;

        /// <summary>The save's campaign changed by `change` and written as it is, with the version it is given: not brought up to date on the way.</summary>
        private static void Rewrite(Host host, Action<CampaignState> change)
        {
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            change(save.Campaign!);
            store.Save(save);
        }

        /// <summary>
        /// N9 (Red, 17/11): a save of the 0.13.0 (campaign version 28) with the «squad» upgrade at its 6 seats, opened by the
        /// host (N4, Arturo's cuadro 23): down to 2 seats, one each, and the 150 § it cost in the stash, the same to both;
        /// opened again, nothing paid twice.
        /// </summary>
        [Fact]
        public void ASaveOfTheFirstRunsComesDownToTwoSeatsOnceForBoth()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            var had = 0;
            Rewrite(host, (c) =>
            {
                c.Version = Campaign.FirstRunsVersion;
                (c.Upgrades ??= new Dictionary<string, int>())[UpgradeIds.Squad] = 1;
                c.Squad = c.Soldiers.Select((x) => x.Id).ToList();
                had = Runs.StashSupplies(c);
            });
            Assert.Equal(Campaign.FirstRunsVersion, (int)JObject.Parse(File.ReadAllText(host.SavePath))["campaign"]!["version"]!);
            for (var open = 0; open < 2; open++)
            {
                (ana, pepe) = Reopen(host, anaToken, pepeToken);
                host.Say(ana, new { t = "continueCampaign" });
                Assert.Equal("base", host.Room.Summary().phase);
                foreach (var p in new[] { ana, pepe })
                {
                    var c = CampaignOf(p);
                    Assert.Equal((Campaign.RunsCampaignVersion, 0, 2), (c.Version, Runs.Level(c, UpgradeIds.Squad), Runs.SeatsOf(c)));
                    Assert.Equal(had + 150, Runs.StashSupplies(c));
                    Assert.Single(c.Log, (e) => e.Text == Lore.SeatsReset(150));
                    Assert.Equal(new[] { 0, 1 }, c.Squad.Select((id) => c.Soldiers.Single((x) => x.Id == id).Owner).OrderBy((o) => o));
                }
            }
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>
        /// N9 (Red, 17/11): a save of the 0.13.0 with a run under way, its four out on the 4 seats it had for nothing: opened
        /// by the host, the run goes on with the four to its end (Migration.MigrateRuns), and both fight with them.
        /// </summary>
        [Fact]
        public void ARunOfTheFirstRunsUnderWayGoesOnWithItsFour()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            // Out with four, as the 0.13.0 went (the 4 seats of now's first upgrade, and two each as before the 0.14.19), and
            // saved as the 0.13.0 had it.
            Rewrite(host, (c) =>
            {
                (c.Upgrades ??= new Dictionary<string, int>())[UpgradeIds.Squad] = 1;
                OneMoreEach(c);
            });
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            var squad = host.Saved().Run!.Squad;
            Assert.Equal(4, squad.Count);
            Rewrite(host, (c) =>
            {
                c.Version = Campaign.FirstRunsVersion;
                c.Upgrades!.Remove(UpgradeIds.Squad);
            });
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            var run = CampaignOf(pepe);
            Assert.Equal((Campaign.RunsCampaignVersion, 2), (run.Version, Runs.SeatsOf(run)));
            Assert.Equal(squad, run.Run!.Squad);
            var node = RowOf(CampaignSent(ana), 1).First();
            host.Say(ana, Ccmd(new { type = "chooseNode", node }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal("mission", host.Room.Summary().phase);
            foreach (var p in new[] { ana, pepe })
            {
                var s = SnapshotOf(p);
                var soldiers = s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null).ToList();
                Assert.Equal(squad.OrderBy((id) => id), soldiers.Select((u) => u.CampaignId!).OrderBy((id) => id));
                Assert.Equal(new[] { 0, 0, 1, 1 }, soldiers.Select((u) => u.Owner ?? -1).OrderBy((o) => o));
            }
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>
        /// N9 (Red, 17/11; R4's c2): Pepe's last soldier falls with the whole squad while he is away, and he comes into the room
        /// after the end, before the base. What he gets is the stage over and the campaign as it goes on: since N8 (cuadro
        /// 118) no recruit for nothing (RunReport.Recruits null), and the game isn't lost while Ana has one at the base.
        /// </summary>
        [Fact]
        public void WhoComesAfterTheSquadFellHearsTheGameGoesOn()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            // Two each, as before the 0.14.19, and Pepe's soldier who stays at the base gone before: his only one is the one
            // going out, and Ana has one at the base.
            Rewrite(host, (c) =>
            {
                OneMoreEach(c);
                foreach (var x in c.Soldiers.Where((x) => x.Owner == 1 && !c.Squad.Contains(x.Id))) x.Alive = false;
            });
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            GoOut(host, ana, pepe);
            // Pepe goes; Ana leaves the fight as it is, and the save has the whole squad down.
            pepe.Close("se va");
            host.Room.Pump();
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.Room = host.Make();
            ana = host.Join("Ana", anaToken);
            host.Advance(2000);
            Assert.Equal("mission", host.Room.Summary().phase);
            Assert.Equal((Outcomes.Defeat, EndReasons.Wiped), (store.Load()!.State!.Outcome, store.Load()!.State!.OutcomeReason));
            // Pepe comes now: the stage over. Since N8 (Gameplay, 22/11, cuadro 118) no recruit for nothing: the game counts,
            // not the player, and goes on with Ana's soldier at the base.
            pepe = host.Join("Pepe", pepeToken);
            Assert.Equal(Outcomes.Defeat, SnapshotOf(pepe).Outcome);
            var c = CampaignOf(pepe);
            Assert.Null(c.Run);
            Assert.Null(c.LastReport!.Run!.Recruits);
            Assert.DoesNotContain(c.Soldiers, (x) => x.Owner == 1 && x.Alive);
            Assert.Contains(c.Soldiers, (x) => x.Owner == 0 && x.Alive);
            Assert.Null(c.Outcome);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>The mission as the room last saved it.</summary>
        private static GameState SavedState(Host host) => new SaveStore(host.SavePath, null, new EngineCampaignRules()).Load()!.State!;

        /// <summary>Every event of `t` that `player` has heard since last asked.</summary>
        private static List<JToken> Heard(MemoryEnd player, string t) => player.Take("events").SelectMany((m) => m["events"]!).Where((e) => (string?)e["t"] == t).ToList();

        /// <summary>A free tile next to `tile` (orthogonal first), out of La Lata's zone, one can stand on.</summary>
        private static Pos NextToZone(GameState s, Pos tile)
        {
            foreach (var d in Grid.Dirs4.Concat(Grid.Dirs8))
            {
                var p = new Pos { X = tile.X + d.X, Y = tile.Y + d.Y, Z = 0 };
                if (Grid.InBounds(s, p.X, p.Y) && !Abilities.InEvacZone(s, p) && Flights.CanStopAt(s, p) && Grid.UnitAt(s, p) == null) return p;
            }
            throw new InvalidOperationException("nowhere next to La Lata's zone");
        }

        /// <summary>
        /// T24 (Red, 18/11; Gameplay's contract, .dev-snapshots/gameplay/t24): getting into La Lata and down again through the
        /// room, two players and the motorbike's two seats. One ends a walk on a tile of its zone: both hear `boarded`, and it
        /// is aboard (off the field, safe) on both screens, after the partner comes back and after the host closes and
        /// continues. Down in the squad's next turn: not the partner's to order; its owner's, to a free tile of the zone, and
        /// both hear `alighted` with that tile. Then both in: La Lata goes by itself, and the fight is won, on both screens.
        /// </summary>
        [Fact]
        public void OneGetsIntoLaLataAndDownAgainTheSameOnBothScreens()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            // The first row's first node a Saqueo with no modifier, in the save; the host opens it again, and out.
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            var n = RunMap.Choices(save.Campaign!.Run!)[0];
            n.Kind = NodeKinds.Normal;
            n.Modifier = null;
            if (n.Seed == null)
            {
                n.Seed = 4242 + n.Row;
                n.Site = Places.Country;
            }
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            host.Say(ana, Ccmd(new { type = "chooseNode", node = n.Id }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal("mission", host.Room.Summary().phase);
            var s = SnapshotOf(pepe);
            Assert.True(Rules.LaLataHere(s));
            Assert.Equal((2, 2), (s.Mission.Seats, s.Mission.EvacZone.Count));
            // Whoever has the command, theirs one step from one tile of the zone; the partner's from the other.
            var mover = s.Command ?? 0;
            var partner = 1 - mover;
            save = store.Load()!;
            var st = save.State!;
            var zone = st.Mission.EvacZone.Select((z) => new Pos { X = z.X, Y = z.Y, Z = 0 }).ToList();
            var mine = st.Units.Single((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Owner == mover);
            var theirs = st.Units.Single((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Owner == partner);
            mine.Pos = NextToZone(st, zone[0]);
            theirs.Pos = NextToZone(st, zone[1]);
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            var players = new[] { ana, pepe };
            var tokens = new[] { anaToken, pepeToken };
            foreach (var p in players) p.Take("events");
            void Say(int slot, object cmd)
            {
                host.Say(players[slot], new { t = "cmd", cmd });
            }
            // The command to `slot`, if it is the other's.
            void Hold(int slot)
            {
                players[1 - slot].Take("rejected");
                if (SavedState(host).Command == 1 - slot) Say(1 - slot, new { type = "pass" });
                var no = players[1 - slot].Take("rejected").Select((r) => (string?)r["message"]).FirstOrDefault();
                Assert.True(SavedState(host).Command != 1 - slot, $"the command not passed to {slot}: «{no}»");
            }

            // In: both hear it, and it is aboard on both screens; La Lata waits for the partner's.
            Say(mover, new { type = "move", unit = mine.Id, to = zone[0] });
            Assert.Empty(players[mover].Take("rejected"));
            foreach (var p in players) Assert.Equal(mine.Id, (string?)Heard(p, "boarded").Single()["unit"]);
            var aboard = SavedState(host);
            var it = aboard.Units.Single((u) => u.Id == mine.Id);
            Assert.Equal((true, false, true), (it.Aboard, it.Alive, it.Evacuated));
            Assert.Equal(((int?)1, (string?)null, false), (Rules.SeatsFree(aboard), aboard.Outcome, aboard.Mission.EvacDone == true));
            Assert.Null(Grid.UnitAt(aboard, zone[0]));
            // The partner back, and the host closed and continued: aboard on both.
            players[partner].Close("se va");
            host.Room.Pump();
            players[partner] = host.Join(partner == 0 ? "Ana" : "Pepe", tokens[partner]);
            Assert.Equal(true, SnapshotOf(players[partner]).Units.Single((u) => u.Id == mine.Id).Aboard);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            players = new[] { ana, pepe };
            foreach (var p in players)
            {
                var again = SnapshotOf(p).Units.Single((u) => u.Id == mine.Id);
                Assert.Equal((true, false), (again.Aboard, again.Alive));
            }
            // No action left this turn (in with it): the squad's next one, both ready, the dead's turn played.
            var turn = SavedState(host).Turn;
            foreach (var slot in new[] { mover, partner }) Say(slot, new { type = "endTurn", ready = true });
            for (var i = 0; i < 60 && !(SavedState(host).Turn > turn && SavedState(host).ActiveTeam == Teams.Xcom); i++) host.Advance(1000);
            var next = SavedState(host);
            Assert.Equal((turn + 1, Teams.Xcom, (string?)null), (next.Turn, next.ActiveTeam, next.Outcome));
            Assert.True(next.Units.Single((u) => u.Id == theirs.Id).Alive);
            Assert.True(next.Units.Single((u) => u.Id == mine.Id).Ap >= 1);
            foreach (var p in players) p.Take("events");
            // Down: not the partner's to order; its owner's, to a free tile of the zone.
            var tile = Rules.AlightTiles(next).First();
            Hold(partner);
            players[partner].Take("rejected");
            Say(partner, new { type = "ability", unit = mine.Id, ability = AbilityIds.Alight, tile });
            Assert.Equal("Es de la escuadra del otro jugador.", (string?)players[partner].Take("rejected").Single()["message"]);
            Hold(mover);
            Say(mover, new { type = "ability", unit = mine.Id, ability = AbilityIds.Alight, tile });
            Assert.Empty(players[mover].Take("rejected"));
            foreach (var p in players)
            {
                var down = Heard(p, "alighted").Single();
                Assert.Equal((mine.Id, tile.X, tile.Y), ((string?)down["unit"], (int)down["tile"]!["x"]!, (int)down["tile"]!["y"]!));
            }
            var out_ = SavedState(host).Units.Single((u) => u.Id == mine.Id);
            Assert.Equal((true, false, false, tile.X, tile.Y), (out_.Alive, out_.Aboard == true, out_.Evacuated, out_.Pos.X, out_.Pos.Y));
            // Both in: it in again on the zone's other tile, the partner's on this one; La Lata goes by itself.
            var other = zone.First((z) => z.X != tile.X || z.Y != tile.Y);
            Say(mover, new { type = "move", unit = mine.Id, to = other });
            Assert.Empty(players[mover].Take("rejected"));
            Hold(partner);
            Say(partner, new { type = "move", unit = theirs.Id, to = tile });
            Assert.Empty(players[partner].Take("rejected"));
            host.Advance(1000);
            foreach (var p in players)
            {
                var events = p.Take("events").SelectMany((m) => m["events"]!).ToList();
                Assert.Equal(new[] { mine.Id, theirs.Id }, events.Where((e) => (string?)e["t"] == "boarded").Select((e) => (string?)e["unit"]));
                Assert.Single(events, (e) => (string?)e["t"] == "evacDeparted");
                Assert.Equal(Outcomes.Victory, (string?)events.Single((e) => (string?)e["t"] == "missionEnded")["outcome"]);
            }
            Assert.Equal(Outcomes.Victory, SavedState(host).Outcome);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>
        /// T24 in an Asedio (Red, 18/11; Producto's decision on Red's finding): one of the squad waiting on a tile of La Lata's
        /// zone as it comes gets in by itself at the turn's start, and both hear it; still aboard after the partner comes
        /// back. The partner's, out, can't ask to leave from out there («Solo desde dentro de La Lata.»); walked onto the tile
        /// left open it gets in, and with everyone in La Lata goes, on both screens.
        /// </summary>
        [Fact]
        public void InAnAsedioWhoWaitsOnItsTileGetsInAsItComesOnBothScreens()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            host.Say(ana, Ccmd(new { type = "startRun" }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            var n = RunMap.Choices(save.Campaign!.Run!)[0];
            n.Kind = NodeKinds.Hold;
            n.Modifier = null;
            if (n.Seed == null)
            {
                n.Seed = 4242 + n.Row;
                n.Site = Places.Country;
            }
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            host.Say(ana, Ccmd(new { type = "chooseNode", node = n.Id }));
            host.Say(pepe, Ccmd(new { type = "vote", accept = true }));
            Assert.Equal("mission", host.Room.Summary().phase);
            var s = SnapshotOf(pepe);
            var comes = s.Mission.HoldUntil!.Value;
            Assert.False(Rules.LaLataHere(s));
            // The turn before it comes: Ana's on one of its tiles, Pepe's beside the other, the dead near them gone.
            save = store.Load()!;
            var st = save.State!;
            var zone = st.Mission.EvacZone.Select((z) => new Pos { X = z.X, Y = z.Y, Z = 0 }).ToList();
            Assert.Equal(2, zone.Count);
            var mine = st.Units.Single((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Owner == 0);
            var theirs = st.Units.Single((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Owner == 1);
            mine.Pos = zone[0];
            theirs.Pos = NextToZone(st, zone[1]);
            foreach (var z in st.Units.Where((u) => u.Alive && u.Team == Teams.Alien && Grid.Distance(u.Pos, zone[0]) < 12))
            {
                z.Alive = false;
                z.Hp = 0;
            }
            st.Turn = comes - 1;
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            var players = new[] { ana, pepe };
            foreach (var p in players) p.Take("events");
            foreach (var slot in new[] { 0, 1 }) host.Say(players[slot], new { t = "cmd", cmd = new { type = "endTurn", ready = true } });
            for (var i = 0; i < 60 && !(SavedState(host).Turn >= comes && SavedState(host).ActiveTeam == Teams.Xcom); i++) host.Advance(1000);
            var come = SavedState(host);
            Assert.Equal((comes, Teams.Xcom, (string?)null), (come.Turn, come.ActiveTeam, come.Outcome));
            Assert.True(Rules.LaLataHere(come));
            // In by itself as it came: both hear it; it is aboard, the partner's still out, and La Lata waits.
            foreach (var p in players) Assert.Equal(mine.Id, (string?)Heard(p, "boarded").Single()["unit"]);
            Assert.Equal((true, true), (come.Units.Single((u) => u.Id == mine.Id).Aboard == true, come.Units.Single((u) => u.Id == theirs.Id).Alive));
            Assert.NotEqual(true, come.Mission.EvacDone);
            // The partner back: aboard.
            players[1].Close("se va");
            host.Room.Pump();
            players[1] = host.Join("Pepe", pepeToken);
            Assert.Equal(true, SnapshotOf(players[1]).Units.Single((u) => u.Id == mine.Id).Aboard);
            // The partner's, out: no asking to leave from there; onto the tile left open, in, and La Lata goes.
            if (SavedState(host).Command == 0) host.Say(players[0], new { t = "cmd", cmd = new { type = "pass" } });
            Assert.NotEqual(0, SavedState(host).Command);
            players[1].Take("rejected");
            host.Say(players[1], new { t = "cmd", cmd = new { type = "evac", unit = theirs.Id } });
            Assert.Equal("Solo desde dentro de La Lata.", (string?)players[1].Take("rejected").Single()["message"]);
            var open = Rules.OpenTiles(SavedState(host)).Single();
            host.Say(players[1], new { t = "cmd", cmd = new { type = "move", unit = theirs.Id, to = new Pos { X = open.X, Y = open.Y, Z = 0 } } });
            Assert.Empty(players[1].Take("rejected"));
            host.Advance(1000);
            foreach (var p in players)
            {
                var events = p.Take("events").SelectMany((m) => m["events"]!).ToList();
                Assert.Equal(new[] { theirs.Id }, events.Where((e) => (string?)e["t"] == "boarded").Select((e) => (string?)e["unit"]));
                Assert.Single(events, (e) => (string?)e["t"] == "evacDeparted");
                Assert.Equal(Outcomes.Victory, (string?)events.Single((e) => (string?)e["t"] == "missionEnded")["outcome"]);
            }
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        /// <summary>A free tile beside `who`, on their floor, one can stand on and reach them from (as RunRescueTests'), the nearest the map's first.</summary>
        private static Pos Beside(GameState s, Unit who)
        {
            foreach (var d in Grid.Dirs8)
            {
                var p = new Pos { X = who.Pos.X + d.X, Y = who.Pos.Y + d.Y, Z = who.Pos.Z };
                if (Grid.InBounds(s, p.X, p.Y) && Flights.CanStopAt(s, p) && Grid.UnitAt(s, p) == null && Looting.ReachesToSearch(s, p, who.Pos)) return p;
            }
            throw new InvalidOperationException("nowhere beside them");
        }

        /// <summary>
        /// N9 (Arturo, 22/11, cuadro 114), through the room: a new game at the level asked for, the same for the partner, in
        /// red.log and in the save; opened again, still so, and the lobby says it. One the room doesn't know begins nothing.
        /// </summary>
        [Fact]
        public void ANewGameIsAtTheLevelAskedForForBothAndStaysSo()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign", level = "imposible" });
            Assert.Equal("Ese nivel de dificultad no existe: no se empieza la partida.", (string?)ana.Take("error").Single()["message"]);
            Assert.Equal("lobby", host.Room.Summary().phase);
            Assert.Empty(pepe.Take("campaign"));
            host.Say(ana, new { t = "newCampaign", level = LevelIds.Easy });
            Assert.Equal("base", host.Room.Summary().phase);
            Assert.Equal(LevelIds.Easy, CampaignOf(ana).GameLevel);
            Assert.Equal(LevelIds.Easy, CampaignOf(pepe).GameLevel);
            Assert.Equal(LevelIds.Easy, host.Saved().GameLevel);
            Assert.Contains("[campaña] Nueva partida, nivel easy, con 2 jugador(es).", host.Log);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            Assert.Equal(LevelIds.Easy, (string?)pepe.Take("room").Last()["savedCampaign"]!["gameLevel"]);
            host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal(LevelIds.Easy, CampaignOf(pepe).GameLevel);
        }

        /// <summary>
        /// A run's stage over (Producto, 23/11): one line in the host's red.log, and the same to the partner (CampaignMessage
        /// .line) for theirs: how it ended, the level, chapter, row, kind and site, the seats and who went out by player, the
        /// fallen, hurt and boarded, and the § home. Here the squad falls (the base's soldiers keep the game going).
        /// </summary>
        [Fact]
        public void AStagesEndIsALineInBothRedLogs()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign", level = LevelIds.Medium });
            // Two each, as before the 0.14.19: the squad falls and the game goes on with those at the base.
            (ana, pepe) = TwoEach(host, anaToken, pepeToken);
            GoOut(host, ana, pepe);
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            var node = RunMap.Node(save.Campaign!.Run!, save.Campaign.Run!.At)!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            Assert.DoesNotContain(host.Log, (l) => l.StartsWith("[campaña] Etapa "));
            // Pepe in first: the fight is over as soon as someone is (SyncTurn), and the line goes to whoever is in then.
            host.Room = host.Make();
            pepe = host.Join("Pepe", pepeToken);
            ana = host.Join("Ana", anaToken);
            host.Advance(2000);
            Assert.Null(CampaignOf(ana).Outcome);
            var line = Assert.Single(host.Log, (l) => l.StartsWith("[campaña] Etapa "));
            Assert.StartsWith("[campaña] Etapa 1 terminada: perdida (escuadra caída) en el turno ", line);
            Assert.Contains($" · nivel medium, capítulo 1, fila 1 · {node.Kind} en {node.Site}", line);
            Assert.Contains(" · plazas 2, salen 2 (Ana 1, Pepe 1) · caídos 2, heridos 0, a La Lata 0 · § netos 0", line);
            Assert.Equal(line, (string?)pepe.Take("campaign").Last((m) => m["line"] != null && m["line"]!.Type != JTokenType.Null)["line"]);
        }

        /// <summary>
        /// The 0.14.2's review, 6: a stage's line that fails stops nothing. The result is applied, sent to both and saved; the
        /// failure is one line in red.log, and the partner gets the campaign without the line.
        /// </summary>
        [Fact]
        public void AStagesLineThatFailsStopsNothing()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign", level = LevelIds.Medium });
            GoOut(host, ana, pepe);
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            host.StageNoted = (_) => throw new InvalidOperationException("prueba");
            host.Room = host.Make();
            pepe = host.Join("Pepe", pepeToken);
            ana = host.Join("Ana", anaToken);
            host.Advance(2000);
            Assert.Contains("[campaña] No se pudo escribir la línea de la etapa: InvalidOperationException: prueba", host.Log);
            // The result went out to the partner, without the line, and is in the save.
            var sent = pepe.Take("campaign").Last();
            Assert.True(sent["line"] == null || sent["line"]!.Type == JTokenType.Null);
            Assert.NotNull(sent["state"]!.ToObject<CampaignState>(Json.Serializer)!.LastReport?.Run);
            Assert.NotNull(host.Saved().LastReport?.Run);
            Assert.True(store.Load()!.ResultApplied);
        }

        /// <summary>
        /// Cuadro 130 (Arturo, 23/11): «Alojar partida» asks only the name, and the level is picked in the room, on «Nueva
        /// partida» (RoomMenu), by either. Hosted with a game at Medio left for the menu (the room opens a save in its phase),
        /// one who joins sees its level in the room before anything; then they start a new one at Supervivencia, and the room
        /// makes it for both, the old kept aside.
        /// </summary>
        [Fact]
        public void TheOneWhoJoinsSeesTheLevelAndMayStartAnother()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign", level = LevelIds.Medium });
            Assert.Equal(LevelIds.Medium, host.Saved().GameLevel);
            host.Say(ana, new { t = "backToMenu" });
            host.Room = host.Make();
            ana = host.Join("Ana", anaToken);
            Assert.Equal("lobby", host.Room.Summary().phase);
            var pepe = host.Join("Pepe");
            Assert.Equal(LevelIds.Medium, (string?)pepe.Take("room").Last()["savedCampaign"]!["gameLevel"]);
            host.Say(pepe, new { t = "newCampaign", level = LevelIds.Survival });
            Assert.Equal("base", host.Room.Summary().phase);
            Assert.Equal(LevelIds.Survival, CampaignOf(ana).GameLevel);
            Assert.Equal(LevelIds.Survival, CampaignOf(pepe).GameLevel);
            Assert.Equal(LevelIds.Survival, host.Saved().GameLevel);
            Assert.Contains(host.Log, (l) => l.StartsWith("[save] La campaña anterior queda en"));
            Assert.Contains("[campaña] Nueva partida, nivel survival, con 2 jugador(es).", host.Log);
        }

        /// <summary>
        /// N9: a new game without a level, and a save from before N9 (no field at all), play Levels.Single since the 0.14.19
        /// (note 7 of 28/11, cuadro 205: Fácil's dead and horde, Difícil's loot; before, Difícil). Opened again and saved
        /// again by the room, still no level in the file, and «single» for the lobby and the start screen (SaveStore.Peek).
        /// </summary>
        [Fact]
        public void AGameWithoutALevelIsSingle()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            Assert.Null(CampaignOf(ana).GameLevel);
            Assert.Contains($"[campaña] Nueva partida, nivel {Levels.Single.Id}, con 1 jugador(es).", host.Log);
            Assert.DoesNotContain("gameLevel", File.ReadAllText(host.SavePath));
            host.Room = host.Make();
            ana = host.Join("Ana", anaToken);
            Assert.Equal(Levels.Single.Id, (string?)ana.Take("room").Last()["savedCampaign"]!["gameLevel"]);
            host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal(Levels.Single.Id, Levels.Of(CampaignOf(ana)).Id);
            Assert.Equal("base", host.Room.Summary().phase);
            Assert.Null(host.Saved().GameLevel);
            Assert.DoesNotContain("gameLevel", File.ReadAllText(host.SavePath));
            Assert.Equal(Levels.Single.Id, new SaveStore(host.SavePath, null, new EngineCampaignRules()).Peek()!.GameLevel);
        }

        /// <summary>
        /// Cuadro 122 (Arturo, 22/11: «quitamos el abandonar combate»): a campaign's fight can't be left; asked, it says why
        /// and goes on as it was. A call left in a save from before only goes away, even said yes to.
        /// </summary>
        [Fact]
        public void ACampaignsFightCantBeLeft()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            pepe.Take("events");
            host.Say(ana, new { t = "abandon" });
            Assert.Equal("Un combate de expedición no se puede abandonar.", (string?)ana.Take("rejected").Single()["message"]);
            Assert.Contains("[campaña] Ana: pide abandonar el combate: un combate de expedición no se abandona.", host.Log);
            Assert.Empty(pepe.Take("events"));
            Assert.Null(SavedState(host).AbandonCall);
            // A call from before cuadro 122, in the save: Pepe's yes doesn't take them out.
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            save.State!.AbandonCall = new AbandonCall { By = 0 };
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal("mission", host.Room.Summary().phase);
            host.Say(pepe, new { t = "abandonAnswer", accept = true });
            Assert.Equal("mission", host.Room.Summary().phase);
            Assert.Null(SavedState(host).Outcome);
            Assert.Null(SavedState(host).AbandonCall);
        }

        /// <summary>
        /// Producto's review of the 0.14.0 (23/11): a campaign's fight with no way out may be left (Rules.AbandonAllowed): one
        /// saved half played before the 0.14.0 with no La Lata (a Limpieza had none). Ana asks, Pepe says yes, and it is over,
        /// left, nobody fallen for it.
        /// </summary>
        [Fact]
        public void ACampaignsFightWithoutLaLataMayBeLeft()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            GoOut(host, ana, pepe);
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            save.State!.Mission.EvacZone.Clear();
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            Assert.True(Rules.AbandonAllowed(SavedState(host)));
            host.Say(ana, new { t = "abandon" });
            Assert.Empty(ana.Take("rejected"));
            host.Say(pepe, new { t = "abandonAnswer", accept = true });
            var s = SavedState(host);
            Assert.Equal((Outcomes.Defeat, EndReasons.Abandoned), (s.Outcome, s.OutcomeReason));
            Assert.All(CampaignOf(ana).Soldiers, (x) => Assert.True(x.Alive));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("no se abandona"));
        }

        /// <summary>
        /// N8 (Gameplay, 22/11, cuadro 118), through the room: the whole squad falls with nobody at the base either, and the
        /// game is lost for both. red.log says so; every order on the base is refused; the lobby offers nothing to go on with;
        /// and another begins from the lost one's base, at the level asked for, the lost one kept next to the save.
        /// </summary>
        /// <summary>
        /// 0.14.20 (Pruebas, 29/11): «Nueva partida» from the base of a game lost goes out at once, as from the menu (note 14:
        /// UI's BaseController sends Straight, the room takes it from there as from the lobby). Since the 0.14.21 (Arturo,
        /// 29/11: «al primer nodo que es la lata abajo») that is the run's map, La Lata at its foot and the first stop to
        /// choose (Runs.Begin), not a fight.
        /// </summary>
        [Fact]
        public void AnotherGameFromALostOnesBaseGoesStraightIn()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign" });
            // Lost: on the base, nobody left.
            Rewrite(host, (c) =>
            {
                c.Outcome = Outcomes.Defeat;
                foreach (var x in c.Soldiers) x.Alive = false;
            });
            host.Room = host.Make();
            ana = host.Join("Ana", anaToken);
            host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal("base", host.Room.Summary().phase);
            Assert.Equal(Outcomes.Defeat, CampaignOf(ana).Outcome);
            host.Say(ana, new { t = "newCampaign", straight = true });
            Assert.Equal("base", host.Room.Summary().phase);
            var c2 = CampaignOf(ana);
            Assert.Null(c2.Outcome);
            Assert.NotNull(c2.Run);
            Assert.Equal(("choose", (string?)null), (c2.Run!.Phase, c2.Run.At));
            Assert.Single(c2.Run.Squad);
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        [Fact]
        public void AGameLostIsOverForBothAndAnotherBeginsFromItsBase()
        {
            using var host = new Host();
            var ana = host.Join("Ana");
            var pepe = host.Join("Pepe");
            var anaToken = (string)ana.Take("welcome").Single()["token"]!;
            var pepeToken = (string)pepe.Take("welcome").Single()["token"]!;
            host.Say(ana, new { t = "newCampaign", level = LevelIds.Survival });
            // Nobody at the base: those going out are all there are.
            Rewrite(host, (c) =>
            {
                foreach (var x in c.Soldiers.Where((x) => !c.Squad.Contains(x.Id))) x.Alive = false;
            });
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Say(ana, new { t = "continueCampaign" });
            GoOut(host, ana, pepe);
            // The fight left for the menu, and the whole squad down in its save.
            host.Say(ana, new { t = "backToMenu" });
            var store = new SaveStore(host.SavePath, null, new EngineCampaignRules());
            var save = store.Load()!;
            foreach (var u in save.State!.Units.Where((u) => u.Team == Teams.Xcom))
            {
                u.Alive = false;
                u.Hp = 0;
            }
            save.Phase = RoomPhases.Mission;
            store.Save(save);
            (ana, pepe) = Reopen(host, anaToken, pepeToken);
            host.Advance(2000);
            Assert.Equal(Outcomes.Defeat, SnapshotOf(pepe).Outcome);
            Assert.Equal(Outcomes.Defeat, CampaignOf(ana).Outcome);
            Assert.Equal(Outcomes.Defeat, CampaignOf(pepe).Outcome);
            Assert.Contains(host.Log, (l) => l.StartsWith("[campaña] Partida terminada: defeat (nivel survival, capítulo 1, "));
            // Back on the base: nothing more to order.
            host.Say(ana, new { t = "returnToBase" });
            Assert.Equal("base", host.Room.Summary().phase);
            host.Say(pepe, Ccmd(new { type = "startRun" }));
            Assert.Equal("La campaña ha terminado.", (string?)pepe.Take("rejected").Single()["message"]);
            // The lobby: nothing to go on with («Continuar» is for a game under way).
            host.Say(ana, new { t = "leaveCampaign" });
            Assert.Equal("lobby", host.Room.Summary().phase);
            var room = ana.Take("room").Last();
            Assert.True(room["savedCampaign"] == null || room["savedCampaign"]!.Type == JTokenType.Null);
            // Back to it to see it again, and another from there: the lost one kept aside.
            host.Say(ana, new { t = "continueCampaign" });
            Assert.Equal("base", host.Room.Summary().phase);
            host.Say(pepe, new { t = "newCampaign", level = LevelIds.Medium });
            Assert.Equal("base", host.Room.Summary().phase);
            var fresh = CampaignOf(ana);
            Assert.Null(fresh.Outcome);
            Assert.Equal(LevelIds.Medium, fresh.GameLevel);
            Assert.Contains(fresh.Soldiers, (x) => x.Owner == 0 && x.Alive);
            Assert.Contains(fresh.Soldiers, (x) => x.Owner == 1 && x.Alive);
            Assert.Equal(LevelIds.Medium, CampaignOf(pepe).GameLevel);
            Assert.Contains(host.Log, (l) => l.StartsWith("[save] La campaña anterior queda en "));
            Assert.DoesNotContain(host.Log, (l) => l.Contains("Fallo") || l.StartsWith("[sala]"));
        }

        [Fact]
        public void TheRecordingHasWhatItSaysItHas()
        {
            // A new campaign alone and with two, a siege with its posts and one at night, and the saves of version 25.
            var states = Launched.ToDictionary((m) => (string)m["source"]!, (m) => m["state"]!);
            Assert.Equal(7, states.Count);
            bool Partner(JToken s) => s["units"]!.Any((u) => (string?)u["team"] == "xcom" && (int?)u["owner"] == 1);
            Assert.False(Partner(states["states.json#solo-new"]));
            Assert.True(Partner(states["states.json#duo-new"]));
            // The sieges are fought on the base: one with its posts, one at night.
            Assert.All(new[] { "states.json#siege-posts", "states.json#mission-5" }, (n) => Assert.NotNull(states[n]["base"]));
            Assert.True(CampaignOf("states.json#siege-posts")["siegePosts"]!.HasValues);
            var night = CampaignOf("states.json#mission-5").ToObject<CampaignState>(Json.Serializer)!;
            Assert.True(Campaign.ActiveOffer(night)!.Night);
        }
    }
}

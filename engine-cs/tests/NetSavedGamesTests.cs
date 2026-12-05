using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bastion.Engine;
using Bastion.Net;
using Xunit;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// The saved games' lists (0.14.18: Arturo's notes of 28/11, #6; cuadro 202, «Con un tope de 5»): alone and in
    /// Multijugador, each of SavedGames.Cap, with names, renaming and deleting, and the 0.14.17's save.json brought in.
    /// </summary>
    public class NetSavedGamesTests : IDisposable
    {
        private readonly string dir = Path.Combine(Path.GetTempPath(), "bastion-partidas-" + Guid.NewGuid().ToString("N"));
        private readonly FakeCampaignRules campaign = new FakeCampaignRules();
        private readonly List<string> log = new List<string>();

        private SavedGames Games() => new SavedGames(dir, (line) => log.Add(line), campaign);

        /// <summary>A campaign saved in `game`, as the room writes it.</summary>
        private static void Played(SavedGame game, int day = 3, params string[] seats)
        {
            File.WriteAllText(game.SavePath, Json.Write(Save(day, seats.Length > 0 ? seats : new[] { "Ana" })));
        }

        private static SaveFile Save(int day, string[] seats) => new SaveFile
        {
            Seats = seats.Select((n, i) => (SavedSeat?)new SavedSeat { Slot = i, Name = n, Token = "t" + i }).Concat(Enumerable.Repeat<SavedSeat?>(null, Math.Max(0, 2 - seats.Length))).ToList(),
            Mode = "campaign",
            Campaign = new CampaignState { Version = Campaign.RunsCampaignVersion, Day = day, Level = 2, Doom = 3, MissionsFlown = day - 1, Players = new List<int> { 0 } },
        };

        public void Dispose()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Fact]
        public void EachModeHoldsFiveAndASixthIsRefused()
        {
            var games = Games();
            for (int i = 0; i < SavedGames.Cap; i++) Played(games.New(false)!);
            Assert.True(games.Full(false));
            Assert.Null(games.New(false));
            // The other list is apart.
            Assert.False(games.Full(true));
            Played(games.New(true)!, 2, "Ana", "Pepe");
            Assert.Equal((5, 1), (games.List(false).Count, games.List(true).Count));
            Assert.Equal("Ya hay 5 partidas de un jugador guardadas. Borra una para empezar otra.", Lore.SavesText.Full(false));
        }

        [Fact]
        public void ANumberIsNeverGivenTwice()
        {
            var games = Games();
            var first = games.New(false)!;
            Played(first);
            var second = games.New(false)!;
            Played(second);
            games.Delete(second);
            Assert.False(Directory.Exists(Path.GetDirectoryName(second.SavePath)));
            var third = games.New(false)!;
            Assert.Equal((1, 2, 3), (first.Number, second.Number, third.Number));
            Assert.Equal("partida-3", third.Id);
        }

        [Fact]
        public void AGameThatNeverStartedIsNoGame()
        {
            // Made, and the app closed before the room wrote its save: not in the list, nor in the count; the next New clears it.
            var games = Games();
            var left = games.New(false)!;
            Assert.Empty(games.List(false));
            var next = games.New(false)!;
            Assert.False(Directory.Exists(Path.GetDirectoryName(left.SavePath)));
            Played(next);
            Assert.Single(games.List(false));
        }

        [Fact]
        public void TheNameIsWhoPlayedOrTheOneGiven()
        {
            var games = Games();
            var alone = games.New(false)!;
            Played(alone);
            var two = games.New(true)!;
            Played(two, 2, "Ana", "Pepe");
            games.Played(two, new[] { "Ana", "Pepe" });
            Assert.Equal("Partida 1", games.List(false).Single().Shown);
            Assert.Equal("Ana y Pepe", games.List(true).Single().Shown);
            games.Rename(two, "  La de los viernes  ");
            Assert.Equal("La de los viernes", games.List(true).Single().Shown);
            games.Rename(two, " ");
            Assert.Equal("Ana y Pepe", games.List(true).Single().Shown);
            games.Rename(alone, new string('a', 60));
            Assert.Equal(SavedGames.NameMax, games.List(false).Single().Shown.Length);
        }

        [Fact]
        public void TheLastPlayedGoesFirstWithItsCampaign()
        {
            var games = Games();
            var older = games.New(false)!;
            Played(older, 4);
            File.SetLastWriteTime(older.SavePath, DateTime.Now.AddDays(-2));
            var newer = games.New(false)!;
            Played(newer, 9);
            var list = games.List(false);
            Assert.Equal(new[] { newer.Id, older.Id }, list.Select((g) => g.Id).ToArray());
            Assert.Equal(9, list[0].Campaign!.Day);
            Assert.Equal(4, list[1].Campaign!.Day);
            Assert.True(list[0].Played > list[1].Played);
        }

        [Fact]
        public void ABrokenFileOfItsOwnLeavesTheGame()
        {
            var games = Games();
            var game = games.New(true)!;
            Played(game, 2, "Ana", "Pepe");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(game.SavePath)!, SavedGames.InfoFile), "{ a medias");
            var read = Assert.Single(games.List(true));
            Assert.Equal(1, read.Number);
            Assert.Equal("Partida 1", read.Shown);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheGameOfBeforeComesInOnceAndStaysWhereItWas(bool two)
        {
            // Note 6: «la partida de hoy pasa a ser la primera de su lista, sin perderse».
            Directory.CreateDirectory(dir);
            var save = Path.Combine(dir, "save.json");
            File.WriteAllText(save, Json.Write(Save(7, two ? new[] { "Arturo", "Ana" } : new[] { "Arturo" })));
            File.WriteAllText(Path.Combine(dir, "save.anterior.json"), Json.Write(Save(6, new[] { "Arturo" })));
            File.WriteAllText(Path.Combine(dir, "save.etapa-3.json"), "{}");
            File.WriteAllText(Path.Combine(dir, "medida.json"), "{}");
            var when = DateTime.Now.AddHours(-5);
            File.SetLastWriteTime(save, when);
            var games = Games();
            var brought = games.Migrate(dir)!;
            Assert.Equal(two, brought.Together);
            var game = Assert.Single(games.List(two));
            Assert.Empty(games.List(!two));
            Assert.Equal(7, game.Campaign!.Day);
            Assert.Equal(two ? "Arturo y Ana" : "Partida 1", game.Shown);
            Assert.InRange((game.Played - when).Duration().TotalSeconds, 0, 2);
            var folder = Path.GetDirectoryName(game.SavePath)!;
            Assert.Equal(new[] { "partida.json", "save.anterior.json", "save.etapa-3.json", "save.json" }, Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy((f) => f, StringComparer.Ordinal).ToArray());
            // Copied, not moved: an older Bastion still finds it.
            Assert.True(File.Exists(save));
            // Once.
            Assert.Null(Games().Migrate(dir));
            Assert.Single(games.List(two));
        }

        [Fact]
        public void NothingToGoOnWithIsNotBrought()
        {
            Directory.CreateDirectory(dir);
            var over = Save(7, new[] { "Arturo" });
            over.Campaign!.Outcome = "lost";
            File.WriteAllText(Path.Combine(dir, "save.json"), Json.Write(over));
            var games = Games();
            Assert.Null(games.Migrate(dir));
            Assert.Empty(games.List(false));
            Assert.True(Directory.Exists(games.Root));
        }

        [Fact]
        public void WithNoGameOfBeforeTheListsStartEmpty()
        {
            var games = Games();
            Assert.Null(games.Migrate(dir));
            Assert.Empty(games.List(false));
            Assert.Empty(games.List(true));
        }

        [Fact]
        public void ANewGameWithBothInTheLobbyGoesOnInTheSameRoom()
        {
            // «Nueva partida» from the room's picker with the partner in (NetLink.NewGame): Room.WriteTo, nobody thrown out.
            var games = Games();
            var before = games.New(true)!;
            Played(before, 5, "Ana", "Pepe");
            var room = new Room(new SaveStore(before.SavePath, null, campaign), new FakeRules(), "1.0.0", null, new FakeClock(), new Rng(3), null, campaign);
            var ends = new List<MemoryEnd>();
            foreach (var (who, at) in new[] { ("Ana", "127.0.0.1:5000"), ("Pepe", "192.168.1.30:5001") })
            {
                var (player, host) = MemoryEnd.Pair("jugador", at);
                room.Connect(host);
                room.Pump();
                player.Send($"{{\"t\":\"hello\",\"name\":\"{who}\",\"version\":\"1.0.0\"}}");
                room.Pump();
                ends.Add(player);
            }
            // As the room left it with the two in (their seats' tokens written).
            var was = File.ReadAllBytes(before.SavePath);
            var next = games.New(true)!;
            room.WriteTo(new SaveStore(next.SavePath, null, campaign));
            room.Pump();
            ends[0].Send("{\"t\":\"newCampaign\"}");
            room.Pump();
            Assert.All(ends, (e) => Assert.False(e.IsClosed));
            Assert.Equal(new[] { "Ana", "Pepe" }, room.Summary().players);
            // The new game has its campaign; the one before, as it was saved, and no copy of it beside the new one.
            Assert.True(File.Exists(next.SavePath));
            Assert.Equal(was, File.ReadAllBytes(before.SavePath));
            Assert.Equal(new[] { "partida.json", "save.json" }, Directory.GetFiles(Path.GetDirectoryName(next.SavePath)!).Select(Path.GetFileName).Where((f) => !f!.Contains("etapa")).OrderBy((f) => f, StringComparer.Ordinal).ToArray());
            Assert.Equal(2, games.List(true).Count);
        }

        [Fact]
        public void TheRoomWritesTheGameItWasGiven()
        {
            // As NetLink hosts it: a room on the game's own save, its campaign begun; the list then has it.
            var games = Games();
            var game = games.New(false)!;
            var room = new Room(new SaveStore(game.SavePath, null, campaign), new FakeRules(), "1.0.0", null, new FakeClock(), new Rng(3), null, campaign);
            var (player, host) = MemoryEnd.Pair("jugador", "127.0.0.1:5000");
            room.Connect(host);
            room.Pump();
            player.Send("{\"t\":\"hello\",\"name\":\"Jugador\",\"version\":\"1.0.0\"}");
            room.Pump();
            player.Send("{\"t\":\"newCampaign\"}");
            room.Pump();
            var listed = Assert.Single(games.List(false));
            Assert.NotNull(listed.Campaign);
            Assert.Equal("Partida 1", listed.Shown);
        }
    }
}

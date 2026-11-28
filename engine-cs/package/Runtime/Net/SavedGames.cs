using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Bastion.Engine;
using Newtonsoft.Json;

namespace Bastion.Net
{
    /// <summary>
    /// One saved game of a list (SavedGames; Arturo, 28/11, note 6 and cuadro 202): its folder, alone or two, its number,
    /// the name it was given, who played its last session, when, and its campaign as «Continuar» would go on with it.
    /// </summary>
    public sealed class SavedGame
    {
        /// <summary>Its folder's name in the mode's list, «partida-3».</summary>
        public string Id { get; set; } = "";

        /// <summary>Multijugador's list; false, the one alone («en solitario»).</summary>
        public bool Together { get; set; }

        /// <summary>The mode's count when it was made: «Partida 3» alone (Lore.SavesText.DefaultName).</summary>
        public int Number { get; set; }

        /// <summary>The name given with «Renombrar»; null, the default one (Shown).</summary>
        public string? Name { get; set; }

        /// <summary>Who were in its last session, as they came in.</summary>
        public List<string> Players { get; set; } = new List<string>();

        /// <summary>When it was made.</summary>
        public DateTime Made { get; set; }

        /// <summary>When it was last written (its save's time on disk, this computer's clock), or Made before its first save.</summary>
        [JsonIgnore]
        public DateTime Played { get; set; }

        /// <summary>Its campaign as the room would go on with it (SaveStore.Peek); null without one to go on with.</summary>
        [JsonIgnore]
        public SavedCampaign? Campaign { get; set; }

        /// <summary>Its save's path, for the room's SaveStore.</summary>
        [JsonIgnore]
        public string SavePath { get; set; } = "";

        /// <summary>What the list says: the name given, or «Arturo y Ana» (two), «Partida 3» (alone).</summary>
        [JsonIgnore]
        public string Shown => !string.IsNullOrWhiteSpace(Name) ? Name! : Lore.SavesText.DefaultName(Together ? Players : null, Number);
    }

    /// <summary>
    /// The games saved on this computer, two lists of Cap each (cuadro 202: «Con un tope de 5»), one alone and one in
    /// Multijugador: `partidas/solo/partida-N/` and `partidas/dos/partida-N/` in the data folder, each with its save
    /// (save.json and the copies SaveStore keeps beside it) and partida.json, what the list shows. «Nueva partida» adds one;
    /// with Cap, it refuses until one is deleted. The 0.14.17's save.json comes in as the first of its list, once (Migrate).
    /// </summary>
    public sealed class SavedGames
    {
        public const int Cap = Lore.SavesText.Cap;

        /// <summary>A game's own file, beside its save.</summary>
        public const string InfoFile = "partida.json";

        private readonly string root;
        private readonly Action<string> log;
        private readonly ICampaignRules? campaignRules;

        /// <summary>`dataDir`: the app's data folder (NetLink.DataDir); `campaignRules`: to read each campaign (Peek).</summary>
        public SavedGames(string dataDir, Action<string>? log = null, ICampaignRules? campaignRules = null)
        {
            root = Path.Combine(dataDir, "partidas");
            this.log = log ?? ((_) => { });
            this.campaignRules = campaignRules;
        }

        /// <summary>Where the lists are: «partidas» in the data folder.</summary>
        public string Root => root;

        private string Folder(bool together) => Path.Combine(root, together ? "dos" : "solo");

        /// <summary>
        /// The mode's games, the last played first. Only those with a save: a folder left without one (a game that never
        /// started) isn't a game, and New takes it away. Each one's campaign read now: not for every frame.
        /// </summary>
        public List<SavedGame> List(bool together)
        {
            var found = new List<SavedGame>();
            var folder = Folder(together);
            if (!Directory.Exists(folder)) return found;
            foreach (var dir in Directory.GetDirectories(folder))
            {
                var game = Read(dir, together);
                if (game != null) found.Add(game);
            }
            return found.OrderByDescending((g) => g.Played).ThenByDescending((g) => g.Number).ToList();
        }

        /// <summary>The mode has Cap games: «Nueva partida» asks for one to be deleted first (Lore.SavesText.Full).</summary>
        public bool Full(bool together) => List(together).Count >= Cap;

        private SavedGame? Read(string dir, bool together)
        {
            var save = Path.Combine(dir, "save.json");
            var backup = Path.Combine(dir, "save.anterior.json");
            if (!File.Exists(save) && !File.Exists(backup)) return null;
            SavedGame game;
            try
            {
                game = Json.Read<SavedGame>(File.ReadAllText(Path.Combine(dir, InfoFile), Encoding.UTF8));
            }
            catch (Exception)
            {
                // Its own file lost or broken: the game is still there, with its folder's number and the default name.
                game = new SavedGame { Number = NumberOf(Path.GetFileName(dir)), Made = Directory.GetCreationTime(dir) };
            }
            game.Id = Path.GetFileName(dir);
            game.Together = together;
            game.Players ??= new List<string>();
            game.SavePath = save;
            game.Played = File.Exists(save) ? File.GetLastWriteTime(save) : File.GetLastWriteTime(backup);
            try
            {
                game.Campaign = new SaveStore(save, null, campaignRules).Peek();
            }
            catch (Exception)
            {
                game.Campaign = null;
            }
            return game;
        }

        private static int NumberOf(string id)
        {
            return id.StartsWith("partida-", StringComparison.Ordinal) && int.TryParse(id.Substring(8), out var n) ? n : 0;
        }

        /// <summary>
        /// A new game for the mode, its folder made and its file written; its save comes when the room first writes it.
        /// Null with Cap games already (Full). Its number is the mode's next one, never one given before.
        /// </summary>
        public SavedGame? New(bool together, IEnumerable<string>? players = null)
        {
            var folder = Folder(together);
            Directory.CreateDirectory(folder);
            // Folders without a save: games that never started. Out, so they don't keep their number in use.
            foreach (var dir in Directory.GetDirectories(folder))
                if (!File.Exists(Path.Combine(dir, "save.json")) && !File.Exists(Path.Combine(dir, "save.anterior.json")))
                    Remove(dir);
            if (List(together).Count >= Cap) return null;
            var counter = Path.Combine(folder, "siguiente.txt");
            int last = Directory.GetDirectories(folder).Select((d) => NumberOf(Path.GetFileName(d))).DefaultIfEmpty(0).Max();
            if (File.Exists(counter) && int.TryParse(File.ReadAllText(counter).Trim(), out var kept)) last = Math.Max(last, kept - 1);
            var number = last + 1;
            var game = new SavedGame { Id = $"partida-{number}", Together = together, Number = number, Made = DateTime.Now, Players = players?.ToList() ?? new List<string>() };
            var dirOf = Path.Combine(folder, game.Id);
            Directory.CreateDirectory(dirOf);
            game.SavePath = Path.Combine(dirOf, "save.json");
            game.Played = game.Made;
            Write(game);
            File.WriteAllText(counter, (number + 1).ToString(), new UTF8Encoding(false));
            log($"[partidas] nueva: {(together ? "dos" : "solo")}/{game.Id}");
            return game;
        }

        /// <summary>«Renombrar»: `name` trimmed, at most NameMax; empty, back to the default one.</summary>
        public void Rename(SavedGame game, string? name)
        {
            name = (name ?? "").Trim();
            if (name.Length > NameMax) name = name.Substring(0, NameMax);
            game.Name = name.Length > 0 ? name : null;
            Write(game);
            log($"[partidas] {(game.Together ? "dos" : "solo")}/{game.Id} se llama {(game.Name == null ? "como por defecto" : $"«{game.Name}»")}");
        }

        /// <summary>A name's longest.</summary>
        public const int NameMax = 40;

        /// <summary>Who are in the session now (as they come in): the default name of a game of two («Arturo y Ana»).</summary>
        public void Played(SavedGame game, IReadOnlyList<string> players)
        {
            if (game.Players.SequenceEqual(players)) return;
            game.Players = players.ToList();
            Write(game);
        }

        /// <summary>«Borrar»: the game's folder, its save and every copy beside it. For good.</summary>
        public void Delete(SavedGame game)
        {
            var dir = Path.Combine(Folder(game.Together), game.Id);
            if (!Directory.Exists(dir)) return;
            Remove(dir);
            log($"[partidas] borrada: {(game.Together ? "dos" : "solo")}/{game.Id}");
        }

        private static void Remove(string dir)
        {
            Directory.Delete(dir, true);
        }

        private void Write(SavedGame game)
        {
            var file = Path.Combine(Folder(game.Together), game.Id, InfoFile);
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, Json.Write(game), new UTF8Encoding(false));
            if (File.Exists(file)) File.Delete(file);
            File.Move(tmp, file);
        }

        /// <summary>
        /// The 0.14.17's game, `save.json` in the data folder, as the first of its list (note 6: «sin perderse»), once:
        /// copied with every copy beside it (save.*.json), never moved, so an older Bastion still finds it. Two seats, the
        /// list of two, with their names; one, the one alone. Done once the lists' folder exists, with or without a game.
        /// The game brought, or null.
        /// </summary>
        public SavedGame? Migrate(string dataDir)
        {
            if (Directory.Exists(root)) return null;
            Directory.CreateDirectory(root);
            var save = Path.Combine(dataDir, "save.json");
            if (!File.Exists(save) && !File.Exists(Path.Combine(dataDir, "save.anterior.json"))) return null;
            SavedCampaign? campaign;
            List<string> seats;
            try
            {
                campaign = new SaveStore(save, null, campaignRules).Peek();
                var read = File.Exists(save) ? Json.Read<SaveFile>(File.ReadAllText(save, Encoding.UTF8)) : null;
                seats = read?.Seats?.Where((s) => s != null && !string.IsNullOrWhiteSpace(s.Name)).Select((s) => s!.Name).ToList() ?? new List<string>();
            }
            catch (Exception e)
            {
                log($"[partidas] la partida de antes no se ha podido leer, y se queda donde está: {e.GetType().Name}: {e.Message}");
                return null;
            }
            // Nothing to go on with (no campaign, or one over): nothing to bring.
            if (campaign == null) return null;
            var together = seats.Count >= 2;
            var game = New(together, seats);
            if (game == null) return null;
            var into = Path.GetDirectoryName(game.SavePath)!;
            foreach (var file in Directory.GetFiles(dataDir, "save*.json"))
            {
                var name = Path.GetFileName(file);
                if (name != "save.json" && !name.StartsWith("save.", StringComparison.Ordinal)) continue;
                File.Copy(file, Path.Combine(into, name), true);
            }
            // Its time, as the list shows it: the game's, not the copy's.
            if (File.Exists(save)) File.SetLastWriteTime(game.SavePath, File.GetLastWriteTime(save));
            log($"[partidas] la partida de antes pasa a {(together ? "dos" : "solo")}/{game.Id} (copiada; save.json se queda)");
            return game;
        }
    }
}

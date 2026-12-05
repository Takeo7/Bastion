using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Menu;
using Bastion.Client.Net;
using Bastion.Engine;
using Bastion.Net;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The room, between joining and the mission or the base (lobby.ts; docs/UNITY-UI.md), remade as a screen of the game
    /// (cuadro 124, Arturo 23/11) after the start screen it comes from: over Arte's crossroads, the main menu's band with the
    /// title and the room's keys: «Continuar» (nothing under it: note 5 of 28/11), «Nueva partida» (its level, on the four
    /// cards, and what it replaces or that the partner isn't in) and «Volver» (a host with the partner in is warned first).
    /// No «Escaramuza» since the 0.14.18 (note 10). The two players big in the middle, each in its colour; under them how the
    /// partner joins (a line: 0.14.17, all on the house's network).
    /// It reads NetLink.LastRoom and never listens to NetLink.Message: what the host sends waits there for the game, its
    /// snapshot first (AppFlow loads the battle when the room's phase is mission).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RoomMenu : MonoBehaviour
    {

        VisualElement root;
        NetLink link;
        string key;
        bool warned;
        /// <summary>main, new (a new game's level and question) or skirmish.</summary>
        string page = "main";
        LevelPicker levels;
        /// <summary>The band's entries and the sheet's keys (StartLook, cuadro 151).</summary>
        StartLook.Entries roomEntries, sheetEntries;
        /// <summary>A made-up room for a capture (Preview); null, NetLink's.</summary>
        RoomMessage previewRoom;
        bool previewHosting;
        int previewSlot;
        string previewNotice;
        /// <summary>A capture's saved games (Preview: «partidas»); null, NetLink's.</summary>
        List<SavedGame> previewGames;
        /// <summary>
        /// The host's list (Arturo's note 6, 28/11; I01/N3, cuadro 234): Multijugador's saved games in the band's column while
        /// the partner is awaited («durante la espera»), between «Nueva partida» and «Volver», as «Un jugador»'s; to pick one,
        /// rename it or delete it (SavesPicker).
        /// </summary>
        SavesPicker saves;
        /// <summary>What went wrong going on with a game or starting one (NetLink's words), at the foot till the next key.</summary>
        string problem;
        /// <summary>
        /// Narrower than this (the panel's width), the host's players smaller and further right (Room.uss .room--tight): the open
        /// Duo's 951 points, where the list in the column ran under them (5/12); the iPad mini's 1133 as they were.
        /// </summary>
        const float TightBelow = 1100;

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            var tree = Resources.Load<VisualTreeAsset>("Start/Room");
            if (tree == null)
            {
                Debug.LogError("Room: Resources/Start/Room.uxml missing");
                return;
            }
            doc.rootVisualElement.Clear();
            tree.CloneTree(doc.rootVisualElement);
            root = doc.rootVisualElement.Q("room");
            root.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            // As the start screen's (cuadro 151): the veil, not the dark band; the keys as entries.
            var fade = root.Q("fade");
            Ui.Show(fade, false);
            root.Insert(root.IndexOf(fade) + 1, StartLook.Veil());
            roomEntries = new StartLook.Entries(root);
            sheetEntries = new StartLook.Entries(root);
            // The crossroads of «Partida multijugador», where the room is hosted or joined from; again when the room comes back
            // after a mission or the base (the start scene loaded anew).
            if (MenuBackdrop.Current == null || MenuBackdrop.Current.Shown != MenuBackdrop.Scene.Crossroads) MenuBackdrop.Show(MenuBackdrop.Scene.Crossroads);
            link = NetLink.Instance;
            saves = new SavesPicker(() => previewGames ?? link.Games(true), PickSaved, (g, n) => previewRoom != null ? null : link.Rename(g, n), g => previewRoom != null ? null : link.Delete(g)) { Redraw = () => key = null };
            link.GamesChanged -= CountGames;
            link.GamesChanged += CountGames;
            CountGames();
            warned = false;
            page = "main";
            key = null;
            root.Q<Label>("title").text = RoomText.Title.ToUpperInvariant();
            sheetEntries.Make(root.Q<Button>("start"), "", Begin, false);
            sheetEntries.Make(root.Q<Button>("back"), RoomText.Back, () => Go("main"), false);
            levels = new LevelPicker(StartScreen.HostLevel);
            levels.Picked += id => StartScreen.HostLevel = id;
            root.Q("levels").Add(levels.Root);
            Draw();
        }

        /// <summary>
        /// A room to show without a connection (HudShots.Room): its players, hosting or not, the page (main, new, skirmish),
        /// this app's seat; why the partner may not find the game (as Red's HostNotice).
        /// </summary>
        public void Preview(RoomMessage room, bool hosting, string page = "main", int slot = 0, string notice = null, List<SavedGame> games = null)
        {
            previewGames = games;
            previewRoom = room;
            previewHosting = hosting;
            previewSlot = slot;
            previewNotice = notice;
            this.page = page;
            key = null;
        }

        RoomMessage Room => previewRoom ?? link.LastRoom;
        bool Hosting => previewRoom != null ? previewHosting : link.Hosting;
        int Slot => previewRoom != null ? previewSlot : link.Slot;
        /// <summary>Hosting, why the partner may not find or reach this game, in Lore's words (Red's HostNotice, 0.14.17); null, none.</summary>
        string HostNotice => previewRoom != null ? previewNotice : link.HostNotice;

        void Update()
        {
            if (root == null) return;
            var room = Room;
            // Drawn again only when who is in, their state, or the choices change.
            var k = room == null ? "" : string.Join("|", room.Players.Select(p => $"{p.Slot}:{p.Name}:{p.Connected}:{p.Away}:{p.Color}"));
            var saved = room?.SavedCampaign;
            k += $"#{Hosting}#{warned}#{page}#{(saved != null ? RoomText.Saved(saved) + saved.GameLevel : "")}#{room?.SetAside}#{room?.Restored}#{HostNotice}";
            // One chosen always; the arrows and Intro on the band's column.
            if (page == "main")
            {
                roomEntries.ChooseFirst();
                // (Not under a loading sheet: the review, 2; nor while a game's name is written, its space the field's.)
                if (!App.AppFlow.Veiled && !saves.Editing) roomEntries.Keys();
            }
            else sheetEntries.ChooseFirst();
            if (k == key) return;
            key = k;
            Draw();
        }

        void OnDisable()
        {
            if (link != null) link.GamesChanged -= CountGames;
        }

        void Draw()
        {
            var room = Room;
            var players = room?.Players ?? new List<PlayerInfo>();
            var main = page == "main";
            Ui.Show(root.Q("menu"), main);
            Ui.Show(root.Q("players"), main);
            Ui.Show(root.Q("center"), !main);
            Ui.Show(root.Q("sheet"), page == "new");
            DrawSeats(room, players);
            DrawInvite(players);
            DrawMenu(room, players);
            DrawSheet(room, players);
            Fit();
            Say(warned ? Lore.QuitHostWarning(Partner(players)) : problem ?? "");
        }

        /// <summary>The players out of the list's way on a narrow screen (TightBelow): only the host's column has the list.</summary>
        void Fit()
        {
            var width = root.layout.width;
            root.EnableInClassList("room--tight", Hosting && !float.IsNaN(width) && width > 0 && width < TightBelow);
        }

        /// <summary>Multijugador's games changed (NetLink.GamesChanged): the column drawn again, not mid-question.</summary>
        void CountGames()
        {
            if (!saves.Editing) key = null;
        }

        /// <summary>A game of the list picked by the host: on with it (the same room if it is the one open, the partner still in).</summary>
        void PickSaved(SavedGame game)
        {
            Go("main");
            if (previewRoom != null) return;
            App.AppFlow.Ask(App.AppFlow.Asked.GoOn);
            problem = link.Continue(game, link.LastName);
        }

        /// <summary>
        /// The two players (cuadro 124: big), as «Partida multijugador»'s cards: the host's flag and the partner's two soldiers
        /// in each one's colour, the name in the band with whether they are in; this app's marked «TÚ»; the seat still empty,
        /// faint, waiting.
        /// </summary>
        void DrawSeats(RoomMessage room, List<PlayerInfo> players)
        {
            var seats = root.Q("seats");
            seats.Clear();
            for (var slot = 0; slot < 2; slot++)
            {
                var p = players.FirstOrDefault(x => x.Slot == slot);
                Color grey = new Color32(0xc4, 0xc6, 0xc2, 0xff);
                var colour = p != null ? Ui.Hex(p.Color, grey) : grey;
                var seat = Ui.El("room__seat", seats);
                seat.EnableInClassList("room__seat--empty", p == null);
                seat.EnableInClassList("room__seat--offline", p != null && !p.Connected);
                if (p != null) SetBorder(seat, colour);
                var face = Ui.El("room__seat-face", seat);
                var icon = Ui.El("room__seat-icon", face);
                var art = Resources.Load<Texture2D>(slot == 0 ? "Start/icono-alojar" : "Start/icono-unirse");
                if (art != null) icon.style.backgroundImage = art;
                icon.style.unityBackgroundImageTintColor = p != null ? colour : new Color(0.77f, 0.78f, 0.76f, 0.7f);
                var band = Ui.El("room__seat-band", seat);
                if (p != null) band.style.borderTopColor = colour;
                Ui.Text((p != null ? p.Name : room != null ? RoomText.WaitingPlayer : RoomText.Connecting).ToUpperInvariant(), "room__seat-name font-title", band);
                if (p != null) Ui.Text(!p.Connected ? RoomText.Offline : p.Away == true ? RoomText.Away : RoomText.Connected, "room__seat-state", band);
                if (p != null && p.Slot == Slot) Ui.Text(RoomText.You.ToUpperInvariant(), "room__you", seat);
            }
        }

        static void SetBorder(VisualElement e, Color c)
        {
            e.style.borderTopColor = c;
            e.style.borderRightColor = c;
            e.style.borderBottomColor = c;
            e.style.borderLeftColor = c;
        }

        /// <summary>
        /// The room's keys on the band (lobby.ts renderMain): «Continuar partida» with the saved game's chapter and level and
        /// where it is (the level in view, cuadro 124); «Nueva partida»; «Escaramuza» (not with a mission half played: why,
        /// under it); the notes of a campaign kept aside or a save that wouldn't start; «Ir al inicio».
        /// </summary>
        void DrawMenu(RoomMessage room, List<PlayerInfo> players)
        {
            var menu = root.Q("menu");
            menu.Clear();
            roomEntries.Clear();
            var saved = room?.SavedCampaign;
            var ok = room != null && players.Any(p => p.Connected);
            // The host's: «Nueva partida» (one more game in the host's list, five at most: with five, the line to delete one
            // first) and under it Multijugador's saved games, to pick one (I01/N3, cuadro 234: no «Continuar» to open them).
            // Who joined goes on with the game the host has open, as before.
            if (Hosting)
            {
                Key(menu, RoomText.NewCampaign, ok, () =>
                {
                    if (previewRoom == null && link.GamesFull(true)) saves.Open(Lore.SavesText.Full(true));
                    else Go("new");
                });
                menu.Add(saves.Root);
                saves.Fill();
                if (!ok) saves.Root.Query<Button>().ForEach(b => b.SetEnabled(false));
            }
            else if (saved != null)
                Key(menu, RoomText.Continue, ok, () =>
                {
                    // (What the loading sheet says: what was pressed, R22.)
                    App.AppFlow.Ask(App.AppFlow.Asked.GoOn);
                    Send(new ContinueCampaignMessage());
                });
            // (No «Escaramuza» since the 0.14.18, note 10: the mode is gone; nor the notice of the campaign of before, note 1.)
            // The save wouldn't start: which copy the game goes on from (the host's words, Red 0.12.17).
            if (!string.IsNullOrEmpty(room?.Restored)) Ui.Text(room.Restored, "room__note", menu);
            // («Volver», note 12; not HostClosed.Home, which stands beside «Volver a entrar» on its card: Lore.)
            Key(menu, warned ? Lore.QuitText.Accept : StartText.Back, true, Leave);
        }

        void Key(VisualElement menu, string text, bool enabled, System.Action click)
        {
            var b = new Button();
            menu.Add(b);
            roomEntries.Make(b, text, click);
            b.SetEnabled(enabled);
        }

        /// <summary>
        /// The plate in the middle. A new game (cuadro 124: its level in view): the four levels (LevelPicker, the one last picked
        /// marked), that the partner isn't in yet; «Empezar».
        /// </summary>
        void DrawSheet(RoomMessage room, List<PlayerInfo> players)
        {
            var alone = players.Count(p => p.Connected) < 2;
            var connected = players.Count(p => p.Connected);
            var isNew = page == "new";
            // (The level's cards only while a new game asks it: LevelPicker.Asked, off since the 0.14.19.)
            var asks = isNew && LevelPicker.Asked;
            root.Q("sheet").EnableInClassList("start__form--levels", asks);
            root.Q("sheet").EnableInClassList("room__sheet--levels", asks);
            Ui.Show(root.Q("levels"), asks);
            if (asks) levels.Set(StartScreen.HostLevel);
            var ask = root.Q("ask");
            ask.Clear();
            if (isNew && alone) Ui.Text(RoomText.AloneText, "room__ask-text", ask);
            var start = root.Q<Button>("start");
            // (It replaces nothing since the 0.14.18: a new game is one more in the list.)
            StartLook.Entries.SetText(start, RoomText.StartNew);
            start.SetEnabled(room != null && connected > 0);
        }

        void Go(string to)
        {
            page = to;
            warned = false;
            problem = null;
            key = null;
        }

        void Send(ClientMessage msg)
        {
            if (previewRoom == null) link.Send(msg);
        }

        /// <summary>The plate's go key: the new game at the level picked.</summary>
        void Begin()
        {
            if (page != "new") return;
            Go("main");
            if (previewRoom != null) return;
            App.AppFlow.Ask(App.AppFlow.Asked.New);
            // One more game in the host's list (Red's NewGame; note 6), under the name this player came in with.
            problem = link.NewGame(true, link.LastName, LevelPicker.Asked ? levels.Level : null);
        }

        /// <summary>
        /// How the partner joins, hosting while they aren't in (lobby.ts invite): the line of where they will see this game
        /// (0.14.17, Arturo: «Todo en local», no addresses, router nor key), and under it why they may not, when the app knows.
        /// </summary>
        void DrawInvite(List<PlayerInfo> players)
        {
            var invite = root.Q("invite");
            invite.Clear();
            if (!Hosting || players.Count(p => p.Connected) >= 2) return;
            var plate = Ui.El("room__invite-plate", invite);
            Ui.Text(RoomText.InviteSeen(players.FirstOrDefault(p => p.Slot == Slot)?.Name), "room__invite-line", plate);
            if (HostNotice is string why) Ui.Text(why, "room__invite-why", plate);
        }

        /// <summary>Back to the start screen; a host whose partner is in is told what happens first, and presses again.</summary>
        void Leave()
        {
            var partnerIn = Hosting && Room != null && Room.Players.Any(p => p.Slot != Slot && p.Connected);
            if (partnerIn && !warned)
            {
                warned = true;
                key = null;
                return;
            }
            warned = false;
            if (previewRoom != null) return;
            link.Leave();
        }

        string Partner(List<PlayerInfo> players) => players.FirstOrDefault(p => p.Slot != Slot)?.Name ?? "";

        void Say(string text)
        {
            var status = root.Q<Label>("status");
            status.text = text;
            status.EnableInClassList("start__status--on", !string.IsNullOrEmpty(text));
            status.EnableInClassList("start__status--bad", !string.IsNullOrEmpty(text));
        }
    }
}

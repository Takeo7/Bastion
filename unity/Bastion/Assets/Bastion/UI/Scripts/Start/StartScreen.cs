using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Menu;
using Bastion.Client.Net;
using Bastion.Net;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The start screen (Arturo's notes of 14/11, menu-inicial; 0.12.24), over Arte's scene. The main menu: BASTIÓN at the
    /// top and under it Jugar, Ajustes and Salir (cuadro 234); «Jugar», Un jugador and Multijugador; «Un jugador», its
    /// saved games between «Nueva partida» and «Volver». «Partida multijugador»: Alojar and, while a game is heard on the
    /// network, «Unirse a la partida de Ana»; nothing to type (0.14.17, Arturo: «Todo en local», no addresses). The name is
    /// asked before a new game (and before anything while there is none); a new game over a saved one is asked first.
    ///
    /// Red's NetLink does the rest (Continue, NewGame, Host, Join): each says at once what is wrong, else Joined or
    /// Failed come later; meanwhile the keys rest and a line at the foot says what goes on, and what went wrong.
    /// A saved game picked and «Nueva partida» go straight to the base (NetLink.Opening; AppFlow keeps this screen up until
    /// then). It never listens to NetLink.Message: what the host sends meanwhile waits there for the game.
    ///
    /// Behind it, Arte's MenuBackdrop: the road at dusk under the main menu, the crossroads from above under «Partida
    /// multijugador» and what it asks.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class StartScreen : MonoBehaviour
    {
        /// <summary>Why the player is back here (the host closed the game, the seat was opened elsewhere…), said once.</summary>
        public static string Note;

        /// <summary>In: this player's seat. The app's flow loads the game.</summary>
        public event Action<int> Entered;

        /// <summary>
        /// Which of Arte's views is behind (PLAN of 14/11: La Lata on a snowy road at dusk for the main menu, a snowy
        /// crossroads seen from above for «Partida multijugador»): «menu» or «multijugador»; SceneChanged when it changes.
        /// </summary>
        public static string Scene { get; private set; } = "menu";
        public static event Action<string> SceneChanged;

        /// <summary>The backdrop this screen put up last (MenuBackdrop.Show); null, none yet since it came on.</summary>
        string backdrop;

        /// <summary>The main band's dark: solid to these shares of the width at the top and the foot, then clear over Band more.</summary>
        const float SolidTop = 0.3f, SolidFoot = 0.2f, Band = 0.2f;

        /// <summary>
        /// I01/N3 (Arturo, 5/12; cuadros 234 and 235): the main menu Jugar, Ajustes, Salir; «Jugar» Un jugador, Multijugador,
        /// Volver; «Un jugador» its saved games in the column, as plates, under its heading, between «Nueva partida» and
        /// «Volver» (none in the middle over the picture any more: «tapa media portada»). The room's host, Multijugador's the
        /// same (RoomMenu).
        /// </summary>
        enum Page { Menu, Name, Two, Play, Solo }

        /// <summary>«Jugar» (the two modes) and «Un jugador» (its saved games), their entries.</summary>
        VisualElement playMenu, soloMenu;
        StartLook.Entries playEntries, soloEntries;
        SavesPicker soloSaves;

        VisualElement root;
        VisualElement fade, side, menu, cards, form, nameBox;
        TextField nameField;
        Button goKey, backKey;
        /// <summary>
        /// The main menu's entries (cuadro 149, Arturo's picture): words with no plates, the chosen one on an amber brush
        /// stroke, dark; one chosen always, by the pointer over it, the finger on it or the arrows; Intro presses it.
        /// </summary>
        StartLook.Entries menuEntries, twoEntries, formEntries;
        /// <summary>«Partida multijugador»'s column (cuadro 151: as the main menu's): Alojar, Unirse, Volver.</summary>
        VisualElement twoMenu;
        /// <summary>«Unirse a Ana», while a game of this version is heard on the network.</summary>
        Button heardEntry;
        /// <summary>
        /// Under «Multijugador»'s entries while no game of this version is heard (0.14.17, «Todo en local»; Lore's words):
        /// «Buscando partidas en tu red…», and under it why it may not come when the app knows it (Red's SearchNotice: no
        /// network, «Red local», a VPN, only another version's, nothing after a sweep).
        /// </summary>
        Label lanLine, lanWhy;
        Label title;
        Label status, joinLabel;
        GameMenu settings;
        readonly List<Button> buttons = new List<Button>();
        Page page;
        /// <summary>The name asked from the main menu or from «Partida multijugador», and what it does once given.</summary>
        Page nameFrom;
        Func<string, string> afterName;
        string afterNameWaiting;
        /// <summary>
        /// The game's level (N9; cuadro 125, Arturo 23/11: the four as cards in the middle, Medio picked to start with), asked
        /// with the name for a new game; a hosted one's, in the room (RoomMenu, HostLevel).
        /// </summary>
        string level = Bastion.Engine.LevelIds.Medium;
        bool askingLevel;
        VisualElement levelsBox;
        LevelPicker levelPicker;
        /// <summary>The level last picked in the room's «Nueva partida» (cuadro 124), marked there the next time.</summary>
        public static string HostLevel = Bastion.Engine.LevelIds.Medium;
        bool busy;
        NetLink link;
        /// <summary>The game «Unirse a…» joins: the first of this version heard on the network; null, none.</summary>
        LanGame heard;
        IReadOnlyList<LanGame> heardList = new LanGame[0];

        // The labs' (Preview): a game saved or not, one heard on the network. Asked before play, kept serialized for then
        // (entering play reloads the scene: a plain field came back empty).
        [SerializeField, HideInInspector] string previewAsked;
        bool previewing;
        string previewName;
        /// <summary>The frame a form opened: its fields heed no Intro in it nor the next two (Go).</summary>
        int formOpened = -10;

        /// <summary>
        /// The game under way was opened from «Un jugador» (a saved game, «Nueva partida»), not from «Multijugador»: its
        /// «Menú principal» goes back to the start screen, not to the room's menu (Arturo's note 9, 28/11; AppFlow).
        /// </summary>
        public static bool Solo;

        /// <summary>Labs (TeclasLab): what would be opened, hosted or joined only said in the log, nothing done.</summary>
        public static bool DryRun;

        /// <summary>The name last played with (a preview's own).</summary>
        string KnownName => previewing && previewName != null ? previewName : link.LastName;
        /// <summary>A capture's saved games («un-jugador»); null, NetLink's.</summary>
        List<SavedGame> previewGames;
        /// <summary>What the list says when it opens next: that it is full («Nueva partida» with five).</summary>
        string savesNote;
        /// <summary>The form asks the name too (Multijugador's; alone only the level: note 7).</summary>
        bool nameAsked = true;
        LanGame previewHeard;
        /// <summary>A capture's SearchNotice (Preview): another version's, nothing found, a VPN; null, none.</summary>
        string previewNotice;

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            var tree = Resources.Load<VisualTreeAsset>("Start/Start");
            if (tree == null)
            {
                Debug.LogError("Start: Resources/Start/Start.uxml missing");
                return;
            }
            doc.rootVisualElement.Clear();
            tree.CloneTree(doc.rootVisualElement);
            root = doc.rootVisualElement.Q("start");
            buttons.Clear();
            backdrop = null;
            busy = false;
            link = NetLink.Instance;
            var tips = new TooltipLayer(root);
            settings = new GameMenu(root, tips, Bastion.Client.Audio.UiSounds.Play);
            settings.Changed += (id, value) => App.GameSettings.Change(id, value);
            Fill();
            link.Joined += OnJoined;
            link.Failed += OnFailed;
            link.LanGamesChanged += Heard;
            link.GamesChanged += GamesChanged;
            // (On iOS too: no beacon is heard there, the sweep finds the games; Red, 0.14.17.)
            link.StartLooking();
            Heard(link.LanGames);
            Go(Page.Menu);
            if (!string.IsNullOrEmpty(Note))
            {
                Say(Note, true);
                Note = null;
            }
            if (!string.IsNullOrEmpty(previewAsked))
            {
                var asked = previewAsked.Split('|');
                previewAsked = null;
                Preview(asked[1] == "1", asked[2], asked[0], asked.Length > 3 ? asked[3] : null, asked.Length > 4 && asked[4] == "1", asked.Length > 5 && asked[5] != "" ? asked[5] : null);
            }
        }

        void OnDisable()
        {
            if (link == null) return;
            link.Joined -= OnJoined;
            link.Failed -= OnFailed;
            link.LanGamesChanged -= Heard;
            link.GamesChanged -= GamesChanged;
            link.StopLooking();
        }

        /// <summary>
        /// For the labs' captures (HudShots.Entry, BASTION_INICIO): `saved`, a game saved (only said in the log since «Continuar»
        /// went, cuadro 234); `heardOf`, a game on the network hosted by that name (`otherVersion`, of the 0.14.15, another
        /// version's); then the page: menu, jugar, un-jugador, nombre, nueva, multijugador or ajustes.
        /// </summary>
        public void Preview(bool saved, string heardOf, string open, string name = null, bool otherVersion = false, string notice = null)
        {
            // (A name played with before, or none: «nombre=Ana».)
            previewName = name ?? "";
            if (root == null)
            {
                previewAsked = $"{open}|{(saved ? 1 : 0)}|{heardOf}|{name}|{(otherVersion ? 1 : 0)}|{notice}";
                return;
            }
            Debug.Log($"[inicio] vista previa: {open}, guardada {saved}, en la red {heardOf ?? "nadie"}");
            previewing = true;
            nameField.value = previewName;
            previewHeard = string.IsNullOrEmpty(heardOf) || otherVersion ? null : new LanGame { Name = heardOf, Address = "192.168.1.20:41391", Version = link.Version };
            // (A game of another version: SearchNotice says it, as Red's does; «multijugador-tarde», nothing after a sweep.)
            previewNotice = !string.IsNullOrEmpty(heardOf) && otherVersion ? Bastion.Engine.Lore.JoinText.OtherVersion(heardOf, "0.14.15", link.Version)
                : notice == "vpn" ? Bastion.Engine.Lore.JoinText.Vpn : notice == "sinred" ? Bastion.Engine.Lore.JoinText.NoNetwork("ordenador")
                : open == "multijugador-tarde" ? Bastion.Engine.Lore.JoinText.NoneHeard : null;
            Heard(heardList);
            switch (open)
            {
                case "nombre": AskName(Page.Menu, name => null, StartText.Opening, StartText.Start); break;
                case "nueva": NewGame(); break;
                // «nueva-supervivencia»: the form with Supervivencia picked (the proposal's photo).
                case "nueva-supervivencia": NewGame(); PickLevel(Bastion.Engine.LevelIds.Survival); break;
                case "multijugador": Go(Page.Two); break;
                // «jugar», its page; «un-jugador», the games alone, three made up; «-llena», five and the line that says so;
                // «-renombrar» and «-borrar», what they ask of the second. («partidas», as «un-jugador»: «Continuar»'s list before.)
                case "jugar": Go(Page.Play); break;
                case "partidas":
                case "partidas-llena":
                case "un-jugador":
                case "un-jugador-llena":
                case "un-jugador-renombrar":
                case "un-jugador-borrar":
                    var full = open.EndsWith("-llena");
                    previewGames = MadeUp(full ? 5 : 3);
                    savesNote = full ? Bastion.Engine.Lore.SavesText.Full(false) : null;
                    Go(Page.Solo);
                    if (open == "un-jugador-renombrar") soloSaves.Ask("partida-2", null);
                    if (open == "un-jugador-borrar") soloSaves.Ask(null, "partida-2");
                    break;
                // (Nothing found after a sweep: the line of what to check.)
                case "multijugador-tarde": Go(Page.Two); break;
                case "ajustes": OpenSettings(); break;
            }
        }

        /// <summary>A capture's saved games: `count` made up, the last played first, the second one named.</summary>
        static List<SavedGame> MadeUp(int count)
        {
            var games = new List<SavedGame>();
            var now = DateTime.Now;
            var whens = new[] { now.AddMinutes(-40), now.AddDays(-1).AddHours(-2), now.AddDays(-6), now.AddDays(-20), now.AddDays(-400) };
            for (var i = 0; i < count; i++)
                games.Add(new SavedGame { Id = $"partida-{i + 1}", Number = 5 - i, Name = i == 1 ? "La del hospital" : null, Played = whens[i], Campaign = new SavedCampaign { Chapter = 1 } });
            return games;
        }

        /// <summary>The games alone changed (NetLink.GamesChanged): «Un jugador»'s list read again while it is open, not mid-question.</summary>
        void GamesChanged()
        {
            if (page == Page.Solo && !busy && !soloSaves.Editing) DrawSolo();
        }

        void Fill()
        {
            fade = root.Q("fade");
            fade.generateVisualContent += Fade;
            side = root.Q("side");
            menu = root.Q("menu");
            cards = root.Q("cards");
            form = root.Q("form");
            nameBox = root.Q("name-box");
            // The title in the middle at the top (cuadro 149), out of the keys' column; Arte's worn picture of it when it is there.
            title = root.Q<Label>("title");
            title.text = StartText.Title;
            var start = root.Q("start");
            start.Insert(start.IndexOf(fade) + 1, title);
            if (Resources.Load<Texture2D>(TitleArt) is Texture2D titleArt)
            {
                title.text = "";
                title.style.backgroundImage = titleArt;
                title.AddToClassList("start__title--art");
                root.RegisterCallback<GeometryChangedEvent>(_ => PlaceTitle(title, titleArt, root.layout.width, root.layout.height));
            }
            // Arte's grain over the scene, under the words, and its darker edges (cuadro 149), when they are there.
            // The dark veil with Arte's grain over the top left, its edge on a slant (cuadro 150, Arturo's picture), under the words.
            // (In the editor, BASTION_SIN_VELO=1 leaves the backdrop bare: the labs measure what the veil lies on; cuadro 196.)
            if (!(Application.isEditor && System.Environment.GetEnvironmentVariable("BASTION_SIN_VELO") == "1"))
                start.Insert(start.IndexOf(fade) + 1, StartLook.Veil());
            menuEntries = new StartLook.Entries(root);
            twoEntries = new StartLook.Entries(root);
            formEntries = new StartLook.Entries(root);
            if (Resources.Load<Texture2D>("Start/bordes") is Texture2D edges)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList("start__edges");
                e.style.backgroundImage = edges;
                start.Insert(start.IndexOf(fade) + 1, e);
            }
            // «Jugar» (I01/N3, cuadro 234), where «Continuar», «Nueva partida» and «Multijugador» were: the modes one step in.
            Entry("play", StartText.Play, () => Go(Page.Play));
            Entry("settings", StartText.Settings, OpenSettings);
            // Not with the finger: iOS apps aren't closed from inside them (Apple; Application.Quit there looks like a crash. Red, 7/11;
            // Gameplay, 8/11: wherever the game is played with the finger, the lab's too).
            Ui.Show(Entry("quit", StartText.Quit, Quit), !Bastion.Client.GameInput.Touch);
            backKey = root.Q<Button>("back");
            Ui.Show(backKey, false);
            // «Partida multijugador» as the main menu (cuadro 151): a column of entries where its cards were.
            twoMenu = Ui.El("start__menu", side);
            twoMenu.pickingMode = PickingMode.Ignore;
            Button NewEntry() { var b = new Button(); twoMenu.Add(b); return b; }
            buttons.Add(twoEntries.Make(NewEntry(), StartText.Host, Host));
            // A game heard on the network: «Unirse a Ana»; none, no entry (0.14.17: no address to write).
            heardEntry = twoEntries.Make(NewEntry(), StartText.Join, JoinCard);
            buttons.Add(heardEntry);
            Ui.Show(heardEntry, false);
            buttons.Add(twoEntries.Make(NewEntry(), StartText.Back, () => Go(Page.Play)));
            lanLine = new Label { pickingMode = PickingMode.Ignore };
            Ui.AddClasses(lanLine, "start__lan");
            twoMenu.Add(lanLine);
            lanWhy = new Label { pickingMode = PickingMode.Ignore };
            Ui.AddClasses(lanWhy, "start__lan start__lan--why");
            twoMenu.Add(lanWhy);
            Modes();

            var host = root.Q<Button>("host");
            host.clicked += Host;
            buttons.Add(host);
            root.Q<Label>("host-label").text = StartText.Host.ToUpperInvariant();
            var join = root.Q<Button>("join");
            join.clicked += JoinCard;
            buttons.Add(join);
            joinLabel = root.Q<Label>("join-label");
            Icon(root.Q("host-icon"), "Start/icono-alojar");
            Icon(root.Q("join-icon"), "Start/icono-unirse");

            root.Q<Label>("name-label").text = StartText.NameLabel;
            nameField = root.Q<TextField>("name");
            nameField.value = link.LastName ?? "";
            Levels();
            // (The form's keys as entries too, their strokes round their words; the fields as they were, cuadro 151.)
            goKey = formEntries.Make(root.Q<Button>("go"), StartText.Start, FormGo, false);
            buttons.Add(goKey);
            buttons.Add(formEntries.Make(root.Q<Button>("form-back"), StartText.Back, FormBack, false));
            // Intro in the field, as its key.
            nameField.RegisterCallback<KeyDownEvent>(e =>
            {
                // (Not the Intro that opened the form, come to the field as it took the focus: the review.)
                if (Time.frameCount <= formOpened + 2) return;
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) FormGo();
            });

            status = root.Q<Label>("status");
            root.Q<Label>("version").text = StartText.Version(link.Version);
        }

        /// <summary>
        /// «Jugar», a column as «Multijugador»'s (Un jugador, Multijugador, Volver), and «Un jugador», drawn as it opens and
        /// after each change to its games (DrawSolo).
        /// </summary>
        void Modes()
        {
            playMenu = Ui.El("start__menu", side);
            playMenu.pickingMode = PickingMode.Ignore;
            playEntries = new StartLook.Entries(root);
            Button PlayEntry()
            {
                var b = new Button();
                playMenu.Add(b);
                return b;
            }
            buttons.Add(playEntries.Make(PlayEntry(), StartText.Solo, () => Go(Page.Solo)));
            buttons.Add(playEntries.Make(PlayEntry(), StartText.Two, () => Go(Page.Two)));
            buttons.Add(playEntries.Make(PlayEntry(), StartText.Back, () => Go(Page.Menu)));
            soloMenu = Ui.El("start__menu", side);
            soloMenu.pickingMode = PickingMode.Ignore;
            soloEntries = new StartLook.Entries(root);
            soloSaves = new SavesPicker(() => previewGames ?? link.Games(false), PickSaved, (g, n) => previewing ? null : link.Rename(g, n), g => previewing ? null : link.Delete(g)) { Redraw = DrawSolo };
        }

        /// <summary>
        /// «Un jugador»: its heading (as the room's «MULTIJUGADOR»), «Nueva partida», the games alone (Red's list: five at most),
        /// «Volver». Everything again: the games' entries go in among the page's.
        /// </summary>
        void DrawSolo()
        {
            soloMenu.Clear();
            soloEntries.Clear();
            Ui.Text(StartText.Solo.ToUpperInvariant(), "start__heading font-title", soloMenu);
            Button Add()
            {
                var b = new Button();
                soloMenu.Add(b);
                return b;
            }
            soloEntries.Make(Add(), StartText.New, NewGame);
            soloMenu.Add(soloSaves.Root);
            soloSaves.Fill();
            soloEntries.Make(Add(), StartText.Back, () => Go(Page.Play));
            if (busy) soloMenu.Query<Button>().ForEach(b => b.SetEnabled(false));
        }

        /// <summary>The four levels under the name (N9, cuadro 125): the shared LevelPicker, after the name in the form.</summary>
        void Levels()
        {
            levelPicker = new LevelPicker(level);
            levelPicker.Picked += id => level = id;
            levelsBox = levelPicker.Root;
            buttons.AddRange(levelPicker.Keys);
            nameBox.parent.Insert(nameBox.parent.IndexOf(nameBox) + 1, levelsBox);
        }

        void PickLevel(string id)
        {
            level = id;
            levelPicker?.Set(id);
        }

        Button Key(string name, string text, Action click)
        {
            var b = root.Q<Button>(name);
            b.text = text.ToUpperInvariant();
            b.clicked += click;
            buttons.Add(b);
            return b;
        }

        /// <summary>The worn, stencilled «BASTION»: Arturo's own picture since the 0.14.18 (his note 4, 28/11: as it is); the boot's sheet takes it too (LoadWindow.StartTitle).</summary>
        public const string TitleArt = "Start/titulo";

        /// <summary>
        /// The title placed as Arturo's mockup's (CORRECCIONES-2; his final one of 28/11, measured: its letters from 35.4 %
        /// to 64.4 % of the width and from 5.8 % of the height): its letters 29 % of the screen's width, from 5.8 % of the
        /// height. His picture (1920 × 819) has room round its letters, measured on its alpha: they span ArtLeft to ArtRight
        /// of its width and start at ArtTop of its height.
        /// </summary>
        public static void PlaceTitle(VisualElement title, Texture2D art, float w, float h)
        {
            if (art == null || float.IsNaN(w) || w <= 0 || h <= 0) return;
            var width = Mathf.Round(w * TitleWide / (ArtRight - ArtLeft));
            var high = Mathf.Round(width * art.height / art.width);
            title.style.left = Mathf.Round(w / 2 - width * (ArtLeft + ArtRight) / 2);
            title.style.right = StyleKeyword.Auto;
            title.style.width = width;
            title.style.top = Mathf.Round(h * TitleLetters - high * ArtTop);
            title.style.height = high;
        }

        const float TitleWide = 0.29f, TitleLetters = 0.058f, ArtLeft = 40f / 1920, ArtRight = 1883f / 1920, ArtTop = 187f / 819;

        /// <summary>A main menu's entry (cuadro 149; StartLook): the button of the layout by its name.</summary>
        Button Entry(string name, string text, Action click) => Entry(root.Q<Button>(name), text, click);

        Button Entry(Button key, string text, Action click)
        {
            var b = menuEntries.Make(key, text, click);
            buttons.Add(b);
            return b;
        }

        /// <summary>A card's red icon (Arte's: the flag, the two soldiers), when it is there.</summary>
        static void Icon(VisualElement e, string path)
        {
            var icon = Resources.Load<Texture2D>(path);
            if (icon != null) e.style.backgroundImage = icon;
        }

        void Update()
        {
            if (root == null) return;
            // Ajustes over the title and the keys hid part of «BASTIÓN» (and, on the Duo, of «PARTIDA MULTIJUGADOR»; Producto's
            // review, 23/11): they step out of sight while it is open, the band stays.
            var under = settings.Open ? Visibility.Hidden : Visibility.Visible;
            if (side.resolvedStyle.visibility != under) side.style.visibility = under;
            if (title.resolvedStyle.visibility != under) title.style.visibility = under;
            // One chosen always (the first to start with); the arrows and Intro, on a page of entries.
            var entries = page == Page.Menu ? menuEntries : page == Page.Two ? twoEntries : page == Page.Play ? playEntries : page == Page.Solo ? soloEntries : formEntries;
            if (page == Page.Two) ShowLan();
            entries.ChooseFirst();
            // (Not under Ajustes nor its question, «¿Empezar de cero?», nor under a loading sheet: the review, 1 and 2; nor
            // while a game's name is written, its space and arrows the field's.)
            var column = page == Page.Menu || page == Page.Two || page == Page.Play || (page == Page.Solo && !soloSaves.Editing);
            if (!busy && !settings.Open && !settings.Asking && !App.AppFlow.Veiled && column) entries.Keys();
            // Esc: Ajustes or its question first, then a step back (the form, Partida multijugador).
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            if (settings.Back() || busy) return;
            if (page == Page.Name) Go(nameFrom);
            else if (page == Page.Two) Go(Page.Play);
            else if (page == Page.Play) Go(Page.Menu);
            else if (page == Page.Solo)
            {
                if (soloSaves.Editing) soloSaves.Open();
                else Go(Page.Play);
            }
        }

        /// <summary>
        /// A page up: the main menu (the band, the title and the keys), «Partida multijugador» (the cards and Volver), or
        /// what is asked (the form, under the title from the menu, in the middle from the cards).
        /// </summary>
        void Go(Page to)
        {
            if (DryRun) Debug.Log($"[inicio] página {to}");
            if (to == Page.Name && page != to) formOpened = Time.frameCount;
            page = to;
            var two = to == Page.Two || (to == Page.Name && nameFrom == Page.Two);
            // The veil, never the dark band (cuadro 151); the title on every page; «Partida multijugador» a column as the menu.
            Ui.Show(fade, false);
            Ui.Show(side, true);
            Ui.Show(title, true);
            Ui.Show(menu, to == Page.Menu);
            Ui.Show(twoMenu, to == Page.Two);
            Ui.Show(playMenu, to == Page.Play);
            Ui.Show(soloMenu, to == Page.Solo);
            if (to == Page.Solo)
            {
                soloSaves.Open(savesNote);
                savesNote = null;
            }
            Ui.Show(cards, false);
            Ui.Show(backKey, false);
            var asking = to == Page.Name;
            Ui.Show(form, asking);
            Ui.Show(nameBox, asking && nameAsked);
            Ui.Show(levelsBox, to == Page.Name && askingLevel);
            form.EnableInClassList("start__form--levels", to == Page.Name && askingLevel);
            form.EnableInClassList("start__form--cards", to == Page.Name && askingLevel);
            if (asking) (two || (to == Page.Name && askingLevel) ? root.Q("center") : side).Add(form);
            Say("", false);
            ShowScene(two ? "multijugador" : "menu");
            if (to == Page.Name && nameAsked) nameField.Focus();
        }

        void ShowScene(string scene)
        {
            if (scene != backdrop)
            {
                backdrop = scene;
                // Under a loading window (the app opening, back from a game: cuadro 136), built once the window is drawn,
                // and the window lifted once the backdrop is: the title, not a frozen black, while it builds.
                if (App.AppFlow.Veiled) _ = BackdropUnderWindow(scene);
                else MenuBackdrop.Show(scene == "multijugador" ? MenuBackdrop.Scene.Crossroads : MenuBackdrop.Scene.Road);
            }
            if (scene == Scene) return;
            Scene = scene;
            SceneChanged?.Invoke(scene);
        }

        async Awaitable BackdropUnderWindow(string scene)
        {
            // (Only the window it was built under: «Continuar partida» raises the base's over it meanwhile.)
            var raised = App.AppFlow.Raised;
            try
            {
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                if (backdrop == scene) MenuBackdrop.Show(scene == "multijugador" ? MenuBackdrop.Scene.Crossroads : MenuBackdrop.Scene.Road);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // The screen went first.
            }
            App.AppFlow.LiftVeil(raised);
        }

        bool NoName => string.IsNullOrWhiteSpace(KnownName);

        // ------------------------------------------------------------ the keys

        /// <summary>A game of the list picked: on with it, alone, no name asked (note 7).</summary>
        void PickSaved(SavedGame game)
        {
            if (previewing) return;
            Attempt("", _ =>
            {
                Solo = true;
                // (What the loading sheet says: what was pressed, R22.)
                App.AppFlow.Ask(App.AppFlow.Asked.GoOn);
                return link.Continue(game);
            }, StartText.Opening);
        }

        /// <summary>
        /// «Nueva partida»: a game alone added to the list (cuadro 202: five at most; with five, the list to delete one
        /// first), its level asked and no name (note 7, 28/11: the name only in Multijugador).
        /// </summary>
        void NewGame()
        {
            if (!previewing && link.GamesFull(false))
            {
                savesNote = Bastion.Engine.Lore.SavesText.Full(false);
                Go(Page.Solo);
                return;
            }
            // (No level asked since the 0.14.19, LevelPicker.Asked: nothing left to ask alone, the game starts at once.)
            if (!LevelPicker.Asked)
            {
                // (A lab's preview only says it: nothing is opened.)
                if (previewing)
                {
                    Say(StartText.Opening, false);
                    return;
                }
                Attempt("", _ =>
                {
                    App.AppFlow.Ask(App.AppFlow.Asked.New);
                    Solo = true;
                    return link.NewGame(false, null, null);
                }, StartText.Opening);
                return;
            }
            AskName(Page.Solo, _ =>
            {
                App.AppFlow.Ask(App.AppFlow.Asked.New);
                Solo = true;
                return link.NewGame(false, null, level);
            }, StartText.Opening, StartText.Start, true, false);
        }

        void OpenSettings() => settings.Show(new GameMenuView { Settings = App.GameSettings.Views(), SettingsNote = StartText.SettingsHere, Controls = Bastion.UI.Combat.CombatController.ControlViews() }, "settings");

        /// <summary>
        /// The left card: the game hosted under the name last played with (asked first with none). Its level isn't asked here
        /// but in the room, on «Nueva partida» (cuadro 124: going on with a game saved needs none).
        /// </summary>
        void Host() => WithName(Page.Two, name =>
        {
            Solo = false;
            return link.Host(name);
        }, StartText.Opening, StartText.HostGo);

        /// <summary>«Unirse a Ana»: into the game heard on the network (none, nothing: 0.14.17, no addresses).</summary>
        void JoinCard()
        {
            if (heard == null) return;
            var game = heard;
            WithName(Page.Two, name =>
            {
                Solo = false;
                return link.Join(game, name);
            }, StartText.Entering(game.Name), StartText.Join);
        }

        /// <summary>`run` as the name last played with; with none, the name asked first, under it `go` (what was pressed).</summary>
        void WithName(Page from, Func<string, string> run, string waiting, string go)
        {
            if (NoName) AskName(from, run, waiting, go);
            else Attempt(KnownName.Trim(), run, waiting);
        }

        void AskName(Page from, Func<string, string> run, string waiting, string go, bool levels = false, bool withName = true)
        {
            askingLevel = levels;
            nameAsked = withName;
            nameFrom = from;
            afterName = run;
            afterNameWaiting = waiting;
            Go(Page.Name);
            StartLook.Entries.SetText(goKey, go);
        }

        /// <summary>The form's key (or Intro in it): on with the name given.</summary>
        void FormGo()
        {
            if (busy || page != Page.Name) return;
            var name = nameField.value.Trim();
            if (nameAsked && name.Length == 0)
            {
                Say(StartText.NameMissing, true);
                nameField.Focus();
                return;
            }
            Attempt(name, afterName, afterNameWaiting);
        }

        void FormBack() => Go(page == Page.Name ? nameFrom : Page.Two);

        /// <summary>One try at a time: its words while it runs, the keys resting; what went wrong, and back.</summary>
        void Attempt(string name, Func<string, string> run, string waiting)
        {
            if (busy) return;
            if (DryRun)
            {
                Debug.Log($"[inicio] haría: {waiting} (nombre «{name}»)");
                return;
            }
            SetBusy(true);
            Say(waiting, false);
            var problem = run(name);
            if (problem == null) return;
            Say(problem, true);
            SetBusy(false);
        }

        void OnJoined(int slot)
        {
            // Continuar or Nueva partida: «Abriendo la partida…» until the base is up (AppFlow keeps this screen meanwhile).
            if (!link.Opening) Say("", false);
            Entered?.Invoke(slot);
        }

        /// <summary>It didn't get in (NetLink's words): said, and the keys back. A taken name asks for another one.</summary>
        void OnFailed(string text)
        {
            Say(text, true);
            SetBusy(false);
        }

        void SetBusy(bool on)
        {
            busy = on;
            foreach (var b in buttons) b.SetEnabled(!on);
            // («Un jugador»'s, drawn anew as they come back: an unreadable game stays off.)
            if (on) soloMenu.Query<Button>().ForEach(b => b.SetEnabled(false));
            else if (page == Page.Solo) DrawSolo();
        }

        void Say(string text, bool bad)
        {
            status.text = text ?? "";
            status.EnableInClassList("start__status--on", !string.IsNullOrEmpty(text));
            status.EnableInClassList("start__status--bad", bad);
        }

        /// <summary>The games heard on the network: the right card joins the first of this version («Unirse a la partida de Ana»).</summary>
        void Heard(IReadOnlyList<LanGame> list)
        {
            heardList = list ?? new LanGame[0];
            heard = previewing ? previewHeard : heardList.FirstOrDefault(g => g.Version == link.Version);
            joinLabel.text = (heard != null ? StartText.JoinOf(heard.Name) : StartText.Join).ToUpperInvariant();
            if (heardEntry != null)
            {
                Ui.Show(heardEntry, heard != null);
                if (heard != null) StartLook.Entries.SetText(heardEntry, StartText.JoinOf(heard.Name));
            }
        }

        /// <summary>The lines under «Multijugador»'s entries (lanLine, lanWhy): none with a game of this version heard.</summary>
        void ShowLan()
        {
            var why = heard == null ? previewing ? previewNotice : link.SearchNotice : null;
            Line(lanLine, heard == null ? Bastion.Engine.Lore.JoinText.Searching : null);
            Line(lanWhy, why);
        }

        static void Line(Label label, string text)
        {
            if (label.text != (text ?? "")) label.text = text ?? "";
            Ui.Show(label, !string.IsNullOrEmpty(text));
        }

        /// <summary>
        /// The main menu's band (p1: «Fundir en diagonal el fondo oscuro de la columna con la escena»): dark from the left
        /// to SolidTop of the width at the top and SolidFoot at the foot, then clear over Band more, on the same slant. The
        /// room's too (RoomMenu, cuadro 124).
        /// </summary>
        internal static void Fade(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            float w = r.width, h = r.height;
            if (w <= 0 || h <= 0) return;
            var dark = new Color32(7, 8, 9, 240);
            var clear = new Color32(7, 8, 9, 0);
            float top = w * SolidTop, foot = w * SolidFoot, band = w * Band;
            Vertex At(float x, float y, Color32 c) => new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c };
            var mesh = ctx.Allocate(6, 12);
            mesh.SetAllVertices(new[] { At(0, 0, dark), At(top, 0, dark), At(top + band, 0, clear), At(0, h, dark), At(foot, h, dark), At(foot + band, h, clear) });
            mesh.SetAllIndices(new ushort[] { 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4 });
        }

        /// <summary>
        /// For the labs' captures (HudShots.Entry): the shot's camera kept where the backdrop's own stands, framing as it
        /// frames (as Arte's MenuLab.InPlay): Shots holds the camera it found before play, when the backdrop had none.
        /// </summary>
        public sealed class BackdropShot : MonoBehaviour
        {
            void LateUpdate()
            {
                var eye = MenuBackdrop.Current != null ? MenuBackdrop.Current.Eye : null;
                var own = GetComponent<Camera>();
                if (eye == null || own == null) return;
                own.enabled = true;
                transform.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
                own.nearClipPlane = eye.nearClipPlane;
                own.farClipPlane = eye.farClipPlane;
                own.clearFlags = CameraClearFlags.SolidColor;
                own.backgroundColor = eye.backgroundColor;
                var wide = Camera.VerticalToHorizontalFieldOfView(MenuBackdrop.Current.Fov, 16f / 9);
                own.fieldOfView = own.aspect >= 16f / 9 ? MenuBackdrop.Current.Fov : Camera.HorizontalToVerticalFieldOfView(wide, own.aspect);
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}

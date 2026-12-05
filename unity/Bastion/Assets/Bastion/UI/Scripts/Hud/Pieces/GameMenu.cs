using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Hud
{
    /// <summary>
    /// The game's menu (Esc; hud.ts toggleMenu, renderMenu) and the questions asked before going (confirmLeave,
    /// confirmAbandon, confirmQuit). Over the battle, dimmed, a plate with one entry a line: Continuar; in the battle the
    /// camera and the command, each with its key (UI-COMBATE UI-07: «Ir a Mateo» or «Ver a Ana», «Ceder el mando», the
    /// «Cámara al soldado» switch, which were on the HUD); Ajustes, Volver al menú principal, Abandonar la misión (in
    /// red), Salir de Bastión. Ajustes has its rows and Controles, the keys and the night's rules. It decides nothing: what
    /// each entry does and what each question says come from the presenter.
    /// </summary>
    public sealed class GameMenu
    {
        public const string Leave = "leave";
        public const string Abandon = "abandon";
        public const string Quit = "quit";
        public const string GoTo = "goTo";
        public const string Watch = "watch";
        public const string Pass = "pass";
        /// <summary>«Cámara al soldado» flipped, in Changed: 1 on, 0 off.</summary>
        public const string FollowId = "followTurn";

        readonly VisualElement layer;
        readonly VisualElement modal;
        /// <summary>The partner's menu open: the battle dimmed under a card saying so (SetPause).</summary>
        readonly VisualElement pause;
        string paused;
        readonly TooltipLayer tips;
        readonly Action<string> sound;
        GameMenuView view;
        Action yes;

        /// <summary>An entry chosen (Leave, Abandon, Quit); the menu has closed.</summary>
        public event Action<string> Chose;

        /// <summary>A setting changed: its id and its value (a choice's index, or the slider's).</summary>
        public event Action<string, float> Changed;

        public GameMenu(VisualElement host, TooltipLayer tips, Action<string> sound)
        {
            this.tips = tips;
            this.sound = sound;
            // (Under the menu: whoever opens theirs too sees their own.)
            pause = Ui.El("game-menu game-menu--pause", host);
            pause.pickingMode = PickingMode.Ignore;
            Ui.Show(pause, false);
            layer = Ui.El("game-menu", host);
            modal = Ui.El("game-menu game-menu--modal", host);
            Ui.Show(layer, false);
            Ui.Show(modal, false);
        }

        public bool Open { get; private set; }
        public bool Asking { get; private set; }

        /// <summary>Opened on its first page, or closed.</summary>
        public void Toggle(GameMenuView v)
        {
            if (Open) Close();
            else Show(v);
        }

        public void Show(GameMenuView v) => Show(v, "main");

        /// <summary>
        /// Opened on `page`; on another than the main one (the start screen's «Ajustes», 0.12.24), its «Volver» to the main
        /// page closes it instead.
        /// </summary>
        public void Show(GameMenuView v, string page)
        {
            view = v ?? new GameMenuView();
            if (!Open) sound?.Invoke("paper");
            Open = true;
            first = page;
            Ui.Show(layer, true);
            layer.EnableInClassList("game-menu--cover", view.Cover);
            Page(page);
        }

        /// <summary>The page it was opened on (Show).</summary>
        string first = "main";

        public void Close()
        {
            if (!Open) return;
            sound?.Invoke("paper");
            Open = false;
            layer.Clear();
            Ui.Show(layer, false);
        }

        /// <summary>
        /// The partner's menu open in the mission (Arturo, 28/10): the battle dimmed under a card with `line` and `sub`, the
        /// pointer going through (the partner's calls to evacuate or abandon are still answered on the bar). Null, gone.
        /// With `ask` (N4, Arturo 5/12), «Pedir que siga» under them, off for AskEvery once pressed (the room's own wait).
        /// </summary>
        public void SetPause(string line, string sub, Action ask = null)
        {
            var key = line == null ? null : line + "|" + sub + "|" + (ask != null);
            if (key == paused) return;
            paused = key;
            askResume = ask;
            pause.Clear();
            Ui.Show(pause, line != null);
            if (line == null) return;
            var card = Ui.El("panel game-menu__card game-menu__card--pause", pause);
            PlateFrame.Dress(card);
            Ui.Text(line, "game-menu__paused font-title", card);
            if (!string.IsNullOrEmpty(sub)) Ui.Text(sub, "game-menu__note", card);
            card.Query<VisualElement>().ForEach(x => x.pickingMode = PickingMode.Ignore);
            if (ask == null) return;
            Button button = null;
            button = Entry(card, Bastion.Engine.Lore.PauseText.Ask, () =>
            {
                askedAt = Time.realtimeSinceStartup;
                askResume?.Invoke();
                AskOff(button);
            }, "game-menu__entry--ask");
            AskOff(button);
        }

        /// <summary>«Pedir que siga» pressed: what it calls, when, and how long it stays off after (Room.ResumeAskMs).</summary>
        Action askResume;
        float askedAt = -1000;
        const float AskEvery = 10;

        /// <summary>The key off till AskEvery has gone by since it was pressed, then on again by itself.</summary>
        void AskOff(Button button)
        {
            var left = askedAt + AskEvery - Time.realtimeSinceStartup;
            button.SetEnabled(left <= 0);
            if (left > 0) button.schedule.Execute(() => AskOff(button)).StartingIn((long)(left * 1000) + 50);
        }

        /// <summary>
        /// N4: over the menu of whoever holds the pause, «Ana pide seguir.» (Lore's), on every page, till the pause ends; null,
        /// gone. It is said over the card, not in it, so that it is seen at once and on Ajustes too.
        /// </summary>
        public void SetAsked(string line)
        {
            if (line == asked) return;
            asked = line;
            if (!string.IsNullOrEmpty(line)) sound?.Invoke("notice");
            ShowAsked();
        }

        string asked;
        Label askedLabel;

        void ShowAsked()
        {
            if (askedLabel == null || askedLabel.parent != layer) return;
            askedLabel.text = asked ?? "";
            Ui.Show(askedLabel, !string.IsNullOrEmpty(asked));
        }

        /// <summary>Esc: the question first, then the menu. Whether there was one to close.</summary>
        public bool Back()
        {
            if (Asking)
            {
                CloseConfirm();
                return true;
            }
            if (!Open) return false;
            Close();
            return true;
        }

        /// <summary>A page of it, open (main, settings, controls): for the labs' captures.</summary>
        public void Go(string page)
        {
            if (Open) Page(page);
        }

        void Page(string page)
        {
            layer.Clear();
            notes.Clear();
            hints.Clear();
            rowsById.Clear();
            askedLabel = Ui.Text("", "game-menu__asked font-title", layer);
            ShowAsked();
            var card = Ui.El("panel game-menu__card", layer);
            // mixta.css .game-menu-card: a big plate in the steel frame with rivets (Arturo, 24/10: as the 0.10.1).
            PlateFrame.Dress(card);
            if (page == "main")
            {
                // The same list as the base's (playtest 19/10 #7), one entry a line, all alike; the controls are in Ajustes.
                Ui.Text(HudText.Menu.Title, "game-menu__title font-title", card);
                if (!string.IsNullOrEmpty(view.PauseNote)) Ui.Text(view.PauseNote, "game-menu__note", card);
                Entry(card, HudText.Menu.Continue, Close);
                if (!string.IsNullOrEmpty(view.GoTo)) Keyed(card, view.GoTo, HudText.Command.GoKey, HudText.Command.GoTip, () => Choose(GoTo));
                if (!string.IsNullOrEmpty(view.Watch)) Keyed(card, view.Watch, HudText.Command.GoKey, HudText.Command.WatchTip, () => Choose(Watch));
                if (view.Pass) Keyed(card, HudText.Command.Pass, HudText.Command.PassKey, HudText.Command.PassTip, () => Choose(Pass)).SetEnabled(view.PassOn);
                if (view.Follow) FollowSwitch(card, view.FollowLabel, view.FollowAbout);
                Entry(card, HudText.Menu.Settings, () => Page("settings"));
                if (view.Leave)
                {
                    var leave = Entry(card, HudText.Menu.Leave, () => Choose(Leave));
                    if (!string.IsNullOrEmpty(view.LeaveTip)) tips?.Attach(leave, view.LeaveTip);
                }
                if (view.Abandon)
                {
                    var waiting = !string.IsNullOrEmpty(view.AbandonWaiting);
                    var entry = Entry(card, waiting ? view.AbandonWaiting : view.AbandonLabel, () => Choose(Abandon), "game-menu__entry--danger");
                    entry.SetEnabled(!waiting);
                    tips?.Attach(entry, waiting ? HudText.Menu.AbandonWaitingTip : view.AbandonTip);
                    if (!string.IsNullOrEmpty(view.AbandonWhy)) Ui.Text(view.AbandonWhy, "game-menu__note", card);
                }
                // (No «Salir» here since the 0.14.18: it is the main menu's alone; Arturo's note 11, 28/11.)
            }
            else
            {
                // Ajustes (Arturo's note 16, 28/11; his mockup, «Filete claro»): its tabs in a column on the left, a light rule,
                // and the tab's rows, each its name on the left and its control on the right; «Controles», to read. At the foot,
                // «Volver» and whose they are.
                if (page == "controls") tab = "controls";
                card.AddToClassList("game-menu__card--tabs");
                Ui.Text(HudText.Menu.Settings.ToUpperInvariant(), "game-menu__title font-title", card);
                var body = Ui.El("settings-body", card);
                var tabs = Ui.El("settings-tabs", body);
                var pane = Ui.El("settings-pane", body);
                var names = new[] { ("game", Bastion.Engine.Lore.SettingsText.TabGame), ("sound", Bastion.Engine.Lore.SettingsText.TabSound), ("screen", Bastion.Engine.Lore.SettingsText.TabScreen), ("controls", Bastion.Engine.Lore.SettingsText.TabControls) };
                // (A tab with nothing in it isn't there: no sound's rows, no keys to tell.)
                bool Has(string id) => id == "controls" ? view.Controls.Count > 0 : view.Settings.Exists(x => TabOf(x) == id);
                if (!Has(tab)) tab = "game";
                foreach (var (id, name) in names)
                {
                    if (!Has(id)) continue;
                    var b = new Button(() =>
                    {
                        tab = id;
                        Page("settings");
                    }) { text = name };
                    Ui.AddClasses(b, "settings-tab font-title");
                    b.EnableInClassList("settings-tab--on", id == tab);
                    tabs.Add(b);
                    if (id == tab) Ui.Text(name.ToUpperInvariant(), "settings-pane__title font-title", pane);
                }
                if (tab == "controls")
                {
                    Ui.Text(Bastion.Engine.Lore.SettingsText.ControlsAbout, "game-menu__note", pane);
                    var list = Scroll(pane, "controls");
                    foreach (var c in view.Controls)
                    {
                        var row = Ui.El("controls__row", list);
                        Ui.Text(c.Keys, "controls__keys", row);
                        Ui.Text(c.What, "controls__what", row);
                    }
                    // How the light works at night (Lore's, #50), how moving goes (Arturo 5/11 #14) and how cover hides from
                    // the dead (#4): the battle's, here for whenever they are wanted.
                    foreach (var (label, rules) in new[] { (view.NightLabel, view.NightRules), (view.MoveLabel, view.MoveRules), (view.CoverLabel, view.CoverRules) })
                    {
                        if (string.IsNullOrEmpty(label)) continue;
                        Ui.Text(label, "controls__night font-title", list);
                        foreach (var line in rules) Ui.Text("· " + line, "controls__rule", list);
                    }
                }
                else
                {
                    var rows = Scroll(pane, "settings settings--wide");
                    foreach (var x in view.Settings)
                        if (TabOf(x) == tab) Setting(rows, x);
                    Hints();
                }
                var foot = Ui.El("settings-foot", card);
                BackTo(foot, "main");
                if (!string.IsNullOrEmpty(view.SettingsNote)) Ui.Text(view.SettingsNote, "settings-foot__note", foot);
            }
        }

        /// <summary>Ajustes' tab open: game («Partida»), sound, screen or controls. (In the editor, BASTION_AJUSTES picks the one a capture opens on.)</summary>
        string tab = Application.isEditor && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BASTION_AJUSTES")) ? Environment.GetEnvironmentVariable("BASTION_AJUSTES") : "game";

        static string TabOf(SettingView s) => s.Sound ? "sound" : s.Screen ? "screen" : "game";

        /// <summary>
        /// A list that scrolls when the card would be taller than the screen (Ajustes with the sound, a big «Interfaz»):
        /// its scrollbar slim, over the card's padding, only when there is more below. The rows go in what it returns.
        /// </summary>
        static VisualElement Scroll(VisualElement card, string classes)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Auto, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("game-menu__scroll");
            Ui.AddClasses(scroll.contentContainer, classes);
            card.Add(scroll);
            return scroll.contentContainer;
        }

        Button Entry(VisualElement card, string text, Action click, string extra = null)
        {
            // In capitals, as mixta-hud.css's text-transform (USS has none).
            var b = new Button(click) { text = text.ToUpperInvariant() };
            b.AddToClassList("game-menu__entry");
            b.AddToClassList("font-title");
            Ui.AddClasses(b, extra);
            card.Add(b);
            return b;
        }

        /// <summary>
        /// An entry with something at its right end (its key, a switch): its words in a label of their own, as a button's
        /// own text isn't measured once it holds other elements (the entries came out on top of each other).
        /// </summary>
        Button Row(VisualElement card, string text, Action click)
        {
            var b = new Button(click);
            b.AddToClassList("game-menu__entry");
            b.AddToClassList("game-menu__entry--row");
            b.AddToClassList("font-title");
            Ui.Text(text.ToUpperInvariant(), "game-menu__words", b).pickingMode = PickingMode.Ignore;
            card.Add(b);
            return b;
        }

        /// <summary>An entry with its key at its right end, and its help; with the finger, no key (docs/IOS.md: the keys out).</summary>
        Button Keyed(VisualElement card, string text, string key, string tip, Action click)
        {
            var entry = Row(card, text, click);
            if (Bastion.Client.GameInput.Touch)
            {
                tips?.Attach(entry, tip);
                return entry;
            }
            Ui.Text(key, "game-menu__key", entry).pickingMode = PickingMode.Ignore;
            tips?.Attach(entry, $"{tip} ({key})");
            return entry;
        }

        /// <summary>«Cámara al soldado», an entry with a switch at its right end (as it was on the HUD): a press flips it, at once.</summary>
        void FollowSwitch(VisualElement card, string text, string tip)
        {
            Button entry = null;
            entry = Row(card, text, () =>
            {
                view.FollowOn = !view.FollowOn;
                entry.EnableInClassList("game-menu__entry--on", view.FollowOn);
                Changed?.Invoke(FollowId, view.FollowOn ? 1 : 0);
            });
            entry.EnableInClassList("game-menu__entry--on", view.FollowOn);
            var track = Ui.El("game-menu__switch", entry);
            track.pickingMode = PickingMode.Ignore;
            Ui.El("game-menu__knob", track).pickingMode = PickingMode.Ignore;
            if (!string.IsNullOrEmpty(tip)) tips?.Attach(entry, tip);
        }

        void BackTo(VisualElement card, string page)
        {
            var b = new Button(() =>
            {
                if (page == "main" && first != "main") Close();
                else Page(page);
            }) { text = HudText.Menu.Back };
            b.AddToClassList("game-menu__back");
            card.Add(b);
        }

        void Choose(string what)
        {
            Close();
            Chose?.Invoke(what);
        }

        /// <summary>The notes under the rows of the page open, and the rows whose change takes each away (SettingView.NoteGoesWith).</summary>
        readonly List<(VisualElement note, List<string> ids)> notes = new List<(VisualElement, List<string>)>();

        /// <summary>The hints of the page open that hang on a choice (SettingView.HintWith), and its rows by id.</summary>
        readonly List<(VisualElement hint, SettingView s)> hints = new List<(VisualElement, SettingView)>();
        readonly Dictionary<string, SettingView> rowsById = new Dictionary<string, SettingView>();

        /// <summary>Each hanging hint shown or not by the choices as they stand.</summary>
        void Hints()
        {
            foreach (var (hint, s) in hints)
                Ui.Show(hint, (!rowsById.TryGetValue(s.HintWith, out var with) || with.On == s.HintWithOn) && s.On != s.HintNotOn);
        }

        /// <summary>A row changed: the notes it makes stale go (Ajuste auto's, as it gives back or the level is chosen), and it is said.</summary>
        void Change(string id, float value)
        {
            Hints();
            notes.RemoveAll(n =>
            {
                if (n.ids == null || !n.ids.Contains(id)) return false;
                n.note.RemoveFromHierarchy();
                return true;
            });
            Changed?.Invoke(id, value);
        }

        /// <summary>A row: its name over its choices (the one on marked here, at once) or over its slider and value; its note under them.</summary>
        void Setting(VisualElement rows, SettingView s)
        {
            var row = Ui.El("setting", rows);
            // (Its name and what it does on the left, its control on the right: the mockup's, note 16.)
            var words = Ui.El("setting__words", row);
            Ui.Text(s.Label, "setting__name", words);
            if (!string.IsNullOrEmpty(s.Id)) rowsById[s.Id] = s;
            if (!string.IsNullOrEmpty(s.Hint))
            {
                var hint = Ui.Text(s.Hint, "setting__hint", words);
                if (!string.IsNullOrEmpty(s.HintWith))
                {
                    hints.Add((hint, s));
                    // Shown or not once its rows are all there (Page calls Hints after them too): hidden till then.
                    Ui.Show(hint, false);
                }
            }
            tips?.Attach(row, s.About);
            var choices = Ui.El("setting__choices", row);
            if (!string.IsNullOrEmpty(s.Note)) notes.Add((Ui.Text(s.Note, "setting__note", words), s.NoteGoesWith));
            if (s.Slider)
            {
                // A volume's has no words at its ends (settingsPanel.ts volumeRow): only its share beside it.
                if (!string.IsNullOrEmpty(s.Low)) Ui.Text(s.Low, "setting__end", choices);
                var slider = new Slider(s.Min, s.Max) { value = s.Value };
                slider.AddToClassList("setting__slider");
                choices.Add(slider);
                if (!string.IsNullOrEmpty(s.High)) Ui.Text(s.High, "setting__end", choices);
                string Shown(float k) => s.Percent ? $"{Mathf.RoundToInt(k)} %" : Rate(k);
                var value = Ui.Text(Shown(s.Value), "setting__value", choices);
                slider.RegisterValueChangedCallback(e =>
                {
                    var k = s.Step > 0 ? Mathf.Round(e.newValue / s.Step) * s.Step : e.newValue;
                    value.text = Shown(k);
                    s.Value = k;
                    Change(s.Id, k);
                });
                return;
            }
            // «Sí» or «No»: a switch with its word beside it (the mockup's); a press anywhere on it flips it.
            var yesAt = s.Choices.IndexOf("Sí");
            if (s.Choices.Count == 2 && yesAt >= 0 && s.Choices.Contains("No"))
            {
                Button flip = null;
                Label said = null;
                void Shown()
                {
                    flip.EnableInClassList("game-menu__entry--on", s.On == yesAt);
                    said.text = s.Choices[s.On];
                }
                flip = new Button(() =>
                {
                    s.On = 1 - s.On;
                    Shown();
                    Change(s.Id, s.On);
                });
                flip.AddToClassList("setting__flip");
                said = Ui.Text("", "setting__flip-word", flip);
                said.pickingMode = PickingMode.Ignore;
                var track = Ui.El("game-menu__switch", flip);
                track.pickingMode = PickingMode.Ignore;
                Ui.El("game-menu__knob", track).pickingMode = PickingMode.Ignore;
                Shown();
                choices.Add(flip);
                return;
            }
            var buttons = new List<Button>();
            for (var i = 0; i < s.Choices.Count; i++)
            {
                var n = i;
                var b = new Button { text = s.Choices[i] };
                b.AddToClassList("setting__choice");
                b.EnableInClassList("setting__choice--on", i == s.On);
                b.clicked += () =>
                {
                    if (s.On == n) return;
                    s.On = n;
                    for (var j = 0; j < buttons.Count; j++) buttons[j].EnableInClassList("setting__choice--on", j == n);
                    Change(s.Id, n);
                };
                buttons.Add(b);
                choices.Add(b);
                if (s.ChoiceTips != null && i < s.ChoiceTips.Count) tips?.Attach(b, s.ChoiceTips[i]);
            }
        }

        /// <summary>«×1,4»: a speed's rate, the Spanish way.</summary>
        static string Rate(float k) => "×" + k.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        // ------------------------------------------------------- the question

        /// <summary>A question over everything; `onYes` if it is answered yes. Esc, or «No», closes it.</summary>
        public void Confirm(ConfirmView v, Action onYes)
        {
            modal.Clear();
            yes = onYes;
            Asking = true;
            Ui.Show(modal, true);
            sound?.Invoke("paper");
            var card = Ui.El("panel game-menu__card game-menu__card--ask", modal);
            Ui.Text(v.Title, "game-menu__ask-title font-title", card);
            foreach (var line in v.Lines) Ui.Text(line, "game-menu__line", card);
            if (!string.IsNullOrEmpty(v.Warning)) Ui.Text(v.Warning, "game-menu__line game-menu__warning", card);
            var actions = Ui.El("card__actions game-menu__actions", card);
            var accept = new Button(() =>
            {
                var then = yes;
                CloseConfirm();
                then?.Invoke();
            }) { text = (v.Yes ?? "").ToUpperInvariant() };
            var refuse = new Button(CloseConfirm) { text = (v.No ?? "").ToUpperInvariant() };
            // The dangerous answer in red, the safe one the one to press; otherwise, yes is.
            accept.AddToClassList(v.Danger ? "btn-danger" : "btn-primary");
            if (v.Danger) refuse.AddToClassList("btn-primary");
            actions.Add(accept);
            actions.Add(refuse);
            PlateFrame.Dress(card);
            Slant.Dress(v.Danger ? refuse : accept);
        }

        public void CloseConfirm()
        {
            if (!Asking) return;
            Asking = false;
            yes = null;
            modal.Clear();
            Ui.Show(modal, false);
        }
    }
}

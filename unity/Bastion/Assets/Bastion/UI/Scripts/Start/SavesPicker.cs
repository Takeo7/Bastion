using System;
using System.Collections.Generic;
using Bastion.Engine;
using Bastion.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The saved games to go on with (Arturo's note 6 of 28/11; cuadro 202: five in each mode): what «Continuar» opens, on
    /// the start screen (the games alone) and in the room (Multijugador's). Each with its name (the one given, or who
    /// played it last) and when it was last played; pressed, it goes on; «Renombrar» and «Borrar», asked first, on its
    /// row. Red's lists (NetLink.Games, Rename, Delete), read when it opens and after each change, never every frame;
    /// Lore's words (Lore.SavesText).
    /// </summary>
    public sealed class SavesPicker
    {
        public readonly VisualElement Root;
        readonly Func<IReadOnlyList<SavedGame>> games;
        readonly Action<SavedGame> pick;
        readonly Func<SavedGame, string, string> rename;
        readonly Func<SavedGame, string> delete;
        readonly Action back;
        /// <summary>The game (its Id) whose name is being written, or whose deleting is being asked; null, none.</summary>
        string renaming, deleting;
        string note;

        public SavesPicker(Func<IReadOnlyList<SavedGame>> games, Action<SavedGame> pick, Func<SavedGame, string, string> rename, Func<SavedGame, string> delete, Action back)
        {
            this.games = games;
            this.pick = pick;
            this.rename = rename;
            this.delete = delete;
            this.back = back;
            Root = new VisualElement();
            Ui.AddClasses(Root, "start__form saves");
        }

        /// <summary>The list read again and drawn; `why`, a line over its foot (the list full, what went wrong).</summary>
        public void Open(string why = null)
        {
            renaming = deleting = null;
            note = why;
            Draw();
        }

        void Draw()
        {
            Root.Clear();
            Ui.Text(Lore.SavesText.Title.ToUpperInvariant(), "saves__title font-title", Root);
            var list = games() ?? new List<SavedGame>();
            if (list.Count == 0) Ui.Text(Lore.SavesText.Empty, "saves__when", Root);
            foreach (var g in list) Row(g);
            if (!string.IsNullOrEmpty(note)) Ui.Text(note, "saves__note", Root);
            var foot = Ui.El("start__row", Root);
            foot.Add(Key(StartText.Back, back, "start__key font-title"));
        }

        void Row(SavedGame g)
        {
            var row = Ui.El("saves__row", Root);
            if (deleting == g.Id)
            {
                var words = Ui.El("saves__words", row);
                Ui.Text(Lore.SavesText.DeleteTitle(g.Shown), "saves__name font-title", words);
                Ui.Text(Lore.SavesText.DeleteText, "saves__when", words);
                row.Add(Key(Lore.SavesText.Delete, () => Done(delete(g)), "saves__act saves__act--danger"));
                row.Add(Key(Lore.SavesText.Cancel, () => Open(), "saves__act"));
                return;
            }
            if (renaming == g.Id)
            {
                var words = Ui.El("saves__words", row);
                Ui.Text(Lore.SavesText.NameLabel, "start__label", words);
                var field = new TextField { value = g.Name ?? "", maxLength = 30 };
                field.AddToClassList("start__input");
                field.textEdition.placeholder = g.Shown;
                words.Add(field);
                void Save() => Done(rename(g, field.value.Trim()));
                field.RegisterCallback<KeyDownEvent>(e =>
                {
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Save();
                });
                row.Add(Key(Lore.SavesText.Save, Save, "saves__act"));
                row.Add(Key(Lore.SavesText.Cancel, () => Open(), "saves__act"));
                field.schedule.Execute(() => field.Focus());
                return;
            }
            var open = Key(null, () => pick(g), "saves__open");
            Ui.Text(g.Shown, "saves__name font-title", open).pickingMode = PickingMode.Ignore;
            Ui.Text(Lore.SavesText.When(g.Played, DateTime.Now), "saves__when", open).pickingMode = PickingMode.Ignore;
            // (One with nothing to go on with, its save unreadable: there to be deleted, not opened.)
            open.SetEnabled(g.Campaign != null);
            row.Add(open);
            row.Add(Key(Lore.SavesText.Rename, () =>
            {
                renaming = g.Id;
                deleting = null;
                note = null;
                Draw();
            }, "saves__act"));
            row.Add(Key(Lore.SavesText.Delete, () =>
            {
                deleting = g.Id;
                renaming = null;
                note = null;
                Draw();
            }, "saves__act"));
        }

        /// <summary>After a change: the list again, with what went wrong if anything did.</summary>
        void Done(string problem) => Open(problem);

        static Button Key(string text, Action click, string classes)
        {
            var b = new Button(click);
            if (text != null) b.text = text;
            Ui.AddClasses(b, classes);
            // (Out of UI Toolkit's own navigation, as the entries.)
            b.focusable = false;
            return b;
        }
    }
}

using System;
using System.Collections.Generic;
using Bastion.Engine;
using Bastion.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The saved games to go on with (Arturo's note 6 of 28/11; cuadro 202: five in each mode), in a page's column (I01/N3,
    /// cuadro 234: plates, with the mouse and the finger), between «Nueva partida» and «Volver», which the page draws: on
    /// «Un jugador» (the games alone) and in the room, the host's (Multijugador's). Each a plate with its name (the one
    /// given, or who played it last) and when it was last played; pressed, it goes on; «Renombrar» and «Borrar», asked
    /// first, on its plate. Red's lists (NetLink.Games, Rename, Delete), read when it opens and after each change, never
    /// every frame; Lore's words (Lore.SavesText).
    /// </summary>
    public sealed class SavesPicker
    {
        public readonly VisualElement Root;
        /// <summary>The page drawn again (it draws its own entries and calls Fill among them); none, Fill alone.</summary>
        public Action Redraw;
        readonly Func<IReadOnlyList<SavedGame>> games;
        readonly Action<SavedGame> pick;
        readonly Func<SavedGame, string, string> rename;
        readonly Func<SavedGame, string> delete;
        /// <summary>The game (its Id) whose name is being written, or whose deleting is being asked; null, none.</summary>
        string renaming, deleting;
        string note;

        public SavesPicker(Func<IReadOnlyList<SavedGame>> games, Action<SavedGame> pick, Func<SavedGame, string, string> rename, Func<SavedGame, string> delete)
        {
            this.games = games;
            this.pick = pick;
            this.rename = rename;
            this.delete = delete;
            Root = new VisualElement();
            Ui.AddClasses(Root, "saves");
        }

        /// <summary>A name being written or a deleting asked: the page's keys (the arrows, Intro, the space) rest, Esc says no.</summary>
        public bool Editing => renaming != null || deleting != null;

        /// <summary>The list read again and drawn; `why`, a line over its foot (the list full, what went wrong).</summary>
        public void Open(string why = null)
        {
            renaming = deleting = null;
            note = why;
            Draw();
        }

        void Draw()
        {
            // (The page round it drawn again too: its entries go with the games.)
            if (Redraw != null) Redraw();
            else Fill();
        }

        /// <summary>The games drawn into Root, read again (the page calls it as it draws itself).</summary>
        public void Fill()
        {
            Root.Clear();
            var list = games() ?? new List<SavedGame>();
            if (list.Count == 0) Ui.Text(Lore.SavesText.Empty, "saves__when saves__empty", Root);
            foreach (var g in list) Row(g);
            if (!string.IsNullOrEmpty(note)) Ui.Text(note, "saves__note", Root);
        }

        /// <summary>A game's name asked (`renaming`) or its deleting (`deleting`), the rest as it was (a lab's capture too).</summary>
        public void Ask(string renameId, string deleteId)
        {
            renaming = renameId;
            deleting = deleteId;
            note = null;
            Draw();
        }

        /// <summary>Its name being written: the field (its own, with the name shown as a hint) and «Guardar», «Cancelar».</summary>
        void Renaming(SavedGame g, VisualElement row)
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
                Renaming(g, row);
                return;
            }
            var open = Key(null, () => pick(g), "saves__open");
            Ui.Text(g.Shown, "saves__name font-title", open).pickingMode = PickingMode.Ignore;
            Ui.Text(Lore.SavesText.When(g.Played, DateTime.Now), "saves__when", open).pickingMode = PickingMode.Ignore;
            // (One with nothing to go on with, its save unreadable: there to be deleted, not opened.)
            open.SetEnabled(g.Campaign != null);
            row.Add(open);
            row.Add(Key(Lore.SavesText.Rename, () => Ask(g.Id, null), "saves__act"));
            row.Add(Key(Lore.SavesText.Delete, () => Ask(null, g.Id), "saves__act"));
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

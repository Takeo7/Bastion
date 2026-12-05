using System;
using System.Linq;
using Bastion.Client.Net;
using Bastion.Engine;
using Bastion.UI.Hud;

namespace Bastion.UI.Combat
{
    public sealed partial class CombatController
    {
        /// <summary>The battle's time stopped or let go (the event player's: Time.timeScale), as the pause comes and goes.</summary>
        public Action<bool> Halt;

        /// <summary>Whether the mission waits now: this player's menu open, or the partner's (the room says whose).</summary>
        public bool Paused { get; private set; }

        /// <summary>What was last said to the host: this player's menu open in the mission.</summary>
        bool pauseSent;

        /// <summary>
        /// The pause (Arturo, 28/10; Ana: Esc didn't stop the game): while either player has the game's menu open in the
        /// mission, it waits for both. This player's menu says so to the host (NetLink.Pause: it holds the orders and the
        /// turn's clock), the battle's time stops on both screens (the event player, the figures, the effects), no order
        /// goes but the answer to the partner's call to evacuate, and the partner's open menu is said over the battle.
        /// Every frame, from the menu as it is: Esc, «Menú», «Continuar» and a question all count.
        /// </summary>
        void PauseTick()
        {
            // Till the end has been seen, not only decided: La Lata leaving after the last order pauses too (Ana, Arturo 01/11 #4).
            var mine = Hud != null && Hud.MenuOpen && (Shown ?? State).Outcome == null && MenuPauses();
            if (mine != pauseSent)
            {
                pauseSent = mine;
                NetLink.Instance?.Pause(mine);
            }
            // (A loop, not LINQ: this runs every frame, and a lambda on `this` is a new delegate each time; review of 10/11.)
            Bastion.Net.PlayerInfo partner = null;
            foreach (var p in Players)
                if (p.Slot != MySlot && p.Paused == true)
                {
                    partner = p;
                    break;
                }
            var paused = mine || partner != null;
            if (paused != Paused)
            {
                Paused = paused;
                Halt?.Invoke(paused);
            }
            Hud?.SetPause(!mine && partner != null ? HudText.Menu.PartnerPaused(partner.Name) : null, HudText.Menu.PartnerPausedSub, Ask);
            // The partner's ask is said only while this player's menu holds the game; it goes with the pause.
            if (!mine && askedBy != null)
            {
                askedBy = null;
                Hud?.SetAsked(null);
            }
        }

        /// <summary>N4 (Arturo, 5/12): «Pedir que siga», to the partner holding the pause (Red's; the room spaces them out).</summary>
        /// <summary>(Once: SetPause is told every frame, and a method group would be a new delegate each time.)</summary>
        static readonly Action Ask = () => NetLink.Instance?.AskResume();

        /// <summary>Who asked this player to go on, while their menu holds the game (N4); null, nobody.</summary>
        string askedBy;

        /// <summary>
        /// The partner asks to go on (ResumeAskedMessage): over this player's menu, «Ana pide seguir.», till it is closed. A
        /// request: the pause is still this player's.
        /// </summary>
        public void ResumeAsked(string name)
        {
            if (!pauseSent) return;
            askedBy = string.IsNullOrEmpty(name) ? PartnerHere()?.Name : name;
            Hud?.SetAsked(Lore.PauseText.AskedBy(askedBy));
        }

        /// <summary>
        /// Whether this player's menu stops the mission now (Arturo, 29/11, cuadro 223: «si un jugador pulsa Esc durante el
        /// turno del otro, el turno en curso debe continuar»): alone, always; with the partner here, only while this player
        /// holds the command. In the partner's turn and in the enemy's it goes on under the menu.
        /// </summary>
        bool MenuPauses()
        {
            var v = Shown ?? State;
            if (v == null || PartnerHere() == null) return true;
            if (v.ActiveTeam != Teams.Xcom) return false;
            return v.Command == null || v.Command == MySlot || !Players.Any(p => p.Slot == v.Command && p.Connected);
        }

        /// <summary>
        /// Whether `c` waits for the pause to end: all orders but the answer to the partner's call to evacuate, and a thing
        /// moved within one's own pack (N6, Arturo 5/12; the room lets it through too, Red's), which moves nothing in the fight.
        /// </summary>
        bool HeldByPause(Command c) => Paused && !(c is EvacAnswerCommand) && !(c is ItemCommand item && item.Action == ItemActions.Arrange);
    }
}

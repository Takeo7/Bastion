using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Bastion.Net;
using UnityEngine;
using Grid = Bastion.Engine.Grid;

namespace Bastion.UI.Combat
{
    public sealed partial class CombatController
    {
        /// <summary>
        /// Moves planned without the command (UX-REVISION-2 #35; playtest 18/10 #3), in the order they were planned (#24: a
        /// changed one counts from when it changed): whose, and where to. The partner's come by the network.
        /// </summary>
        readonly List<(string unit, int slot, Pos tile)> plans = new List<(string, int, Pos)>();

        /// <summary>One's routes walked when the command comes (Ajustes' «Seguir las rutas planeadas»), kept on this computer.</summary>
        public static bool AutoPlan
        {
            get => PlayerPrefs.GetInt("bastion.autoPlan", 1) == 1;
            set => PlayerPrefs.SetInt("bastion.autoPlan", value ? 1 : 0);
        }

        /// <summary>Walking one's routes now, the one ordered last (if it is still there next time, the engine refused it), and those passed over.</summary>
        bool following;
        string planSent;
        readonly HashSet<string> planSkip = new HashSet<string>();
        float lastPing = -10;

        /// <summary>Plans or withdraws `u`'s move to `tile` (the same tile again takes it away); the partner sees it.</summary>
        void TogglePlan(Unit u, Pos tile)
        {
            var current = plans.FindIndex(p => p.unit == u.Id);
            if (current >= 0 && Same(plans[current].tile, tile))
            {
                WithdrawPlan(u);
                return;
            }
            if (current >= 0) plans.RemoveAt(current);
            plans.Add((u.Id, MySlot, tile));
            Send(new PlanMessage { Unit = u.Id, Tile = tile });
            DrawPlans();
            Toast(Bastion.Client.GameInput.Touch ? Bastion.UI.Hud.HudText.Touch.Planned(u.Name, PlayerName(State.Command)) : $"Plan para {u.Name}: lo ve {PlayerName(State.Command)}. Otro clic ahí lo quita.");
        }

        void WithdrawPlan(Unit u)
        {
            plans.RemoveAll(p => p.unit == u.Id);
            Send(new PlanMessage { Unit = u.Id, Tile = null });
            DrawPlans();
            Toast("Plan retirado.");
        }

        /// <summary>The partner planned a move (or withdrew one, `tile` null): it counts from now (#24); the log says so.</summary>
        public void PartnerPlan(int slot, string unit, Pos tile)
        {
            if (slot == MySlot) return;
            plans.RemoveAll(p => p.unit == unit);
            if (tile != null) plans.Add((unit, slot, tile));
            DrawPlans();
            var u = UnitById(State, unit);
            if (tile != null && u != null) Hud?.Log($"{PlayerName(slot)} planea mover a {u.Name}", PlayerColor(slot));
        }

        /// <summary>A unit's plan gone (it moved, fell or left in the bus).</summary>
        public void DropPlan(string unit)
        {
            if (plans.RemoveAll(p => p.unit == unit) > 0) DrawPlans();
            if (planSent != null && planSent.StartsWith(unit + ":")) planSent = null;
        }

        /// <summary>
        /// A turn begins: the partner's plans go, and one's own too unless the command is this player's; then they are
        /// walked once the turn has been seen (FollowPlans).
        /// </summary>
        public void PlansAtTurn(bool squad, bool mine)
        {
            plans.RemoveAll(p => p.slot != MySlot || (squad && !mine));
            following = false;
            DrawPlans();
        }

        /// <summary>
        /// Draws every plan along the path it would take now; one it no longer reaches keeps its ring alone (18/10 #3).
        /// One's own while the partner holds the command, in the planning blue; theirs, in their colour.
        /// </summary>
        void DrawPlans()
        {
            if (AimMarks == null || State == null) return;
            var list = new List<(Pos, IList<Pos>, Color32)>();
            foreach (var (id, slot, tile) in plans.ToList())
            {
                var u = UnitById(State, id);
                if (u == null || !u.Alive)
                {
                    plans.RemoveAll(p => p.unit == id);
                    continue;
                }
                var colour = slot == MySlot && !HasCommand() ? MoveOverlay.PlanRing : ColorUtility.TryParseHtmlString(PlayerColor(slot), out var c) ? (Color32)c : MoveOverlay.Hex(0xffffff);
                var reach = Paths.ComputeReach(State, u, Paths.MoveBudget(State, u));
                var path = reach.Cost.Has(Grid.NodeOf(State, tile)) ? Paths.BuildPath(State, u, reach, tile) : null;
                list.Add(path != null && path.Count > 0 ? (u.Pos, (IList<Pos>)path, colour) : (tile, new List<Pos> { tile }, colour));
            }
            AimMarks.ShowPlans(State, list);
        }

        /// <summary>The command has come to this player (its turn, or passed to it): one's routes are walked, from the first planned.</summary>
        public void StartFollowing()
        {
            following = true;
            planSent = null;
            planSkip.Clear();
        }

        /// <summary>
        /// With the command (playtest 18/10 #3), one's planned routes walked in the order they were planned (#24), each an
        /// ordinary move the engine checks as any other, the next once that one has been seen whole (the event player calls
        /// this when it is done). One soldier at a time still (15/10 #9). One that no longer reaches its tile keeps its plan,
        /// said once, and the next goes.
        /// </summary>
        public void FollowPlans()
        {
            if (!following) return;
            if (!AutoPlan || !HasCommand())
            {
                following = false;
                return;
            }
            if (!CanAct()) return;
            foreach (var (id, slot, tile) in plans.ToList())
            {
                if (slot != MySlot) continue;
                var u = UnitById(State, id);
                if (u == null || !u.Alive || Paths.MoveBudget(State, u) < Paths.CostOrtho) continue;
                var key = $"{id}:{tile.X},{tile.Y},{tile.Z}";
                if (planSkip.Contains(key)) continue;
                // Another of one's own still in play: this one waits, as it is, and so do those after it.
                if (WaitingFor(u.Id) != null) return;
                // Ordered last time and still here: the engine refused it. Passed over, as one that doesn't reach.
                var refused = planSent == key;
                var reach = Paths.ComputeReach(State, u, Paths.MoveBudget(State, u));
                if (refused || !reach.Cost.Has(Grid.NodeOf(State, tile)))
                {
                    planSkip.Add(key);
                    var line = Lore.PlanBlockedLine(u.Name);
                    Hud?.Log(line, PlayerColor(MySlot));
                    Toast(line);
                    DrawPlans();
                    continue;
                }
                if (picked != u.Id) Pick(u.Id);
                Hud?.Log(Lore.PlanFollowedLine(u.Name), PlayerColor(MySlot));
                planSent = key;
                Send(new MoveCommand { Unit = u.Id, To = tile });
                return;
            }
            following = false;
        }

        /// <summary>
        /// P (G till cuadro 154): the tile under the pointer marked for both (playtest 18/10 #7), an enemy's in red; at most a few a second. From
        /// above (the map, M: Arturo, 02/11 A3), the ground's tile under the pointer, or `at`.
        /// </summary>
        void Ping(Pos at = null, Pos to = null)
        {
            var tile = at ?? (Overhead ? GroundUnderPointer() : hover);
            if (tile == null || Time.unscaledTime - lastPing < 0.4f) return;
            lastPing = Time.unscaledTime;
            var occupant = Grid.UnitAt(State, tile);
            if (to != null && to.X == tile.X && to.Y == tile.Y && to.Z == tile.Z) to = null;
            Send(new PingMessage { Tile = tile, Kind = occupant != null && occupant.Team == Teams.Alien && Visible(occupant) ? "enemy" : "point", To = to });
        }

        /// <summary>
        /// A mark begun and not let go yet (Arturo, 29/11: pressed and dragged, an arrow to where it is let go, to say a
        /// direction): the tile it was pressed on. Let go on that same tile, the point alone.
        /// </summary>
        Pos markFrom;

        void MarkBegin(Pos tile)
        {
            if (tile != null) markFrom = tile;
        }

        /// <summary>The mark being dragged: its arrow so far to `now` (this player's only), and once `up`, sent.</summary>
        void MarkDrag(Pos now, bool up)
        {
            if (markFrom == null) return;
            if (up)
            {
                Ping(markFrom, now);
                MarkDrop();
                return;
            }
            var colour = ColorUtility.TryParseHtmlString(PlayerColor(MySlot), out var c) ? (Color32)c : MoveOverlay.Hex(0xffffff);
            AimMarks?.MarkDraft(Board.TileToWorld(Shown, markFrom, 0.08f * Board.Tile), Board.TileToWorld(Shown, now ?? markFrom, 0.08f * Board.Tile), colour);
        }

        void MarkDrop()
        {
            markFrom = null;
            AimMarks?.MarkDraft(null, Vector3.zero, default);
        }

        /// <summary>The ground's tile under the pointer, from above (the map: the ground's storey, as a click there takes it).</summary>
        Pos GroundUnderPointer()
        {
            return Bastion.Client.GameInput.HasPointer && Rig != null && Board.RayToPlace(State, Rig.Camera.ScreenPointToRay(Bastion.Client.GameInput.Point), 0, out var p) ? p : null;
        }

        /// <summary>A mark from above on `tile`, as Shift and a click there (the labs: PackSteps «marca-mapa=x/y»).</summary>
        internal void MarkFromAbove(Pos tile)
        {
            if (Overhead) Ping(tile);
        }

        /// <summary>A mark dragged from one tile to another, as Shift, the press on the first and letting go on the second (the labs: PackSteps «flecha=x/y>x/y»).</summary>
        internal void MarkArrow(Pos from, Pos to) => Ping(from, to);

        /// <summary>A ping heard (one's own too, which the host sends back): its beam and rings, whose it is over it, and the partner's in the log.</summary>
        public void OnPing(int slot, Pos tile, string kind, Pos to = null)
        {
            if (State == null) return;
            // (The room only checks the storey of a mark's tiles: one off the map's plan is no arrow.)
            if (to != null && (to.X < 0 || to.Y < 0 || to.X >= State.Width || to.Y >= State.Height)) to = null;
            var at = Board.TileToWorld(Shown, tile);
            var colour = PlayerColor(slot);
            var enemy = kind == "enemy";
            // Dragged (Arturo, 29/11): an arrow on the ground from the tile to where it was let go.
            Vector3? end = to != null ? Board.TileToWorld(Shown, to, 0.08f * Board.Tile) : (Vector3?)null;
            AimMarks?.Ping(at, enemy ? MoveOverlay.Hex(0xff4a4a) : ColorUtility.TryParseHtmlString(colour, out var c) ? (Color32)c : MoveOverlay.Hex(0xffffff), end);
            Sfx.Mark(at);
            // The partner's, off this player's screen: a small arrow at the screen's edge towards it (UnitFlags.Plate).
            Hud?.Pin(Board.TileToWorld(Shown, tile, 2.9f * Board.Tile), PlayerName(slot), colour, edge: slot != MySlot, foot: at);
            if (slot != MySlot) Hud?.Log($"{PlayerName(slot)} marca {(enemy ? "un enemigo" : to != null ? "una dirección" : "una posición")}", colour);
        }
    }
}

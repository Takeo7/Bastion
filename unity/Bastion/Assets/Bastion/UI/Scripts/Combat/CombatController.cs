using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Map;
using Bastion.Client.Units;
using Bastion.Engine;
using Bastion.Net;
using Bastion.UI.Hud;
using UnityEngine;
using GameInput = Bastion.Client.GameInput;
using Grid = Bastion.Engine.Grid;

namespace Bastion.UI.Combat
{
    /// <summary>
    /// The combat's hands (game.ts of the 0.10.1, UI's; docs/UNITY-UI.md §6), in four files:
    /// - this one: who plays and who holds the command, which soldier is picked (Tab, or a click on it), the floor shown,
    ///   the tile under the pointer and the marks of a move there (MoveOverlay), the keys;
    /// - Orders: what is armed (an aim, a throw, something by hand, a self ability) and the orders that go out;
    /// - Bar: the action bar's keys;
    /// - Hud: what the HUD shows, from the state (the presenter).
    /// Orders go out as the engine's commands (Order) and the network's messages (Message), which the game sends.
    /// Clicks on the HUD stay the HUD's.
    /// </summary>
    public sealed partial class CombatController : MonoBehaviour, IHudHandlers
    {
        /// <summary>The latest state: orders and their checks go by it.</summary>
        public GameState State;

        /// <summary>What has been played out on screen so far (the event player's); null, the same as State.</summary>
        public GameState View;

        /// <summary>What the player reads (turn, squad, health): what has been seen.</summary>
        public GameState Shown => View ?? State;

        /// <summary>This player's seat.</summary>
        public int MySlot;

        /// <summary>Who is in the room (the server's `room`: protocol.ts PlayerInfo); empty, a lone player.</summary>
        public List<PlayerInfo> Players = new List<PlayerInfo>();

        public CameraRig Rig;
        public MoveOverlay Overlay;

        /// <summary>The combat's sound (Red's CombatSound, 0.10.1's sfx.ts): the event player calls it as game.ts called sfx.</summary>
        public readonly Bastion.Client.Audio.CombatSound Sfx = new Bastion.Client.Audio.CombatSound();

        /// <summary>The HUD over the map, if any: its views, and a click on it isn't the map's.</summary>
        public HudRoot Hud;

        /// <summary>The floor shown (the floor buttons, PgUp/PgDn): the pointer picks on it.</summary>
        public int Level;

        /// <summary>Whether the squad sees a unit (the fog of war: game.ts visibleAliens); by default, the squad's own and the enemies in its sight (Seen).</summary>
        public Func<Unit, bool> Visible;

        /// <summary>
        /// The event player filming La Lata leaving (Arturo, 31/10 #1): no zone of any kind, a move's nor the mission's,
        /// as over a shoulder. Once on it stays: La Lata gone, the mission is over.
        /// </summary>
        public bool Film;

        /// <summary>
        /// Where a unit's body stands now (its feet, mid-walk included), to pick it with a click and ring it; by default
        /// its figure's (Arte's Figures), else the middle of its tile.
        /// </summary>
        public Func<string, Vector3?> BodyOf;

        /// <summary>An order for the engine (move, ability, end turn…), for the game to send.</summary>
        public event Action<Command> Order;

        /// <summary>A message for the room (abandon, a new mission…), for the game to send.</summary>
        public event Action<ClientMessage> Message;

        /// <summary>The pick changed (null: none).</summary>
        public event Action<string> Picked;

        /// <summary>F on a partner's moment (the event player's): the camera there; false, none.</summary>
        public Func<bool> SeeMoment;

        /// <summary>Whether a unit still has events to be seen (the event player's): its move's marks wait for them.</summary>
        public Func<string, bool> Busy = id => false;
        /// <summary>Whether the event player is showing anything (EventPlayer.Busy): the turn camera waits for it (T16).</summary>
        public Func<bool> Playing = () => false;

        /// <summary>The enemy's turn on screen (the event player's): the space bar hurries it then (Hurry), and gives no orders.</summary>
        public Func<bool> EnemyTurnPlaying = () => false;

        /// <summary>
        /// La Camilla (0.14.11): whether a unit at 0 is about to lie downed, not dead (the event player's, EventPlayer.Downs):
        /// its bust isn't «CAÍDO» between the blow and its `downed`.
        /// </summary>
        public Func<string, bool> Downing = _ => false;
        public Action<bool> Hurry;

        string picked;
        string partnerPicked;
        Color partnerColor;
        Reach reach;
        List<MoveTile> tiles;
        Pos hover;
        bool hoverHeld;
        /// <summary>
        /// The soldier whose action was just sent, till its events come (or 2 s, or the host turns it down): its reach, the
        /// pointer's path and the enemies' tags wait meanwhile, not flashing between the confirm and the action (Gameplay, 29/10).
        /// </summary>
        string sent;
        float sentAt;

        public string PickedId => picked;
        public Pos Hovered => hover;

        void Awake()
        {
            if (BodyOf == null) BodyOf = id => Figures.FeetOf(id) is Transform t ? t.position : (Vector3?)null;
            if (Visible == null) Visible = u => (u.Team == Teams.Xcom && !Unfound(u)) || seen.Contains(u.Id);
        }

        void Start()
        {
            if (Hud != null)
            {
                Hud.Bind(this);
                Hud.BindGear(this);
                // Mayús + clic in the pack with nothing at its feet: onto the floor (M3).
                if (Hud.Gear != null) Hud.Gear.Ground = Floor;
                Hud.Look += at => LookAt(at - Vector3.up * Board.Tile);
                Hud.SightToggled += ToggleSight;
                Hud.TargetPicked += PickTarget;
                // The squad list's busts (Ana, Arturo 29/10), drawn by Arte's Portraits.
                Hud.PortraitOf = Bastion.Client.Portraits.Soldier;
                Bastion.Client.Portraits.Changed += OnBust;
                if (Hud.HeadOf == null) Hud.HeadOf = FlagAt;
                // The objective's card opens the mission's window as it stands now (#13).
                Hud.IntroNow = IntroNow;
            }
        }

        void Send(Command c)
        {
            // In the pause the host turns orders down; said here at once (PauseTick).
            if (HeldByPause(c))
            {
                Toast(HudText.Menu.PausedOrder);
                return;
            }
            // (Before it goes: the combat lab plays it at once.)
            if (c is AbilityCommand action)
            {
                sent = action.Unit;
                sentAt = Time.realtimeSinceStartup;
            }
            Order?.Invoke(c);
        }
        void Send(ClientMessage m) => Message?.Invoke(m);

        /// <summary>
        /// The host asked for the mission's whole state, as NetLink does on a gap (EventPlayer.Recover, when what is seen
        /// can't be trusted): its snapshot comes back as a resync (CombatSession.Load). Nothing in the labs.
        /// </summary>
        public void AskWhole() => Send(new SyncMessage());

        /// <summary>The host turned the last order down: what waited for its events comes back.</summary>
        public void TurnedDown()
        {
            if (sent == null) return;
            sent = null;
            Refresh();
        }

        readonly List<Vector3> enemyFeet = new List<Vector3>();

        /// <summary>Where the enemies in sight stand now, for their rings (alive, on a floor not cut away over the one shown).</summary>
        List<Vector3> EnemyFeet()
        {
            enemyFeet.Clear();
            foreach (var u in Shown.Units)
                if (u.Alive && u.Team == Teams.Alien && !u.Evacuated && u.Pos.Z <= Level && Marked(u) && FeetOf(u.Id) is Vector3 feet)
                    enemyFeet.Add(feet);
            return enemyFeet;
        }

        /// <summary>
        /// Whether a unit wears its marks (its flag, an enemy's red ring and eye, its field of view on the ground): in the
        /// squad's sight and, an enemy, its figure drawn (Arte's UnitViews.Drawn: not inside a building nobody has found
        /// yet, nor on a storey the cut hides; Ana, 7/11 #14: the model and its marks never apart). No figures (the labs),
        /// by sight alone.
        /// </summary>
        bool Marked(Unit u) => (Visible?.Invoke(u) ?? true) && !Unfound(u) && (u.Team == Teams.Xcom || Bastion.Client.Units.UnitViews.Current?.Drawn(u.Id) != false);

        /// <summary>
        /// Of the squad's side but not shown yet (N2, 17/11): a run's survivor till someone of the squad finds them
        /// (Rules.SurvivorShown on the state seen). No flag, no name, no pointer and no beam over them till then.
        /// </summary>
        public bool Unfound(Unit u) => !Rules.SurvivorShown(Shown, u);

        void Toast(string text)
        {
            if (Hud != null) Hud.Toast(text);
        }

        /// <summary>«Ajuste auto» watching this battle's frame rate (App.QualityGuard), from its start.</summary>
        App.QualityGuard guard;
        bool qualityNoticed;

        /// <summary>The guard took the level down: said once, quietly (game.ts qualityLowered; the details are in Ajustes).</summary>
        void QualityLowered()
        {
            if (qualityNoticed) return;
            qualityNoticed = true;
            Toast("Calidad ajustada para ir más fluido.");
            Hud?.Log("Calidad ajustada para ir más fluido (Menú → Ajustes).");
        }

        // ------------------------------------------------------- who plays

        /// <summary>When each player who dropped did (unscaled: the enemy turn's speed doesn't shorten it): within the server's grace they still count as here (game.ts droppedAt).</summary>
        readonly Dictionary<int, float> droppedAt = new Dictionary<int, float>();

        /// <summary>The partner whose soldiers this player commands too, gone past the grace (game.ts commandingFor); null, none.</summary>
        string commandingFor;

        /// <summary>When the next dropped player's grace runs out (unscaled), to say so then; none waiting, +∞.</summary>
        float graceEnds = float.PositiveInfinity;

        /// <summary>
        /// The room's players, as the server says (game.ts setPlayers): one who drops still counts as here for the server's
        /// grace (Room.ReconnectGraceMs; AwayGraceMs if their game was out of sight); past it this player commands their
        /// soldiers too, and is told so once (CommandChanged).
        /// </summary>
        public void SetPlayers(List<PlayerInfo> players)
        {
            var now = Time.unscaledTime;
            foreach (var p in players)
            {
                if (p.Connected) droppedAt.Remove(p.Slot);
                // The host says how long they still count (also for one never seen here: a mission opened again without them).
                else if (p.GraceMs != null)
                {
                    droppedAt[p.Slot] = now + p.GraceMs.Value / 1000f - Grace(p);
                    graceEnds = Mathf.Min(graceEnds, now + p.GraceMs.Value / 1000f + 0.2f);
                }
                else if (Players.FirstOrDefault(q => q.Slot == p.Slot)?.Connected == true)
                {
                    droppedAt[p.Slot] = now;
                    graceEnds = Mathf.Min(graceEnds, now + Grace(p) + 0.2f);
                }
            }
            Players = players;
            if (!CommandChanged()) Refresh();
        }

        static float Grace(PlayerInfo p) => (p.Away == true ? Bastion.Net.Room.AwayGraceMs : Bastion.Net.Room.ReconnectGraceMs) / 1000f;

        /// <summary>The players who count as here (game.ts activeSlots): connected, or dropped within the server's grace.</summary>
        List<int> ActiveSlots()
        {
            var now = Time.unscaledTime;
            return Players.Where(p => p.Connected || droppedAt.TryGetValue(p.Slot, out var at) && now - at < Grace(p)).Select(p => p.Slot).ToList();
        }

        /// <summary>The partner who is gone and has soldiers on the field (game.ts partnerGone): this player commands them too.</summary>
        PlayerInfo PartnerGone()
        {
            if (State == null) return null;
            var active = ActiveSlots();
            return Players.FirstOrDefault(p => p.Slot != MySlot && !active.Contains(p.Slot) && State.Units.Any(u => u.Alive && u.Team == Teams.Xcom && u.Owner == p.Slot));
        }

        /// <summary>
        /// The partner's soldiers come under this player's orders (the partner is gone) or go back to them (game.ts
        /// commandChanged): said once, and everything drawn again. Whether it changed.
        /// </summary>
        bool CommandChanged()
        {
            var gone = PartnerGone()?.Name;
            if (gone == commandingFor) return false;
            var before = commandingFor;
            commandingFor = gone;
            if (gone != null) Toast($"{gone} no está: mandas también sus soldados.");
            else if (before != null) Toast($"{before} ha vuelto: cada uno manda en lo suyo.");
            Refresh();
            return true;
        }

        /// <summary>
        /// For tests (PackSteps «gone»): the dropped players' grace over now. A capture's game time runs far ahead of the
        /// unscaled one, so it never sees 30 s go by.
        /// </summary>
        public void EndGraces()
        {
            foreach (var slot in droppedAt.Keys.ToList()) droppedAt[slot] = float.NegativeInfinity;
            GraceOver();
        }

        /// <summary>A dropped player's grace ran out: the next one's to wait for, and whether the command changed.</summary>
        void GraceOver()
        {
            var now = Time.unscaledTime;
            graceEnds = float.PositiveInfinity;
            foreach (var p in Players)
                if (!p.Connected && droppedAt.TryGetValue(p.Slot, out var at) && at + Grace(p) + 0.2f > now) graceEnds = Mathf.Min(graceEnds, at + Grace(p) + 0.2f);
            CommandChanged();
        }

        /// <summary>The partner, when connected: only then is there a command to share.</summary>
        PlayerInfo PartnerHere() => Players.FirstOrDefault(p => p.Slot != MySlot && p.Connected);

        string PlayerName(int? slot) => Players.FirstOrDefault(p => p.Slot == slot)?.Name ?? "el otro jugador";

        string PlayerColor(int slot) => Players.FirstOrDefault(p => p.Slot == slot)?.Color ?? Content.PlayerColors[slot];

        /// <summary>
        /// Whether this player gives orders to `u` (rules.ts commandsFor): its own, the shared ones, and the partner's while
        /// the partner is gone (Arturo, 17/10). A siege's turret fires on its own: nobody's.
        /// </summary>
        /// <remarks>Not a captive nor an objective (the VIP before it is freed, the relay): the engine's CommandUnit turns them down since the 0.12.16.</remarks>
        public bool Commands(Unit u) => u.Team == Teams.Xcom && u.Automaton == null && !u.Captive && !u.Objective && Content.CommandsFor(MySlot, u.Owner, ActiveSlots());

        /// <summary>Whether this player holds the command (el mando); a holder who left blocks nobody.</summary>
        public bool HasCommand()
        {
            var holder = State.Command;
            return holder == null || holder == MySlot || !Players.Any(p => p.Slot == holder && p.Connected);
        }

        /// <summary>Orders are taken once the enemy's turn has played out on screen, not just on the server.</summary>
        /// <remarks>
        /// The squad's turn shown too, the same one: ending it, the engine plays the enemy's turn and opens the next in that
        /// same answer, and until the screen has played them an order went to the next turn (Arturo, 15/11, E1: a soldier put
        /// on watch while the dead were still to move was still on watch in the next turn).
        /// </remarks>
        public bool CanAct() => State != null && State.ActiveTeam == Teams.Xcom && Shown.ActiveTeam == Teams.Xcom && Shown.Turn == State.Turn && State.Outcome == null;

        List<Unit> MyUnits() => State.Units.Where(u => u.Alive && Commands(u)).ToList();

        static Unit UnitById(GameState s, string id) => id == null ? null : s.Units.FirstOrDefault(x => x.Id == id);

        Unit Unit() => UnitById(State, picked) is Unit u && u.Alive ? u : null;

        /// <summary>The picked one if it is inside La Lata (T24: Unit.Aboard, off the field) and this player's: it can Bajar.</summary>
        Unit Inside() => State.Outcome == null && State.Mission.EvacDone != true && UnitById(State, picked) is Unit u && u.Aboard == true && Commands(u) ? u : null;

        /// <summary>
        /// One inside La Lata the player picked by its card (OnSelectUnit): kept picked (AutoSelect), where one that has just
        /// got in gives way to the next soldier.
        /// </summary>
        string insideChosen;

        // ------------------------------------------------------- picking

        /// <summary>Picks a soldier (null: none), its reach worked out and shown, the camera to it (`look`).</summary>
        public void Pick(string id, bool look = true)
        {
            if (Rig != null) Rig.TakeControl();
            if (id != insideChosen) insideChosen = null;
            var changed = picked != id;
            if (picked != id)
            {
                picked = id;
                CancelModeSilently();
            }
            var u = Unit();
            looking = u != null && !Paths.HasTurnLeft(u) && CanAct() ? u.Id : null;
            if (u != null && look && Rig != null)
            {
                Rig.Focus(Board.TileToWorld(State, u.Pos));
                if (changed && Commands(u)) Arrive(u.Id);
            }
            // One inside La Lata (T24): the camera to La Lata, where it would get down.
            else if (u == null && look && Rig != null && Inside() != null && State.Mission.EvacZone.Count > 0)
            {
                var zone = State.Mission.EvacZone;
                Rig.Focus(Bastion.Client.Map.MapView.Current?.LataAt ?? Board.TileToWorld(State, new Pos { X = zone[zone.Count / 2].X, Y = zone[zone.Count / 2].Y }));
            }
            // Picking another of one's own while one is in play is allowed, to look. It asks to leave the one in play
            // (Arturo, 7/11: its turn ends when the player says so), saying what it still has; picked again, it is left.
            var waiting = u != null && Commands(u) && Paths.HasTurnLeft(u) ? WaitingFor(u.Id) : null;
            var busy = waiting != null ? UnitById(State, State.ActiveUnit) : null;
            if (busy != null && HasCommand() && CanAct())
            {
                leaveAsked = busy.Id;
                RefreshHud();
            }
            else if (waiting != null) Toast(waiting);
            Refresh();
            Picked?.Invoke(id);
        }

        /// <summary>The soldier the partner has picked, ringed in their colour (null: none).</summary>
        public void PartnerPicked(string id, Color color)
        {
            partnerPicked = id;
            partnerColor = color;
        }

        /// <summary>
        /// Turns go one soldier at a time (playtest 15/10 #9; rules.ts `inPlay`): while one of mine is in play with anything
        /// left (actions or movement: Arturo, 7/11) and the partner can still play, another of mine waits. Why, or null.
        /// </summary>
        string WaitingFor(string id)
        {
            var s = State;
            var busy = s.ActiveUnit != null && s.ActiveUnit != id ? UnitById(s, s.ActiveUnit) : null;
            if (busy == null || !busy.Alive || !Paths.HasTurnLeft(busy) || busy.Owner != MySlot || !HasCommand()) return null;
            var partner = PartnerHere();
            if (partner == null || s.Ready[partner.Slot] || !AbilityTexts.BusySlots(s).Contains(partner.Slot)) return null;
            return $"Primero termina con {busy.Name}, o cede el turno.";
        }

        /// <summary>
        /// Keeps a valid pick (game.ts autoSelect): the one in play if it is mine, else the current one while it has anything
        /// left, movement too (Arturo, 7/11: it never jumps to another while it can still move), else the next that can.
        /// </summary>
        void AutoSelect()
        {
            var current = Unit();
            // (Within a turn: as one opens, its banner says so.)
            var sameTurn = State.Turn == autoTurn;
            autoTurn = State.Turn;
            var playing = UnitById(State, State.ActiveUnit);
            var mineInPlay = playing != null && playing.Alive && Paths.HasTurnLeft(playing) && Commands(playing) ? playing : null;
            var turned = State.ActiveUnit != lastInPlay || State.Command != lastCommand;
            lastInPlay = State.ActiveUnit;
            lastCommand = State.Command;
            if (mineInPlay != null && turned && CanAct() && HasCommand())
            {
                looking = null;
                if (current?.Id == mineInPlay.Id) return;
                picked = mineInPlay.Id;
                TurnCameraSoon(mineInPlay);
                if (sameTurn) NextSoldier(current, mineInPlay);
                return;
            }
            // One fallen for the host but standing on screen (the enemy's turn not played yet: R23 A1) stays picked, their
            // card and keys with them, till their fall is seen: none at once told of it before.
            if (current == null && !CanAct() && UnitById(Shown, picked) is Unit seen && seen.Alive) return;
            // One inside La Lata picked by its card (T24): it stays, to get down or ask La Lata to go.
            if (current == null && insideChosen != null && insideChosen == picked && Inside() != null) return;
            // The partner's soldier comes into play: the camera to it too, if wanted (#47).
            if (turned && playing != null && playing.Alive && !Commands(playing) && playing.Team == Teams.Xcom) TurnCamera(playing);
            if (current != null && current.Id == looking)
            {
                if (!Paths.HasTurnLeft(current)) return;
                looking = null;
            }
            // The current one stays while it has anything left: movement after acting too (Arturo, 5/11 #14: move 3,
            // shoot, move the 5 left).
            if (current != null && Commands(current) && (Paths.HasTurnLeft(current) || !CanAct())) return;
            // With the command and only soldiers inside La Lata left with actions (T24, two players): the first of them, to
            // get down; its keys say so, and «Ceder el mando» beside (OnlyInside).
            if (OnlyInside() && MyInside().FirstOrDefault() is Unit waiting)
            {
                insideChosen = waiting.Id;
                if (picked != waiting.Id) Pick(waiting.Id, true);
                return;
            }
            var next = mineInPlay ?? MyUnits().FirstOrDefault(x => x.Ap > 0) ?? MyUnits().FirstOrDefault(Paths.HasTurnLeft) ?? (current != null && Commands(current) ? current : MyUnits().FirstOrDefault());
            if (CameraRig.Logging && next?.Id != current?.Id)
                Debug.Log($"[cámara] cambio de soldado: {current?.Id ?? "ninguno"} → {next?.Id ?? "ninguno"} ({(current == null ? $"elegido «{picked}»" : $"acciones {current.Ap}, movimiento {Paths.MoveBudget(State, current)}, manda {Commands(current)}")}, órdenes {CanAct()})");
            picked = next?.Id;
            if (next != null && current != null && next.Id != current.Id && CanAct())
            {
                // The camera only with the command: with the partner holding it (turns one soldier each), it goes to
                // theirs as it passes (CommandPassedEvent), not to this one, who waits (Arturo, 15/11).
                if (HasCommand()) TurnCameraSoon(next);
                if (sameTurn) NextSoldier(current, next);
            }
        }

        /// <summary>
        /// The camera to the soldier who comes in, once what plays now has been seen (Arturo, 18/11 T16: «al acabar el turno
        /// de un soldado sigue sin ir la cámara al soldado que le toca»). The pick goes on as the order's state comes, before
        /// its events are played; the camera sent then was taken back to the one acting by its own action's playing. Now it
        /// waits for the event player to be done (Update), unless the pick has changed meanwhile.
        /// </summary>
        void TurnCameraSoon(Unit u)
        {
            if (u == null) return;
            if (Playing()) turnAfter = u.Id;
            else
            {
                turnAfter = null;
                TurnCamera(u);
            }
        }

        /// <summary>Who the camera goes to once the event player is done (TurnCameraSoon); null, nobody.</summary>
        string turnAfter;

        /// <summary>The turn AutoSelect last saw.</summary>
        int autoTurn = -1;
        /// <summary>How long the next soldier's name stays over it (NextSoldier).</summary>
        const float NextSoldierSeconds = 2f;

        /// <summary>
        /// The pick gone on by itself to `to`, `from` having nothing left (Arturo, 14/11: «el juego pasó al siguiente sin
        /// avisar»): the new one's name over it a moment, in its player's colour, and a sound, so the change is seen
        /// wherever the camera is.
        /// </summary>
        void NextSoldier(Unit from, Unit to)
        {
            if (from == null || to == null || from.Id == to.Id || !Commands(from) || Paths.HasTurnLeft(from) || Hud == null) return;
            var at = FeetOf(to.Id) ?? Board.TileToWorld(State, to.Pos);
            var name = !string.IsNullOrEmpty(to.Nickname) ? $"«{to.Nickname}»" : to.Name.Split(' ')[0];
            Hud.Pin(at + Vector3.up * 1.25f, name, PlayerColor(to.Owner ?? MySlot), NextSoldierSeconds);
            Bastion.Client.Audio.Sound.Play("ui.return");
        }

        /// <summary>
        /// The camera keeps off the soldier whose turn it is only while the player is moving it right then: as the squad's
        /// turn opens («TU TURNO»: Arturo, 14/11, one moved in the enemy's turn kept it away) and as the next soldier comes
        /// in (Arturo, 15/11: «tengo el toggle de ir al soldado on y no me lleva al soldado que le toca»). It was 4 s
        /// (game.ts TURN_CAMERA_QUIET_MS): a turn of the wheel while aiming was enough to lose it.
        /// </summary>
        const float TurnCameraQuiet = 1f;

        /// <summary>
        /// The camera to the soldier whose turn it is (playtest 17/10 #47; game.ts turnCamera): as the turn begins, the
        /// command passes or a soldier comes into play, if the HUD's switch («Cámara al soldado») says so; never fighting
        /// the player (not if they moved the camera in the last few seconds).
        /// </summary>
        void TurnCamera(Unit u)
        {
            // BASTION_CAMARA_LOG: whether it goes, and why not.
            if (CameraRig.Logging && u != null && Rig != null)
                Debug.Log($"[cámara] al soldado {u.Id}: {(Hud == null || !Hud.FollowsTurn ? "no, «Cámara al soldado» apagado" : Time.unscaledTime - Rig.TakenAt < TurnCameraQuiet ? $"no, el jugador la movió hace {Time.unscaledTime - Rig.TakenAt:0.0} s" : "va")}");
            if (u == null || !u.Alive || Hud == null || !Hud.FollowsTurn || Rig == null || Time.unscaledTime - Rig.TakenAt < TurnCameraQuiet) return;
            SetLevel(StoreyOf(u));
            Rig.Focus(FeetOf(u.Id) ?? Board.TileToWorld(State, u.Pos));
            if (u.Id == picked && Commands(u)) Arrive(u.Id);
        }

        /// <summary>
        /// N5 (Arturo, 22/11, cuadro 113: «hasta que la cámara no está donde el soldado que le toca no se activa ni su
        /// movimiento ni sus botones de acciones»): the camera sent to the soldier just picked (its turn come, Tab, its card
        /// clicked twice, its body clicked), its walking range and its keys wait till the camera is within a tile of it
        /// (ArriveNear). The player taking the camera meanwhile lets them go at once (the camera never fights the player), and
        /// so does ArriveLongest. Measured on 22/11 (the rig's spring): 0.3 s for a soldier 2 tiles off, 1.1 s for one 50 off.
        /// </summary>
        string arriving;
        int arrivingEpoch;
        float arrivingFrom;
        /// <summary>Whether the range and the keys were held back at the last Refresh: Update refreshes again when that changes.</summary>
        bool held;
        const float ArriveNear = 1.5f;
        const float ArriveLongest = 1.5f;

        /// <summary>The camera has just been sent to `id`, picked: its range and its keys wait for it (Arriving).</summary>
        void Arrive(string id)
        {
            if (Rig == null || Rig.Left < ArriveNear) return;
            arriving = id;
            arrivingEpoch = Rig.Epoch;
            arrivingFrom = Time.unscaledTime;
            if (CameraRig.Logging) Debug.Log($"[cámara] {id} espera a la cámara ({Rig.Left / 1.5f:0.0} casillas)");
        }

        /// <summary>
        /// Whether the picked soldier's range and keys wait for the camera (N5): it is on its way to it, or about to go once
        /// what plays now has been seen (TurnCameraSoon).
        /// </summary>
        bool Arriving()
        {
            if (turnAfter != null && turnAfter == picked) return true;
            if (arriving == null) return false;
            var taken = Rig == null || Rig.Epoch != arrivingEpoch;
            var late = Time.unscaledTime - arrivingFrom >= ArriveLongest;
            if (arriving == picked && !taken && !late && Rig.Left >= ArriveNear) return true;
            if (CameraRig.Logging) Debug.Log($"[cámara] {arriving} activo a los {Time.unscaledTime - arrivingFrom:0.00} s ({(arriving != picked ? "otro elegido" : taken ? "el jugador tomó la cámara" : late ? "tope" : "la cámara a una casilla")})");
            arriving = null;
            return false;
        }

        /// <summary>The camera to `slot`'s soldier whose turn it is in `v` (the event player: a turn opens, the command passes).</summary>
        public void TurnCamera(GameState v, int slot, bool opening = false) => TurnCamera(TurnSoldier(v, slot, opening));

        string lastInPlay;
        int? lastCommand;

        /// <summary>The one in play whose turn the call's card asks to end (another of one's own picked meanwhile); null, none.</summary>
        string leaveAsked;

        /// <summary>One picked with no actions left, to look at its sheet (playtest 18/10 #2): it stays until another is picked.</summary>
        string looking;

        /// <summary>The next (or previous) of one's own that can still act or move (game.ts cycleUnit).</summary>
        void CycleUnit(int dir)
        {
            var list = MyUnits().Where(x => Paths.HasTurnLeft(x) || !CanAct()).ToList();
            if (list.Count == 0) return;
            var i = list.FindIndex(x => x.Id == picked);
            var next = list[((i < 0 ? (dir > 0 ? -1 : 0) : i) + dir + list.Count) % list.Count];
            Pick(next.Id);
        }

        // ------------------------------------------------------- floors

        /// <summary>The highest storey of the map anyone can stand on (game.ts topLevel): 0 without storeys.</summary>
        int MaxLevel
        {
            get
            {
                var levels = State.Levels;
                if (levels == null) return 0;
                for (var k = levels.Count; k >= 1; k--)
                    if (levels[k - 1].Tiles.Any(t => t != null && Grid.CanStandOn(t))) return k;
                return 0;
            }
        }

        /// <summary>
        /// The floor shown (game.ts setLevel): the camera rises or drops to it, the map shows it (Arte's ShowLevel), and the
        /// pointer, the range and the previews move to it.
        /// </summary>
        void SetLevel(int k)
        {
            var level = Mathf.Clamp(k, 0, MaxLevel);
            if (level == Level && (MaxLevel == 0 || MapView.Current == null || MapView.Current.Level == level)) return;
            Level = level;
            if (MaxLevel > 0 && MapView.Current != null) MapView.Current.ShowLevel(level);
            if (Rig != null)
            {
                var at = Rig.Target;
                Rig.Focus(new Vector3(at.x, level * Board.Storey, at.z));
            }
            hover = null;
            Refresh();
        }

        /// <summary>The floor the picker last showed (-1 none) and the map's top floor then (cuadro 121).</summary>
        int floorsShown = -2, floorsMax = -1;

        /// <summary>The floor follows the picked soldier: when it is picked, and when it climbs or comes down.</summary>
        void FollowLevel()
        {
            var u = Unit();
            var key = u != null ? $"{u.Id}@{StoreyOf(u)}" : null;
            if (key == levelFor) return;
            levelFor = key;
            if (u == null) return;
            Level = Mathf.Clamp(StoreyOf(u), 0, MaxLevel);
            if (MaxLevel > 0 && MapView.Current != null) MapView.Current.ShowLevel(Level);
        }

        string levelFor;

        /// <summary>
        /// The storey `u` is seen with (Arte's Cutaway.StoreyOf; Arturo, 29/11): its own, and on the top tile of a flight of
        /// stairs the one it climbs to, which the cut then shows.
        /// </summary>
        int StoreyOf(Unit u) => Bastion.Client.Map.Cutaway.StoreyOf(State, u.Pos);

        // ------------------------------------------------------- refresh

        /// <summary>
        /// Everything that hangs on the state and the pick (game.ts refreshInteractive): the pick kept valid, the floor,
        /// what is armed checked, the reach and the pointer's marks again, the HUD.
        /// </summary>
        static readonly Unity.Profiling.ProfilerMarker MRefresh = new Unity.Profiling.ProfilerMarker("Bastion.UI.Refresh");
        static readonly Unity.Profiling.ProfilerMarker MRefreshSee = new Unity.Profiling.ProfilerMarker("Bastion.UI.Refresh.See");
        static readonly Unity.Profiling.ProfilerMarker MRefreshReach = new Unity.Profiling.ProfilerMarker("Bastion.UI.Refresh.Reach");
        static readonly Unity.Profiling.ProfilerMarker MRefreshWay = new Unity.Profiling.ProfilerMarker("Bastion.UI.Refresh.Way");
        static readonly Unity.Profiling.ProfilerMarker MRefreshHud = new Unity.Profiling.ProfilerMarker("Bastion.UI.Refresh.Hud");

        public void Refresh()
        {
            if (State == null) return;
            using var mark = MRefresh.Auto();
            using (MRefreshSee.Auto()) See();
            AutoSelect();
            FollowLevel();
            CheckMode();
            // The action sent has its events now: they keep its marks away while they play.
            if (sent != null && Busy(sent)) sent = null;
            var u = Unit();
            // (Not while the camera is on its way to it: N5.)
            held = Arriving();
            // The movement it has left, apart from its actions (Arturo, 5/11 #14): one reach, in sky blue (#13).
            // (Less than a step is none: Paths.HasTurnLeft, 0.12.16.)
            var moving = mode == Mode.Move && u != null && CanAct() && Commands(u) && Paths.MoveBudget(State, u) >= Paths.CostOrtho && WaitingFor(u.Id) == null && !Busy(u.Id) && u.Id != sent && !held;
            using (MRefreshReach.Auto())
            {
                reach = moving ? Paths.ComputeReach(State, u, Paths.MoveBudget(State, u)) : null;
                tiles = reach != null ? Tiles(u) : null;
            }
            // Without the command the range is still shown, fainter: it is for planning (#35). Only the floor shown's, and of
            // a building's inside only if the squad has found it (Arturo, 11/11: «El área de andar debería entrar también en
            // casas», only the found ones); one not found shows nothing inside, its doorway yes (Ana, 7/11 #15), and the tile
            // just inside each door or window it gets to, to go in by it (Gameplay, 14/11: the window broken on the way).
            var found = tiles != null ? FoundInside() : null;
            List<MoveTile> shown = null;
            if (tiles != null)
            {
                shown = new List<MoveTile>();
                foreach (var t in tiles)
                {
                    // (The steps that come up to the storey in view too, seen down their stairwell: cuadro 189.)
                    if (t.Pos.Z != Level && !(t.Pos.Z == Level - 1 && Flights.MidFlight(State, t.Pos))) continue;
                    if (Interior(State, t.Pos) && !found[Grid.NodeOf(State, t.Pos)])
                    {
                        if (!JustInside(State, t.Pos)) continue;
                        t.Entry = true;
                    }
                    shown.Add(t);
                }
            }
            Overlay?.ShowRange(State, shown, Planning, Soft);
            using (MRefreshWay.Auto()) ShowWay();
            DrawPlans();
            using (MRefreshHud.Auto()) RefreshHud();
        }

        bool Planning => !HasCommand();

        /// <summary>Whether `p` is inside a building, under a storey of it (GameState.Storeys: its walls and its inside).</summary>
        static bool Interior(GameState s, Pos p)
        {
            if (s.Storeys == null || !Grid.InBounds(s, p.X, p.Y)) return false;
            var storeys = s.Storeys[Grid.TileIndex(s, p.X, p.Y)];
            return storeys > 0 && p.Z < storeys;
        }

        /// <summary>
        /// Whether `p` is the tile just inside a door or a window of a building's outer wall (the opening beside it, the
        /// street beyond): where one goes in by it, into a building not found (Gameplay, 14/11).
        /// </summary>
        static bool JustInside(GameState s, Pos p)
        {
            foreach (var d in Grid.Dirs4)
            {
                int ox = p.X + d.X, oy = p.Y + d.Y, bx = ox + d.X, by = oy + d.Y;
                if (!Grid.InBounds(s, ox, oy) || !Grid.InBounds(s, bx, by)) continue;
                var kind = Grid.KindAt(s, new Pos { X = ox, Y = oy, Z = p.Z });
                if (kind != TileKinds.Door && kind != TileKinds.DoorOpen && !Grid.IsWindow(kind)) continue;
                if (!Interior(s, new Pos { X = bx, Y = by, Z = p.Z })) return true;
            }
            return false;
        }

        /// <summary>
        /// Every place of the map (Grid.NodeOf) that isn't hidden inside a building the squad hasn't found, as the rules have
        /// it (Buildings.Veil: what was found, and what its members find where they stand; a doorway always shows): where
        /// the walking range may go indoors (Arturo, 11/11). Worked out again only when what is found or where the squad
        /// stands changes, not at each Refresh (a Buildings.Hidden a tile was the stalls' kind of cost, 7/11).
        /// </summary>
        bool[] FoundInside()
        {
            var s = State;
            var places = 17L;
            foreach (var a in s.Units)
                if (Los.IsViewer(a, Teams.Xcom)) places = places * 31 + Grid.NodeOf(s, a.Pos);
            var count = s.Discovered?.Count ?? 0;
            if (foundMask != null && foundFor == s && foundList == s.Discovered && foundCount == count && foundPlaces == places) return foundMask;
            var mask = new bool[s.Width * s.Height * Grid.LevelCount(s)];
            for (var i = 0; i < mask.Length; i++) mask[i] = true;
            Buildings.Veil(s, mask);
            // (What is seen from beside a window is shown, not found (N1): no walking range in it while its building isn't
            // found, as in the rest of it; Producto, 18/11, Red's pass 8.)
            var side = Buildings.SidePeeks(s);
            if (side.Count > 0)
            {
                var foundTiles = Buildings.FoundTiles(s);
                foreach (var i in side) if (!foundTiles.Contains(i)) mask[i] = false;
            }
            (foundMask, foundFor, foundList, foundCount, foundPlaces) = (mask, s, s.Discovered, count, places);
            return mask;
        }

        bool[] foundMask;
        GameState foundFor;
        List<int> foundList;
        int foundCount;
        long foundPlaces;

        /// <summary>
        /// Where `u` can end its move (game.ts reach): all of it one band now, the movement apart from the actions (Arturo,
        /// 5/11 #13, #14: no dash); where it only gets running, the whole turn's movement in one stretch (Paths.IsRun:
        /// heard; Arturo, 6/11); where an enemy the squad sees would notice it while the squad is hidden, behind cover or
        /// hiding as the rules count it (Los.ConcealShare, #4); where the ground burns (Arturo, 01/11: the soldiers' ways
        /// don't go round it).
        /// </summary>
        List<MoveTile> Tiles(Unit u)
        {
            var watchers = State.Concealed ? State.Units.Where(a => a.Alive && a.Team == Teams.Alien && Visible(a)).ToList() : new List<Unit>();
            var keep = Kept(u);
            return Paths.Destinations(State, u, reach).Select(d => new MoveTile
            {
                Pos = d.Pos,
                // Only with the hidden squad's extra (Gameplay, 16/11): the second band, lost if the squad is found.
                Dash = d.Cost > keep,
                Run = Paths.IsRun(State, u, d.Cost),
                Detected = watchers.Any(a => Notices(a, u, d.Pos)),
                // As shown, not as the engine has it already: a molotov's fire marks the reach once it has caught on screen.
                Fire = Burning.At(Shown, d.Pos),
            }).ToList();
        }

        /// <summary>
        /// Whether `a` would notice `u` standing on `p`, as the rules do (Gameplay's Rules.Notices, 21/11: in its notice cone, as
        /// far as it notices there, one sitting by a camp's fire only close, cut by cover and hiding). The move's eyes and the
        /// way's warning (U28).
        /// </summary>
        bool Notices(Unit a, Unit u, Pos p) => Rules.Notices(State, a, u, p);

        /// <summary>
        /// On `u`'s way (`path`, its end left out: the destination's own eye says it), the first step where an enemy in sight
        /// would notice it, the squad hidden, and who (U28, Producto 21/11: the move's eyes, dead or living, for the steps
        /// too: the rules notice it on any of them, Rules.MoveAlong); none, null.
        /// </summary>
        (Pos step, Unit by)? NoticedOnWay(Unit u, List<Pos> path)
        {
            if (path == null || path.Count < 2 || !State.Concealed || tiles == null) return null;
            var watched = new HashSet<(int, int, int)>(tiles.Where(t => t.Detected).Select(t => (t.Pos.X, t.Pos.Y, t.Pos.Z)));
            if (watched.Count == 0) return null;
            for (var i = 0; i < path.Count - 1; i++)
            {
                var step = path[i];
                if (!watched.Contains((step.X, step.Y, step.Z))) continue;
                var by = State.Units.FirstOrDefault(a => a.Alive && a.Team == Teams.Alien && Visible(a) && Notices(a, u, step));
                if (by != null) return (step, by);
            }
            return null;
        }

        /// <summary>
        /// Those in sight still unaware (Paths.OnPatrol) that would hear `u` search `tile` (R16 of Red, Saqueadores: the stash's
        /// guard turns to the noise and sees the one searching; Producto, 21/11): as the rules' MakeNoise, within the search's
        /// noise (Abilities.NoiseOf, Rules.SquadNoiseRadius) of the tile, a storey between them a tile more. Only while the
        /// squad is hidden, as the move's eyes. None, empty.
        /// </summary>
        List<Unit> HearSearch(Unit u, Pos tile)
        {
            var s = State;
            var none = new List<Unit>();
            if (u == null || tile == null || !s.Concealed) return none;
            var noise = Abilities.NoiseOf(s, u, AbilityIds.Search);
            if (noise <= 0) return none;
            var radius = Rules.SquadNoiseRadius(s, noise, u);
            return s.Units.Where(o => o.Alive && o.Team == Teams.Alien && !o.Objective && string.IsNullOrEmpty(o.ControlledBy) && Visible(o) && Paths.OnPatrol(s, o)
                && Grid.Distance(o.Pos, tile) + Grid.StoreysApart(s, o.Pos, tile) <= radius).ToList();
        }

        /// <summary>
        /// Who would hear it, in words (Lore's: «un Saqueador», «El Toro»; several, «2 enemigos»; the line: «Os oye un Saqueador:
        /// mirará hacia aquí»). Null, nobody.
        /// </summary>
        static string HeardLine(List<Unit> who)
        {
            if (who == null || who.Count == 0) return null;
            return who.Count > 1 ? HudText.Heard.Several(who.Count) : HudText.Heard.One(OneOf(who[0]));
        }

        /// <summary>One enemy by its kind, with Lore's article: «un Saqueador», «un Zombi», but «El Toro».</summary>
        static string OneOf(Unit who)
        {
            var name = Content.Templates[who.Template].Name;
            return name.StartsWith("El ") ? name : "un " + name;
        }

        /// <summary>The search last warned of (its soldier and tile), whose second click goes ahead.</summary>
        string searchWarn;

        /// <summary>
        /// Searching `tile` heard by one in sight still unaware (HearSearch): the first time, said and not done (as the move
        /// that gives the squad away: ConcealWarning); the second, done. True while it holds it back.
        /// </summary>
        bool HeldForNoise(Unit u, Pos tile)
        {
            var line = HeardLine(HearSearch(u, tile));
            var key = $"{u.Id}|{tile.X},{tile.Y},{tile.Z}";
            if (line == null || searchWarn == key)
            {
                if (searchWarn != null) Hud?.ClearToast(searchToast);
                searchWarn = null;
                return false;
            }
            searchWarn = key;
            searchToast = HudText.Heard.Ask(line, SearchVerb(Looting.SearchSpot(State, tile)), GameInput.Touch);
            Toast(searchToast);
            return true;
        }

        string searchToast;

        /// <summary>
        /// How much of `u`'s movement left it keeps if the squad is found (Gameplay, 16/11: hidden, each soldier walks
        /// Content.ConcealedMobility tiles more, Paths.ConcealedBonus, and loses them from what is left as the squad is
        /// seen): all of it in the open.
        /// </summary>
        int Kept(Unit u) => Paths.ConcealedBonus(State, u) is var extra && extra > 0 ? Math.Max(0, Paths.MoveBudget(State, u) - extra) : int.MaxValue;

        /// <summary>
        /// The place under a point of the screen on the storey in view: a step of a flight of stairs, on its treads (cuadro
        /// 189: a tile to stop on; Board.RayToStep), else the tile of that storey's floor. Null, off the map.
        /// </summary>
        Pos PlaceUnder(Vector2 at)
        {
            var ray = Rig.Camera.ScreenPointToRay(at);
            if (Board.RayToStep(State, ray, Level, out var step)) return step;
            // Open air on the storey in view (past a building's edge, a roof's): what is seen there is the storey below, down
            // to the street, and that is the place (Arturo, 29/11: the jump ordered on the street's tile, the storey kept).
            for (var z = Level; z >= 0; z--)
            {
                if (!Board.RayToPlace(State, ray, z, out var p)) continue;
                if (z == 0 || Grid.KindAt(State, p) != null) return p;
            }
            return null;
        }

        /// <summary>
        /// Someone standing in the way: the reach's border takes them in and doesn't ring them (Ana, 21/10 #18). Not a thing
        /// any more, a car, a crate or a console: the border goes round it and leaves it out of the ground one walks (Arturo,
        /// 7/11, Ana's #16: a van inside the reach, the line over it).
        /// </summary>
        bool Soft(int x, int y, int z) => Grid.UnitAt(State, new Pos { X = x, Y = y, Z = z }) != null;

        /// <summary>The pointer on `place`, as if it were there (for captures; the real pointer takes over when it moves).</summary>
        /// <summary>The labs: the pointer over ground tile `tile` on the screen; the place its ray finds (PlaceUnder) pointed at.</summary>
        internal Pos LabPoint(Pos tile)
        {
            if (Rig == null || State == null) return null;
            var place = PlaceUnder(Rig.Camera.WorldToScreenPoint(Board.TileToWorld(State, tile)));
            Hover(place);
            return place;
        }

        public void Hover(Pos place)
        {
            hover = place;
            hoverHeld = true;
            ShowWay();
            RefreshHud();
        }

        /// <summary>A click on `place`, as the pointer's there (tests: PackSteps «click=x,y»).</summary>
        public void ClickAt(Pos place)
        {
            Hover(place);
            var at = Rig != null ? (Vector2)Rig.Camera.WorldToScreenPoint(Board.TileToWorld(State, place)) : Vector2.zero;
            // (For the labs: what the click lands on.)
            var u = Unit();
            var dest = tiles?.FirstOrDefault(t => Same(t.Pos, place));
            Debug.Log($"[clic] {place.X}/{place.Y}: bajo el puntero {BodyUnder(at)?.Id ?? "nadie"}, órdenes {CanAct()}, llegando {Arriving()}, en el alcance {dest != null}{(u != null && dest != null && reach.Cost.TryGetValue(Grid.NodeOf(State, place), out var c) ? $" (coste {c} de {Paths.MoveBudget(State, u)})" : "")}, modo {mode}");
            Click(at);
        }

        // ------------------------------------------------------- input

        void Update()
        {
            guard ??= new App.QualityGuard(QualityLowered);
            guard.Frame();
            if (State == null) return;
            if (turnAfter != null && !Playing())
            {
                var after = turnAfter;
                turnAfter = null;
                if (after == picked) TurnCamera(UnitById(State, after));
            }
            // The camera sent to the picked one, or there (N5): its range and keys held back, or now shown.
            if (held != Arriving()) Refresh();
            if (Time.unscaledTime >= graceEnds) GraceOver();
            // An action sent whose events never came (a lost answer): its marks back after 2 s.
            if (sent != null && Time.realtimeSinceStartup - sentAt > 2f) TurnedDown();
            if (moment != null && Time.time >= momentUntil)
            {
                moment = null;
                RefreshMarks();
            }
            if (Overlay != null)
            {
                Overlay.ShowPicked(Unit() != null ? FeetOf(picked) : null, Ui.Hex(PlayerColor(Unit()?.Owner ?? MySlot), Color.white));
                Overlay.ShowPartner(partnerPicked != picked ? FeetOf(partnerPicked) : null, partnerColor);
                Overlay.ShowEnemies(EnemyFeet());
                // The one pointed at from the list (#11), followed as it walks; off once the pointer moves on the map (a list
                // drawn again under it takes its leaving with it).
                if (listPointed != null && GameInput.HasPointer && GameInput.PointMoved != Vector2.zero && Hud != null && !Hud.Over(GameInput.Point)) OnHoverSquad(null);
                Overlay.ShowPointed(listPointed != null ? FeetOf(listPointed) : null);
                // The range's islands while the pointer is on one (Arturo, 14/11).
                Overlay.PointIslands(hover);
            }
            // The loading sheet up: no keys nor pointer for the battle under it (the 0.14.2's review, point 2).
            var sheeted = App.AppFlow.WindowShown;
            if (!sheeted) Keys();
            PauseTick();
            Cutaway();
            ClearView();
            CloseFlags();
            // Over a shoulder, and till the camera is back in its own view, no marks of a move (Ana, Arturo 31/10 #3), nor
            // from above (#12); while La Lata leaves, none of the mission's either (Arturo, 31/10 #1), nor over a shoulder
            // till the camera is back (Gameplay, 01/11: the item one of ours dropped as they fell, its core and its ring,
            // filled half the picture); from above, they stay.
            var away = Rig != null && (Rig.Away || Rig.Overhead) || Film;
            // Another one acting on another storey (the review of 10/11, E-08: the cutaway shows theirs while it plays): the
            // picked one's range, on its own storey, would float over theirs; back as it ends.
            // (Between the partner's actions too, while Arte's cutaway goes on showing the storey of the one it follows:
            // note 11, 28/11, Cutaway.Following.)
            var shown = ActingFocus?.Invoke()?.actor ?? Bastion.Client.Map.Cutaway.Current?.Following;
            var elsewhere = shown != null && shown != picked && UnitById(Shown, shown) is Unit actor && actor.Pos.Z != Level;
            Overlay?.Cinematic(away || elsewhere);
            AimMarks?.Cinematic(away);
            Hud?.SetSight(SightNow());
            // The floor looked at, at the desktop and with the finger (FloorPicker, cuadro 121): only on a map with more than
            // one, and not from above; told again only when it changes.
            var floorsNow = MaxLevel > 0 && !Overhead ? Level : -1;
            if (Hud != null && (floorsNow != floorsShown || MaxLevel != floorsMax))
            {
                floorsShown = floorsNow;
                floorsMax = MaxLevel;
                Hud.SetFloors(floorsNow < 0 ? null : new FloorView { Level = Level, CanUp = Level < MaxLevel, CanDown = Level > 0 });
            }
            // With the finger: the faster key while the enemy plays, the rucksack's (TouchButtons).
            if (Hud != null && Bastion.Client.GameInput.Touch)
                Hud.SetTouch(new TouchView { Hurry = EnemyTurnPlaying(), Search = searchTouch });
            Marks?.Cinematic(Film || Rig != null && Rig.Away);
            // From above, marks and lines no smaller than one reads (cuadro 55); in the view, as the world has them.
            Hud?.SetTagFloor(Overhead ? MapMarkPixels : 0);
            Bastion.Client.Units.SearchOutline.Width = Overhead ? MapOutline : 2;
            if (!sheeted) LootAllKey();
            BesideTick();
            if (sheeted && markFrom != null) MarkDrop();
            if (sheeted || !GameInput.HasPointer || Rig == null) return;
            // With the finger nothing hovers: the gestures say what it did.
            if (GameInput.Touch)
            {
                FingerOnMap();
                return;
            }
            var at = GameInput.Point;
            if (GameInput.PointMoved != Vector2.zero) hoverHeld = false;
            var overHud = Hud != null && Hud.Over(at);
            // A mark pressed and not let go yet: its arrow follows the pointer, and it is sent as the button comes up.
            if (markFrom != null) MarkDrag(Overhead ? GroundUnderPointer() : hover, !GameInput.Held(GameInput.Button.Primary) && !GameInput.Held(GameInput.Button.Middle));
            // Any click or the wheel in the game lets «TU TURNO» go and does what it does (Arturo, 23/10 #8: aiming, it
            // stayed in the middle); one on the stamp itself only lets it go (Banner, with its sound).
            if (Hud != null && (GameInput.Pressed(GameInput.Button.Primary) || GameInput.Pressed(GameInput.Button.Secondary) || GameInput.Pressed(GameInput.Button.Middle) || GameInput.Wheel.y != 0) && !Hud.OverBanner(at))
                Hud.ReleaseBanner(true);
            // A press on the map closes the backpack's menu (one on the HUD, its root: Backpack.PressedAt).
            if (Hud != null && !overHud && (GameInput.Pressed(GameInput.Button.Primary) || GameInput.Pressed(GameInput.Button.Secondary))) Hud.ClosePackMenu();
            // From above (#12) a click only brings the camera down there: no pointer on a tile, no order. Marks, as in the
            // view (Arturo, 02/11 A3): Shift and the click, or the wheel's click, on the tile under the pointer (P: Keys).
            if (Overhead)
            {
                if (!overHud && (Hud == null || !Hud.MenuOpen)) App.GameCursor.Ask(App.GameCursor.Kind.Arrow);
                var marking = GameInput.Shift && !GameInput.SystemHeld;
                if (!overHud && (Hud == null || !Hud.MenuOpen) && (GameInput.Pressed(GameInput.Button.Primary) || GameInput.Pressed(GameInput.Button.Middle)) && Board.RayToPlace(State, Rig.Camera.ScreenPointToRay(at), 0, out var down))
                {
                    if (marking || GameInput.Pressed(GameInput.Button.Middle)) MarkBegin(down);
                    else OverheadClick(down);
                }
                // Shift or Alt and the wheel, the floor, as in the view (U17: without them the wheel brings it closer, the
                // camera's; a Mac's Shift turns the wheel sideways).
                var turned = GameInput.Wheel.y != 0 ? GameInput.Wheel.y : GameInput.Wheel.x;
                if ((marking || GameInput.Alt) && turned != 0 && !overHud && (Hud == null || !Hud.MenuOpen))
                {
                    if (Time.unscaledTime - lastFloorWheel > 0.3f) SetLevel(Level + (turned > 0 ? 1 : -1));
                    lastFloorWheel = Time.unscaledTime;
                }
                return;
            }
            RightClick(at, overHud);
            if (!hoverHeld)
            {
                var place = !overHud ? PlaceUnder(at) : null;
                if (!Same(place, hover))
                {
                    hover = place;
                    ShowWay();
                    if (mode != Mode.Move) RefreshHud();
                    else RefreshFlags();
                }
            }
            // (Not with Cmd or Ctrl too: a screenshot's Cmd+Mayús+4 is no signal. Red, 28/10.)
            var shift = GameInput.Shift && !GameInput.SystemHeld;
            if (!overHud && (Hud == null || !Hud.MenuOpen)) App.GameCursor.Ask(CursorOn(hover, shift));
            if (Hud != null && Hud.MenuOpen) return;
            // Shift and the click, or the wheel's click, mark the tile for both (playtest 19/10 #14); Shift or Alt and the wheel, the floor.
            if (!overHud && GameInput.Pressed(GameInput.Button.Primary))
            {
                if (shift) MarkBegin(hover);
                else Click(at);
            }
            if (!overHud && GameInput.Pressed(GameInput.Button.Middle)) MarkBegin(hover);
            // Shift turns the wheel sideways on a Mac (game.ts: deltaY || deltaX); a trackpad sends a burst of these, one floor a gesture.
            var scroll = GameInput.Wheel;
            var wheel = scroll.y != 0 ? scroll.y : scroll.x;
            var alt = GameInput.Alt;
            if ((shift || alt) && wheel != 0 && !overHud)
            {
                if (Time.unscaledTime - lastFloorWheel > 0.3f) SetLevel(Level + (wheel > 0 ? 1 : -1));
                lastFloorWheel = Time.unscaledTime;
            }
        }

        float lastFloorWheel = -10;

        /// <summary>
        /// The finger on the map (docs/IOS.md, phase 2; Arturo, 7/11, in Gameplay's box). Nothing hovers, so a tap on the
        /// ground points at the tile first, with what the mouse showed on its way there (the way, the destination's note,
        /// the grey eyes and the odds, the cover, «corre»; a door, a box, a throw's area), and a second tap on the same tile
        /// does it, as a click. A tap on a soldier of the squad or an enemy in sight is a click at once (aiming's panel is
        /// its own preview), and so is one on the ground while aiming or with a self ability armed (it backs out). Held: on
        /// an enemy in sight, its sight on the ground while held and its file once let go; on one of this player's
        /// soldiers, its sheet; on the ground, a mark for both. From above (the map), a tap brings the camera down there;
        /// held, a mark.
        /// </summary>
        void FingerOnMap()
        {
            bool tapped = GameInput.Tapped, held = GameInput.LongPressed, letGo = GameInput.LongReleased;
            // Any finger down on the map lets «TU TURNO» go, a drag or a pinch too (Arturo's N5, 5/12; on the HUD: Banner).
            if (Hud != null && GameInput.FingerDown) Hud.ReleaseBanner(true);
            // A mark held on the ground: its arrow follows the finger, and it is sent as the finger comes up (Arturo, 29/11).
            if (markFrom != null)
            {
                var now = GameInput.FingerNow;
                var under = Overhead ? Board.RayToPlace(State, Rig.Camera.ScreenPointToRay(now), 0, out var q) ? q : null : PlaceUnder(now);
                MarkDrag(under, letGo);
                if (letGo) return;
            }
            if (!tapped && !held && !letGo) return;
            var at = GameInput.FingerAt;
            if (Hud != null && (tapped || held))
            {
                // Any tap lets «TU TURNO» go and does what it does (Arturo, 23/10 #8); one on the map closes the backpack's menu.
                Hud.ReleaseBanner(true);
                Hud.ClosePackMenu();
            }
            if (Hud != null && Hud.MenuOpen) return;
            if (Overhead)
            {
                if ((tapped || held) && Board.RayToPlace(State, Rig.Camera.ScreenPointToRay(at), 0, out var down))
                {
                    if (held) MarkBegin(down);
                    else OverheadClick(down);
                }
                return;
            }
            var place = PlaceUnder(at);
            if (letGo)
            {
                // The enemy whose sight was held on the ground: its file once let go (a right click's).
                var seen = heldEnemy != null ? UnitById(State, heldEnemy) : null;
                heldEnemy = null;
                // Its sight goes with the finger (it was the finger's: Lore, «al soltar, su ficha»).
                if (seen != null) Point(null);
                if (seen != null && seen.Alive && Visible(seen)) ShowEnemyFile(seen);
                if (GameInput.Logging) Debug.Log($"[dedo] suelta: {(seen != null ? $"ficha de {seen.Id}" : "nada")}");
                return;
            }
            var body = place != null ? BodyUnder(at, place) : null;
            var unit = body ?? (place != null ? Grid.UnitAt(State, place) : null);
            if (unit != null && (!unit.Alive || (unit.Team != Teams.Xcom && !Visible(unit)))) unit = null;
            string Where(Pos q) => q != null ? $"{q.X}/{q.Y}" : "fuera";
            if (held)
            {
                if (unit != null && unit.Team == Teams.Alien)
                {
                    heldEnemy = unit.Id;
                    Point(unit.Pos);
                }
                else if (unit != null && unit.Team == Teams.Xcom && Commands(unit)) OpenSheet(unit.Id);
                else if (place != null) MarkBegin(place);
                if (GameInput.Logging) Debug.Log($"[dedo] largo en {Where(place)}: {(unit != null ? unit.Team == Teams.Alien ? $"la vista de {unit.Id}" : $"la hoja de {unit.Id}" : "marca")}");
                return;
            }
            // A tap: on a soldier of the squad or an enemy in sight, a click at once; aiming or a self ability armed, too.
            var acts = unit != null || mode == Mode.Target || mode == Mode.Self;
            if (!acts && !Same(place, hover))
            {
                Point(place);
                if (GameInput.Logging) Debug.Log($"[dedo] toque en {Where(place)}: señala");
                return;
            }
            if (place != null && !Same(place, hover)) Point(place);
            if (GameInput.Logging) Debug.Log($"[dedo] toque en {Where(place)}: hace{(unit != null ? $" ({unit.Id})" : "")}");
            Click(at);
        }

        /// <summary>The enemy whose sight a finger holds on the ground (FingerOnMap): its file once let go.</summary>
        string heldEnemy;

        /// <summary>The finger's tile: what the pointer's tile showed (ShowWay), till the next tap.</summary>
        void Point(Pos place)
        {
            hover = place;
            ShowWay();
            if (mode != Mode.Move) RefreshHud();
            else RefreshFlags();
        }

        /// <summary>Where the right button went down off the HUD (a drag of it moves the camera: CameraRig); null, it isn't down.</summary>
        Vector2? rightFrom;
        bool rightMoved;

        /// <summary>
        /// A right click, not a drag (game.ts onUp): planning without the command, it takes the picked soldier's plan away
        /// (playtest 18/10 #25); elsewhere it backs out of aiming, throwing or a door. (On a known enemy the 0.10.1 opened
        /// its file: that comes with the file.)
        /// </summary>
        void RightClick(Vector2 at, bool overHud)
        {
            if (GameInput.Pressed(GameInput.Button.Secondary) && !overHud)
            {
                rightFrom = at;
                rightMoved = false;
            }
            if (rightFrom is Vector2 from && Mathf.Abs(at.x - from.x) + Mathf.Abs(at.y - from.y) > 4 * Mathf.Max(1, Screen.height / 900f)) rightMoved = true;
            if (!GameInput.Released(GameInput.Button.Secondary) || rightFrom == null) return;
            rightFrom = null;
            if (rightMoved || (Hud != null && Hud.MenuOpen)) return;
            // On an enemy in sight, its file (game.ts: a right click, not a drag, while moving); planning, it takes the
            // picked one's plan away; elsewhere it backs out of what is armed.
            var enemy = mode == Mode.Move && modeAbility == null && hover != null ? Grid.UnitAt(Shown, hover) : null;
            var planned = Unit();
            if (enemy != null && enemy.Alive && enemy.Team == Teams.Alien && Visible(enemy)) ShowEnemyFile(enemy);
            else if (mode == Mode.Move && !HasCommand() && planned != null && plans.Any(p => p.unit == planned.Id && p.slot == MySlot)) WithdrawPlan(planned);
            else if (mode != Mode.Move || modeAbility != null) CancelMode();
        }

        /// <summary>
        /// The map's cursor (game.ts updateCursor, #5): the brackets with Mayús held (a click signals, #14), the crosshair
        /// on an enemy in sight while there is a soldier to give orders to, the yellow arrow on another of this player's
        /// soldiers (a click picks it), else the arrow.
        /// </summary>
        App.GameCursor.Kind CursorOn(Pos place, bool shift)
        {
            if (shift) return App.GameCursor.Kind.Signal;
            var hovered = place != null ? Grid.UnitAt(State, place) : null;
            var u = Unit();
            if (hovered != null && hovered.Alive && hovered.Team == Teams.Alien && Visible(hovered) && u != null && CanAct()) return App.GameCursor.Kind.Aim;
            if (hovered != null && hovered.Alive && hovered.Id != u?.Id && Commands(hovered)) return App.GameCursor.Kind.Hot;
            return App.GameCursor.Kind.Arrow;
        }

        /// <summary>The shot over a shoulder on now, and who is in it (the event player's).</summary>
        public System.Func<(string attacker, string target)?> CloseFocus;

        /// <summary>Who acts in the event being played, and on whom (the event player's Acting; the review of 10/11, E-08).</summary>
        public System.Func<(string actor, string target)?> ActingFocus;

        /// <summary>
        /// What the buildings' cutaway opens for (Arte's Cutaway; game.ts mapView.watch): the picked soldier, the tile
        /// under the pointer, the target, and in the shot over a shoulder who is in it. Field by field: its level is
        /// MapView.ShowLevel's.
        /// </summary>
        void Cutaway()
        {
            var cut = Bastion.Client.Map.Cutaway.Current;
            if (cut == null) return;
            cut.Focus.selected = picked;
            // The player's seat, for whose it is to play as the screen shows it (Arte's «mine», note 11, 28/11: not the picked
            // soldier's owner, wrong with another's picked or none). A holder who has left blocks nobody (HasCommand): the
            // command they still hold on screen counts as the player's.
            var held = Shown?.Command;
            cut.Focus.slot = held != null && !Players.Any(p => p.Slot == held && p.Connected) ? held : MySlot;
            cut.Focus.hover = hover;
            cut.Focus.target = mode == Mode.Target ? targetId : null;
            var close = CloseFocus?.Invoke();
            cut.Focus.closeAttacker = close?.attacker;
            cut.Focus.closeTarget = close?.target;
            // Who acts now: their storey while it plays (E-08), over the picked soldier's.
            var acting = ActingFocus?.Invoke();
            cut.Focus.acting = acting?.actor;
            cut.Focus.actingTarget = acting?.target;
            // Over a shoulder, aiming too (game.ts: `close` while rig.closeUp): the buildings stay whole round the shot.
            cut.Focus.close = Rig != null && Rig.CloseUp;
        }

        /// <summary>The keys (game.ts onKey), but the camera's (CameraRig: WASD, arrows, Q/E).</summary>
        void Keys()
        {
            if (!GameInput.HasKeys) return;
            // F12: a capture of the screen, whatever is open (Red, 28/10).
            if (GameInput.Down(GameInput.Key.Screenshot)) App.Screenshots.Take(Toast);
            // Cmd or Ctrl held, the keys are the system's (a screenshot's Cmd+Mayús+4 picked the pistol: Ana, 28/10); the
            // space let go still ends «Rápida».
            if (GameInput.SystemHeld)
            {
                if (GameInput.Up(GameInput.Key.Space)) Hurry?.Invoke(false);
                return;
            }
            var enter = GameInput.Down(GameInput.Key.Confirm);
            var escape = GameInput.Down(GameInput.Key.Back);
            // The game's menu or a question up: the keys are theirs, but Esc, which closes them.
            if (Hud != null && Hud.MenuOpen)
            {
                if (escape) Hud.MenuBack();
                if (GameInput.Up(GameInput.Key.Space)) Hurry?.Invoke(false);
                return;
            }
            // A sheet or an enemy's file over the battle: only to look at; Esc or H closes it, the other keys wait.
            if (Hud != null && Hud.WindowOpen)
            {
                if (escape || GameInput.Down(GameInput.Key.Sheet)) Hud.CloseWindow();
                return;
            }
            // H: the picked soldier's sheet (hud.ts CONTROLS «H · clic en su nombre»).
            if (GameInput.Down(GameInput.Key.Sheet) && picked != null)
            {
                OpenSheet(picked);
                return;
            }
            // The mission's briefing stays until «Entendido» (playtest 14/10 #3; Ana, 20/10 #32): Intro and Space are that
            // button; Esc does nothing over it.
            if (Hud != null && Hud.IntroOpen && (enter || GameInput.Down(GameInput.Key.Space) || escape))
            {
                if (!escape) Hud.CloseIntro();
                return;
            }
            // «TU TURNO» held till it is seen (#50): Intro or Esc let it go and do nothing else; any other key goes on (Arturo, 23/10 #8).
            if ((enter || escape) && Hud != null && Hud.ReleaseBanner()) return;
            // (Mayús, Ctrl, Alt and Cmd alone don't: game.ts.)
            if (Hud != null && GameInput.AnyOtherKey) Hud.ReleaseBanner(true);
            for (var n = 0; n <= 9; n++)
            {
                if (!GameInput.Number(n)) continue;
                NumberKey(n);
                return;
            }
            var shift = GameInput.Shift;
            if (GameInput.Down(GameInput.Key.Cycle))
            {
                if (mode == Mode.Target || HandArmed() != null) CycleTarget(shift ? -1 : 1);
                else CycleUnit(shift ? -1 : 1);
            }
            // In the enemy's turn the space bar, held, plays it «Rápida» (docs/UX-RITMO.md); let go, the chosen speed.
            var space = GameInput.Down(GameInput.Key.Space);
            if (GameInput.Up(GameInput.Key.Space)) Hurry?.Invoke(false);
            if (space && EnemyTurnPlaying() && (Hud == null || !Hud.Covering))
            {
                Hurry?.Invoke(true);
                space = false;
            }
            if (enter || space) ConfirmOrAttack();
            if (escape) Escape();
            if (GameInput.Down(GameInput.Key.Pass)) PassCommand();
            // M: the big map, open or shut (Arturo, 31/10 #12; it was all the sound off, which Ajustes' «Sonido» keeps).
            if (GameInput.Down(GameInput.Key.Map)) ToggleMiniMap();
            // V: the enemies' sight, all of them at once, on or off (Arturo, 5/11 #6).
            if (GameInput.Down(GameInput.Key.Sight)) ToggleSight();
            if (GameInput.Down(GameInput.Key.NextMark)) NextMark();
            if (GameInput.Down(GameInput.Key.Mark)) Ping();
            // The floor's grid, put or taken away (O6, 25/11; kept as Ajustes' «Rejilla del suelo»).
            if (GameInput.Down(GameInput.Key.Grid))
            {
                App.GameSettings.FloorGrid = !Bastion.Client.Map.FloorGrid.Shown;
                Debug.Log($"[rejilla] {(Bastion.Client.Map.FloorGrid.Shown ? "puesta" : "quitada")} con la G");
            }
            if (GameInput.Down(GameInput.Key.Ready)) EndKey();
            if (GameInput.Down(GameInput.Key.FloorUp)) SetLevel(Level + 1);
            if (GameInput.Down(GameInput.Key.FloorDown)) SetLevel(Level - 1);
            if (GameInput.Down(GameInput.Key.Focus))
            {
                // A partner's moment on screen first (its notice's «Ver»), then what the partner holding the command does.
                if (SeeMoment != null && SeeMoment()) return;
                if (PartnerHere() != null && !HasCommand() && CanAct()) WatchPartner();
                else GoToSoldier();
            }
        }

        /// <summary>The detected tile clicked once (breaking concealment can't be undone: the first click only warns).</summary>
        string concealWarn;

        /// <summary>The jump last warned of (its soldier and tile), whose second click goes ahead (N2, cuadros 119 and 122).</summary>
        string jumpWarn, jumpToast;

        /// <summary>
        /// A way's jump (N2, Arturo 22/11, cuadros 119 and 122): the storeys it drops off where nothing else gets there this turn
        /// (Paths.FallAlong; Reach.Leapt) and the health it takes through armour, at least and at most (cuadro 189, Arturo 28/11:
        /// 1–2 off the first storey, 2–3 off the second, rolled as it falls; Paths.FallDamageAlong); `dies`, that it can kill
        /// (the most reaches its health). None, 0.
        /// </summary>
        (int storeys, int min, int max, bool dies) JumpOf(Unit u, List<Pos> path)
        {
            if (u == null || path == null || path.Count == 0) return (0, 0, 0, false);
            var storeys = Paths.FallAlong(State, u.Pos, path);
            var (min, max) = Paths.FallDamageAlong(State, u.Pos, path);
            return (storeys, min, max, storeys > 0 && max >= u.Hp);
        }

        /// <summary>
        /// The jump's words (Lore.JumpText): its note under the pointer, or the first click's question (`ask`; `touch`, the
        /// finger's), in the danger red when it can kill.
        /// </summary>
        string JumpWords((int storeys, int min, int max, bool dies) jump, Unit u, bool ask, bool touch) =>
            JumpLine(ask ? Lore.JumpText.Ask(jump.storeys, jump.min, jump.max, u.Hp, touch) : Lore.JumpText.Note(jump.storeys, jump.min, jump.max, u.Hp), jump.dies);

        /// <summary>
        /// Who closes to `u` the flight of stairs `tile` is on (cuadro 189, Arturo 28/11: its steps are tiles to stop on, and
        /// nobody passes anyone on it): someone the squad sees standing on a step between `tile` (a step, the flight's foot or
        /// its landing) and where `u` gets to on that flight (its own tile, or one of its reach), named as the log names them.
        /// Null: no flight there, `tile` within reach, nobody between, or nobody the squad sees.
        /// </summary>
        string StairClosedBy(Unit u, Pos tile)
        {
            Flight flight = null;
            if (Flights.LongFlightAt(State, tile) is FlightSpot on) flight = on.Flight;
            else
                foreach (var d in Grid.Dirs4)
                {
                    // Its foot (the flight starts beside, on its storey) or its landing (it ends beside, a storey down).
                    foreach (var z in new[] { tile.Z, tile.Z - 1 })
                    {
                        var beside = new Pos { X = tile.X + d.X, Y = tile.Y + d.Y, Z = z };
                        if (z < 0 || !Grid.InBounds(State, beside.X, beside.Y) || !(Flights.LongFlightAt(State, beside) is FlightSpot near)) continue;
                        if (Same(Flights.FlightFoot(near.Flight), tile) || Same(Flights.FlightLanding(near.Flight), tile)) flight = near.Flight;
                    }
                    if (flight != null) break;
                }
            if (flight == null) return null;
            // Along it: its foot, its steps from the lowest, its landing.
            var line = new List<Pos> { Flights.FlightFoot(flight) };
            line.AddRange(flight.Tiles.Select(t => new Pos { X = t.X, Y = t.Y, Z = flight.Z }));
            line.Add(Flights.FlightLanding(flight));
            var at = line.FindIndex(p => Same(p, tile));
            var budget = Paths.MoveBudget(State, u);
            bool Reached(Pos p) => Same(p, u.Pos) || (reach.Cost.TryGetValue(Grid.NodeOf(State, p), out var cost) && cost <= budget);
            if (at < 0 || Reached(tile)) return null;
            for (var k = 1; k < line.Count - 1; k++)
            {
                var who = Grid.UnitAt(State, line[k]);
                if (who == null || !who.Alive || who.Id == u.Id || k == at) continue;
                if (who.Team != Teams.Xcom && !Visible(who)) continue;
                // Between the pointer's tile and one `u` gets to.
                var from = at < k ? Enumerable.Range(k + 1, line.Count - k - 1) : Enumerable.Range(0, k);
                if (from.Any(i => Reached(line[i]))) return who.Team == Teams.Alien ? OneOf(who) : who.Name;
            }
            return null;
        }

        /// <summary>The jump's line (Lore.JumpText): in the danger red when it kills (Arturo: «muy claro antes»).</summary>
        static string JumpLine(string line, bool dies) => dies ? $"<color=#ff6b5a>{line}</color>" : line;

        const string ConcealWarning = "Desde ahí os ven: se rompe la ocultación. Haz clic otra vez para mover.";
        /// <summary>The same, seen on the way there and not there (U28: Producto, 21/11; till Lore's words).</summary>
        const string ConcealWayWarning = "Por el camino os ven: se rompe la ocultación. Haz clic otra vez para mover.";

        /// <summary>
        /// A click on the map (game.ts clickTile): a target picked, or acted on if picked already; one of the squad picked
        /// (a partner's says whose); with something armed, it is done there; an enemy aimed at with the first attack that
        /// reaches it; a closed door or a box beside, opened; a tile of the reach, moved to (planned without the command;
        /// warned first where the squad would be seen).
        /// </summary>
        void Click(Vector2 screen)
        {
            var u = Unit();
            var body = BodyUnder(screen);
            var tile = hover;
            // Bajar armed (T24): a free tile of La Lata's is where it gets down; anywhere else backs out.
            if (AlightArmed())
            {
                if (tile != null && Rules.AlightTiles(State).Any(t => Same(t, tile))) SendAlight(tile);
                else CancelMode();
                return;
            }
            // Aiming: a click on one of the targets picks it; again, it acts.
            if (mode == Mode.Target && body != null && TargetOptions(modeAbility).Any(o => o.Unit.Id == body.Id))
            {
                if (targetId == body.Id) ConfirmTarget();
                else
                {
                    targetId = body.Id;
                    Refresh();
                }
                return;
            }
            // With an area armed, a soldier's tile is a place to throw at like any other (the preview warns «¡Aliado!»).
            if (body != null && body.Team == Teams.Xcom && mode != Mode.Tile)
            {
                // A turret is nobody's to pick.
                if (body.Automaton != null) return;
                if (Commands(body)) Pick(body.Id);
                else Toast($"{body.Name} es de la escuadra de {(body.Owner != null ? PlayerName(body.Owner) : "el otro jugador")}.");
                return;
            }
            if (!CanAct() || u == null || tile == null || Arriving()) return;
            var waiting = WaitingFor(u.Id);
            if (waiting != null)
            {
                Toast(waiting);
                return;
            }
            // Without the command a click plans a move instead of ordering it (#35); nothing is armed (#15).
            var planning = !HasCommand();
            // By hand: a click on what is marked does it, anywhere else backs out.
            if (HandArmed() != null)
            {
                // (A tent by any of its tiles: cuadro 188.)
                var at = HandArmed() == AbilityIds.Search ? SpotTile(tile) : tile;
                if (HandTiles().Any(t => Same(t, at))) ConfirmHand(at);
                else CancelMode();
                return;
            }
            if (mode == Mode.Tile)
            {
                ThrowAt(tile);
                return;
            }
            var enemy = body ?? Grid.UnitAt(State, tile);
            if (enemy != null && enemy.Team == Teams.Alien && Visible(enemy))
            {
                // Without the command nothing is armed to wait for it (Arturo, 5/11 #15).
                if (planning) return;
                // One of the dead the Golpe silencioso takes down, nothing else armed: the click arms it, and again (on its
                // tile as on its body) it strikes (Gameplay, 16/11: hidden, «es lo que el jugador quiere casi siempre»).
                var quietly = mode == Mode.Target && modeAbility == AbilityIds.Takedown;
                if ((mode == Mode.Move || quietly) && BarView(AbilityIds.Takedown)?.Enabled == true && TargetOptions(AbilityIds.Takedown).Any(o => o.Unit.Id == enemy.Id))
                {
                    if (quietly && targetId == enemy.Id) ConfirmTarget();
                    else EnterTarget(AbilityIds.Takedown, enemy.Id);
                    return;
                }
                var attack = AbilityTexts.PrimaryAttacks.FirstOrDefault(id => BarView(id)?.Enabled == true && TargetOptions(id).Any(o => o.Unit.Id == enemy.Id));
                if (attack != null) EnterTarget(attack, enemy.Id);
                else Toast("No puede atacar a ese enemigo desde aquí.");
                return;
            }
            // A click on the ground backs out of aiming, or of an armed self ability.
            if (mode == Mode.Target || mode == Mode.Self)
            {
                CancelMode();
                return;
            }
            // (A fallen comrade's body beside no longer opens the pack on a click (U12): a body is walked to as any tile and
            // searched only with Registrar, or its things taken in the pack (Arturo, 25/11, O5).)
            // A closed door beside the soldier: the click opens it, for free (playtest 13/10 #2). Furniture beside: it searches it (18/10 #29).
            // A boarded window beside, with the crowbar: the boards come off (02/11 A11).
            foreach (var id in new[] { AbilityIds.OpenDoor, AbilityIds.Search, AbilityIds.Pry })
            {
                // (A tent is searched by any of its tiles, at its mark's: cuadro 188.)
                var on = id == AbilityIds.Search ? SpotTile(tile) : tile;
                if (!HandTiles(id).Any(t => Same(t, on))) continue;
                // A body is walked to like any other tile (U9), searched only with Registrar or its key (Arturo, 25/11, O5:
                // «los cuerpos solo con el botón de registrar»).
                if (id == AbilityIds.Search && BodyLike(Looting.SearchSpot(State, on))) continue;
                var view = BarView(id);
                if (view?.Enabled == true) UseDoor(id, on);
                else if (view?.Reason != null) Toast(view.Reason);
                return;
            }
            var dest = tiles?.FirstOrDefault(t => Same(t.Pos, tile));
            if (dest == null || !reach.Cost.TryGetValue(Grid.NodeOf(State, tile), out var cost) || cost > Paths.MoveBudget(State, u)) return;
            if (planning)
            {
                TogglePlan(u, tile);
                return;
            }
            var key = $"{u.Id}|{tile.X},{tile.Y}";
            // A jump on the way (N2): asked first, always, the finger's second tap too (it says so on the first).
            var jump = JumpOf(u, Paths.BuildPath(State, u, reach, tile));
            if (jump.storeys > 0 && jumpWarn != key && !GameInput.Touch)
            {
                jumpWarn = key;
                jumpToast = JumpWords(jump, u, true, false);
                Toast(jumpToast);
                return;
            }
            if (jumpToast != null) Hud?.ClearToast(jumpToast);
            jumpToast = null;
            jumpWarn = null;
            // Seen there, or on the way (U28): asked once.
            var onWay = !dest.Detected ? NoticedOnWay(u, Paths.BuildPath(State, u, reach, tile)) : null;
            if ((dest.Detected || onWay != null) && concealWarn != key && !GameInput.Touch)
            {
                concealWarn = key;
                Toast(dest.Detected ? ConcealWarning : ConcealWayWarning);
                return;
            }
            // Answered: the question goes, not left under the «OCULTACIÓN ROTA» that follows (P4 of 15/11).
            if (concealWarn != null)
            {
                Hud?.ClearToast(ConcealWarning);
                Hud?.ClearToast(ConcealWayWarning);
            }
            concealWarn = null;
            Send(new MoveCommand { Unit = u.Id, To = tile });
        }

        /// <summary>
        /// The unit whose figure is under the pointer (BodyOf: upright, BodyLow to BodyHigh over its feet and BodyReach
        /// round), the nearest the camera if two are; else the one on the pointer's tile (the finger's: `onTile`). Measured in the
        /// world, so the same at any distance: 28 pixels round the chest went past the figure onto the tile behind it
        /// (straight up the screen, at the camera's first distance) and, further away, onto more of its neighbours, and a
        /// click there picked that one again instead of moving there (7/11, looking into Arturo's «no se puede mover en diagonal»).
        /// </summary>
        Unit BodyUnder(Vector2 screen, Pos onTile = null)
        {
            Unit best = null;
            var bestAlong = float.MaxValue;
            var ray = Rig.Camera.ScreenPointToRay(screen);
            foreach (var u in State.Units)
            {
                if (!u.Alive || (u.Team != Teams.Xcom && !Visible(u)) || Unfound(u)) continue;
                var w = FeetOf(u.Id);
                if (w == null) continue;
                if (RayToSegment(ray, w.Value + Vector3.up * BodyLow, w.Value + Vector3.up * BodyHigh, out var along) > BodyReach || along >= bestAlong) continue;
                bestAlong = along;
                best = u;
            }
            var tile = onTile ?? hover;
            if (best != null || tile == null) return best;
            return State.Units.FirstOrDefault(u => u.Alive && Same(u.Pos, tile) && (u.Team == Teams.Xcom || Visible(u)) && !Unfound(u));
        }

        /// <summary>A figure for the pointer, metres over its feet: from its shins to its neck, and BodyReach round (head and shoulders in).</summary>
        const float BodyLow = 0.2f;
        const float BodyHigh = 1.5f;
        const float BodyReach = 0.3f;

        /// <summary>How near a ray passes to a segment, metres, and how far along the ray that is.</summary>
        static float RayToSegment(Ray ray, Vector3 a, Vector3 b, out float along)
        {
            var u = ray.direction;
            var v = b - a;
            var w = ray.origin - a;
            var uv = Vector3.Dot(u, v);
            var vv = Vector3.Dot(v, v);
            var uw = Vector3.Dot(u, w);
            var vw = Vector3.Dot(v, w);
            var den = vv - uv * uv;
            var s = den > 1e-6f ? Mathf.Clamp01((vw - uv * uw) / den) : 0;
            along = Mathf.Max(0, Vector3.Dot(a + v * s - ray.origin, u));
            var near = ray.origin + u * along;
            s = Mathf.Clamp01(Vector3.Dot(near - a, v) / vv);
            return Vector3.Distance(near, a + v * s);
        }

        /// <summary>
        /// What the pointer's tile shows (game.ts updateHover): moving, on a tile the picked one can end its move on, the
        /// way there, a ring in the band's colour (red where it would be noticed) and the cover there; on no other tile a
        /// ring (Ana, Arturo 01/11 #1); aiming, throwing or by hand, their own marks (Orders: ShowArmed).
        /// </summary>
        void ShowWay()
        {
            // The rucksacks over a body or a car go unless the pointer or Registrar puts them back (below; ShowArmed): the
            // tags over the map made again once, after.
            searchNext = null;
            ShowWayMarks();
            // Shift held: everything to search instead (U11). Else what the picked one searches from where it stands, with
            // no pointer (U14), and what the pointer marks besides.
            // The rooms still to search too, with Mayús (U18); made again with the marks.
            ShowRooms(lootAll);
            if (lootAll)
            {
                ShowSearchMarks(AllToSearch());
                return;
            }
            var marks = BesideToSearch();
            foreach (var m in searchNext ?? new List<(Pos at, bool lit)>())
                if (!marks.Any(b => Same(b.at, m.at))) marks.Add(m);
            ShowSearchMarks(marks);
        }

        void ShowWayMarks()
        {
            Overlay?.ShowPath(State, null, null);
            Overlay?.ShowCover(State, null);
            // The pointer's ring only on a tile the picked one can walk to (below; #1: it went on every tile, as the web's).
            Overlay?.ShowHover(State, null, MoveOverlay.WalkRing);
            AimMarks?.ShowCharges(null, null, false);
            ShowVision();
            ShowArmed();
            // At night, a lit tile says what the light does there and how long it lasts (#50); over one of the dead, whom
            // it sees and where it goes next (21/10 #11). A move, a door or a box beside say theirs instead (below).
            var hovered = hover != null ? Grid.UnitAt(Shown, hover) : null;
            // Over Mordido's bitten, found (U23): their count in words (Lore's), as the flag can't take the pointer.
            var biteNote = hovered != null && BiteLeft(Shown, hovered) is int left && !Unfound(hovered) ? Lore.BiteText.Countdown(left) : null;
            Note(hover, hover != null && Burning.At(Shown, hover) ? $"Fuego: quita {Content.Flames.Damage} de salud al pisarlo, y {Content.Flames.Damage} más al empezar el turno en él" : null, Shown.Mission.Night == true && hover != null && Los.IsLit(Shown, hover) ? Lore.LitNote(LightTurns(hover)) : null, BreakableNote(hover), IntentNote(hovered), biteNote);
            // The pointer on El Toro: whom his charge reaches from there (H6).
            if (hovered != null && hovered.Id == Shown.Mission?.Boss) ShowBossCharges(hovered);
            if (AlightArmed())
            {
                ShowAlight();
                return;
            }
            if (mode == Mode.Tile) ThrowNote();
            if (mode == Mode.Target) AimLitNote();
            if (mode != Mode.Move) return;
            var u = Unit();
            if (u != null && hover != null && CanAct() && Commands(u))
            {
                // A closed door beside the soldier: the click opens it, for free. The door outlined and its icon over it, as
                // a body (Arturo, 7/11); words only for the finger.
                if (HandTiles(AbilityIds.OpenDoor).Any(t => Same(t, hover)))
                {
                    searchNext = new List<(Pos, bool)> { (hover, true) };
                    if (GameInput.Touch) Note(hover, HudText.Touch.Door);
                    return;
                }
                // La llave's armoury door, locked, to one without the key (U22): why, wherever the door has been seen (Lore's
                // words); beside it, outlined and its icon greyed as well. With the key it is a door as any (above).
                if (LockedSeen(hover) && Looting.KeyOf(u) == null)
                {
                    if (hover.Z == u.Pos.Z && Math.Max(Math.Abs(hover.X - u.Pos.X), Math.Abs(hover.Y - u.Pos.Y)) == 1 && Looting.ReachesToSearch(State, u.Pos, hover))
                        searchNext = new List<(Pos, bool)> { (hover, false) };
                    Note(hover, Lore.KeyText.Locked);
                    return;
                }
                // A boarded window or door beside one with the crowbar (02/11 A11): a click takes the boards off.
                if (Abilities.AbilitiesOf(u).Contains(AbilityIds.Pry) && HandTiles(AbilityIds.Pry).Any(t => Same(t, hover)))
                {
                    var stop = Abilities.AbilityBlocker(State, u, AbilityIds.Pry);
                    var what = Abilities.Boards(State, hover) == DecorKinds.DoorBoards ? "Puerta tapiada" : "Ventana tapiada";
                    // The boards outlined and the crowbar over them, greyed if it can't now (Arturo, 7/11); why, in words.
                    searchNext = new List<(Pos, bool)> { (hover, stop == null) };
                    if (stop == null && !GameInput.Touch) return;
                    Note(hover, stop != null ? $"{what} · {stop.TrimEnd('.').ToLowerInvariant()}" : GameInput.Touch ? HudText.Touch.Boards(what) : $"{what} · clic: quitar las tablas");
                    return;
                }
                // (A fallen comrade's body is a tile like any other under the pointer: its things are taken in the pack, Arturo
                // 25/11, O5.)
                // A box the squad has seen: its name, and whether it can be opened from here (docs/FASE8.md §B).
                // (A tent under the pointer, by any of its tiles: its mark's, where it is searched; cuadro 188.)
                var spotAt = SpotTile(hover);
                var decor = HasSpots ? Looting.SearchSpot(State, spotAt) : null;
                // A body only where a click searches it (U9, Arturo 18/11): from further, beside it without the means, or
                // searched, its tile is a tile like any other (the way there, its ring and its cover; below). And only once
                // the figure is there, not while it still walks to it (Producto, 18/11). A police station's dead officer the
                // same (U15: on the floor, its tile walked on).
                // (Arturo, 25/11, O5: never a body now, beside or not: «no quiero que los cuerpos se seleccionen por encima del
                // movimiento, los cuerpos solo con el botón de registrar»; the way there, its ring and its cover, below.)
                if (BodyLike(decor)) decor = null;
                // A body or a car's boot: the thing itself outlined and a rucksack over it, no frame on the tile and no
                // words (Arturo, 5/11 #12); lit where a click searches it. Searched, nothing.
                if (decor != null && IsBodyOrBoot(decor))
                {
                    if (Looting.WasSearched(State, hover)) return;
                    var reach = SearchesAt(u, hover);
                    searchNext = new List<(Pos, bool)> { (hover, reach) };
                    // With the finger the first tap only points: what the second does, said (Lore, 7/11).
                    // Its verb as Lore has it (Producto, 18/11, U15): «toca otra vez: abrir» a boot, «registrar» a body.
                    if (GameInput.Touch && reach) Note(hover, HudText.Touch.Open(Capitalize(SpotName(decor, "el cuerpo")), SearchVerb(decor)));
                    return;
                }
                if (decor != null)
                {
                    var name = Capitalize(Lore.SearchSpots.TryGetValue(decor, out var spot) ? spot.Name : "la caja");
                    // A body is searched, the rest opened (Arturo, 02/11 A9, A13).
                    var body = decor == Looting.Body;
                    if (Looting.WasSearched(State, spotAt))
                    {
                        // A piece searched (G19): no mark and no words, as one empty from the start (Producto, 18/11, U15).
                        if (IsPiece(decor)) return;
                        // Agreeing with what it is (Lore's Masculine): «El maletero · ya está abierto» (0.11.5).
                        Note(hover, body ? $"{name} · ya está registrado" : $"{name} · ya está {(spot != null && spot.Masculine ? "abierto" : "abierta")}");
                        return;
                    }
                    var near = HandTiles(AbilityIds.Search).Any(t => Same(t, spotAt));
                    var blocked = near ? Abilities.AbilityBlocker(State, u, AbilityIds.Search) : null;
                    // (A piece by Lore's title: «Abrir las taquillas», «Registrar el armero».)
                    var verb = SearchVerb(decor);
                    // The box or the furniture outlined and the rucksack over it, lit where a click opens it (Arturo, 7/11:
                    // not a tile on the floor); words only for why not and for the finger.
                    searchNext = new List<(Pos, bool)> { (spotAt, near && blocked == null) };
                    // Who would hear it, the squad hidden (R16 of Red: Saqueadores' stash guard turns to it): said under it.
                    var hearing = near && blocked == null ? HeardLine(HearSearch(u, spotAt)) : null;
                    if (blocked != null) Note(hover, $"{name} · {blocked.TrimEnd('.').ToLowerInvariant()}");
                    else if (GameInput.Touch && near) Note(hover, HudText.Touch.Open(name, verb), hearing);
                    else if (hearing != null) Note(hover, $"{name} · {char.ToLowerInvariant(hearing[0])}{hearing.Substring(1)}");
                    return;
                }
            }
            var dest = u != null && hover != null ? tiles?.FirstOrDefault(t => Same(t.Pos, hover)) : null;
            var enemy = hover != null ? Grid.UnitAt(State, hover) : null;
            if (enemy != null && (enemy.Team != Teams.Alien || !Visible(enemy))) enemy = null;
            // A flight someone on a step closes (cuadro 189: nobody passes anyone on it): who, under the pointer (Lore's words).
            if (dest == null && enemy == null && u != null && hover != null && reach != null && CanAct() && Commands(u) && StairClosedBy(u, hover) is string closer) Note(hover, Lore.StairText.Closed(closer));
            if (enemy != null || u == null || dest == null) return;
            var path = Paths.BuildPath(State, u, reach, hover);
            Overlay?.ShowPath(State, u.Pos, path, dest.Dash, Planning);
            // Where on it an enemy in sight would react (T20, Gameplay's Rules.ReactionsAlong): marked before moving. And the
            // first step where one would notice it, the squad hidden (U28): the same mark, with the line to who.
            var onWay = !Planning && !dest.Detected ? NoticedOnWay(u, path) : null;
            if (Overlay != null && path != null && !Planning)
            {
                var marks = Rules.ReactionsAlong(State, u, path).Select(r => (r.Tile, UnitById(State, r.Unit)?.Pos)).ToList();
                if (onWay.HasValue && !marks.Any(m => Same(m.Item1, onWay.Value.step))) marks.Add((onWay.Value.step, onWay.Value.by.Pos));
                Overlay.ShowReactions(State, marks);
            }
            Overlay?.ShowCover(State, CoverMatters() ? hover : null);
            // A jump that kills, in the noticed ring's red too (N2).
            var jump = Planning ? (storeys: 0, min: 0, max: 0, dies: false) : JumpOf(u, path);
            Overlay?.ShowHover(State, hover, Planning ? MoveOverlay.PlanRing : dest.Detected || onWay != null || jump.dies ? MoveOverlay.NoticedRing : dest.Dash ? MoveOverlay.DashRing : MoveOverlay.WalkRing);
            // Into El Toro's line, his charge drawn to it before one stands there (Gameplay, 16/11).
            var charged = ChargeLineTo(u, hover);
            // Running, a door or a window is heard (docs/FASE2.md): an icon under the destination, no words (Ana, 7/11 #3); the
            // fire it goes through; and at night, whether it ends in the light.
            // With the finger, the second tap: what it does (Lore, 7/11).
            var again = !GameInput.Touch ? null : Planning ? HudText.Touch.AgainPlan : jump.storeys > 0 ? null : dest.Detected ? HudText.Touch.Concealed : onWay != null ? HudText.Touch.ConcealedWay : HudText.Touch.AgainMove;
            // The jump (N2): its cost, and with the finger what the second tap does (Lore.JumpText).
            var jumpLine = jump.storeys == 0 ? null : JumpWords(jump, u, GameInput.Touch, true);
            var heard = path != null && AbilityTexts.MoveNoise(State, u, path, dest.Run) != null;
            // Into the hidden squad's extra: that it is lost if they are seen (Gameplay, 16/11).
            // Who would see it on the way (U28; Lore's words): «Por el camino os ve un Saqueador», «… os ve El Toro».
            var seenOnWay = onWay.HasValue ? $"Por el camino os ve {OneOf(onWay.Value.by)}" : null;
            NoteWith(hover, heard ? "noise" : null, jumpLine, BoardNote(u, hover), seenOnWay, charged ? HudText.Boss.InLine : null, dest.Dash ? HudText.Moves.Hidden : null, FireNote(path), LitNote(hover), again);
        }

        /// <summary>
        /// The fire on a way (Arturo, 01/11; Lore's words): each burning tile it steps on costs a point of health, and ending
        /// the turn on one another; none, nothing.
        /// </summary>
        string FireNote(List<Pos> path)
        {
            var burns = path?.Count(p => Burning.At(Shown, p)) ?? 0;
            if (burns == 0) return null;
            var line = $"Fuego en el camino: −{burns * Content.Flames.Damage} de salud";
            return Burning.At(Shown, path[path.Count - 1]) ? $"{line}, y −{Content.Flames.Damage} más si empieza el turno ahí" : line;
        }

        /// <summary>At night a tile in the light is seen from as far as by day (los.ts sightTo, detectionTo): the previews say so.</summary>
        string LitNote(Pos tile) => State.Mission.Night == true && tile != null && Los.IsLit(State, tile) ? "A la luz: os ven de lejos" : null;

        /// <summary>Aiming at night from a lit tile (where it strikes from, or where it stands): seen from far, said there instead of the pointer's line.</summary>
        void AimLitNote()
        {
            var u = Unit();
            var option = CurrentTarget();
            if (u == null || option == null || !CanAct()) return;
            var from = option.Tile ?? u.Pos;
            var lit = LitNote(from);
            if (lit != null) Note(from, lit);
        }

        /// <summary>The line on `tile`: its parts that say something, joined; none, no line.</summary>
        void Note(Pos tile, params string[] parts) => NoteWith(tile, null, parts);

        /// <summary>The tile's line with a drawn icon before it (`icon`: LineIcon's; null, none).</summary>
        void NoteWith(Pos tile, string icon, params string[] parts)
        {
            if (Hud == null) return;
            var text = string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
            var shown = tile != null && (text.Length > 0 || icon != null);
            // (Over a step, at its treads' height: cuadro 189.)
            Hud.SetNote(shown ? Board.WayPoint(Shown, tile, 0.15f * Board.Tile) : (Vector3?)null, text, icon);
        }

        static string Capitalize(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>The turns left of the light on `p` (a flare's, a fire's); none for a street lamp, which never goes out.</summary>
        int? LightTurns(Pos p)
        {
            var s = Shown;
            var node = Grid.NodeOf(s, p);
            int? lasting = null;
            foreach (var l in s.Lights ?? new List<Bastion.Engine.Light>())
            {
                if (!(l.Tiles != null ? l.Tiles.Contains(node) : Grid.Distance(l.Tile, p) <= l.Radius)) continue;
                if (l.Turns == null) return null;
                lasting = Math.Max(lasting ?? 0, l.Turns.Value);
            }
            return lasting;
        }

        /// <summary>
        /// Over one of the dead under the pointer: whom it sees and where it goes next (playtest 21/10 #11; ai.ts
        /// takeZombieTurn). The Chillón screams and keeps away: only whom it sees.
        /// </summary>
        string IntentNote(Unit a)
        {
            var v = Shown;
            if (a == null || !a.Alive || a.Team != Teams.Alien || !Content.Templates[a.Template].Undead || !Visible(a) || v.Concealed || v.Outcome != null) return null;
            var seen = Grid.Combatants(v, Teams.Xcom).Where(u => Los.CanSee(v, a, u)).Select(u => !string.IsNullOrEmpty(u.Nickname) ? $"«{u.Nickname}»" : u.Name).ToList();
            var who = seen.Count > 1 ? $"{string.Join(", ", seen.Take(seen.Count - 1))} y {seen[seen.Count - 1]}" : seen.FirstOrDefault();
            if (Abilities.AbilitiesOf(a).Contains(AbilityIds.Mindspin)) return who != null ? $"Ve a {who}" : null;
            if (who != null) return $"Ve a {who}: va a por {(seen.Count == 1 ? "ese soldado" : "el más cercano")}";
            if (v.Mission.Siege != null) return "No os ve: va a por el soldado más cercano";
            return a.Heard != null ? "No os ve: va al último ruido que oyó" : "No os ve: deambula";
        }

        /// <summary>A live unit's feet: its body's (BodyOf), or the middle of its tile.</summary>
        /// <summary>
        /// Each figure's top over its feet (m): the highest its head has stood, between 1.2 and 2.4.
        /// </summary>
        readonly Dictionary<string, float> tops = new Dictionary<string, float>();

        /// <summary>
        /// Where a unit's flag hangs: over its feet, at its top and a little more. 0.10.1's hangs from the figure's root
        /// (unitViews.ts: rig.top + 0.45), so it never moves with the body; hung from the head bone, a figure turning
        /// about in the fog swung it round and round (Ana, 28/10: «la barra de vida gira»).
        /// </summary>
        Vector3? FlagAt(string id)
        {
            if (FeetOf(id) is not Vector3 feet) return null;
            // Cut away with its storey (Arte, 16/11: a soldier upstairs while the ground floor is in view, the flag in the
            // black): the flag goes with the figure, frame by frame as the cutaway does.
            if (Bastion.Client.Map.Cutaway.Current is { } cut && Shown.Units.FirstOrDefault(x => x.Id == id) is Unit u && cut.Hides(u.Pos)) return null;
            var top = Figures.HeadOf(id) is Transform head ? Mathf.Clamp(head.position.y - feet.y, 1.2f, 2.4f) : 1.65f;
            if (tops.TryGetValue(id, out var was) && was >= top) top = was;
            else tops[id] = top;
            return feet + Vector3.up * (top + 0.35f);
        }

        /// <summary>
        /// Whether the squad's cover is worth showing: always now, as it hides from the dead too (Arturo, 5/11 #4: behind low
        /// cover they see and notice at 3/4 of their range, behind high at half; Los.CoverShare). It showed only once one
        /// that shoots had been seen (Arturo, 28/10; Ana: «si no hay enemigos con pistolas…»).
        /// </summary>
        bool CoverMatters() => true;

        /// <summary>Whether `u` has an attack from afar (a gun, a turret's), not only bites and blows.</summary>
        static bool Shoots(Unit u) =>
            Content.Templates.TryGetValue(u.Template, out var t) && t.Abilities.Any(a => Content.IsAttack(a) && Content.Abilities[a].Target == AbilityTargets.Enemy);

        Vector3? FeetOf(string id)
        {
            var u = id != null ? Shown.Units.FirstOrDefault(x => x.Id == id && x.Alive) : null;
            if (u == null) return null;
            return BodyOf?.Invoke(id) ?? Board.TileToWorld(Shown, u.Pos);
        }

        static bool Same(Pos a, Pos b)
        {
            if (a == null || b == null) return a == b;
            return a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        }
    }
}

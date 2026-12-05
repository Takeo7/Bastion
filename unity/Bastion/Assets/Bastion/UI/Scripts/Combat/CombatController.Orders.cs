using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Bastion.Net;
using UnityEngine;
using Grid = Bastion.Engine.Grid;

namespace Bastion.UI.Combat
{
    /// <summary>A target an ability can be aimed at (game.ts TargetOption): who, and for a blow the tile it is struck from.</summary>
    public sealed class TargetOption
    {
        public Unit Unit;
        public Pos Tile;
        public int Hit;
        /// <summary>What takes most off its odds (U1, 25/11: its icon by the % over it); null, nothing does.</summary>
        public Bastion.UI.Hud.ModView Worst;
    }

    public sealed partial class CombatController
    {
        /// <summary>
        /// What is armed (game.ts mode): moving; aiming an ability at someone (Target); an area to throw at, or something by
        /// hand on a tile beside (Tile); a self ability (Self), which the first press already uses (playtest 19/10 #17).
        /// </summary>
        enum Mode { Move, Target, Tile, Self }

        Mode mode = Mode.Move;

        /// <summary>Something is armed to aim (an attack, a support ability, something by hand): not a throw, which waits for the pointer.</summary>
        public bool Armed => mode == Mode.Target || HandArmed() != null || AlightArmed();

        /// <summary>What is armed and open, for the lab's log.</summary>
        public string LabState() => $"{(Unit() is Unit me ? $"{me.Id} acciones {me.Ap}, movimiento {Bastion.UI.Hud.HudText.Moves.Tiles(Paths.MoveBudget(State, me))} de {Bastion.UI.Hud.HudText.Moves.Tiles(Paths.FullMoves(State, me))} en {me.Pos.X}/{me.Pos.Y}, " : "")}cobertura {(CoverMatters() ? "sí" : "no")} (disparan: {string.Join(" ", Shown.Units.Where(u => u.Alive && u.Team == Teams.Alien && Shoots(u)).Select(u => u.Template + (Visible(u) ? "*" : "")).Distinct())}), modo {mode} {modeAbility ?? "-"}, blanco {targetId ?? "-"}, menú de la barra {(Hud != null && Hud.AbilityMenuOpen ? "abierto" : "cerrado")}, menú {(Hud != null && Hud.MenuOpen ? "abierto" : "cerrado")}; barra: {string.Join(" ", BarKeys().Select(v => $"{v.Id}{(v.Menu != null ? "<" + v.Menu : "")}{(v.Enabled ? "" : "(off)")}"))}";
        string modeAbility;
        string targetId;
        /// <summary>By hand: the tile picked among those within reach (the pointer, Tab or a click).</summary>
        Pos handPick;

        /// <summary>The marks of what is armed; made with the controller's.</summary>
        public AimOverlay AimMarks;

        /// <summary>«Terminar turno» pressed once with soldiers that can still act: a second press ends it, until this time.</summary>
        float endArmedUntil = -1;
        bool EndArmed => Time.time < endArmedUntil;

        /// <summary>«Evacuar» pressed once: the second asks, until this time; the soldier it is for.</summary>
        float evacArmedUntil = -1;
        string evacArmed;
        /// <summary>The note the first press of «Evacuar» left, until the second.</summary>
        string evacQuestion;

        /// <summary>The partner's last soldier moved, for «Ver» (game.ts partnerLast); the game sets it from the events.</summary>
        public string PartnerLast;

        /// <summary>Why an order cannot go out yet: the partner holds the command.</summary>
        string CommandLock() => $"Tiene el mando {PlayerName(State.Command)}: puedes planear, pero no dar la orden.";

        /// <summary>The confirm button's text while planning; null with the command.</summary>
        string LockLabel() => HasCommand() ? null : $"MANDO: {PlayerName(State.Command).ToUpperInvariant()}";

        /// <summary>What is armed, checked against the latest state (game.ts refreshInteractive): gone if it no longer can be.</summary>
        void CheckMode()
        {
            // The turn or the command gone, nothing stays armed for later (Arturo, 5/11 #15).
            if (mode != Mode.Move && (!CanAct() || !HasCommand())) CancelModeSilently();
            if (mode == Mode.Target && CurrentTarget() == null) CancelModeSilently();
            if (mode == Mode.Tile || mode == Mode.Self)
            {
                var u = Unit();
                if (u == null || !CanAct() || Abilities.AbilityBlocker(State, u, modeAbility) != null) CancelModeSilently();
            }
        }

        void CancelModeSilently()
        {
            concealWarn = null;
            mode = Mode.Move;
            modeAbility = null;
            targetId = null;
            handPick = null;
            alightArmed = false;
            alightPick = null;
        }

        void CancelMode()
        {
            CancelModeSilently();
            Refresh();
        }

        // ------------------------------------------------------- targets

        /// <summary>Valid targets for a targeted ability, best first (game.ts targetOptions).</summary>
        /// <summary>
        /// An odds' term as the aim's panel shows it (U1, 25/11): its icon by the engine's label (Aim.PreviewShot's), how far
        /// for the reach's, and the target's defence the right way round: a target with less than none adds, and said so
        /// («Defensa +11» read as its own defence; A3).
        /// </summary>
        static Bastion.UI.Hud.ModView OddsMod(Modifier m, ShotPreview shot, Unit target, bool crit)
        {
            var v = new Bastion.UI.Hud.ModView { Label = crit ? CritLabel(target, m.Label) : m.Label, Value = m.Value, Icon = OddsIcon(m.Label, crit) };
            if (!crit && m.Label == "Alcance")
            {
                v.Note = Bastion.UI.Hud.HudText.Shot.Tiles(shot.Tiles);
                v.About = Bastion.UI.Hud.HudText.Shot.TilesLong(shot.Tiles);
            }
            // What covers it (Gameplay's P5: «Cobertura alta −40» and the shelf it is).
            if (!crit && m.Label.StartsWith("Cobertura")) v.Note = Bastion.UI.Hud.HudText.Shot.CoverPiece(shot.CoverPiece);
            if (!crit && m.Label == "Esquiva" && m.Value > 0) v.Label = Bastion.UI.Hud.HudText.Shot.WeakDefense;
            return v;
        }

        /// <summary>The term that takes most off a shot's odds, if one does (U1: by the other targets' %).</summary>
        static Bastion.UI.Hud.ModView WorstOf(ShotPreview shot, Unit target) =>
            shot?.Mods.Where(m => m.Value < 0).OrderBy(m => m.Value).Select(m => OddsMod(m, shot, target, false)).FirstOrDefault();

        /// <summary>An odds' term's icon (HudIcons' «aim:…», Arte's), by Aim.PreviewShot's label (U1).</summary>
        static string OddsIcon(string label, bool crit)
        {
            switch (label)
            {
                case "Puntería":
                case "Base":
                    return "aim:soldier";
                case "Arma":
                case "Arma cuerpo a cuerpo":
                case "Gastada":
                case "Culata":
                    return "aim:weapon";
                case "Mira": return "aim:scope";
                case "Alcance":
                case "Visión de escuadra":
                    return "aim:range";
                case "Quemarropa": return "aim:close";
                case "Ventaja de altura": return "aim:height";
                case "Cobertura baja": return "aim:coverLow";
                case "Cobertura alta": return "aim:coverHigh";
                case "Humo": return "aim:smoke";
                case "Esquiva":
                case "Puesto fijo":
                case "Parapeto":
                case "Cubriéndose":
                case "Tumbado":
                case "Atendido":
                case "Reflejos":
                    return "aim:defense";
                case "Flanqueo": return "aim:flank";
                case "Codo con codo":
                case "Fuego cruzado":
                    return "aim:partner";
                case "Habilidad":
                case "Golpe certero":
                case "Tiro":
                case "Cuerpo a cuerpo":
                case "Pistolero":
                case "Gatillo fino":
                case "Tejado":
                    return "aim:skill";
                // (Each its own, cuadro 158: they shared «lo demás».)
                case "Marcado": return "aim:marked";
                case "Mala racha": return "aim:luck";
                case "Desorientación": return "aim:dizzy";
                case "Supresión": return "aim:suppress";
                case "Fuego de reacción": return "aim:reaction";
                // N18 (0.14.27): the weapon's level («Buena», «Rara») and a unique's own («El Carnicero»), the weapon's.
                default: return Tiers.Names.Contains(label) || Uniques.Defs.Values.Any(d => d.Name == label) ? "aim:weapon" : "aim:other";
            }
        }

        List<TargetOption> TargetOptions(string ability)
        {
            var u = Unit();
            if (u == null || ability == null) return new List<TargetOption>();
            var s = State;
            var def = Content.Abilities[ability];
            // Golpe silencioso (Gameplay, 16/11): not an attack, no roll; those it kills for sure, from where it stands.
            if (ability == AbilityIds.Takedown)
                return Abilities.TakedownTargets(s, u).Select(t => new TargetOption { Unit = t, Hit = 100 }).ToList();
            if (def.Target == AbilityTargets.Melee && Content.IsAttack(ability))
                return Abilities.MeleeTargets(s, u, ability)
                    .Select(o =>
                    {
                        var p = Aim.PreviewShot(s, u, o.Target, new ShotOptions { Ability = ability, From = o.Tile });
                        return new TargetOption { Unit = o.Target, Tile = o.Tile, Hit = p?.Hit ?? 0, Worst = WorstOf(p, o.Target) };
                    })
                    .OrderByDescending(o => o.Hit).ToList();
            if (def.Target == AbilityTargets.Enemy && Content.IsAttack(ability))
                return VisibleShots(u, ability).Select(x => new TargetOption { Unit = x.t, Hit = x.shot.Hit, Worst = WorstOf(x.shot, x.t) }).OrderByDescending(o => o.Hit).ToList();
            if (def.Target == AbilityTargets.Enemy) return Abilities.AbilityTargets(s, u, ability).Where(Visible).Select(t => new TargetOption { Unit = t }).ToList();
            if (def.Target == AbilityTargets.Ally)
                return Abilities.AbilityTargets(s, u, ability).OrderBy(a => (double)a.Hp / a.MaxHp).Select(t => new TargetOption { Unit = t }).ToList();
            return new List<TargetOption>();
        }

        /// <summary>
        /// Whether `ability` has a target now: TargetOptions' list, not made (the bar: it only asks whether there is one, and
        /// the list works out the odds of a shot at each, 7/11).
        /// </summary>
        bool HasTargets(string ability)
        {
            var u = Unit();
            if (u == null || ability == null) return false;
            var s = State;
            var def = Content.Abilities[ability];
            if (ability == AbilityIds.Takedown) return Abilities.TakedownTargets(s, u).Count > 0;
            // Abilities.MeleeTargets with the reach before the sight: it walks every soldier's line to every enemy on the map
            // first, and only those beside count (7/11).
            if (def.Target == AbilityTargets.Melee && Content.IsAttack(ability))
                return s.Units.Any(t => t.Alive && Content.HostileTo(u, t) && !t.Captive && Aim.InReachOf(s, u, u.Pos, t.Pos) && Aim.TeamSees(s, u.Team, t));
            if (def.Target == AbilityTargets.Enemy && Content.IsAttack(ability)) return VisibleShots(u, ability, true).Count > 0;
            // Supresión aims as Disparar (Abilities.AbilityTargets).
            if (def.Target == AbilityTargets.Enemy && ability == AbilityIds.Suppression) return VisibleShots(u, AbilityIds.Shoot, true).Count > 0;
            if (def.Target == AbilityTargets.Enemy) return Abilities.AbilityTargets(s, u, ability).Any(Visible);
            if (def.Target == AbilityTargets.Ally) return Abilities.AbilityTargets(s, u, ability).Count > 0;
            return false;
        }

        /// <summary>
        /// Abilities.RangedTargets(State, u, ability) among those in sight (Visible), in its order, with the shot at each: the
        /// shot worked out only for those. The engine's works one out for every enemy on the map, in sight or not, and the
        /// bar asks for each key: 13–47 ms a refresh with eighty of the dead in a city (Red and Arte, 7/11). `first`: the
        /// first one only (whether there is any).
        /// </summary>
        List<(Unit t, ShotPreview shot)> VisibleShots(Unit u, string ability, bool first = false)
        {
            var s = State;
            var list = new List<(Unit, ShotPreview)>();
            foreach (var t in s.Units)
            {
                if (!t.Alive || !Content.HostileTo(u, t) || t.Captive || !Visible(t)) continue;
                var shot = Aim.PreviewShot(s, u, t, new ShotOptions { Ability = ability });
                if (shot == null) continue;
                list.Add((t, shot));
                if (first) break;
            }
            return list;
        }

        TargetOption CurrentTarget() => mode == Mode.Target ? TargetOptions(modeAbility).FirstOrDefault(o => o.Unit.Id == targetId) : null;

        void EnterTarget(string ability, string id = null)
        {
            var list = TargetOptions(ability);
            if (list.Count == 0)
            {
                Toast(Content.Abilities[ability].Target == AbilityTargets.Ally ? "No hay aliados válidos." : "No hay enemigos a su alcance.");
                return;
            }
            mode = Mode.Target;
            modeAbility = ability;
            targetId = id != null && list.Any(t => t.Unit.Id == id) ? id : list[0].Unit.Id;
            FocusTarget();
            Refresh();
        }

        /// <summary>An ability aimed at `target` (if it is one of its targets), as if picked: for a capture.</summary>
        public void ArmAt(string ability, string target) => EnterTarget(ability, target);

        void CycleTarget(int dir)
        {
            if (HandArmed() != null)
            {
                CycleHand(dir);
                return;
            }
            if (mode != Mode.Target) return;
            var list = TargetOptions(modeAbility);
            if (list.Count == 0) return;
            var i = list.FindIndex(t => t.Unit.Id == targetId);
            targetId = list[(i + dir + list.Count) % list.Count].Unit.Id;
            FocusTarget();
            Refresh();
        }

        /// <summary>Another target's odds clicked over its flag (Arturo, 5/11 #11): aimed at, over the shoulder too.</summary>
        void PickTarget(string id)
        {
            if (mode != Mode.Target || id == targetId || !TargetOptions(modeAbility).Any(o => o.Unit.Id == id)) return;
            targetId = id;
            Debug.Log($"[hombro] objetivo {id} por su rótulo");
            Refresh();
        }

        /// <summary>The camera between the soldier and its target.</summary>
        void FocusTarget()
        {
            var u = Unit();
            var t = UnitById(State, targetId);
            if (u != null && t != null && Rig != null) Rig.Focus(Vector3.Lerp(Board.TileToWorld(State, u.Pos), Board.TileToWorld(State, t.Pos), 0.5f));
        }

        void ConfirmTarget()
        {
            if (mode == Mode.Self)
            {
                ConfirmSelf();
                return;
            }
            // The armed panel's button for Registrar or a door (playtest 13/10 #11).
            if (HandArmed() != null)
            {
                ConfirmHand(HandTarget());
                return;
            }
            var u = Unit();
            if (u == null || mode != Mode.Target || targetId == null) return;
            // Without the command, aiming only shows the odds.
            if (!HasCommand())
            {
                Toast(CommandLock());
                return;
            }
            Send(new AbilityCommand { Unit = u.Id, Ability = modeAbility, Target = targetId });
            CancelMode();
        }

        /// <summary>A key of the bar, or a choice of one of its menus (game.ts useAbility).</summary>
        void UseAbility(string id)
        {
            if (id == AbilityIds.Alight)
            {
                UseAlight();
                return;
            }
            if (id == "passCommand")
            {
                PassCommand();
                return;
            }
            if (id == "evac" || id == "evacAccept" || id == "evacRefuse")
            {
                UseEvac(id);
                return;
            }
            if (id == "abandon" || id == "abandonAccept" || id == "abandonRefuse")
            {
                var call = State.AbandonCall;
                if (id != "abandon" && call != null && call.By != MySlot && State.Outcome == null) Send(new AbandonAnswerMessage { Accept = id == "abandonAccept" });
                return;
            }
            var u = Unit();
            // Only in one's own turn and with the command: out of it a key neither arms nor waits for it (Arturo, 5/11 #15).
            if (u == null || !CanAct() || !HasCommand() || AbilityTexts.IsMenu(id)) return;
            var view = BarView(id);
            if (view == null || !view.Enabled)
            {
                if (view?.Reason != null) Toast(view.Reason);
                return;
            }
            switch (Content.Abilities[id].Target)
            {
                case AbilityTargets.Enemy:
                case AbilityTargets.Melee:
                case AbilityTargets.Ally:
                case AbilityTargets.Corpse:
                    if (mode == Mode.Target && modeAbility == id) ConfirmTarget();
                    else EnterTarget(id);
                    return;
                case AbilityTargets.Tile:
                    // By hand (Registrar, a door): armed on the tiles beside the soldier; a single door is opened or closed at once.
                    if (AbilityTexts.Hand.Contains(id))
                    {
                        var hand = HandTiles(id);
                        if (HandArmed() == id) ConfirmHand(HandTarget());
                        // (Dejar, U25: an action, never at once on its only tile; armed, its tile shown first.)
                        else if (hand.Count == 1 && id != AbilityIds.SetDown) UseDoor(id, hand[0]);
                        else ArmHand(id);
                        return;
                    }
                    if (mode == Mode.Tile && modeAbility == id) CancelModeSilently();
                    else
                    {
                        mode = Mode.Tile;
                        modeAbility = id;
                        targetId = null;
                    }
                    Refresh();
                    return;
                case AbilityTargets.Self:
                    // The first press does it (playtest 19/10 #17): what it does is on the card, and there is nothing to aim.
                    mode = Mode.Self;
                    modeAbility = id;
                    targetId = null;
                    ConfirmSelf();
                    return;
            }
        }

        void ConfirmSelf()
        {
            var u = Unit();
            if (u == null || mode != Mode.Self) return;
            if (!HasCommand())
            {
                Toast(CommandLock());
                CancelMode();
                return;
            }
            Send(new AbilityCommand { Unit = u.Id, Ability = modeAbility });
            CancelMode();
        }

        /// <summary>
        /// Space and Enter use what is armed: a self ability goes, an aimed one fires at its target, a throw lands where the
        /// pointer is. With nothing armed, Space aims the first usable attack.
        /// </summary>
        void ConfirmOrAttack()
        {
            switch (mode)
            {
                case Mode.Self:
                    ConfirmSelf();
                    return;
                case Mode.Target:
                    ConfirmTarget();
                    return;
                case Mode.Tile:
                    if (HandArmed() != null) ConfirmHand(HandTarget());
                    else if (hover != null) ThrowAt(hover);
                    else Toast(Bastion.Client.GameInput.Touch ? Bastion.UI.Hud.HudText.Touch.ThrowWhere : "Señala con el ratón dónde lanzarla.");
                    return;
            }
            // Nothing armed: the first attack, only with the command (#15); not before the camera is on the soldier (N5).
            if (!CanAct() || !HasCommand() || Arriving()) return;
            var views = BarKeys();
            var usable = AbilityTexts.PrimaryAttacks.Select(id => views.FirstOrDefault(v => v.Id == id)).FirstOrDefault(v => v != null && v.Enabled);
            if (usable != null) UseAbility(usable.Id);
            else Toast(views.FirstOrDefault(v => v.Id == AbilityIds.Shoot)?.Reason ?? "No puede atacar ahora.");
        }

        /// <summary>A number key: a choice of the open menu, a key of the bar, or a menu opened (game.ts onKey).</summary>
        void NumberKey(int n)
        {
            // Out of one's turn or without the command, nothing (Arturo, 5/11 #15: the 3 armed Vigilar and waited); nor
            // while the camera goes to the soldier (N5).
            if (!CanAct() || !HasCommand() || Arriving()) return;
            if (Hud != null && Hud.AbilityMenuOpen)
            {
                Hud.PickMenu(n);
                return;
            }
            // The key showing that number: its place along the bar (Arturo, 18/11 T15), the calls after them having none.
            var bar = BarKeys();
            var keys = bar.Where(v => string.IsNullOrEmpty(v.Menu)).ToList();
            var number = n.ToString();
            var v = keys.FirstOrDefault(k => k.Hotkey == number || (k.Hotkey ?? "").StartsWith(number + " ·", System.StringComparison.Ordinal));
            if (v == null) return;
            if (v.Id.StartsWith("evac")) return;
            var options = bar.Where(o => o.Menu == v.Id).ToList();
            // (Registrar with only one of its two to do: that one at once, as a press on its key; note 11, 28/11.)
            if (v.Id == "menu:investigate" && options.Count(o => o.Enabled) == 1) options = options.Where(o => o.Enabled).ToList();
            if (options.Count > 1)
            {
                if (v.Enabled) Hud?.ToggleAbilityMenu(v.Id);
                else if (v.Reason != null) Toast(v.Reason);
            }
            else UseAbility(options.Count == 1 ? options[0].Id : v.Id);
        }

        /// <summary>Esc: a menu of the bar, then what is armed, then a pending «Terminar turno»; otherwise the game's menu.</summary>
        void Escape()
        {
            if (Hud != null && (Hud.CloseGear() || Hud.CloseAbilityMenu() || Hud.ClosePackMenu())) return;
            if (CloseMiniMap()) return;
            if (mode != Mode.Move || AlightArmed()) CancelMode();
            // (A detected tile's warning too: game.ts.)
            else if (EndArmed || concealWarn != null)
            {
                concealWarn = null;
                DisarmEndTurn();
            }
            else ToggleMenu();
        }

        // ------------------------------------------------------- areas

        /// <summary>Throws (or casts) the area armed at `tile`, or as far toward it as it reaches.</summary>
        void ThrowAt(Pos tile)
        {
            var u = Unit();
            if (u == null || mode != Mode.Tile || !CanAct()) return;
            if (!HasCommand())
            {
                Toast(CommandLock());
                return;
            }
            var centre = AbilityTexts.ThrowTile(u, modeAbility, tile);
            if (Abilities.CanTargetTile(State, u, modeAbility, centre))
            {
                Send(new AbilityCommand { Unit = u.Id, Ability = modeAbility, Tile = centre });
                CancelMode();
            }
            else Toast("La escuadra no ve esa zona.");
        }

        /// <summary>A click on a tile with an area or something by hand armed (game.ts clickTile).</summary>
        void ClickTile(Pos tile)
        {
            var u = Unit();
            if (!CanAct() || u == null) return;
            var waiting = WaitingFor(u.Id);
            if (waiting != null)
            {
                Toast(waiting);
                return;
            }
            // By hand: a click on what is marked does it, anywhere else backs out.
            if (HandArmed() != null)
            {
                if (HandTiles().Any(t => Same(t, tile))) ConfirmHand(tile);
                else CancelMode();
                return;
            }
            ThrowAt(tile);
        }

        // ------------------------------------------------------- by hand

        /// <summary>Registrar, or a door opened or closed (playtest 13/10 #2), armed on the tiles beside the soldier.</summary>
        string HandArmed() => mode == Mode.Tile && modeAbility != null && AbilityTexts.Hand.Contains(modeAbility) ? modeAbility : null;

        /// <summary>The tiles beside the soldier `id` works on: furniture to search, closed or open doors, boarded windows.</summary>
        List<Pos> HandTiles(string id = null)
        {
            id ??= HandArmed();
            var u = Unit();
            if (u == null || id == null) return new List<Pos>();
            if (id == AbilityIds.Pry) return Abilities.BoardedBeside(State, u.Pos);
            if (id == AbilityIds.SetDown) return Abilities.SetDownTiles(State, u);
            return id == AbilityIds.Search ? Looting.SearchableTiles(State, u) : Abilities.DoorTiles(State, u, id == AbilityIds.OpenDoor ? "door" : "doorOpen");
        }

        /// <summary>The tile the armed hand would act on: the one picked, else the first within reach.</summary>
        Pos HandTarget()
        {
            var list = HandTiles();
            return (handPick != null ? list.FirstOrDefault(t => Same(t, handPick)) : null) ?? list.FirstOrDefault();
        }

        /// <summary>For the labs: `id` armed by hand on what is beside, one thing too (its panel shown, as with two).</summary>
        public void LabArmHand(string id) => ArmHand(id);

        void ArmHand(string id, Pos tile = null)
        {
            mode = Mode.Tile;
            modeAbility = id;
            targetId = null;
            handPick = tile ?? HandTarget();
            Refresh();
        }

        void CycleHand(int dir)
        {
            var list = HandTiles();
            if (list.Count < 2) return;
            var current = HandTarget();
            var i = list.FindIndex(t => current != null && Same(t, current));
            handPick = list[(i + dir + list.Count) % list.Count];
            Refresh();
        }

        void ConfirmHand(Pos tile)
        {
            var u = Unit();
            var id = HandArmed();
            if (u == null || id == null || !CanAct()) return;
            if (!HasCommand())
            {
                Toast(CommandLock());
                return;
            }
            if (tile == null)
            {
                Toast(id == AbilityIds.SetDown ? Abilities.AbilityBlocker(State, u, id) : id == AbilityIds.Search ? "No hay nada que abrir ni registrar a tu lado." : id == AbilityIds.Pry ? "No hay ninguna ventana ni puerta tapiada a tu lado." : "No hay ninguna puerta a tu lado.");
                return;
            }
            // Heard by one unaware in sight (R16): asked once.
            if (id == AbilityIds.Search && HeldForNoise(u, tile)) return;
            Send(new AbilityCommand { Unit = u.Id, Ability = id, Tile = tile });
            CancelMode();
        }

        /// <summary>Whether the wounded set down on `tile` goes into La Lata at once (U25; the engine's rule: La Lata here, its zone).</summary>
        bool AboardIfSetDown(Pos tile) => tile != null && Rules.LaLataHere(State) && Abilities.InEvacZone(State, tile);

        /// <summary>By hand on `tile`, at once: a door opened or closed (free, and it can be undone).</summary>
        void UseDoor(string id, Pos tile)
        {
            var u = Unit();
            if (u == null || !CanAct()) return;
            if (!HasCommand())
            {
                Toast(CommandLock());
                return;
            }
            if (id == AbilityIds.Search && HeldForNoise(u, tile)) return;
            Send(new AbilityCommand { Unit = u.Id, Ability = id, Tile = tile });
            CancelMode();
        }

        // ------------------------------------------------------- marks

        /// <summary>
        /// The marks of what is armed (game.ts aim and updateHover): the target's ring (marked, an enemy picked to shoot or
        /// strike; a line to an ally); a throw's reach and its area where the pointer is; what the hand reaches.
        /// </summary>
        void ShowArmed()
        {
            Pose();
            if (AimMarks == null) return;
            AimMarks.Clear();
            var u = Unit();
            if (u == null) return;
            var hand = HandArmed();
            if (hand != null)
            {
                // The pointer on one of those within reach picks it. Each thing is outlined with its action's icon over it,
                // the one picked lit, no frame on its tile (Arturo, 5/11 #12 for bodies and boots; 7/11 for the rest).
                var list = HandTiles();
                // (A tent by any of its tiles: cuadro 188.)
                var pointed = hand == AbilityIds.Search ? SpotTile(hover) : hover;
                if (pointed != null && list.Any(t => Same(t, pointed))) handPick = pointed;
                var pick = HandTarget();
                // Dejar (U25): a frame on each free tile beside, white on the one picked; La Lata's in its green, where the
                // wounded goes in at once (Producto, 19/11: seen before confirming).
                if (hand == AbilityIds.SetDown)
                {
                    AimMarks.ShowSpots(State, list, pick, list.Where(t => AboardIfSetDown(t)).ToList());
                    return;
                }
                searchNext = list.Select(t => (t, Same(t, pick))).ToList();
                return;
            }
            if (mode == Mode.Tile)
            {
                AimMarks.ShowRange(State, u.Pos, Abilities.AbilityRange(u, modeAbility));
                if (hover == null) return;
                var centre = AbilityTexts.ThrowTile(u, modeAbility, hover);
                var area = Abilities.BlastTiles(State, modeAbility, centre, u);
                var allies = area.Where(t => Grid.UnitAt(State, t)?.Team == Teams.Xcom).ToList();
                AimMarks.ShowBlast(State, centre, area, Abilities.CanTargetTile(State, u, modeAbility, centre), allies, Abilities.BreachedWalls(State, modeAbility, centre, u), modeAbility == AbilityIds.Molotov);
                return;
            }
            var option = CurrentTarget();
            if (option == null) return;
            var friendly = Content.Abilities[modeAbility].Target == AbilityTargets.Ally;
            var attack = Content.IsAttack(modeAbility) && !friendly;
            var shot = attack ? Aim.PreviewShot(State, u, option.Unit, new ShotOptions { Ability = modeAbility, From = option.Tile }) : null;
            // Leaning out (U1, 25/11; Gameplay's P5): the tile it fires from, if not its own, and the line from there; and the
            // tile of what covers the target from it.
            var cover = shot?.CoverTile;
            AimMarks.ShowAim(State, shot?.Origin ?? u.Pos, option.Unit.Pos, friendly, attack, shot != null && shot.Peeked ? shot.Origin : null, cover);
        }

        /// <summary>
        /// Where a throw lands, its line (game.ts updateHover; docs/FASE7.md §4–5): «Se oye hasta 4 casillas · Ruido +0 dB · Rompe
        /// una pared · Hunde el suelo», what of it there is; none, the tile's own line stays.
        /// </summary>
        void ThrowNote()
        {
            var u = Unit();
            if (u == null || hover == null) return;
            var centre = AbilityTexts.ThrowTile(u, modeAbility, hover);
            var loud = Abilities.NoiseOf(State, u, modeAbility);
            var walls = Abilities.BreachedWalls(State, modeAbility, centre, u).Count;
            // A molotov burns on any floor it lands on since cuadro 120 (Burning.At by node; before, the ground only: 01/11 #10).
            var molotov = modeAbility == AbilityIds.Molotov;
            // Pointed past its reach, it falls short, where the line is: said (Arturo, 15/11, E3: the stone fell nearer than aimed).
            var parts = new[]
            {
                Same(centre, hover) ? null : Bastion.UI.Hud.HudText.Throw.Short,
                molotov ? $"Arde {Content.MolotovTurns} turnos" : null,
                loud > 0 ? $"Se oye hasta {AbilityTexts.HeardTiles(State, u, loud)}" : null,
                loud > 0 && AbilityTexts.MeterRise(State, u, loud) is string rise ? $"Ruido {rise}" : null,
                walls == 0 ? null : walls == 1 ? "Rompe una pared" : $"Rompe {walls} paredes",
                Abilities.BreaksFloor(State, modeAbility, centre) ? "Hunde el suelo" : null,
                // The floor it lands on and how to aim at another (cuadro 121), on a map with more than one.
                MaxLevel > 0 ? Bastion.UI.Hud.HudText.Floors.Throw(centre.Z) : null,
            };
            if (parts.Any(p => p != null)) Note(centre, parts);
        }

        string highlighted;
        string aiming;

        /// <summary>
        /// The figures while aiming (game.ts aim and updateAimPose; Arte's UnitViews): the enemy picked to shoot or strike lit
        /// red (Arturo, 23/10 #3), and the soldier turned to it with its gun up; let go, the gun down.
        /// </summary>
        void Pose()
        {
            var views = Bastion.Client.Units.UnitViews.Current;
            if (views == null) return;
            var u = Unit();
            var option = CurrentTarget();
            var enemy = u != null && option != null && Content.Abilities[modeAbility].Target != AbilityTargets.Ally && option.Unit.Team != Teams.Xcom ? option.Unit : null;
            var target = enemy?.Id;
            if (target != highlighted)
            {
                highlighted = target;
                views.Highlight(target);
            }
            var aimer = enemy != null ? u.Id : null;
            if (aiming != null && aiming != aimer) views.AimAt(aiming, null);
            // On guard for a blow, the blade from the belt; the pistol out of its holster if it fires that (game.ts updateAimPose).
            var melee = aimer != null && Content.Abilities[modeAbility].Target == AbilityTargets.Melee;
            var sidearm = aimer != null && Content.IsAttack(modeAbility) && Content.FiresSidearm(u, modeAbility);
            if (aimer != null) views.AimAt(aimer, FeetOf(enemy.Id) is Vector3 at ? at + Vector3.up * 1.25f : (Vector3?)null, melee, sidearm);
            aiming = aimer;
            AimCam(enemy != null ? u : null, enemy);
        }

        // ------------------------------------------------------- the turn

        void ToggleReady()
        {
            if (!CanAct()) return;
            var ready = State.Ready[MySlot];
            // (Only with the command, since note 10: EndKey turns the key away without it.)
            // Ending the turn with soldiers that can still act asks first (Backspace is easy to hit by mistake).
            var idle = IdleSoldiers();
            if (!ready && idle > 0 && !EndArmed)
            {
                endArmedUntil = Time.time + 4;
                var partner = PartnerHere();
                var next = partner == null || State.Ready[partner.Slot] ? "juega el enemigo" : HasCommand() ? $"el mando pasa a {partner.Name}" : $"{partner.Name} sigue con el mando";
                // (Actions or movement left: Lore, 5/11 #14.)
                endQuestion = $"{(idle == 1 ? "A un soldado le quedan" : $"A {idle} soldados les quedan")} acciones o movimiento. Pulsa otra vez para terminar: {next}.";
                Toast(endQuestion);
                // Who, pointed out (Arturo, 15/11): their cards, and the picked one's actions and movement if it is one of them.
                var picked = Unit();
                var left = picked != null && Commands(picked) && Paths.HasTurnLeft(picked);
                Hud?.PointOut(left && picked.Ap > 0, left && Paths.MoveBudget(State, picked) >= Paths.CostOrtho, MyUnits().Where(Paths.HasTurnLeft).Select(x => x.Id).ToList());
                RefreshHud();
                return;
            }
            DisarmEndTurn();
            // The question answered goes with it (Gameplay, 26/10: it stayed through the enemy's turn).
            if (endQuestion != null) Hud?.ClearToast(endQuestion);
            endQuestion = null;
            Send(new EndTurnCommand { Ready = !ready });
        }

        /// <summary>The end-of-turn question last asked, to take it away once answered.</summary>
        string endQuestion;

        /// <summary>«Tiene el mando Ana…», said to the key pressed without the command: gone as the command comes (RefreshHud).</summary>
        string noCommandSaid;

        /// <summary>My soldiers that still have actions this turn.</summary>
        /// <summary>One's soldiers with anything left: an action or movement (Arturo, 5/11 #14: the turn ends by itself only when none has).</summary>
        int IdleSoldiers() => MyUnits().Count(Paths.HasTurnLeft);

        void DisarmEndTurn()
        {
            if (endArmedUntil < 0) return;
            endArmedUntil = -1;
            RefreshHud();
        }

        void PassCommand()
        {
            if (!CanAct()) return;
            if (!HasCommand())
            {
                Toast($"Tiene el mando {PlayerName(State.Command)}.");
                return;
            }
            var partner = PartnerHere();
            if (partner == null) Toast("El otro jugador no está conectado.");
            else if (State.Ready[partner.Slot]) Toast($"{partner.Name} ya ha terminado el turno.");
            else if (!AbilityTexts.BusySlots(State).Contains(partner.Slot)) Toast($"A {partner.Name} no le quedan acciones ni movimiento.");
            else Send(new PassCommand());
        }

        /// <summary>
        /// `slot`'s soldier in play, else (one's own) the picked one, else its first with actions (game.ts turnSoldier).
        /// `opening`: the turn's start, when everyone's actions are still the last turn's.
        /// </summary>
        Unit TurnSoldier(GameState v, int slot, bool opening = false)
        {
            var inPlay = UnitById(v, v.ActiveUnit);
            if (inPlay != null && inPlay.Alive && inPlay.Owner == slot) return inPlay;
            var mine = slot == MySlot ? Unit() : null;
            if (mine != null && mine.Team == Teams.Xcom && (opening || Paths.HasTurnLeft(mine))) return mine;
            return v.Units.FirstOrDefault(x => x.Alive && x.Team == Teams.Xcom && x.Owner == slot && !x.Evacuated && (opening || Paths.HasTurnLeft(x)));
        }

        /// <summary>The camera to the soldier whose turn it is, and it picked (F, «Ir a…»: playtest 19/10 #15).</summary>
        void GoToSoldier()
        {
            var u = TurnSoldier(Shown, MySlot) ?? Unit();
            if (u == null || !u.Alive) return;
            var changed = u.Id != picked && Commands(u);
            if (changed) Pick(u.Id, false);
            SetLevel(StoreyOf(u));
            if (Rig != null)
            {
                Rig.TakeControl();
                Rig.Focus(FeetOf(u.Id) ?? Board.TileToWorld(Shown, u.Pos));
                // Another picked: its keys wait for the camera (N5).
                if (changed) Arrive(u.Id);
            }
        }

        /// <summary>«Ver» (playtest 16/10 #8): with the partner holding the command, the camera to their soldier in play, else the last one they moved.</summary>
        void WatchPartner()
        {
            var inPlay = UnitById(Shown, State.ActiveUnit);
            var id = inPlay != null && inPlay.Owner != MySlot ? inPlay.Id : PartnerLast;
            var u = UnitById(Shown, id);
            if (u == null || !u.Alive)
            {
                Toast($"Todavía no hay nada que ver: {PlayerName(State.Command)} no ha movido a nadie.");
                return;
            }
            SetLevel(StoreyOf(u));
            if (Rig != null)
            {
                Rig.TakeControl();
                Rig.Focus(FeetOf(u.Id) ?? Board.TileToWorld(Shown, u.Pos));
            }
        }

        // ------------------------------------------------------- evacuation

        /// <summary>
        /// What leaving now costs, for Lore's words: a Limpieza, the objective, who would stay outside, and who is in the
        /// zone without a seat in a run's La Lata (N2: Rules.NoSeat, of MissionState.Seats).
        /// </summary>
        Lore.EvacSituation EvacSituation(GameState s) => Situation(s);

        /// <summary>
        /// Lore.EvacSituation of `s` (the event player's too): outside, and the bitten with no Cuarentena to go to (playtest
        /// 15/10 #13), they stay; a run's survivor still waiting to be talked to is nobody's yet, not one who stays (N2).
        /// In an expedition (U27, Lore and Producto, 20/11), what its stage costs: Separados' group with nobody going, by name
        /// (Rules.SplitShort); the stage's kind; the boss's name on his; and the reward already out of reach (`lost`: a
        /// Separados' group all fallen, Mordido's bitten turned, El herido dead), when only that is said.
        /// </summary>
        public static Lore.EvacSituation Situation(GameState s)
        {
            var waiting = Abilities.Waiting(s);
            var m = s.Mission;
            var gone = (m.Bitten == true || m.Wounded == true) && UnitById(s, m.ObjectiveUnit) is Unit vip && !vip.Alive && !vip.Evacuated;
            return new Lore.EvacSituation(
                m.Kind == MissionKinds.Elimination,
                Rules.EvacWins(s),
                // Mordido's bitten not cured stays outside even on La Lata's tiles: it never takes them (Lore, 20/11).
                s.Units.Where(x => x.Alive && x.Team == Teams.Xcom && x.Id != waiting?.Id && (!Abilities.InEvacZone(s, x.Pos) || Rules.BittenUncured(s, x))).Select(x => x.Name).ToList(),
                Rules.NoSeat(s).Select(x => x.Name).ToList(),
                m.Seats ?? 0,
                Rules.SplitShort(s)?.Select(x => x.Name).ToList(),
                s.Run?.NodeKind,
                !string.IsNullOrEmpty(m.Boss) ? UnitById(s, m.Boss)?.Name : null,
                Rules.SplitLost(s) || gone);
        }

        /// <summary>
        /// Ours who can ask La Lata to go, on the state orders go by: in a run, only those inside it (T24, Unit.Aboard; the
        /// engine's too, Gameplay 18/11: those waiting on its tiles get in by themselves as it comes); out of one, anyone in
        /// its zone.
        /// </summary>
        List<Unit> MineAboard() => State.Units.Where(x => Commands(x) && (x.Aboard == true || (x.Alive && (State.Run == null || State.Mission.Seats == null) && Abilities.InEvacZone(State, x.Pos)))).ToList();

        // ------------------------------------------------------- La Lata (T24)

        /// <summary>Bajar pressed with more than one free tile: the next click (or the key again) gets down there.</summary>
        bool alightArmed;
        /// <summary>The free tile Bajar would use: the one under the pointer, else the first.</summary>
        Pos alightPick;

        bool AlightArmed() => alightArmed && Inside() != null;

        /// <summary>Mine inside La Lata with an action left, to get down (T24).</summary>
        List<Unit> MyInside() => State.Units.Where(u => u.Aboard == true && Commands(u) && u.Ap > 0).ToList();

        /// <summary>
        /// With two (T24, Gameplay and Producto, 18/11): this player holds the command and has nothing left but soldiers inside
        /// La Lata with an action, and the partner has something to do. The engine gives the command for them to get down,
        /// and doesn't take it back: the player chooses each time, Bajar or «Ceder el mando» (Arturo, by Producto, 18/11:
        /// «Espera a que cedas»; it went by itself after 4 s), the latter first and lit on the bar, and by the partner's name.
        /// </summary>
        bool OnlyInside()
        {
            if (!CanAct() || !HasCommand() || !Rules.LaLataHere(State) || IdleSoldiers() > 0 || MyInside().Count == 0) return false;
            var partner = PartnerHere();
            return partner != null && !State.Ready[partner.Slot] && AbilityTexts.BusySlots(State).Contains(partner.Slot);
        }

        /// <summary>The tile Bajar would get down to now.</summary>
        Pos AlightTarget()
        {
            var free = Rules.AlightTiles(State);
            return (alightPick != null ? free.FirstOrDefault(t => Same(t, alightPick)) : null) ?? free.FirstOrDefault();
        }

        /// <summary>
        /// Bajar (T24, AbilityIds.Alight): why not, said (Rules.AlightRefusal); one free tile, down there at once; more, armed
        /// on them (a click on one, or the key again, gets down).
        /// </summary>
        void UseAlight()
        {
            var inside = Inside();
            if (inside == null || !CanAct()) return;
            if (!HasCommand())
            {
                Toast(CommandLock());
                return;
            }
            var free = Rules.AlightTiles(State);
            var no = Rules.AlightRefusal(State, inside, MySlot, ActiveSlots(), free.FirstOrDefault());
            if (no != null)
            {
                Toast(no);
                return;
            }
            if (free.Count == 1 || AlightArmed())
            {
                SendAlight(AlightTarget());
                return;
            }
            alightArmed = true;
            alightPick = free[0];
            Refresh();
        }

        void SendAlight(Pos tile)
        {
            var inside = Inside();
            alightArmed = false;
            alightPick = null;
            if (inside != null && tile != null) Send(new AbilityCommand { Unit = inside.Id, Ability = AbilityIds.Alight, Tile = tile });
            Refresh();
        }

        /// <summary>Bajar armed: the pointer on a free tile picks it; the tile it would get down to ringed.</summary>
        void ShowAlight()
        {
            if (hover != null && Rules.AlightTiles(State).Any(t => Same(t, hover))) alightPick = hover;
            Overlay?.ShowHover(State, AlightTarget(), MoveOverlay.WalkRing);
        }

        /// <summary>
        /// A walk's last tile on La Lata's (T24): that it gets in (Lore.BoardText.WillBoard), or that there is no seat left
        /// (Full); elsewhere, nothing.
        /// </summary>
        string BoardNote(Unit u, Pos tile)
        {
            // On a tile of La Lata's (its whole zone: the open ones are Rules.OpenTiles, all the engine's InEvacZone means now).
            if (u == null || tile == null || !Rules.LaLataHere(State) || !State.Mission.EvacZone.Any(z => z.X == tile.X && z.Y == tile.Y) || tile.Z != 0) return null;
            if (Rules.WouldBoard(State, u, tile)) return Lore.BoardText.WillBoard;
            return Rules.SeatsFree(State) == 0 ? Lore.BoardText.Full.TrimEnd('.') : null;
        }

        /// <summary>The partner whose yes leaving needs (Sim.callEvac): here, and with soldiers on the field.</summary>
        PlayerInfo EvacPartner()
        {
            var active = ActiveSlots();
            var p = Players.FirstOrDefault(q => q.Slot != MySlot && active.Contains(q.Slot));
            return p != null && State.Units.Any(x => x.Alive && x.Team == Teams.Xcom && x.Owner == p.Slot) ? p : null;
        }

        /// <summary>The bar's evacuation, pressed: arm then ask (ours), or answer (the partner's).</summary>
        void UseEvac(string id)
        {
            if (id != "evac")
            {
                if (State.EvacCall != null && State.EvacCall.By != MySlot) Send(new EvacAnswerCommand { Accept = id == "evacAccept" });
                return;
            }
            // The same soldier the bar offered (Bar: EvacActions).
            var s = State;
            var sel = Unit();
            var u = MineAboard().OrderBy(x => x.Id != sel?.Id).FirstOrDefault();
            if (u == null || s.EvacCall != null) return;
            if (!(evacArmed == u.Id && Time.time < evacArmedUntil))
            {
                // The first press only says what leaving costs: it can't be undone.
                evacArmed = u.Id;
                evacArmedUntil = Time.time + 5;
                var p = Lore.EvacPrompt(EvacSituation(State), EvacPartner()?.Name);
                evacQuestion = $"{p.Text} Pulsa otra vez «{p.Go}».";
                Toast(evacQuestion);
                RefreshHud();
                return;
            }
            evacArmed = null;
            // Answered: its question goes (it stayed under the stage's card: Producto, 18/11).
            if (evacQuestion != null) Hud?.ClearToast(evacQuestion);
            evacQuestion = null;
            Send(new EvacCommand { Unit = u.Id });
        }

        // ------------------------------------------------------- the HUD's buttons (IHudHandlers)

        public void OnAbility(string id) => UseAbility(id);
        public void OnEndTurn() => EndKey();

        /// <summary>
        /// «Terminar turno», one key (Arturo, 7/11, Ana's #5: there were two, this and the soldier's ✓): with one of one's
        /// own in play, it ends that soldier's turn (DoneCommand: what it has left goes, and the command passes if turns
        /// alternate) and stays armed, so a second press ends the whole turn; with none in play, the turn as it was
        /// (ToggleReady, asking first with soldiers that can still act).
        /// </summary>
        void EndKey()
        {
            // Without the command, nothing (note 10, Arturo, 28/11): the key is off, and its own key (Retroceso) says who holds it.
            if (CanAct() && !HasCommand())
            {
                Debug.Log("[fin] sin el mando: nada");
                noCommandSaid = Bastion.UI.Hud.HudText.EndTurn.Command(PlayerName(State.Command));
                Toast(noCommandSaid);
                return;
            }
            var playing = InPlayMine();
            Debug.Log($"[fin] {(playing != null && !EndArmed ? $"el turno de {playing.Name}" : "el turno")}");
            if (playing != null && !EndArmed)
            {
                // With something left, said first, and what is left pointed out (Arturo, 15/11); a second press ends its turn.
                if (warnedLeft != playing.Id || Time.time > warnedUntil)
                {
                    warnedLeft = playing.Id;
                    warnedUntil = Time.time + 4;
                    var budget = Paths.MoveBudget(State, playing);
                    var moves = budget >= Paths.CostOrtho;
                    endQuestion = Bastion.UI.Hud.HudText.EndTurn.Left(ShortName(playing), playing.Ap, moves ? Bastion.UI.Hud.HudText.Moves.Tiles(budget) : null);
                    Toast(endQuestion);
                    Hud?.PointOut(playing.Ap > 0, moves, new[] { playing.Id });
                    RefreshHud();
                    return;
                }
                warnedLeft = null;
                if (endQuestion != null) Hud?.ClearToast(endQuestion);
                endQuestion = null;
                Send(new DoneCommand { Unit = playing.Id });
                endArmedUntil = Time.time + 4;
                RefreshHud();
                return;
            }
            ToggleReady();
        }

        /// <summary>The soldier in play whose turn «Terminar turno» was pressed once for, and until when a second press ends it.</summary>
        string warnedLeft;
        float warnedUntil;

        /// <summary>A soldier warned about (EndKey) and the second press still to come.</summary>
        bool WarnedLeft => warnedLeft != null && Time.time <= warnedUntil;

        /// <summary>«Yuki», or the nickname: as the next soldier's name says it.</summary>
        static string ShortName(Unit u) => !string.IsNullOrEmpty(u.Nickname) ? $"«{u.Nickname}»" : u.Name.Split(' ')[0];

        /// <summary>One's own soldier in play (the rules' ActiveUnit, while it has anything left), with the command and in one's turn; none, null.</summary>
        Unit InPlayMine()
        {
            var u = UnitById(State, State.ActiveUnit);
            return u != null && u.Alive && Commands(u) && Paths.HasTurnLeft(u) && CanAct() && HasCommand() && !State.Ready[MySlot] ? u : null;
        }

        /// <summary>
        /// A card clicked (UI-COMBATE UI-02, UI-08): the soldier picked where the camera is; twice, the camera goes to it. One
        /// not seen (cuadro 117, Arturo, 22/11: off the screen, or under the panels), the camera goes to it at once, and its
        /// keys wait for it (N5).
        /// </summary>
        public void OnSelectUnit(string id)
        {
            var u = UnitById(State, id);
            // One inside La Lata too (T24), to get down or ask it to go: the camera to La Lata.
            if (u == null || !(u.Alive || u.Aboard == true) || !Commands(u)) return;
            if (u.Aboard == true) insideChosen = id;
            // Its body's middle, as the camera has it now (before the pick, which may show another floor).
            var unseen = u.Aboard != true && !Overhead && Rig != null && Hud != null
                && !Hud.InView(Rig.Camera, (FeetOf(id) ?? Board.TileToWorld(Shown, u.Pos)) + Vector3.up * 0.9f);
            if (CameraRig.Logging && u.Aboard != true) Debug.Log($"[cámara] busto de {id}: {(unseen ? "no se ve, va la cámara" : "se ve, la cámara se queda")}");
            Pick(id, u.Aboard == true);
            if (unseen) OnLookUnit(id);
        }

        /// <summary>A card clicked twice (UI-08): the camera to that soldier, on its floor.</summary>
        public void OnLookUnit(string id)
        {
            var u = UnitById(Shown, id);
            // Inside La Lata (T24): where it got in, by La Lata.
            if (u == null || (!(u.Alive || u.Aboard == true)) || (u.Evacuated && u.Aboard != true)) return;
            SetLevel(StoreyOf(u));
            // From the map above, the camera comes down there.
            if (Overhead) OverheadClick(u.Pos);
            else if (Rig != null)
            {
                Rig.TakeControl();
                Rig.Focus(FeetOf(u.Id) ?? Board.TileToWorld(Shown, u.Pos));
                // Picked by the first click, its keys wait for the camera now (N5).
                if (u.Id == picked && Commands(u)) Arrive(u.Id);
            }
        }

        /// <summary>The soldier whose card in the list is under the pointer (#11): its ring lit, an arrow over it or at the edge.</summary>
        string listPointed;

        public void OnHoverSquad(string id)
        {
            if (listPointed == id) return;
            listPointed = id;
            RefreshFlags();
            RefreshMarks();
        }

        public void OnConfirmTarget() => ConfirmTarget();
        public void OnCancel() => CancelMode();
        public void OnCycleTarget(int dir) => CycleTarget(dir);
        public void OnPassCommand() => PassCommand();
        public void OnWatchPartner() => WatchPartner();
        public void OnGoToSoldier() => GoToSoldier();
        public void OnFollowTurn(bool on) { }

        public void OnCallAnswer(bool accept)
        {
            // The question about the one in play (LeaveCall): its turn ended, or back to it.
            if (LeaveCall() != null && !(State.EvacCall != null && State.EvacCall.By != MySlot) && !(State.AbandonCall != null && State.AbandonCall.By != MySlot))
            {
                var busy = leaveAsked;
                leaveAsked = null;
                if (accept) Send(new DoneCommand { Unit = busy });
                else Pick(busy);
                RefreshHud();
                return;
            }
            if (State.EvacCall != null && State.EvacCall.By != MySlot) Send(new EvacAnswerCommand { Accept = accept });
            else if (State.AbandonCall != null && State.AbandonCall.By != MySlot) Send(new AbandonAnswerMessage { Accept = accept });
        }

        /// <summary>The arrival card closed, the stamp let go: the game's (the turn clock), through these events.</summary>
        public event System.Action IntroClosed;
        public event System.Action BannerReleased;

        public void OnIntroClosed() => IntroClosed?.Invoke();
        public void OnBannerReleased() => BannerReleased?.Invoke();

        /// <summary>The skirmish's kinds and maps «Misión al azar» picks from (hud.ts KINDS, MAPS).</summary>
        static readonly string[] SkirmishKinds = { MissionKinds.Elimination, MissionKinds.Recovery, MissionKinds.Sabotage, MissionKinds.Hack, MissionKinds.Rescue, MissionKinds.Scavenge };

        /// <summary>«Otra igual» (the same kind, a new map), or «Misión al azar»: any kind on any map.</summary>
        public void OnNewMission(bool random)
        {
            if (!random)
            {
                Send(new NewMissionMessage());
                return;
            }
            var maps = SkirmishMaps.All.ToList();
            Send(new NewMissionMessage { Mission = SkirmishKinds[UnityEngine.Random.Range(0, SkirmishKinds.Length)], Map = maps[UnityEngine.Random.Range(0, maps.Count)] });
        }

        /// <summary>A campaign mission over: both back to the base (the room ignores backToMenu then).</summary>
        public void OnReturnToBase() => Send(new ReturnToBaseMessage());
        public void OnBackToMenu() => Send(new BackToMenuMessage());
        public void OnSheet(string unit) => OpenSheet(unit);
        public void OnFloor(int dir) => SetLevel(Level + dir);
        public void OnMenu() => ToggleMenu();
        public void OnHurry(bool on) => Hurry?.Invoke(on);

        /// <summary>The rucksack's button, with the finger (U11, Arturo 18/11 cuadro 55): a tap shows everything to search, another hides it.</summary>
        public void OnSearchAll()
        {
            searchTouch = !searchTouch;
            LootAllKey();
        }
        public void OnTurnCamera(int dir) => Rig?.Rotate(dir);
    }
}

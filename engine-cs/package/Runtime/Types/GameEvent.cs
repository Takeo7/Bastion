#nullable enable
// events.ts: the GameEvent union, one class per variant (its `t` as the class's T). applyEvent is not here yet.
using System.Collections.Generic;

namespace Bastion.Engine
{
    /// <summary>
    /// Everything that changes the game state is an event. The host produces them
    /// (rolling dice), and every client replays them with the same reducer, so all
    /// copies of the state stay identical without sending full snapshots.
    /// </summary>
    public abstract class GameEvent
    {
        /// <summary>The event's tag (TypeScript `t`).</summary>
        public abstract string T { get; }
    }

    public sealed class TurnBeganEvent : GameEvent
    {
        public override string T => "turnBegan";
        public string Team { get; set; } = ""; // Teams
        public int Turn { get; set; }
        public int? Command { get; set; } // Slot
    }

    /// <summary>A soldier left for this turn (DoneCommand): no actions nor movement left.</summary>
    public sealed class UnitDoneEvent : GameEvent
    {
        public override string T => "unitDone";
        public string Unit { get; set; } = "";
    }

    /// <summary>The command (el mando) changes hands.</summary>
    public sealed class CommandPassedEvent : GameEvent
    {
        public override string T => "commandPassed";
        public int To { get; set; } // Slot
    }

    /// <summary>The soldier in play changes (playtest 2026-10-15, #9); null, none.</summary>
    public sealed class UnitActiveEvent : GameEvent
    {
        public override string T => "unitActive";
        public string? Unit { get; set; }
    }

    public sealed class MovedEvent : GameEvent
    {
        public override string T => "moved";
        public string Unit { get; set; } = "";
        public List<Pos> Path { get; set; } = new List<Pos>();
        public int Ap { get; set; }
        /// <summary>Movement spent, in path cost (Paths.CostOrtho a tile; Arturo, 5/11 #14: movement apart from the actions); on the walk's first segment.</summary>
        public int? Moves { get; set; }
        /// <summary>A run: the whole turn's movement at once (Paths.IsRun). It is heard, and drawn at a run.</summary>
        public bool? Run { get; set; }
    }

    /// <summary>
    /// A walk cut short (note 12, 28/11): `By` came into the way since it was planned (a pod scampering to cover, a
    /// civilian walking), at `At`, the tile it didn't step on; after the walk so far and any step back off a window's frame
    /// or a flight of stairs. `Moves`: the movement given back, what the first segment took for the way not walked; null,
    /// none (nothing taken yet, or a walk that took all of it with an action: one of the dead's).
    /// </summary>
    /// <summary>
    /// Nota 2 del 28/11 (cuadro 205): a run's survivor talked to with no seat for them on La Lata (Rules.NoSeatFor): found,
    /// they don't join; they offer § for what whoever talked to them (`By`) carries (MissionState.Trade), and go after
    /// (SurvivorLeftEvent). The stage counts as it does (Rules.RunsRescue: a Saqueo).
    /// </summary>
    public sealed class SurvivorOffersEvent : GameEvent
    {
        public override string T => "survivorOffers";
        public string Unit { get; set; } = "";
        public string By { get; set; } = "";
    }

    /// <summary>
    /// Nota 2: what `Unit` gave the survivor (`To`): its gear `Gear` out of its pack, and its § (`Supplies`, Content.SellPrice)
    /// into it as a search's (`Packed`, `Floor` at its feet with no room, `NextGear`).
    /// </summary>
    public sealed class TradedEvent : GameEvent
    {
        public override string T => "traded";
        public string Unit { get; set; } = "";
        public string To { get; set; } = "";
        public string Gear { get; set; } = "";
        public int Supplies { get; set; }
        public List<Placed>? Packed { get; set; }
        public List<Gear>? Floor { get; set; }
        public int? NextGear { get; set; }
    }

    /// <summary>
    /// Nota 6 del 29/11 (cuadro 215): a mod `Mod` put on (`On`) the weapon in kit place `Slot` from the pack (`Gear`, the pile
    /// it came from, one less), or taken off it into the pack (`Gear`, the new gear's id, laid at `X`, `Y`, `Turned`; the gear
    /// counter after it, `NextGear`).
    /// </summary>
    public sealed class ModMovedEvent : GameEvent
    {
        public override string T => "modMoved";
        public string Unit { get; set; } = "";
        public string Slot { get; set; } = "";
        public string Mod { get; set; } = "";
        public bool On { get; set; }
        public string Gear { get; set; } = "";
        public int? X { get; set; }
        public int? Y { get; set; }
        public bool? Turned { get; set; }
        public int? NextGear { get; set; }
    }

    /// <summary>Nota 2: the survivor of a trade goes (ItemActions.Farewell, or as the squad's turn ends): off the map, the trade over.</summary>
    public sealed class SurvivorLeftEvent : GameEvent
    {
        public override string T => "survivorLeft";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// Nota 5 del 28/11 (cuadro 205, Arturo: «un solo motion y daño a al vez»): Hacerse sitio (AbilityIds.ElbowRoom) is one
    /// spin, not a blow after another: this comes first, with everyone alongside it reaches (`Targets`, in the order their
    /// blows follow), and their blows' events after it (each one's attack and its damage, as a Tajo's), to be shown as one
    /// motion with the damage at once. Changes nothing of the state.
    /// </summary>
    public sealed class SpunEvent : GameEvent
    {
        public override string T => "spun";
        public string Unit { get; set; } = "";
        public List<string> Targets { get; set; } = new List<string>();
    }

    /// <summary>
    /// Cuadro 190 (Arturo, 28/11: «Un turno siempre»; cuadro 195: «Frena al primero»): one of the dead walking into a shut
    /// door stops before it and breaks it, loud (a NoiseEvent after), and its turn is over (Ap and movement spent). The
    /// door stays open for good (MissionState.BrokenDoors): nobody closes it again; whoever comes after goes through. A
    /// TileChangedEvent opens it after this one.
    /// </summary>
    public sealed class DoorBrokenEvent : GameEvent
    {
        public override string T => "doorBroken";
        public string Unit { get; set; } = "";
        public Pos Pos { get; set; } = new Pos();
    }

    public sealed class WalkBlockedEvent : GameEvent
    {
        public override string T => "walkBlocked";
        public string Unit { get; set; } = "";
        public string By { get; set; } = "";
        public Pos At { get; set; } = new Pos();
        public int? Moves { get; set; }
    }

    /// <summary>Real time (docs/TIEMPO-REAL.md): the clock, on every tick of the host's.</summary>
    public sealed class RtClockEvent : GameEvent
    {
        public override string T => "rtClock";
        public int Clock { get; set; }
    }

    /// <summary>Real time: stopped or going again, by a player (null: the host).</summary>
    public sealed class RtPausedEvent : GameEvent
    {
        public override string T => "rtPaused";
        public bool Paused { get; set; }
        public int? Slot { get; set; } // Slot
    }

    /// <summary>Real time: a unit's standing order changes.</summary>
    public sealed class RtOrderEvent : GameEvent
    {
        public override string T => "rtOrder";
        public string Unit { get; set; } = "";
        public RtOrder Order { get; set; } = new IdleRtOrder();
    }

    /// <summary>Real time: what a unit starts doing, until when (clock ms), at whom and with what.</summary>
    public sealed class RtDoingEvent : GameEvent
    {
        public override string T => "rtDoing";
        public string Unit { get; set; } = "";
        public string Doing { get; set; } = ""; // RtDoings
        public int Until { get; set; }
        public string? Target { get; set; }
        public string? Ability { get; set; } // AbilityIds
    }

    /// <summary>Real time: the clock runs at this speed (1, or slow while an ability is being aimed).</summary>
    public sealed class RtSpeedEvent : GameEvent
    {
        public override string T => "rtSpeed";
        public double Speed { get; set; }
    }

    /// <summary>
    /// Real time: a round has gone by (realtime.ts RT_ROUND): for `unit`, its own (what lasts a turn on it wears off:
    /// cover, a stun, cooldowns), each one's from when it was first about; without, the map's (smoke, bengalas).
    /// </summary>
    public sealed class RtRoundEvent : GameEvent
    {
        public override string T => "rtRound";
        public string? Unit { get; set; }
    }

    /// <summary>An ability was activated: pays its actions (negative = gains), cooldown and charge.</summary>
    public sealed class AbilityUsedEvent : GameEvent
    {
        public override string T => "abilityUsed";
        public string Unit { get; set; } = "";
        public string Ability { get; set; } = ""; // AbilityIds
        public int Ap { get; set; }
        public int Cooldown { get; set; }
        public string? Charge { get; set; } // ChargeIds
    }

    public sealed class ShotEvent : GameEvent
    {
        public override string T => "shot";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public string Ability { get; set; } = ""; // AttackAbilities
        public Pos From { get; set; } = new Pos();
        public string Result { get; set; } = ""; // ShotResults
        public double Chance { get; set; }
        /// <summary>The d100, 1–100: it hits when `roll ≤ chance`.</summary>
        public int Roll { get; set; }
        public bool Reaction { get; set; }
    }

    /// <summary>`amount` is what got through armour; `mitigated` what the armour stopped.</summary>
    public sealed class DamagedEvent : GameEvent
    {
        public override string T => "damaged";
        public string Unit { get; set; } = "";
        public int Amount { get; set; }
        /// <summary>What the armour soaked.</summary>
        public int Mitigated { get; set; }
        public int Shred { get; set; }
        /// <summary>0.14.23: what Defensa took off after the armour; null for none.</summary>
        public int? Guarded { get; set; }
        /// <summary>N18: what El chaleco del cabo took off its first wound of the fight (Uniques.Braces); null for none.</summary>
        public int? Braced { get; set; }
    }

    /// <summary>`by`: the unit whose attack or explosive dealt the killing blow.</summary>
    public sealed class DiedEvent : GameEvent
    {
        public override string T => "died";
        public string Unit { get; set; } = "";
        public string? By { get; set; }
    }

    public sealed class StunnedEvent : GameEvent
    {
        public override string T => "stunned";
        public string Unit { get; set; } = "";
    }

    /// <summary>`melee`: with the blade (docs/FASE10.md §4), it strikes whoever comes alongside.</summary>
    public sealed class OverwatchEvent : GameEvent
    {
        public override string T => "overwatch";
        public string Unit { get; set; } = "";
        public bool KillZone { get; set; }
        public bool? Melee { get; set; }
    }

    public sealed class HunkerEvent : GameEvent
    {
        public override string T => "hunker";
        public string Unit { get; set; } = "";
    }

    /// <summary>A soldier takes the boards off a window or a door with the crowbar (Arturo, 2/11): `tile`, a window's pile, is open floor; a doorway's planks, a shut door.</summary>
    public sealed class BoardsRemovedEvent : GameEvent
    {
        public override string T => "boardsRemoved";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
    }

    /// <summary>A soldier hides (Esconderse; Ana's #1 of 1/11): Unit.hidden till its next turn.</summary>
    public sealed class HiddenEvent : GameEvent
    {
        public override string T => "hidden";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// Some of a group of enemies, those who saw or heard what woke them, go on their own as a new group, `into`, and the
    /// rest stay as they were (Ana's #4 of 1/11: each of the dead with its own eyes and ears).
    /// </summary>
    public sealed class PodSplitEvent : GameEvent
    {
        public override string T => "podSplit";
        public string Pod { get; set; } = "";
        public string Into { get; set; } = "";
        public List<string> Units { get; set; } = new List<string>();
    }

    /// <summary>A stone thrown at `target` (docs/FASE10.md §4); `hit`, who was standing there.</summary>
    public sealed class StoneThrownEvent : GameEvent
    {
        public override string T => "stoneThrown";
        public string Unit { get; set; } = "";
        public Pos Target { get; set; } = new Pos();
        public string? Hit { get; set; }
    }

    /// <summary>A bar filled out there (docs/FASE10.md §2): its line's stat goes up `growth` percent at once. `filled`, the bars of that line now.</summary>
    public sealed class BarFilledEvent : GameEvent
    {
        public override string T => "barFilled";
        public string Unit { get; set; } = "";
        public string Skill { get; set; } = ""; // SkillIds
        public int Filled { get; set; }
        public int Growth { get; set; }
        /// <summary>The line's growth before this bar: what Forma física's dodge is reckoned from (Lore.BarGain; Lore, 6/11). Null for none.</summary>
        public int? From { get; set; }
    }

    public sealed class ReloadEvent : GameEvent
    {
        public override string T => "reload";
        public string Unit { get; set; } = "";
    }

    public sealed class ExplosiveEvent : GameEvent
    {
        public override string T => "explosive";
        public string Unit { get; set; } = "";
        public string Ability { get; set; } = ""; // BlastAbilities
        public Pos Target { get; set; } = new Pos();
    }

    public sealed class HealedEvent : GameEvent
    {
        public override string T => "healed";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public int Amount { get; set; }
    }

    public sealed class AidedEvent : GameEvent
    {
        public override string T => "aided";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public int Amount { get; set; }
    }

    /// <summary>Revival / Restoration: stun, disorientation and panic are gone.</summary>
    public sealed class CleansedEvent : GameEvent
    {
        public override string T => "cleansed";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
    }

    public sealed class RefundEvent : GameEvent
    {
        public override string T => "refund";
        public string Unit { get; set; } = "";
        public string Reason { get; set; } = ""; // RefundReasons
    }

    /// <summary>RefundEvent.reason: `'implacable' | 'deathFromAbove' | 'snitch'`.</summary>
    public static class RefundReasons
    {
        public const string Implacable = "implacable";
        public const string DeathFromAbove = "deathFromAbove";
        /// <summary>N18: a kill with La Chivata (Uniques.Refunds).</summary>
        public const string Snitch = "snitch";

        public static readonly IReadOnlyList<string> All = new[] { Implacable, DeathFromAbove, Snitch };
    }

    public sealed class SuppressedEvent : GameEvent
    {
        public override string T => "suppressed";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
    }

    /// <summary>The suppressor lets go (it acted, moved, died or its turn came).</summary>
    public sealed class SuppressionEndedEvent : GameEvent
    {
        public override string T => "suppressionEnded";
        public string Unit { get; set; } = "";
    }

    public sealed class MarkedEvent : GameEvent
    {
        public override string T => "marked";
        public string Unit { get; set; } = "";
        public int Amount { get; set; }
    }

    public sealed class RupturedEvent : GameEvent
    {
        public override string T => "ruptured";
        public string Unit { get; set; } = "";
        public int Amount { get; set; }
    }

    public sealed class PsiEvent : GameEvent
    {
        public override string T => "psi";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public bool Success { get; set; }
        public string? Effect { get; set; } // PsiEffects
        public double Chance { get; set; }
    }

    /// <summary>Mind control ends: the soldier fights for XCOM again. Nothing takes control any more: kept for missions saved before.</summary>
    public sealed class ReleasedEvent : GameEvent
    {
        public override string T => "released";
        public string Unit { get; set; } = "";
    }

    public sealed class ControlTickEvent : GameEvent
    {
        public override string T => "controlTick";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// A corpse rises as a zombie: raised by a Chillón (`unit`), or by itself, a
    /// soldier fallen in the fight (docs/FASE3.md; Arturo, 7/11: all of them): then `pod` is its own new group.
    /// </summary>
    public sealed class ReanimatedEvent : GameEvent
    {
        public override string T => "reanimated";
        public string? Unit { get; set; }
        public string Corpse { get; set; } = "";
        public Unit Zombie { get; set; } = new Unit();
        public Pod? Pod { get; set; }
    }

    public sealed class SmokeDeployedEvent : GameEvent
    {
        public override string T => "smokeDeployed";
        public string Unit { get; set; } = "";
        public Pos Pos { get; set; } = new Pos();
        public double Radius { get; set; }
        public int Turns { get; set; }
    }

    /// <summary>Flashbang: disoriented until the end of its own next turn.</summary>
    public sealed class DisorientedEvent : GameEvent
    {
        public override string T => "disoriented";
        public string Unit { get; set; } = "";
    }

    public sealed class EvacuatedEvent : GameEvent
    {
        public override string T => "evacuated";
        public string Unit { get; set; } = "";
    }

    public sealed class ItemPickedEvent : GameEvent
    {
        public override string T => "itemPicked";
        public string Unit { get; set; } = "";
    }

    public sealed class ItemDroppedEvent : GameEvent
    {
        public override string T => "itemDropped";
        public Pos Pos { get; set; } = new Pos();
    }

    /// <summary>A player asks to evacuate, from `unit` in the bus; the partner answers (docs/PRUEBA-2026-10-14.md P1).</summary>
    public sealed class EvacCalledEvent : GameEvent
    {
        public override string T => "evacCalled";
        public int Slot { get; set; } // Slot
        public string Unit { get; set; } = "";
    }

    /// <summary>The partner said no: everyone stays.</summary>
    public sealed class EvacRefusedEvent : GameEvent
    {
        public override string T => "evacRefused";
        public int Slot { get; set; } // Slot
    }

    /// <summary>A player asks to abandon the mission; the partner answers (playtest 16/10), as with the bus.</summary>
    public sealed class AbandonCalledEvent : GameEvent
    {
        public override string T => "abandonCalled";
        public int Slot { get; set; } // Slot
    }

    public sealed class AbandonRefusedEvent : GameEvent
    {
        public override string T => "abandonRefused";
        public int Slot { get; set; } // Slot
    }

    /// <summary>The bus leaves: `evacuated` for whoever is in it and `leftBehind` for the rest follow.</summary>
    public sealed class EvacDepartedEvent : GameEvent
    {
        public override string T => "evacDeparted";
    }

    /// <summary>Not in the bus when it left: lost (docs/PRUEBA-2026-10-14.md P1).</summary>
    public sealed class LeftBehindEvent : GameEvent
    {
        public override string T => "leftBehind";
        public string Unit { get; set; } = "";
        /// <summary>In the zone, but there was no seat for them (N2, Rules.NoSeat): Lore.EvacNoSeatLine.</summary>
        public bool? NoSeat { get; set; }
    }

    /// <summary>`decor`: what it is to look like from now on (a breached wall), turned `facing` (DIRS4; north if none); without it, the decor stays.</summary>
    public sealed class TileChangedEvent : GameEvent
    {
        public override string T => "tileChanged";
        public Pos Pos { get; set; } = new Pos();
        public string Kind { get; set; } = ""; // TileKinds
        public string? Decor { get; set; } // DecorKinds
        public int? Facing { get; set; }
    }

    /// <summary>Somebody burns, stepping on fire or ending a turn on it (GameState.fires; Arturo, 1/11). Its harm follows (`damaged`).</summary>
    public sealed class BurnedEvent : GameEvent
    {
        public override string T => "burned";
        public string Unit { get; set; } = "";
        public Pos Pos { get; set; } = new Pos();
    }

    /// <summary>A trap of the base goes off under one of the dead (docs/FASE12.md §11.4): one use less. Its harm follows (`damaged`, `stunned`).</summary>
    public sealed class TrapSprungEvent : GameEvent
    {
        public override string T => "trapSprung";
        public string Trap { get; set; } = "";
        public string Unit { get; set; } = "";
    }

    /// <summary>One of the dead beats on a door or a barricade (docs/FASE12.md §4): `left`, what it still holds; at 0 a `tileChanged` follows, it gave way.</summary>
    public sealed class SmashedEvent : GameEvent
    {
        public override string T => "smashed";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
        public int Amount { get; set; }
        public int Left { get; set; }
    }

    /// <summary>A storey's slab gives way under a grenade (docs/FASE7.md §5): the place is open air.</summary>
    public sealed class FloorBrokenEvent : GameEvent
    {
        public override string T => "floorBroken";
        public Pos Pos { get; set; } = new Pos();
    }

    /// <summary>Down through a broken floor onto `to` (docs/FASE7.md §5); the damage comes after, as `damaged`.</summary>
    public sealed class FellEvent : GameEvent
    {
        public override string T => "fell";
        public string Unit { get; set; } = "";
        public Pos From { get; set; } = new Pos();
        public Pos To { get; set; } = new Pos();
    }

    /// <summary>`unit`: the soldier they saw (or who attacked them); `by`: the alien that saw it.</summary>
    public sealed class PodActivatedEvent : GameEvent
    {
        public override string T => "podActivated";
        public string Pod { get; set; } = "";
        public string Cause { get; set; } = ""; // PodCauses
        public string? Unit { get; set; }
        public string? By { get; set; }
    }

    /// <summary>
    /// Who gave the squad away and how: `unit` is the soldier seen (or who fired,
    /// sang or hacked), `by` the alien that saw it, `range` its detection in tiles.
    /// </summary>
    public sealed class ConcealmentBrokenEvent : GameEvent
    {
        public override string T => "concealmentBroken";
        public string Reason { get; set; } = ""; // ConcealReasons
        public string? Unit { get; set; }
        public string? By { get; set; }
        public double? Range { get; set; } // Fractional at night (los.ts detectionTo).
    }

    public sealed class ReadyEvent : GameEvent
    {
        public override string T => "ready";
        public int Slot { get; set; } // Slot
        public bool Ready { get; set; }
    }

    public sealed class MissionEndedEvent : GameEvent
    {
        public override string T => "missionEnded";
        public string Outcome { get; set; } = ""; // Outcomes
        public string Reason { get; set; } = ""; // EndReasons
    }

    /// <summary>Hack attempt on the objective terminal.</summary>
    public sealed class HackedEvent : GameEvent
    {
        public override string T => "hacked";
        public string Unit { get; set; } = "";
        public bool Success { get; set; }
        public double Chance { get; set; }
    }

    /// <summary>A soldier reached the VIP, who now follows that player's orders.</summary>
    /// <summary>
    /// The VIP freed by `by` (outside the runs, walking up to them); in a run's Rescate, the survivor talked to by `by`
    /// (AbilityIds.Talk, N2): they join, `owner`'s to command, with their actions at once.
    /// </summary>
    public sealed class VipRescuedEvent : GameEvent
    {
        public override string T => "vipRescued";
        public string Unit { get; set; } = "";
        public string By { get; set; } = "";
        public int? Owner { get; set; } // Slot
    }

    /// <summary>
    /// Into La Lata (T24, Arturo 18/11): `unit` ended its walk on a tile of its zone with a seat free, and is in, safe, off
    /// the field (Unit.Aboard); an item it carried is aboard with it.
    /// </summary>
    public sealed class BoardedEvent : GameEvent
    {
        public override string T => "boarded";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// G23.3 El herido: `unit` takes up `target`, the wounded (Unit.Carrying, Unit.CarriedBy), an action spent: from beside
    /// them (AbilityIds.Carry), or passed on by `from` beside it (AbilityIds.Pass, `from`'s action). Off the field while
    /// carried, they go where `unit` goes.
    /// </summary>
    public sealed class CarriedEvent : GameEvent
    {
        public override string T => "carried";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public string? From { get; set; }
    }

    /// <summary>
    /// G23.3: `unit` puts `target`, the wounded, down on `tile` (AbilityIds.SetDown, an action; `fell`: `unit` fell, and
    /// they are on the floor where it was, no action).
    /// </summary>
    public sealed class SetDownEvent : GameEvent
    {
        public override string T => "setDown";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
        public bool? Fell { get; set; }
    }

    /// <summary>
    /// La Camilla (cuadros 164 and 165): `unit`, of the squad, falls but lives, on the floor where it is (Unit.Downed, Lame):
    /// the expedition's Camilla spent (MissionState.Stretcher false). `by`: who felled it, if anyone.
    /// </summary>
    public sealed class DownedEvent : GameEvent
    {
        public override string T => "downed";
        public string Unit { get; set; } = "";
        public string? By { get; set; }
    }

    /// <summary>Down out of La Lata (T24, AbilityIds.GetOut): `unit` on `tile`, a free one of its zone, an action spent.</summary>
    public sealed class AlightedEvent : GameEvent
    {
        public override string T => "alighted";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
    }

    /// <summary>A run's Rescate (N2): `by` of the squad has seen the survivor, `unit`; from now they are shown (MissionState.SurvivorFound).</summary>
    public sealed class SurvivorFoundEvent : GameEvent
    {
        public override string T => "survivorFound";
        public string Unit { get; set; } = "";
        public string By { get; set; } = "";
    }

    /// <summary>G23.6 Evacuación: `by` of the squad has seen the civilian `unit` (CivilianSpot.Found): shown, and walking to La Lata.</summary>
    public sealed class CivilianFoundEvent : GameEvent
    {
        public override string T => "civilianFound";
        public string Unit { get; set; } = "";
        public string By { get; set; } = "";
    }

    /// <summary>
    /// G23.6: panic took the civilian `unit` at the sight of `dead` (Arturo, cuadro 100: «Random entre los 3»): `kind`, what it
    /// does this step (PanicKinds).
    /// </summary>
    public sealed class CivilianPanickedEvent : GameEvent
    {
        public override string T => "civilianPanicked";
        public string Unit { get; set; } = "";
        public string Kind { get; set; } = ""; // PanicKinds
        public string? Dead { get; set; }
    }

    /// <summary>G23.6: the civilian `unit` hid in a building in panic: hidden again, to be found in `area` (CivilianSpot).</summary>
    public sealed class CivilianHidEvent : GameEvent
    {
        public override string T => "civilianHid";
        public string Unit { get; set; } = "";
        public SearchArea Area { get; set; } = new SearchArea();
    }

    /// <summary>G23 Las cargas: `unit` sets a charge (its gear, out of its pack) at the point on `tile`; `left`, how many are still to set.</summary>
    public sealed class ChargePlacedEvent : GameEvent
    {
        public override string T => "chargePlaced";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
        public string Gear { get; set; } = "";
        public int Left { get; set; }
    }

    /// <summary>G23 Las cargas: the count, after an enemy turn (`left`, turns to go; at 0 they blow: ChargesBlownEvent).</summary>
    public sealed class ChargesTickEvent : GameEvent
    {
        public override string T => "chargesTick";
        public int Left { get; set; }
    }

    /// <summary>G23 Las cargas: the three points go off at once (the damage, each its DamagedEvent; the scenery, TileChangedEvent).</summary>
    public sealed class ChargesBlownEvent : GameEvent
    {
        public override string T => "chargesBlown";
        public List<Pos> Points { get; set; } = new List<Pos>();
    }

    /// <summary>Flare: reinforcements will land here at the end of the next alien turn.</summary>
    public sealed class ReinforcementsIncomingEvent : GameEvent
    {
        public override string T => "reinforcementsIncoming";
        public Reinforcement R { get; set; } = new Reinforcement();
    }

    /// <summary>New units on the battlefield (reinforcements), already formed.</summary>
    public sealed class SpawnedEvent : GameEvent
    {
        public override string T => "spawned";
        public List<Unit> Units { get; set; } = new List<Unit>();
        public Pod Pod { get; set; } = new Pod();
        public string? Reinforcement { get; set; }
    }

    /// <summary>An inactive pod heads for its next patrol waypoint.</summary>
    public sealed class PatrolEvent : GameEvent
    {
        public override string T => "patrol";
        public string Pod { get; set; } = "";
        public int Index { get; set; }
    }

    // Noise and searching (docs/FASE2.md).

    /// <summary>
    /// Something `by` did was heard `radius` tiles around `tile`. `heard`: the
    /// enemies that now go to look (Unit.heard). The squad's noise also winds up
    /// the Saqueo's horde.
    /// </summary>
    public sealed class NoiseEvent : GameEvent
    {
        public override string T => "noise";
        public Pos Tile { get; set; } = new Pos();
        public double Radius { get; set; } // Fractional: the squad's is louder (rules.ts makeNoise).
        public string? By { get; set; }
        public List<string> Heard { get; set; } = new List<string>();
    }

    /// <summary>It reached what it heard and found nobody: it stops looking for it.</summary>
    public sealed class ForgotEvent : GameEvent
    {
        public override string T => "forgot";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// One of the dead goes after `target`, a soldier it saw (Unit.hunting), `missed` of its turns since it last saw
    /// any of the living; null: it has forgotten them.
    /// </summary>
    public sealed class HuntingEvent : GameEvent
    {
        public override string T => "hunting";
        public string Unit { get; set; } = "";
        public string? Target { get; set; }
        public int Missed { get; set; }
    }

    /// <summary>An enemy turns where it stands to face `facing` (radians, Unit.facing): a pod woken by a soldier, the dead looking round.</summary>
    public sealed class TurnedEvent : GameEvent
    {
        public override string T => "turned";
        public string Unit { get; set; } = "";
        public double Facing { get; set; }
    }

    /// <summary>A soldier searched the furniture on `tile`; `loot` went into the backpack (null: nothing).</summary>
    public sealed class SearchedEvent : GameEvent
    {
        public override string T => "searched";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
        public Loot? Loot { get; set; }
        /// <summary>A run's fight (H3): the gear found that went into the searcher's pack (onto a pile where one lies), …</summary>
        public List<Placed>? Packed { get; set; }
        /// <summary>… what found no room and lies at its feet, and the gear counter after it (RunFight.NextGear).</summary>
        public List<Gear>? Floor { get; set; }
        public int? NextGear { get; set; }
    }

    /// <summary>A room searched, by its id (loot.ts roomAt; docs/FASE8.md §B); what it turned up, as `searched`.</summary>
    /// <summary>G23.1: a locked door opened with the key (MissionState.Locked): unlocked, the key gone from the unit's pack.</summary>
    public sealed class UnlockedEvent : GameEvent
    {
        public override string T => "unlocked";
        public string Unit { get; set; } = "";
        public Pos Tile { get; set; } = new Pos();
        /// <summary>The key's gear id.</summary>
        public string Gear { get; set; } = "";
    }

    public sealed class RoomSearchedEvent : GameEvent
    {
        public override string T => "roomSearched";
        public string Unit { get; set; } = "";
        public int Room { get; set; }
        public Loot? Loot { get; set; }
        /// <summary>A run's fight (H3): as SearchedEvent's.</summary>
        public List<Placed>? Packed { get; set; }
        public List<Gear>? Floor { get; set; }
        public int? NextGear { get; set; }
        /// <summary>Rebuscar (AbilityIds.PatchUp): a room searched again, already searched or not.</summary>
        public bool? Again { get; set; }
    }

    /// <summary>
    /// A run's pack in a fight (H3, RunPack): `gear` moved by `unit`, as `action` says (ItemActions): dropped at its feet;
    /// taken from the floor, arranged or given into a pack at x, y (onto an equal pile there, as much as it takes); put in
    /// a kit place (`slot`), what was there going to x, y of the pack. `ap`: the actions it took (0 or 1).
    /// </summary>
    public sealed class GearMovedEvent : GameEvent
    {
        public override string T => "gearMoved";
        public string Unit { get; set; } = "";
        public string Gear { get; set; } = "";
        public string Action { get; set; } = ""; // ItemActions
        /// <summary>Give: who gets it.</summary>
        public string? To { get; set; }
        /// <summary>Equip: the kit place.</summary>
        public string? Slot { get; set; } // KitSlots
        public int? X { get; set; }
        public int? Y { get; set; }
        public bool? Turned { get; set; }
        public int Ap { get; set; }
    }

    /// <summary>A run's medicine used in a fight (H3), off its pile in the pack: on `target`, who heals as `healed` says.</summary>
    public sealed class GearUsedEvent : GameEvent
    {
        public override string T => "gearUsed";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public string Gear { get; set; } = "";
        /// <summary>Without spending an action: Manos de enfermero. Absent, it takes one.</summary>
        public bool? Free { get; set; }
    }

    /// <summary>The backpack (docs/FASE8.md §C): a thing left on the soldier's tile, free; it becomes `dropped` l&lt;n&gt;.</summary>
    public sealed class LootDroppedEvent : GameEvent
    {
        public override string T => "lootDropped";
        public string Unit { get; set; } = "";
        public int Index { get; set; }
    }

    /// <summary>A thing picked up from the soldier's tile (GameState.dropped), free.</summary>
    public sealed class LootTakenEvent : GameEvent
    {
        public override string T => "lootTaken";
        public string Unit { get; set; } = "";
        public string Id { get; set; } = "";
    }

    /// <summary>A thing handed to a partner next to the soldier, for an action.</summary>
    public sealed class LootGivenEvent : GameEvent
    {
        public override string T => "lootGiven";
        public string Unit { get; set; } = "";
        public string To { get; set; } = "";
        public int Index { get; set; }
    }

    /// <summary>A medicine used from the backpack, for an action; the cure itself comes as `healed` and `cured`.</summary>
    public sealed class MedicineUsedEvent : GameEvent
    {
        public override string T => "medicineUsed";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public int Index { get; set; }
        /// <summary>Without spending an action: Manos de enfermero (Arturo, 7/11). Absent, it takes one.</summary>
        public bool? Free { get; set; }
    }

    /// <summary>A weapon from the backpack taken in hand (or at the belt), for an action: the one it replaces goes into the backpack, or to the floor.</summary>
    public sealed class WeaponEquippedEvent : GameEvent
    {
        public override string T => "weaponEquipped";
        public string Unit { get; set; } = "";
        public int Index { get; set; }
    }

    /// <summary>A vest from the backpack put on (playtest 16/10 #18): its health at once, the new points full.</summary>
    public sealed class VestWornEvent : GameEvent
    {
        public override string T => "vestWorn";
        public string Unit { get; set; } = "";
        public int Index { get; set; }
    }

    /// <summary>A belt thing from the backpack put on the belt (playtest 18/10 #5), for an action: its uses, its ability and what it gives, at once.</summary>
    public sealed class BeltEquippedEvent : GameEvent
    {
        public override string T => "beltEquipped";
        public string Unit { get; set; } = "";
        public int Index { get; set; }
    }

    /// <summary>Apaños (docs/FASE9.md): `amount` of condition back to the weapon in `target`'s hand.</summary>
    public sealed class PatchedEvent : GameEvent
    {
        public override string T => "patched";
        public string Unit { get; set; } = "";
        public string Target { get; set; } = "";
        public double Amount { get; set; } // Fractional when the condition is (Arms.Condition).
    }

    // Night (docs/ALTURA-Y-NOCHE.md).

    /// <summary>A light goes on at night (a Bengala, a fire): whoever stands in it is seen from as far as by day.</summary>
    public sealed class LightOnEvent : GameEvent
    {
        public override string T => "lightOn";
        public Light Light { get; set; } = new Light();
    }

    /// <summary>A Bengala or a fire burns out.</summary>
    public sealed class LightOffEvent : GameEvent
    {
        public override string T => "lightOff";
        public string Id { get; set; } = "";
    }

    /// <summary>A molotov sets the ground on fire (Arturo, 1/11): GameState.fires gets it, for its turns.</summary>
    public sealed class FireLitEvent : GameEvent
    {
        public override string T => "fireLit";
        public string Unit { get; set; } = "";
        public Fire Fire { get; set; } = new Fire();
    }

    /// <summary>A molotov's fire burns out, at the end of the enemy's turn as its last one goes.</summary>
    public sealed class FireOutEvent : GameEvent
    {
        public override string T => "fireOut";
        public string Id { get; set; } = "";
    }

    // ---------------------------------------------------------------- El Toro (H6)

    /// <summary>El Toro roars on first sight: every group on the map wakes, and comes to him.</summary>
    public sealed class RoaredEvent : GameEvent
    {
        public override string T => "roared";
        public string Unit { get; set; } = "";
    }

    /// <summary>
    /// El Toro's charge: the run along `path` (tiles, the last beside the soldier); `target`, the soldier it crashes into,
    /// null if the line was cut before. Both its actions.
    /// </summary>
    public sealed class ChargedEvent : GameEvent
    {
        public override string T => "charged";
        public string Unit { get; set; } = "";
        public List<Pos> Path { get; set; } = new List<Pos>();
        public string? Target { get; set; }
    }

    /// <summary>A soldier knocked down where it stands (Unit.Down): no overwatch, −20 of defence till it gets up.</summary>
    public sealed class KnockedDownEvent : GameEvent
    {
        public override string T => "knockedDown";
        public string Unit { get; set; } = "";
    }

    /// <summary>A soldier gets up as the squad's turn begins, before anything: one of its actions.</summary>
    public sealed class GotUpEvent : GameEvent
    {
        public override string T => "gotUp";
        public string Unit { get; set; } = "";
    }

    /// <summary>What reacts to a walk (Rules.ReactionsAlong, T20).</summary>
    public static class PathReactions
    {
        /// <summary>One of the dead beside the way, that sees the soldier going past (Rules.PassBite).</summary>
        public const string Bite = "bite";
        /// <summary>Whoever keeps watch (Overwatch, the gun's or the blade's).</summary>
        public const string Watch = "watch";
        /// <summary>Whoever suppresses the soldier.</summary>
        public const string Suppress = "suppress";
    }

    /// <summary>An enemy that would react to a walk (Rules.ReactionsAlong): on the path's tile `index`, `unit`, how.</summary>
    public sealed class PathReaction
    {
        public int Index { get; set; }
        public Pos Tile { get; set; } = new Pos();
        public string Unit { get; set; } = "";
        public string Kind { get; set; } = ""; // PathReactions
    }
}

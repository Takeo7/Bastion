using System;
using System.Collections.Generic;
using Bastion.UI.Gear;

namespace Bastion.UI.Strategy
{
    // The runs' base and map (.dev-snapshots/gameplay/runs/PLAN-RUNS.md, H0-DISENO.md), as plain views: the presenter
    // fills them from the campaign's state, the lab with made-up ones.

    /// <summary>
    /// Almacén (H2): the shared stash on the left, the chosen soldier's kit and pack on the right, the clearing with that
    /// soldier between them (Arte's Soldados framing).
    /// </summary>
    [Serializable]
    public sealed class StashScreenView
    {
        public string Head;
        /// <summary>The supplies in the stash, «230 §» (Gears.Supplies): not money, so no coins (Arturo, 16/11).</summary>
        public string Supplies;
        public string SuppliesTip;
        public GearGridView Stash;
        /// <summary>How things are handled, under the stash.</summary>
        public string Hint;
        /// <summary>The soldiers to choose from: the player's own first, then the partner's (shown only).</summary>
        public List<KitTabView> Soldiers = new List<KitTabView>();
        /// <summary>The chosen one's; null, none chosen.</summary>
        public KitView Kit;
    }

    /// <summary>A soldier to choose in Almacén: name, health, whose.</summary>
    [Serializable]
    public sealed class KitTabView
    {
        public string Id;
        public string Name;
        public bool On;
        /// <summary>This player may handle it (Runs.Controls: the partner's too while they are away).</summary>
        public bool Mine;
        /// <summary>
        /// The other seat's, whoever handles it now: its bust's light and studio, as Soldados' (a partner away left them lit
        /// as one's own here and as theirs there, and each screen's light drew the bust again: every frame).
        /// </summary>
        public bool Theirs;
        /// <summary>The partner's colour on theirs («#rrggbb»); null on one's own.</summary>
        public string Color;
        public string Tip;
        /// <summary>In a run, the health left and the most (Run.Hp, Runs.MaxHp); 0, none shown.</summary>
        public int Hp, HpMax;
        /// <summary>
        /// Between stages (U10, Arturo 18/11): one of this player's with a cell it can learn now (Missions.CanSpendPoints),
        /// Soldados' «▲» on its bust.
        /// </summary>
        public bool Points;
        public string PointsTip;
    }

    /// <summary>A soldier's kit (Kit): its six places and its pack.</summary>
    [Serializable]
    public sealed class KitView
    {
        public string Soldier;
        public string Name;
        /// <summary>Under the name: «9 de 12 de salud».</summary>
        public string Line;
        public bool Mine;
        /// <summary>primary, melee, pistol, vest, belt0, belt1, each with its box.</summary>
        public List<GearSlotView> Slots = new List<GearSlotView>();
        public GearGridView Pack;
        /// <summary>On the partner's: whose it is and that it can't be touched.</summary>
        public string Note;
        /// <summary>
        /// Between stages (U10): Soldados' «Tablero de habilidades» under the name, its points to spend, pressing for
        /// them if one's own; null, none (Almacén).
        /// </summary>
        public string Board;
        /// <summary>Its skill points to spend, a number in the key's corner (Arturo, 7/12); 0, none.</summary>
        public int BoardLeft;
        public bool BoardPulse;
        /// <summary>
        /// The characteristics (0.14.23, cuadros 222 and 224; the engine's Characteristics.SheetOf): those in a percent as
        /// bars up to where points can take them, those in units as pieces; null, none shown.
        /// </summary>
        public List<StatRowView> Stats;
        /// <summary>The points of characteristic left to spend, and their words («4 puntos por gastar»; null with none).</summary>
        public int StatLeft;
        public string StatPoints;
        /// <summary>Points can be put now (cuadro 249): one's own soldier, alive, out of a fight.</summary>
        public bool StatOpen;
        /// <summary>The rank's name, by the health under the soldier's name.</summary>
        public string Rank;
    }

    /// <summary>A stop proposed to the vote on the map: which, whose words and colour, and whether it is this player's.</summary>
    [Serializable]
    public sealed class RunProposalView
    {
        public string Node;
        public string Line;
        public string Color;
        public bool Mine;
    }

    /// <summary>A characteristic's row (Characteristics.StatRow).</summary>
    [Serializable]
    public sealed class StatRowView
    {
        public string Id;
        public string Name;
        /// <summary>In pieces (health, actions, movement, armour); else a bar in a percent.</summary>
        public bool Units;
        public int Value;
        /// <summary>What isn't the base nor the points': tiles of the board, gear, rank. In green beside the name.</summary>
        public int Extra;
        /// <summary>Where the bar ends: as far as points can take it («71 % de 85»).</summary>
        public int End;
        /// <summary>What its next rise would make it; null, points don't go here (health, movement, actions, armour) or it rises no more.</summary>
        public int? Next;
        /// <summary>The points its next rise takes, all at once (Arturo's N16, 5/12); 0, none: no «+».</summary>
        public int Cost;
        /// <summary>«+» can be pressed: one's own soldier with the points it takes, and the engine lets it (else it is there, off).</summary>
        public bool Raise;
        public string Tip;
        /// <summary>The points put in it, applied.</summary>
        public int Points;
        /// <summary>
        /// The rises «+» can put before «Aplicar» (cuadro 249), one after another from what it has: the points each takes
        /// and what it leaves it at; up to the first past the points left (its cost still shown), or the last there is.
        /// Empty: none (no points, none of one's own, or it rises no more).
        /// </summary>
        public List<StatRiseView> Rises = new List<StatRiseView>();
    }

    /// <summary>A rise of a characteristic (cuadro 249): the points it takes and what it leaves the figure at.</summary>
    [Serializable]
    public sealed class StatRiseView
    {
        public int Cost;
        public int Value;
    }

    /// <summary>
    /// The map of an expedition (H1): its rows from the start at the bottom to the boss at the top, the ways between the
    /// stages, where the squad is, what can be chosen now; the squad's kits on the right (between stages); «Volver a la base».
    /// </summary>
    [Serializable]
    public sealed class RunMapView
    {
        /// <summary>Which expedition (its chapter and seed), and whether it hasn't gone anywhere yet: the map builds itself once (T9).</summary>
        public string Run;
        public bool Fresh;
        /// <summary>«Expedición · Capítulo 1».</summary>
        public string Head;
        /// <summary>Under it: what to do now («Elige la siguiente etapa.»).</summary>
        public string Line;
        public List<RunNodeView> Nodes = new List<RunNodeView>();
        public List<RunLinkView> Links = new List<RunLinkView>();
        /// <summary>The start's name under it («La base»).</summary>
        public string Start;
        /// <summary>No stage reached yet: the squad at the start.</summary>
        public bool AtStart;
        /// <summary>«Volver a la base», its help and why not (null, it can): an expedition started before G22's only.</summary>
        public string Back;
        public string BackTip;
        public string BackWhy;
        public string SquadHead;
        public List<KitTabView> Squad = new List<KitTabView>();
        public KitView Kit;
        /// <summary>The stop the squad is at (H4), over the map; null, none.</summary>
        public StopView Stop;
        /// <summary>
        /// La Lata's trunk (Baúl de La Lata, cuadro 165), while it can be reached (Runs.TrunkOpen: on the map between stages
        /// and at the stops); null without it. Its head, «BAÚL».
        /// </summary>
        public GearGridView Trunk;
        public string TrunkHead;
        /// <summary>
        /// A stage proposed to the vote (two players, ChooseNodeAction): its id, whose («Propuesta de Ana», «Tu propuesta») and
        /// in whose colour, on the map itself (cuadro 132); null, none.
        /// </summary>
        public string Proposed;
        public string ProposedLine;
        public string ProposedColor;
        /// <summary>This player's own proposal (Retirar beside the stop), or the partner's (Aceptar and Rechazar).</summary>
        public bool ProposedMine;
        /// <summary>
        /// Every stop proposed now, one a player at most (0.14.23: Runs.WayProposals; Arturo's report of 29/11, «si dos
        /// jugadores proponen rutas a la vez, mostrar ambas… cada una con el color del jugador»). Proposed and the rest
        /// above are the first's.
        /// </summary>
        public List<RunProposalView> Proposals = new List<RunProposalView>();
        /// <summary>
        /// The stop the partner has picked on their map, not proposed yet (N10, Arturo 5/12: Red's PlayerInfo.Picked), and
        /// their colour: its way and its symbol in it; null, none.
        /// </summary>
        public string PartnerPicked;
        public string PartnerColor;
        /// <summary>The stage card's words: «Ir a esta etapa» and its two heads; the legend's.</summary>
        public string Go;
        public string WhatHead;
        public string WhereHead;
        public List<string> Legend = new List<string>();
    }

    /// <summary>A stage on the map: where it sits, what it is (if it is seen), its weather or wake, how far the squad got.</summary>
    [Serializable]
    public sealed class RunNodeView
    {
        public string Id;
        /// <summary>1–7, from the bottom; its place in its row of `Cols`.</summary>
        public int Row, Col, Cols;
        /// <summary>Not seen yet: dark, without kind nor modifier (RunMap.Visible).</summary>
        public bool Hidden;
        public string Name;
        /// <summary>The HUD's icon of its kind.</summary>
        public string Icon;
        /// <summary>A stop (no fight): drawn apart from the fights.</summary>
        public bool Stop;
        public bool Boss;
        /// <summary>Passed by the squad; where it is now; one it can go to now.</summary>
        public bool Done, At, Open;
        /// <summary>Night, storm, the horde awake: its name and icon; null, none.</summary>
        public string Modifier;
        public string ModifierIcon;
        /// <summary>Modifiers: night, storm, awake (its badge's colour).</summary>
        public string ModifierId;
        /// <summary>One an event left (H4: RunNode.Added, or RunState.Pending on the fights to choose): a second badge.</summary>
        public string AddedId;
        public string AddedIcon;
        /// <summary>A special map (the hospital, the offices…: Arturo, 17/11): its place's drawing as a third badge; null, none.</summary>
        public string SiteIcon;
        /// <summary>
        /// Its place's picture on the map (Resources/Strategy/MapaSitios, Arturo's, 7/12): the place's id, «country-houses»
        /// for the country with houses, the boss's «factory»; null, a stop with none (its symbol of always).
        /// </summary>
        public string SiteArt;
        /// <summary>A line under its name, in red: a Rescate with no seat left in La Lata (N2, 17/11: Lore.RescueNoSeatTag).</summary>
        public string Warn;
        /// <summary>One it can go to, but can't now (ChooseNodeRefusal); null, it can.</summary>
        public string Why;
        /// <summary>Its card on hover after the name: what it is, where, how hard, its modifier.</summary>
        public List<string> Card = new List<string>();
        /// <summary>
        /// The stage card in parts (cuadros 126 and 132; Producto's review 16), seen only: «Etapa · fila 4»; its danger (0,
        /// none: a stop); what to do; where (the place's name, its drawing, its line); its modifiers' lines.
        /// </summary>
        public string Kicker;
        public int Danger;
        public string What;
        public string Place;
        public string PlaceIcon;
        public string PlaceLine;
        public List<string> Notes = new List<string>();
        /// <summary>The warning's whole line on the card («Sin plaza libre»'s, Lore.RescueNoSeat); null, none.</summary>
        public string WarnLine;
    }

    /// <summary>A way between two stages (From null: from the start).</summary>
    [Serializable]
    public sealed class RunLinkView
    {
        public string From, To;
        /// <summary>The way the squad took; the ways it can take now; to a stage not seen yet.</summary>
        public bool Taken, Open, Dim;
    }

    /// <summary>
    /// A stop on the way (H4), over the map: the Refugio's rest, the Trueque's wares, a Suceso's two options, a
    /// Superviviente asking to come; what happened once answered; «Seguir» (with two, once both have asked).
    /// </summary>
    [Serializable]
    public sealed class StopView
    {
        /// <summary>refuge, trade, event, survivor.</summary>
        public string Kind;
        /// <summary>The stop's kind over the title («TRUEQUE»).</summary>
        public string Kicker;
        public string Title;
        public string Text;
        /// <summary>An event's two, a survivor's yes and no; none once answered.</summary>
        public List<StopOptionView> Options = new List<StopOptionView>();
        /// <summary>What happened; null, not answered yet.</summary>
        public string Outcome;
        /// <summary>The Trueque: what is on offer, and the supplies the player's soldiers carry.</summary>
        public List<WareView> Wares = new List<WareView>();
        public string Purse;
        /// <summary>The § in La Lata's trunk, which pay too (cuadro 167); null with none.</summary>
        public string PurseTrunk;
        /// <summary>Whose pack a ware goes into («Va a la mochila de Rafael»: the soldier chosen on the right).</summary>
        public string For;
        /// <summary>The same, by its name only, by the wares' head (U2: «→ Rafael»); `For` on hover.</summary>
        public string ForName;
        /// <summary>That only what the soldiers carry counts on an expedition, not the stash (B18).</summary>
        public string PurseNote;
        /// <summary>
        /// The Trueque's other side (M10, cuadro 141): what the chosen soldier wears and carries that the trader takes, each at
        /// what it pays (Price, «+45»), why not now; whose it is (OffersFrom); null, no such side (not a Trueque).
        /// </summary>
        public List<WareView> Offers;
        public string OffersFrom;
        /// <summary>With more than one of this player's soldiers: how to offer another's (OffersOther); null, one only.</summary>
        public string OffersOther;
        /// <summary>«Seguir»; on, this player has asked; why not yet (answer first); the partner awaited.</summary>
        public string Leave;
        public bool LeaveOn;
        public string LeaveWhy;
        /// <summary>A Refugio's «Volver a la base» (G22, U21), after «Seguir»: asked first (EndAsk); why not; null, none.</summary>
        public string Home;
        public string HomeTip;
        public string HomeWhy;
        public string Waiting;
        /// <summary>With two: the answer goes to a vote (the plate shows it).</summary>
        public string Vote;
    }

    [Serializable]
    public sealed class StopOptionView
    {
        public int Index;
        public string Label;
        /// <summary>What it does, short, beside the button («+25 § · horda despierta en la siguiente etapa»).</summary>
        public string Short;
        public string Why;
    }

    /// <summary>A ware of the Trueque: the thing, what it costs, why it can't be had now.</summary>
    [Serializable]
    public sealed class WareView
    {
        public GearItemView Gear;
        public string Price;
        public string Why;
        /// <summary>On the side offered (M10): that it is worn, not in the pack («Lo lleva puesto»); null, in the pack.</summary>
        public string Note;
        /// <summary>Short of supplies for it (U2): its price red, the reason on hover rather than under its name.</summary>
        public bool Short;
        /// <summary>
        /// On the side offered, where it is when not on the soldier (cuadro 167: La Lata's trunk, «BAÚL»), a mark by its name
        /// as «PUESTO», with its help; not asked before it goes, as what is worn is.
        /// </summary>
        public string Tag;
        public string TagTip;
    }

    /// <summary>
    /// The Taller and the Chatarrero (cuadros 164 and 165), the base's tab beside the Almacén, whose grid stays on the left:
    /// what the Taller makes, each with «Hacer» and its price, from the stash's §; and what of the stash the Chatarrero takes,
    /// each with what it pays and «Cambiar». Each list null without its upgrade.
    /// </summary>
    [Serializable]
    public sealed class WorkshopView
    {
        public string MakesHead;
        public List<WareView> Makes;
        public string OffersHead;
        public string OffersSub;
        public List<WareView> Offers;
        /// <summary>Nothing in the stash the Chatarrero takes.</summary>
        public string OffersNone;
    }

    /// <summary>Mejoras (H2): the base's six, each with its level, what the next costs and «Mejorar» (a vote with two).</summary>
    [Serializable]
    public sealed class UpgradesView
    {
        public string Head;
        public string Supplies;
        public string SuppliesTip;
        public List<UpgradeRowView> Rows = new List<UpgradeRowView>();
        /// <summary>The groups the rows go in, in order (cuadro 164: Soldados, Expedición, Base); each row's `Group` is one's id.</summary>
        public List<UpgradeGroupView> Groups = new List<UpgradeGroupView>();
    }

    /// <summary>A group of upgrades, a column of the screen (cuadro 164): its id and its title.</summary>
    [Serializable]
    public sealed class UpgradeGroupView
    {
        public string Id;
        public string Title;
    }

    [Serializable]
    public sealed class UpgradeRowView
    {
        public string Id;
        public string Name;
        /// <summary>What the next level does (or, at the top, what it does now): its sentence, on hover since U3.</summary>
        public string Line;
        /// <summary>The same in figures (U3, cuadro 157): «4 → 6 plazas», «+2 filas».</summary>
        public string Delta;
        /// <summary>Its group's id (cuadro 164): squad, run or base.</summary>
        public string Group;
        public int Level, Levels;
        /// <summary>The level in words beside its marks (B12): «Sin mejorar», «Nivel 1 de 3», «Nivel 3 de 3: al máximo».</summary>
        public string LevelText;
        /// <summary>«120 §»; null at the top.</summary>
        public string Price;
        /// <summary>«Mejorar», «Al máximo».</summary>
        public string Button;
        /// <summary>Why not now (Runs.UpgradeRefusal); null, it can.</summary>
        public string Why;
        public string Tip;
    }
}

using System;
using System.Collections.Generic;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// Escuadra (screen.ts renderSquad): the squad lined up by La Lata, one's own soldiers to pick on the left, the
    /// partner's on the right, who is ready, the mission and LANZAR at the bottom, a card under each figure.
    /// </summary>
    [Serializable]
    public sealed class SquadView
    {
        /// <summary>«No hay ninguna misión elegida.»: then only this and «Ir al mapa».</summary>
        public string Empty;
        public string MineHead;
        public string MineTip;
        public List<PickRowView> Mine = new List<PickRowView>();
        /// <summary>In a siege, under the head (#58): how to post one's defenders, or the one in hand's; null, none.</summary>
        public string PostHelp;
        /// <summary>«Que empiece junto al Bastión», for the one in hand with a post; null, none.</summary>
        public string PostHome;
        public string PartnerHead;
        /// <summary>«Los elige su jugador».</summary>
        public string PartnerTip;
        public List<PickRowView> Partner = new List<PickRowView>();
        /// <summary>Each player and whether they are ready (only with both connected); empty, none.</summary>
        public List<ReadyView> Ready = new List<ReadyView>();
        public string Title;
        /// <summary>«DE NOCHE»; null, by day.</summary>
        public string Night;
        /// <summary>The briefing, with **bold** and ==the goal== (offerBriefing).</summary>
        public string Briefing;
        /// <summary>The living's warning (LIVING_TIP), in amber; null, none.</summary>
        public string Warning;
        /// <summary>«LANZAR MISIÓN», «DEFENDER EL BASTIÓN», «A PUNTO».</summary>
        public string Launch;
        public bool LaunchReady;
        /// <summary>The partner is ready and waits for this player: the button glows.</summary>
        public bool LaunchWaiting;
        public bool LaunchEnabled = true;
        public string LaunchWhy;
        /// <summary>«Volver al Bastión»; null for the first story mission.</summary>
        public string Back;
        /// <summary>One card per pad, in order.</summary>
        public List<LineupCardView> Cards = new List<LineupCardView>();
    }

    /// <summary>A soldier's row in a squad list: hexagon, name, rank, a chip (✓, 2 misiones).</summary>
    [Serializable]
    public sealed class PickRowView
    {
        public string Id;
        public string Name;
        public string Accent;
        public float[] Skills = new float[6];
        public int Rank;
        /// <summary>«Fogueado · 6 puntos gastados en el tablero».</summary>
        public string RankTip;
        public string Chip;
        /// <summary>good, bad, warn or null.</summary>
        public string ChipTone;
        public string ChipTip;
        public bool In;
        public bool Enabled = true;
        public string Tip;
        /// <summary>The siege's defender in hand, to post on the clearing.</summary>
        public bool Picked;
        /// <summary>Their sheet in short, by the list while the pointer is on the row (Arturo, 1/11 #2).</summary>
        public SoldierPeekView Peek;
    }

    /// <summary>
    /// A soldier's sheet in short (Arturo, 1/11 #2): the rank, health, aim and movement, the weapon and the belt, the
    /// board's abilities, and their wounds or bite.
    /// </summary>
    [Serializable]
    public sealed class SoldierPeekView
    {
        public string Name;
        /// <summary>«Fogueada · tuya».</summary>
        public string Kicker;
        public List<PeekStatView> Stats = new List<PeekStatView>();
        /// <summary>«Fusil de asalto · Machete».</summary>
        public string Weapon;
        /// <summary>«Botiquín · Granada de humo»; null, nothing.</summary>
        public string Belt;
        /// <summary>The runs' kit (M4, Arturo 23/11): the vest worn; null, none.</summary>
        public string Vest;
        /// <summary>The runs' pack: «3 cosas · le queda sitio», «Llena», «Vacía»; null, not shown.</summary>
        public string Pack;
        /// <summary>The experience's lines with bars filled («Disparo 2 · Forma física 1»); null, none yet.</summary>
        public string Experience;
        /// <summary>«2 puntos por gastar»; null, none.</summary>
        public string Points;
        /// <summary>The board's abilities by name; empty, none yet.</summary>
        public List<string> Abilities = new List<string>();
        /// <summary>«Sin heridas», «Heridas · 2 misiones», «Mordisco · se convierte en 3 días».</summary>
        public string Health;
        /// <summary>good, bad, warn or null.</summary>
        public string HealthTone;
    }

    [Serializable]
    public sealed class PeekStatView
    {
        /// <summary>«Salud», «Puntería», «Movimiento».</summary>
        public string Name;
        public string Value;
    }

    [Serializable]
    public sealed class ReadyView
    {
        public string Name;
        public string Color;
        public bool Ready;
        /// <summary>«A punto para salir», «A punto para defender», «Aún elige la escuadra».</summary>
        public string Tip;
    }

    /// <summary>
    /// The card under a figure of the line-up (Escuadra and the debrief): the bust, the name, a line or two under it,
    /// «×» to take them out; an empty pad says «Libre» (and maybe «Reclutar»).
    /// </summary>
    [Serializable]
    public sealed class LineupCardView
    {
        /// <summary>null: an empty pad.</summary>
        public string Id;
        public string Name;
        public string Accent;
        /// <summary>Under the name: «Fogueada»; in the debrief «ILESO», «HERIDAS · 2 MISIONES», «CAÍDO EN COMBATE».</summary>
        public List<string> Lines = new List<string>();
        /// <summary>«CAÍDO»: the card in red.</summary>
        public bool Fallen;
        /// <summary>A woman's: «CAÍDA» on it (Lore, 23/11); unknown (the survivor fallen after joining, with no soldier), «CAÍDO».</summary>
        public bool Female;
        public bool Removable;
        public bool Ready;
        /// <summary>What the mission taught (learnedTags): «+4 Disparo», «▲ DISPARO +8 %», «+1 Habilidad».</summary>
        public List<LearnedView> Learned = new List<LearnedView>();
        /// <summary>An empty pad: «Libre», a hint under it, or a recruit's button.</summary>
        public string EmptyLabel;
        public string EmptyHint;
        public string Recruit;
        public bool RecruitEnabled = true;
        public string Tip;
        /// <summary>The stage's report (U10): «1 punto por gastar», a key to the soldier's board; null, none.</summary>
        public string Learn;
        /// <summary>
        /// One who never became a soldier (Id «»: the survivor left outside La Lata, R23 B8): their bust's own key, their look
        /// as the fight had it (null: a body of their sex by their name) and the seed they were dressed by there.
        /// </summary>
        public string Bust;
        public Bastion.Engine.Appearance Look;
        public string BustSeed;
    }

    [Serializable]
    public sealed class LearnedView
    {
        /// <summary>skill (a line's tag in its colour), bar (a bar filled: «▲»), point («→ +2 Habilidades»).</summary>
        public string Kind;
        /// <summary>A point's: how many the mission gave.</summary>
        public int Count = 1;
        /// <summary>The line's place in SkillIds.All (its colour); −1, none.</summary>
        public int Line = -1;
        public string Text;
        public string Tip;
    }

    /// <summary>The debrief (screen.ts renderDebrief): the result, the haul, what changed, the lines, the story's page.</summary>
    [Serializable]
    public sealed class DebriefView
    {
        public bool Victory;
        public string Result;
        public string Mission;
        public List<HaulView> Haul = new List<HaulView>();
        public List<ChipView> Events = new List<ChipView>();
        /// <summary>Fallen, the base's damage («En la base: 2 rotas…» with «Construir»), the night.</summary>
        public List<DebriefLineView> Lines = new List<DebriefLineView>();
        /// <summary>The story's page after the mission, open by CONTINUAR; null, none.</summary>
        public string Story;
        public string Continue;
        public List<LineupCardView> Cards = new List<LineupCardView>();
    }

    /// <summary>A tile of the haul: its icon and figure; the story's goal first and larger.</summary>
    [Serializable]
    public sealed class HaulView
    {
        public string Icon;
        public string Figure;
        public bool Big;
        /// <summary>Supplies and rounds (Arturo, 29/11, cuadro 223): the haul's first section, the things in the one under it.</summary>
        public bool Stock;
        /// <summary>A better weapon than the usual (purple).</summary>
        public bool Better;
        /// <summary>The runs: the gear's kind and type, for Arte's picture (GearPictures) in place of the icon.</summary>
        public string Kind;
        public string Type;
        /// <summary>A unique's id (Uniques.Of), for its own picture (cuadro 248); null, none.</summary>
        public string Unique;
        public string Tip;
    }

    [Serializable]
    public sealed class DebriefLineView
    {
        public string Text;
        /// <summary>A button at the end of the line (Construir); null, none.</summary>
        public string Button;
        public bool Bad;
    }
}

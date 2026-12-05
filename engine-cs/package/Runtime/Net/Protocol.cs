using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;

namespace Bastion.Net
{
    // The messages between a player's app and the host (protocol.ts ClientMessage, campaignMessageSchema and
    // ServerMessage). Each one a class told by its `t`, as in TypeScript.
    // New since TypeScript: `version` in hello and welcome (two apps of different builds must not play together),
    // `report` (the client's telemetry and errors, which went by POST to /__report) and `replaced` (the WebSocket's close
    // code 4000: TCP has none). The campaign and the base: with the engine's types (Types/Campaign.cs, CampaignCommand.cs;
    // the base's screens, BaseViews, are there too). Left for later: real time.

    /// <summary>The screen the room is on (protocol.ts RoomPhase): the lobby, the campaign's base, or a mission.</summary>
    public static class RoomPhases
    {
        public const string Lobby = "lobby";
        public const string Base = "base";
        public const string Mission = "mission";
    }

    /// <summary>The joint decisions that wait for the partner's answer (protocol.ts DeadlineKind); a base proposal comes with the base.</summary>
    public static class DeadlineKinds
    {
        public const string Proposal = "proposal";
        public const string Evac = "evac";
        public const string Abandon = "abandon";
    }

    /// <summary>The maps a skirmish is played on (protocol.ts skirmishMapSchema).</summary>
    public static class SkirmishMaps
    {
        public const string Plaza = "plaza";
        public const string City = "city";
        public const string Wilds = "wilds";
        public const string Facility = "facility";
        public const string Torre = "torre";
        public const string Roadside = "roadside";
        public const string Industrial = "industrial";
        public const string Bastion = "bastion";

        public static readonly IReadOnlyList<string> All = new[] { Plaza, City, Wilds, Facility, Torre, Roadside, Industrial, Bastion };
    }

    /// <summary>What a player's app says to the host.</summary>
    public abstract class ClientMessage
    {
        public abstract string T { get; }
    }

    /// <summary>The seat asked for: by token if the app has one, else by name (a free seat, or one of that name nobody plays).</summary>
    public sealed class HelloMessage : ClientMessage
    {
        public override string T => "hello";
        public string Name { get; set; } = "";
        public string? Token { get; set; }
        public string? Version { get; set; }
    }

    /// <summary>
    /// Is there a game here? (LanSweep; cuadro 199, Arturo 28/11: «Sí, buscar en la red»): the room answers `here`, what its
    /// beacon says, and closes. Without a seat, and from the house only, as everything.
    /// </summary>
    public sealed class WhoMessage : ClientMessage
    {
        public override string T => "who";
    }

    /// <summary>A skirmish (the only game of the first milestone).</summary>
    public sealed class StartMessage : ClientMessage
    {
        public override string T => "start";
        public string? Mission { get; set; } // MissionKinds
        public string? Map { get; set; } // SkirmishMaps
        public bool? Veterans { get; set; }
        public bool? Night { get; set; }
    }

    public sealed class NewMissionMessage : ClientMessage
    {
        public override string T => "newMission";
        public string? Mission { get; set; }
        public string? Map { get; set; }
        public bool? Night { get; set; }
    }

    /// <summary>
    /// Back to the main menu, for both (campaignMessageSchema): from the base; from a skirmish, over or not (it ends there);
    /// from a campaign mission under way, which waits as it is for «Continuar campaña» (playtest 19/10, #7).
    /// </summary>
    public sealed class BackToMenuMessage : ClientMessage
    {
        public override string T => "backToMenu";
    }

    /// <summary>The same as backToMenu (the base's own button).</summary>
    public sealed class LeaveCampaignMessage : ClientMessage
    {
        public override string T => "leaveCampaign";
    }

    /// <summary>
    /// A campaign afresh, from the lobby (or from the base of one lost, N8): the one there was is kept as it was, next to
    /// the save.
    /// </summary>
    public sealed class NewCampaignMessage : ClientMessage
    {
        public override string T => "newCampaign";
        /// <summary>
        /// N9 (Arturo, 22/11, cuadro 114): the level it is played at, chosen now and never changed (LevelIds); null, Difícil,
        /// as every game before. One the room doesn't know starts nothing.
        /// </summary>
        public string? Level { get; set; }
        /// <summary>
        /// Nota 14 del 28/11 (cuadro 202; Arturo, 29/11): a game of runs goes out on its run at once, one soldier a player, La
        /// Lata at the map's foot to choose the first stop (Runs.Begin), without the base's «Elegir soldados» nor «Partir». The
        /// game's start screen sends it; null, into the base with no run, as before.
        /// </summary>
        public bool? Straight { get; set; }
    }

    /// <summary>Back to the campaign: to its mission left half played, as it was, or else to the base.</summary>
    public sealed class ContinueCampaignMessage : ClientMessage
    {
        public override string T => "continueCampaign";
    }

    /// <summary>A campaign mission over: back to the base.</summary>
    public sealed class ReturnToBaseMessage : ClientMessage
    {
        public override string T => "returnToBase";
    }

    /// <summary>An order on the base (campaign.ts executeCampaignCommand).</summary>
    public sealed class CampaignCmdMessage : ClientMessage
    {
        public override string T => "ccmd";
        public CampaignCommand? Cmd { get; set; }
    }

    /// <summary>Which base screen the player is looking at (BaseViews), shown to the partner.</summary>
    public sealed class BaseViewMessage : ClientMessage
    {
        public override string T => "baseView";
        public string View { get; set; } = "";
    }

    /// <summary>
    /// Building on the base (docs/FASE12.md §11.7): the piece in hand and where it points, for the partner to see; no piece
    /// once it is put down or the build mode closed. Passed on as it comes, never kept.
    /// </summary>
    public sealed class BaseCursorMessage : ClientMessage
    {
        public override string T => "baseCursor";
        public string? Piece { get; set; } // PieceIds
        public int X { get; set; }
        public int Y { get; set; }
        public int Rot { get; set; }
    }

    /// <summary>Ends the current mission for both players: asked of the partner first, if here (playtest 16/10).</summary>
    public sealed class AbandonMessage : ClientMessage
    {
        public override string T => "abandon";
    }

    public sealed class AbandonAnswerMessage : ClientMessage
    {
        public override string T => "abandonAnswer";
        public bool Accept { get; set; }
    }

    /// <summary>Ask for a full snapshot (the client detected a gap in the event stream).</summary>
    public sealed class SyncMessage : ClientMessage
    {
        public override string T => "sync";
    }

    public sealed class CmdMessage : ClientMessage
    {
        public override string T => "cmd";
        public Command? Cmd { get; set; }
    }

    /// <summary>The unit selected and the tile under the pointer, shown to the partner.</summary>
    public sealed class PresenceMessage : ClientMessage
    {
        public override string T => "presence";
        public string? Unit { get; set; }
        public Pos? Tile { get; set; }
    }

    /// <summary>Marks a tile for the partner ("go here", "this enemy").</summary>
    public sealed class PingMessage : ClientMessage
    {
        public override string T => "ping";
        public Pos Tile { get; set; } = new Pos();
        public string Kind { get; set; } = "point"; // point | enemy
        /// <summary>Dragged before letting go (Arturo, 29/11): an arrow from Tile to here, a direction; null, the point alone.</summary>
        public Pos? To { get; set; }
    }

    /// <summary>A move planned without the command, shown to the partner; no tile withdraws it.</summary>
    public sealed class PlanMessage : ClientMessage
    {
        public override string T => "plan";
        public string Unit { get; set; } = "";
        public Pos? Tile { get; set; }
    }

    /// <summary>
    /// The game went out of sight (its window minimized or behind another, the laptop asleep) or came back: while away, a
    /// dropped connection keeps its turn and the command longer. Always answered with `room`, which the client takes as
    /// proof the connection survived the sleep.
    /// </summary>
    public sealed class AwayMessage : ClientMessage
    {
        public override string T => "away";
        public bool Away { get; set; }
    }

    /// <summary>This screen has played every event it was sent (`idle`), or has some to play: the turn clock runs only meanwhile (Arturo, 22/10).</summary>
    public sealed class IdleMessage : ClientMessage
    {
        public override string T => "idle";
        public bool Idle { get; set; }
    }

    /// <summary>
    /// The game's menu opened (Esc) or closed in a mission (Arturo, 28/10): while either player has it open, the mission
    /// waits for both (no orders, no turn clock, the screens hold what they play). A drop takes it away; back with the
    /// menu still open, the app says it again (ClientSession.Pause).
    /// </summary>
    public sealed class PauseMessage : ClientMessage
    {
        public override string T => "pause";
        public bool Paused { get; set; }
    }

    /// <summary>
    /// N4 (Arturo, 5/12): this player asks whoever holds the mission paused to go on (`resumeAsked` to them). Only a
    /// request: the pause stays until its holder closes the menu. At most one every Room.ResumeAskMs; more are dropped.
    /// </summary>
    public sealed class ResumeAskMessage : ClientMessage
    {
        public override string T => "resumeAsk";
    }

    /// <summary>
    /// N10 (Arturo, 5/12): the stop this player has picked on the run's map, before proposing it; null, none. No order:
    /// the room keeps it on the seat while on the base and says it in PlayerInfo.Picked, for the partner's map.
    /// </summary>
    public sealed class MapPickMessage : ClientMessage
    {
        public override string T => "mapPick";
        public string? Node { get; set; } // RunNode.Id
    }

    /// <summary>A line for the host's red.log: how the screen draws (`[rend …]`), an error, a hang.</summary>
    public sealed class ReportMessage : ClientMessage
    {
        public override string T => "report";
        public string Line { get; set; } = "";
    }

    /// <summary>What the host says to a player's app.</summary>
    public abstract class ServerMessage
    {
        public abstract string T { get; }
    }

    /// <summary>The answer to `who` (LanSweep): what the room's beacon says (LanBeacon.Beacon), for the start screen's card.</summary>
    public sealed class HereMessage : ServerMessage
    {
        public override string T => "here";
        public string Name { get; set; } = "";
        public List<string> Players { get; set; } = new List<string>();
        public string Phase { get; set; } = "";
        public string Version { get; set; } = "";
    }

    /// <summary>The seat given: its token (kept by the app), its slot, where the partner can connect, and the host's version.</summary>
    public sealed class WelcomeMessage : ServerMessage
    {
        public override string T => "welcome";
        public string Token { get; set; } = "";
        public int Slot { get; set; }
        public List<HostAddress>? Hosts { get; set; }
        public string? Version { get; set; }
    }

    public sealed class PlayerInfo
    {
        public int Slot { get; set; }
        public string Name { get; set; } = "";
        public string Color { get; set; } = "";
        public bool Connected { get; set; }
        /// <summary>Their game out of sight (the `away` message): back soon, their turn waits.</summary>
        public bool? Away { get; set; }
        /// <summary>Their game's menu open in the mission (the `pause` message): the mission waits for both.</summary>
        public bool? Paused { get; set; }
        /// <summary>N10: the stop they have picked on the run's map (the `mapPick` message), on the base only; null, none.</summary>
        public string? Picked { get; set; }
        /// <summary>
        /// Not connected, but still counted as here this many ms more (Room.ActiveSlots): the grace after a drop, or after
        /// a mission opened again without them. Null when connected or past it.
        /// </summary>
        public long? GraceMs { get; set; }
    }

    /// <summary>The campaign there is, for the lobby's «Continuar campaña»: how far it went, and the mission left half played.</summary>
    public sealed class SavedCampaign
    {
        // The campaign of before the runs: its day, outings, Marea and the Bastión's level (0 in one of runs).
        public int Day { get; set; }
        public int Missions { get; set; }
        public int Doom { get; set; }
        public int Level { get; set; }
        /// <summary>The runs (16/11): the chapter open; 0 in a campaign of before.</summary>
        public int Chapter { get; set; }
        /// <summary>The row of the node last reached in the run under way (RunNode.Row, 1 to RunMap.Rows); 0 before the first; null in the base.</summary>
        public int? Row { get; set; }
        /// <summary>The campaign's soldiers alive, not only the squad's.</summary>
        public int Soldiers { get; set; }
        /// <summary>The supplies (§) in the stash.</summary>
        public int Supplies { get; set; }
        /// <summary>Nodes entered in all the campaign (CampaignState.NodesPlayed).</summary>
        public int NodesPlayed { get; set; }
        /// <summary>
        /// The mission (in the runs, the node) left half played, by its name; in the room's message also the one being played
        /// (R22: the window of whoever comes into it, AppFlow.WindowFor); null without one.
        /// </summary>
        public string? InMission { get; set; }
        /// <summary>N9: the game's level (LevelIds; a game of before, Difícil); null in a campaign of before the runs.</summary>
        public string? GameLevel { get; set; }

        /// <summary>
        /// The room's (RoomMessage) and the start screen's (SaveStore.Peek, «Continuar partida», 0.12.24) from the same
        /// place: `campaign` told, with `inMission` the mission left half played; null without one, or with one over.
        /// </summary>
        public static SavedCampaign? Of(CampaignState? campaign, string? inMission)
        {
            if (campaign == null || campaign.Outcome != null) return null;
            if (Campaign.IsRuns(campaign))
            {
                var run = campaign.Run;
                var at = run?.At != null ? run.Nodes.Find((n) => n.Id == run.At) : null;
                return new SavedCampaign
                {
                    Chapter = campaign.Chapter ?? 1,
                    Row = run == null ? (int?)null : at?.Row ?? 0,
                    Soldiers = campaign.Soldiers.Count((s) => s.Alive),
                    Supplies = Runs.StashSupplies(campaign),
                    NodesPlayed = campaign.NodesPlayed ?? 0,
                    InMission = inMission,
                    GameLevel = Levels.Of(campaign).Id,
                };
            }
            return new SavedCampaign { Day = campaign.Day, Missions = campaign.MissionsFlown ?? 0, Doom = campaign.Doom, Level = Progression.BastionLevel(campaign.Level), InMission = inMission };
        }
    }

    /// <summary>Who is in the room and which screen it is on.</summary>
    public sealed class RoomMessage : ServerMessage
    {
        public override string T => "room";
        public List<PlayerInfo> Players { get; set; } = new List<PlayerInfo>();
        public string Phase { get; set; } = RoomPhases.Lobby;
        public SavedCampaign? SavedCampaign { get; set; }
        /// <summary>A campaign from before the runs kept aside (SaveStore.OutdatedLabel): its file's name, for the lobby to say so.</summary>
        public string? SetAside { get; set; }
        /// <summary>The save wouldn't start (Room): which copy the game goes on from, or that none would, said for the players; null if it started.</summary>
        public string? Restored { get; set; }
    }

    /// <summary>The whole campaign: sent whole after every change (it is small beside a mission).</summary>
    public sealed class CampaignMessage : ServerMessage
    {
        public override string T => "campaign";
        public CampaignState? State { get; set; }

        /// <summary>
        /// A run's stage just over: its line, as the host's red.log has it (Room.StageLine), for the partner's red.log too (Producto,
        /// 23/11: whoever hosts, both players' games say how each stage went). Null in every other.
        /// </summary>
        public string? Line { get; set; }
    }

    /// <summary>The base screen the partner is on.</summary>
    public sealed class PartnerBaseViewMessage : ServerMessage
    {
        public override string T => "baseView";
        public int Slot { get; set; }
        public string View { get; set; } = "";
    }

    /// <summary>The piece the partner has in hand on the base, and where it points.</summary>
    public sealed class PartnerBaseCursorMessage : ServerMessage
    {
        public override string T => "baseCursor";
        public int Slot { get; set; }
        public string? Piece { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Rot { get; set; }
    }

    public sealed class SnapshotMessage : ServerMessage
    {
        public override string T => "snapshot";
        public GameState? State { get; set; }
    }

    /// <summary>What a command (or the host itself) made happen, in order; `seq` the state's after them, `by` whose command.</summary>
    public sealed class EventsMessage : ServerMessage
    {
        public override string T => "events";
        public List<GameEvent> Events { get; set; } = new List<GameEvent>();
        public int Seq { get; set; }
        public int? By { get; set; }
    }

    public sealed class PartnerPresenceMessage : ServerMessage
    {
        public override string T => "presence";
        public int Slot { get; set; }
        public string? Unit { get; set; }
        public Pos? Tile { get; set; }
    }

    public sealed class PartnerPingMessage : ServerMessage
    {
        public override string T => "ping";
        public int Slot { get; set; }
        public Pos Tile { get; set; } = new Pos();
        public string Kind { get; set; } = "point";
        public Pos? To { get; set; }
    }

    public sealed class PartnerPlanMessage : ServerMessage
    {
        public override string T => "plan";
        public int Slot { get; set; }
        public string Unit { get; set; } = "";
        public Pos? Tile { get; set; }
    }

    /// <summary>N4: the partner (`slot`, `name`) asks this player, who holds the mission paused, to go on (`resumeAsk`).</summary>
    public sealed class ResumeAskedMessage : ServerMessage
    {
        public override string T => "resumeAsked";
        public int Slot { get; set; }
        public string Name { get; set; } = "";
    }

    /// <summary>A command the rules refused, and why (for the player who sent it).</summary>
    public sealed class RejectedMessage : ServerMessage
    {
        public override string T => "rejected";
        public string Message { get; set; } = "";
    }

    /// <summary>
    /// A joint decision waits for the partner (playtest 2026-10-14, #28): a call to evacuate or to leave goes ahead on
    /// its own after `ms` more milliseconds, counted on the client's own clock; no `ms`, it was answered.
    /// </summary>
    public sealed class DeadlineMessage : ServerMessage
    {
        public override string T => "deadline";
        public string Kind { get; set; } = ""; // proposal | evac | abandon
        public long? Ms { get; set; }
        /// <summary>
        /// J02 (5/12): with Ms null, the wait ran out and the room answered for whoever didn't (Accepted: its answer). A
        /// return home is answered no (cuadro 232: the expedition goes on, Lore's HomeVoteText.Expired); the rest, yes.
        /// </summary>
        public bool? Expired { get; set; }
        public bool? Accepted { get; set; }
    }

    /// <summary>One player's turn clock: milliseconds left of the turn's total, and whether it runs now.</summary>
    public sealed class TurnClock
    {
        public long Left { get; set; }
        public long Total { get; set; }
        public bool Running { get; set; }
    }

    /// <summary>The squad's turn clock (Arturo, 22/10), each player's, by slot; none outside the squad's turn.</summary>
    public sealed class TurnClockMessage : ServerMessage
    {
        public override string T => "turnClock";
        public List<TurnClock>? Clocks { get; set; }
    }

    /// <summary>The host is shutting down (its app quit): the game is saved; don't wait for it to come back.</summary>
    public sealed class ClosingMessage : ServerMessage
    {
        public override string T => "closing";
    }

    /// <summary>This seat was opened in another window: this one gives it up.</summary>
    public sealed class ReplacedMessage : ServerMessage
    {
        public override string T => "replaced";
    }

    /// <summary>Something refused: before the welcome, the hello itself (a name taken, a full game, another version).</summary>
    public sealed class ErrorMessage : ServerMessage
    {
        public override string T => "error";
        public string Message { get; set; } = "";
    }
}

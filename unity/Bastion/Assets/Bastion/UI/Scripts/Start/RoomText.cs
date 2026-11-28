using System.Linq;
using Bastion.Engine;
using Bastion.Net;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The room menu's words (lobby.ts of the 0.10.1; Lore reviews them): who is in, where the partner joins, the
    /// campaign to go on with or a new one, and the skirmish's sheet (the mission, the map, day or night, start).
    /// </summary>
    public static class RoomText
    {
        public const string Commanders = "Comandantes";
        public const string Connecting = "Conectando…";
        public const string WaitingPlayer = "Esperando jugador…";
        public const string Connected = "En línea";
        public const string Offline = "Sin conexión";
        public const string Away = "Ausente";
        /// <summary>
        /// The room as a screen of the game (cuadro 124, Arturo 23/11): its title, the start screen's «Multijugador»;
        /// this app's seat; where the partner sees this game (Lore's, 23/11; the card quoted by StartText.JoinOf itself, so
        /// the two never part).
        /// </summary>
        public static string Title => StartText.Two;
        public const string You = "Tú";
        /// <summary>(«En tu misma red»: Lore, 0.14.17, all on the house's network.)</summary>
        public static string InviteSeen(string name) => string.IsNullOrEmpty(name)
            ? $"Quien juegue contigo en tu misma red verá tu partida en «{StartText.Two}» de su app."
            : $"Quien juegue contigo en tu misma red verá «{StartText.JoinOf(name)}» en «{StartText.Two}».";
        public const string Mission = "Misión";
        public const string Map = "Mapa";
        public const string Hour = "Hora";
        public const string Day = "De día";
        public const string DayAbout = "Como siempre";
        public const string Night = "De noche";
        public const string NightAbout = "Se ve poco, salvo bajo las farolas. Más muertos y más botín.";
        public const string StartAlone = "Empezar en solitario";
        public const string StartAloneAbout = "Controlarás a todos los soldados";
        public const string StartTwo = "Empezar escaramuza";
        public const string StartTwoAbout = "Cada uno manda a la mitad";
        /// <summary>Back on the start screen because the same seat was opened from another window or app of this computer (Lore, 23/10).</summary>
        public const string Replaced = "Has abierto la partida en otra ventana, y esta se ha desconectado.";

        /// <summary>
        /// How the partner joins, for the game's menu (Esc) in the base and in the mission: hosting while they aren't in
        /// (Gameplay, 14/11), as DrawInvite in the room's menu: the line of where they will see this game (0.14.17, «Todo en
        /// local»: no addresses, router nor key). Null otherwise.
        /// </summary>
        public static Bastion.UI.Hud.InviteView InviteOf(Bastion.Client.Net.NetLink link)
        {
            if (link == null || !link.Hosting || link.PartnerConnected) return null;
            var name = link.LastRoom?.Players.FirstOrDefault(p => p.Slot == link.Slot)?.Name ?? link.LastName;
            return new Bastion.UI.Hud.InviteView { Line = InviteSeen(name) };
        }

        // The main page and a new campaign's question (lobby.ts renderMain, renderConfirm).
        public const string Continue = StartText.Continue;
        public const string NewCampaign = "Nueva partida";
        public const string NewCampaignAbout = "Expediciones desde una base compartida";
        public const string Skirmish = "Escaramuza";
        public const string SkirmishAbout = "Una misión suelta, sin consecuencias";
        public const string SkirmishBlocked = "Antes, acabad la etapa a medias";
        public const string Back = "Volver";
        public const string AskAgain = "¿Empezar de cero?";
        public const string AskAlone = "¿Empezar sin el otro jugador?";
        public const string AloneText = "El otro jugador aún no ha entrado. Puedes empezar igualmente: cuando entre, tomará el mando de 4 soldados.";
        public const string Cancel = "Cancelar";
        public const string Wait = "Esperar";
        public const string StartAgain = "Empezar de cero";
        public const string StartNew = "Empezar";

        /// <summary>«8 salidas · Nivel 3 · Marea 5/12», or the mission left half played (lobby.ts renderMain).</summary>
        public static string Saved(SavedCampaign s)
        {
            // The runs (Red, 16/11: Chapter is 0 in a campaign of before; Lore's words, TEXTOS-GUARDADO.md).
            if (s.Chapter > 0)
            {
                if (s.InMission != null) return $"Capítulo {s.Chapter} · Etapa a medias: {s.InMission}";
                var where = s.Row == null ? "En la base" : s.Row == 0 ? "Antes de la etapa 1" : $"Etapa {s.Row} de {Bastion.Engine.RunMap.Rows}";
                return $"Capítulo {s.Chapter} · {where} · {(s.Soldiers == 1 ? "1 soldado" : $"{s.Soldiers} soldados")} · {s.Supplies} §";
            }
            if (s.InMission != null) return $"Misión a medias: {s.InMission}";
            var outings = Lore.OutingsMark(s.Missions);
            return $"{outings.Substring(0, 1)}{outings.Substring(1).ToLowerInvariant()} · Nivel {s.Level} · {Lore.DoomName(s.Level)} {s.Doom}/12";
        }

        /// <summary>«Etapa a medias: Saqueo · Campo»: a stage left half played (also the loading sheet's, R22).</summary>
        public static string HalfPlayed(string stage) => $"Etapa a medias: {stage}";

        /// <summary>
        /// Under «Continuar partida», after the chapter and level (StartText.SavedLine; cuadro 124): where the game is, «Etapa 3
        /// de 7 · 4 soldados · 245 §» or the stage left half played; a campaign of before the runs, as Saved.
        /// </summary>
        public static string SavedWhere(SavedCampaign s)
        {
            if (s.Chapter <= 0) return Saved(s);
            if (s.InMission != null) return HalfPlayed(s.InMission);
            var where = s.Row == null ? "En la base" : s.Row == 0 ? "Antes de la etapa 1" : $"Etapa {s.Row} de {Bastion.Engine.RunMap.Rows}";
            return $"{where} · {(s.Soldiers == 1 ? "1 soldado" : $"{s.Soldiers} soldados")} · {s.Supplies} §";
        }

        /// <summary>
        /// The saved campaign the new one replaces (renderConfirm): as «Continuar partida» says it (Lore, 24/11: «7 etapas
        /// jugadas» beside «Etapa 3 de 7» read as two games), «(capítulo 1 · etapa 3 de 7 · 4 soldados · 245 §)».
        /// </summary>
        public static string Replaces(SavedCampaign s) => s.Chapter > 0
            // (Not «partida» three times on the room's «Nueva partida»: cuadro 171, Lore's yes.)
            ? $"La guardada (capítulo {s.Chapter} · {Lower(SavedWhere(s))}) se sustituye por una nueva."
            : $"La campaña guardada ({Lore.OutingsMark(s.Missions).ToLowerInvariant()}) se sustituye por una nueva.";

        static string Lower(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);

        /// <summary>A campaign from before the 0.7 kept aside (setAsideNote).</summary>
        public static string SetAside(string file)
        {
            // The campaign from before the expeditions (Red, 16/11: save.antes-de-las-runs.json; Lore's words).
            if ((file ?? "").Contains("antes-de-las-runs")) return $"La campaña anterior no se puede continuar con esta versión. Queda guardada aparte, en {file}. Con «Nueva partida» empezáis la de las expediciones.";
            var release = System.Text.RegularExpressions.Regex.Match(file ?? "", @"antes-(\d+\.\d+)");
            return $"Vuestra campaña anterior está guardada aparte, en {file}: {(release.Success ? $"con la {release.Groups[1].Value}" : "con esta versión")} empieza una nueva.";
        }

        /// <summary>The maps of the first milestone: the city alone (lobby.ts MAPS).</summary>
        public static readonly (string Id, string Name, string About)[] Maps = { ("city", "Ciudad", "Edificios, azoteas y calles") };

        /// <summary>
        /// The missions: their names (setup.ts MISSION_NAMES, from the engine's Setup once it is in C#) and what each is
        /// (lobby.ts MISSIONS).
        /// </summary>
        public static readonly (string Id, string Name, string About)[] Missions =
        {
            ("elimination", "Limpieza", "Abatid a todo lo que haya en el mapa."),
            ("recovery", "Botín", "Recuperad la carga y salid " + Lore.Bus.In + "."),
            ("sabotage", "Sabotaje", "Apagad la alarma antes de que acabe la cuenta atrás."),
            ("hack", "Arreglar la radio", "Llegad a la radio y arregladla. Si falla, salta la alarma."),
            // Not «el VIP»: neither an English acronym nor always a man (Lore, 23/10).
            ("rescue", "Rescate", "Llegad hasta la persona retenida y sacadla con vida."),
            ("scavenge", "Saqueo", "Registrad las casas y salid con lo que podáis: cada ruido trae más muertos."),
        };
    }
}

using System.Collections.Generic;

namespace Bastion.Engine
{
    public static partial class Lore
    {
        // ------------------------------------------------------------------ quit

        /// <summary>
        /// Leaving the game from the desktop app (the Esc menu in a mission, the
        /// base's menu, the lobby): «Salir», as the start menu's (Arturo, cuadro 171:
        /// fewer words). The room saves after every action, so nothing is lost; what
        /// changes is the partner's side.
        /// </summary>
        public static class QuitText
        {
            public const string Button = "Salir";
            public const string Title = "¿Salir?";
            public const string Saved = "La partida queda guardada tal como está.";
            public const string SavedMission = "La partida queda guardada tal como está, con la misión a medias.";
            public const string Accept = "Salir";
            public const string Refuse = "Seguir";
        }

        /// <summary>For the host, with the partner connected: the server stops with the app. «Alojas tú la partida: si sales, Ana se desconecta hasta que vuelvas a abrirla.» Not «en tu ordenador»: on iOS it is an iPad or an iPhone (Lore, 7/11).</summary>
        public static string QuitHostWarning(string partner)
        {
            return $"Alojas tú la partida: si sales, {partner} se desconecta hasta que vuelvas a abrirla.";
        }

        /// <summary>For the guest in a mission, with the host connected: the turns go on, and the host commands an absent player's soldiers (Content.CommandsFor, since 17/10).</summary>
        public static string QuitGuestWarning(string partner)
        {
            return $"{partner} sigue la misión sin ti, y manda en tus soldados hasta que vuelvas.";
        }

        /// <summary>For the guest when the host's game closes (client net.ts): the notice, its second line and, in a browser, the button.</summary>
        public static class HostClosed
        {
            public const string Back = "Cuando la vuelva a abrir, podrás entrar de nuevo.";
            public const string Retry = "Volver a entrar";
            /// <summary>«Volver a entrar» with the game still closed.</summary>
            public const string NotYet = "Aún no está abierta.";
            /// <summary>In the app: back to its start screen.</summary>
            public const string Home = "Ir al inicio";
        }

        /// <summary>
        /// The saved games' picker (0.14.18: notes of 28/11, third PDF, #6; cuadro 202: up to SavesText.Cap a mode): opened by
        /// «Continuar», alone and in Multijugador. Each game by its name, by default who played its last session, and when.
        /// </summary>
        /// <summary>
        /// N4 (Arturo, 5/12): the menu pauses the game only in one's own turn. Whoever sees the other's pause can ask them to
        /// go on: a request, the pause stays until they close the menu, and it can be asked again a while later (Red's).
        /// UI's HudText keeps the rest of the pause («Partida en pausa…»).
        /// </summary>
        public static class PauseText
        {
            /// <summary>The key, for whoever sees the other's pause.</summary>
            public const string Ask = "Pedir que siga";
            /// <summary>In the menu of whoever paused.</summary>
            public static string AskedBy(string? name) => $"{(string.IsNullOrEmpty(name) ? "El otro jugador" : name)} pide seguir.";
            /// <summary>Under «MENÚ» when it is opened in the other's turn: the game goes on.</summary>
            public static string Running(string? name) => $"Turno de {(string.IsNullOrEmpty(name) ? "tu compañero" : name)}: la partida no se para.";
        }

        public static class SavesText
        {
            public const int Cap = 5;
            public const string Title = "Partidas guardadas";
            public const string Empty = "No hay ninguna partida guardada.";
            /// <summary>The default name: «Arturo y Ana», «Arturo»; alone, where no name is asked (#7), «Partida 3» by `n`.</summary>
            public static string DefaultName(IReadOnlyList<string>? names, int n)
            {
                var who = new List<string>();
                if (names != null) foreach (var name in names) if (!string.IsNullOrWhiteSpace(name) && !who.Contains(name.Trim())) who.Add(name.Trim());
                if (who.Count == 0) return $"Partida {n}";
                return who.Count == 1 ? who[0] : $"{string.Join(", ", who.GetRange(0, who.Count - 1))} y {who[who.Count - 1]}";
            }
            /// <summary>When it was last played, by the clock of this computer: «Hoy, 21:40», «Ayer, 19:05», «26 de noviembre, 18:30», another year's with it.</summary>
            public static string When(System.DateTime when, System.DateTime now)
            {
                var time = $"{when.Hour}:{when.Minute:00}";
                if (when.Date == now.Date) return $"Hoy, {time}";
                if (when.Date == now.Date.AddDays(-1)) return $"Ayer, {time}";
                var day = $"{when.Day} de {Months[when.Month - 1]}";
                return when.Year == now.Year ? $"{day}, {time}" : $"{day} de {when.Year}, {time}";
            }
            private static readonly string[] Months = { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
            public const string Rename = "Renombrar";
            public const string NameLabel = "NOMBRE DE LA PARTIDA";
            public const string Save = "Guardar";
            public const string Delete = "Borrar";
            public static string DeleteTitle(string name) => $"¿Borrar «{name}»?";
            public const string DeleteText = "Se borra para siempre: no se puede recuperar.";
            public const string Cancel = "Cancelar";
            /// <summary>«Nueva partida» with the mode's Cap games saved: one is deleted first. The modes as the menu names them (cuadro 230).</summary>
            public static string Full(bool two) => $"Ya hay {Cap} partidas {(two ? "de multijugador" : "de un jugador")} guardadas. Borra una para empezar otra.";
        }

        /// <summary>«Arturo ha cerrado la partida.»; without the host's name, a neutral one.</summary>
        public static string HostClosedLine(string? host = null)
        {
            return !string.IsNullOrEmpty(host) ? $"{host} ha cerrado la partida." : "Quien aloja la partida la ha cerrado.";
        }

        /// <summary>Back to the window (minimised, or the laptop asleep) while the dead socket comes back (client net.ts).</summary>
        public const string RejoinLine = "Volviendo a la partida…";

        /// <summary>
        /// Joining when the host can't be reached (cuadro 172, Arturo 26/11: say why and what to touch; NetLink, by
        /// ClientSession.Unreached's cause). `where` is the address tried, «192.168.1.20:41391».
        /// </summary>
        public static class JoinText
        {
            /// <summary>
            /// No route at once on a Mac: the app without «Red local» (macOS confuses it with several copies, and every
            /// version is a new app: Red, 26/11). `version` names the app as macOS lists it, «Bastión 0.14.12».
            /// </summary>
            public static string NoLocalNetworkMac(string version) => $"Este Mac no deja a Bastion usar la red local: en Ajustes del Sistema › Privacidad y seguridad › Red local, activa «Bastion {version}». Si salen otras versiones de Bastion, bórralas.";
            /// <summary>The same on iOS: `device` is «iPhone» or «iPad».</summary>
            public static string NoLocalNetworkIos(string device) => $"Este {device} no deja a Bastion usar la red local: en Ajustes › Privacidad y seguridad › Red local, activa Bastion.";

            // ---- 0.14.17, «todo en local» (Arturo, 28/11; producto/CONTRATO-0.14.17-local.md §3): the card on the same
            // network, no addresses, no key, no router, no Tailscale. `name` is the host's, as its card says it; null going back
            // in by the address kept (NetLink).

            /// <summary>The start screen while nothing is heard yet (the beacon, or the sweep of the network: cuadro 199).</summary>
            public const string Searching = "Buscando partidas en tu red…";
            /// <summary>Nothing heard after a few seconds (causes 4, 6 and 7, which the app can't tell apart).</summary>
            public const string NoneHeard = "¿No sale la partida? Los dos tenéis que estar en la misma red de casa (no en la wifi de invitados), con la misma versión y sin VPN.";
            /// <summary>No address of a home network at all: `device`, «ordenador», «iPhone» or «iPad».</summary>
            public static string NoNetwork(string device) => $"Este {device} no está conectado a ninguna red. Conéctalo a la de casa para jugar a dos.";
            /// <summary>Cause 1: the way to the home network goes through a VPN or Tailscale, joining or hosting.</summary>
            public const string Vpn = "Tienes una VPN o Tailscale encendida, y por ella no se llega a la red de casa. Apágala para jugar a dos.";
            /// <summary>Cause 3: a game heard of another version, on its card instead of hiding it: «0.14.15», «0.14.16».</summary>
            public static string OtherVersion(string? name, string theirs, string mine) => string.IsNullOrEmpty(name)
                ? $"Hay una partida abierta de la {theirs}, y tú tienes la {mine}. Poned los dos la misma versión."
                : $"{name} tiene abierta una partida de la {theirs}, y tú tienes la {mine}. Poned los dos la misma versión.";
            /// <summary>The card pressed, no route to it from here, and no VPN found (that is Vpn).</summary>
            public static string NoRouteTo(string? name) => $"Desde aquí no se llega a {GameOf(name)}. Mirad que los dos estéis en la misma red de casa y sin VPN.";
            /// <summary>The card pressed, nobody listening any more: the game closed since it was heard.</summary>
            public static string GameClosed(string? name) => $"{Capital(GameOf(name))} ya no está abierta: que vuelva a pulsar «Alojar».";
            /// <summary>Cause 5: heard, but no answer in NetLink.ConnectTimeoutMs and no VPN here: the host's firewall or VPN.</summary>
            public static string NoAnswerFrom(string? name) => $"{Capital(GameOf(name))} sale aquí, pero no deja entrar. En el ordenador {(string.IsNullOrEmpty(name) ? "que la aloja" : $"de {name}")}, mirad que no haya una VPN encendida y que el cortafuegos deje entrar a Bastion (en el Mac: Ajustes del Sistema › Red › Cortafuegos › Opciones).";
            /// <summary>Cause 5 seen by the host: the Mac's firewall shuts it (Red reads it with socketfilterfw, NetLink.HostNotice).</summary>
            public static string FirewallMac(string version) => $"El cortafuegos de este Mac no deja entrar a nadie en la partida: en Ajustes del Sistema › Red › Cortafuegos › Opciones, permite las conexiones entrantes de «Bastion {version}».";

            private static string GameOf(string? name) => string.IsNullOrEmpty(name) ? "la partida" : $"la partida de {name}";
        }
    }
}

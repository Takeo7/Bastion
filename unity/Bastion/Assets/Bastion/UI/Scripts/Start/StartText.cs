using Bastion.Client.Net;

namespace Bastion.UI.Start
{
    /// <summary>
    /// The start screen's words (Arturo's notes of 14/11, menu-inicial; 0.12.24): the main menu's keys, «Partida
    /// multijugador»'s entries, and what is asked (the name); no help under them (Lore reviews
    /// them, docs/UNITY-UI.md §6). Red's NetLink gives its own texts for what fails (Failed).
    /// </summary>
    public static class StartText
    {
        public const string Title = "BASTION";

        // The main menu (p1), in this order; «Continuar» only with a game saved. (Arturo, 26/11: fewer words, «Salir», not
        // «Salir de Bastión»; Producto's table, Lore to review.)
        public const string Continue = "Continuar";
        /// <summary>Under it, the saved game's chapter and level (cuadro 125).</summary>
        public static string SavedLine(int chapter, string level) => Bastion.UI.Hud.LevelPicker.Asked ? $"Capítulo {System.Math.Max(1, chapter)} · {level}" : $"Capítulo {System.Math.Max(1, chapter)}";
        public const string New = "Nueva partida";
        public const string Two = "Multijugador";
        public const string Settings = "Ajustes";
        public const string Quit = "Salir";
        public const string Back = "Volver";

        // I01/N3 (Arturo, 5/12; cuadro 234): «Jugar», and in it the two modes, each with its own saved games («Single player»
        // called «Un jugador»: cuadro 230).
        public const string Play = "Jugar";
        public const string Solo = "Un jugador";

        // «Multijugador» (p2): to host; to join the game heard on the network (0.14.17, Arturo: «Todo en local», no addresses).
        public const string Host = "Alojar";
        /// <summary>In the infinitive as «Alojar» (Lore, 23/11; Producto's review: two forms of the verb side by side).</summary>
        public static string JoinOf(string name) => $"Unirse a {name}";

        // What is asked: the name (before a new game; before anything else while there is none).
        // Under the name, the verb of what was pressed (Lore, 15/11: «Seguir» is staying, in «¿Salir de Bastión?»).
        public const string NameLabel = "TU NOMBRE";
        public const string NameMissing = "Escribe tu nombre.";
        public const string Start = "Empezar";
        public const string ContinueGo = "Continuar";
        public const string HostGo = "Alojar";
        public const string Join = "Unirse";

        // While it goes.
        public const string Opening = "Abriendo la partida…";
        public static string Entering(string name) => $"Entrando en la partida de {name}…";
        public static string Version(string v) => $"versión {v}";

        /// <summary>
        /// «iPad» or «iPhone», what this one is (SystemInfo.deviceModel: «iPad13,18», «iPhone17,1»); anything else, as
        /// NetLink's, is an iPhone (the simulator says «arm64», the touch lab on the Mac its model).
        /// </summary>
        public static string Device => UnityEngine.SystemInfo.deviceModel.StartsWith("iPad") ? "iPad" : "iPhone";

        /// <summary>
        /// «Se guardan en este ordenador» (the settings, on the base's menu and the start screen's), or on this iPad or iPhone:
        /// by the finger (GameInput.Touch), so the touch lab says what the phone says (Lore, 0.14.25).
        /// </summary>
        public static string SettingsHere => Bastion.Client.GameInput.Touch ? $"Se guardan en este {Device}." : "Se guardan en este ordenador.";
    }
}

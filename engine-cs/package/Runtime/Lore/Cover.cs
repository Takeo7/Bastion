using System.Collections.Generic;

namespace Bastion.Engine
{
    public static partial class Lore
    {
        // ------------------------------------------------------------------- cover

        /// <summary>
        /// Cover hides from the dead too (docs/PRUEBA-2026-11-05-ARTURO.md #4): whatever stands between the zombie and
        /// the soldier, as for shots; behind low cover they see and notice at 3/4 of their range, behind high cover at
        /// half; hiding counts the most it hides, never both. The help's title and its rules, a line each, as NightText.
        /// </summary>
        public static class CoverText
        {
            public const string Label = "La cobertura y los zombis";
            public static readonly IReadOnlyList<string> Rules = new[]
            {
                "La cobertura también oculta de los zombis. Cuenta la que haya entre el zombi y el soldado, como en los disparos.",
                "Detrás de cobertura baja, un zombi ve y nota al soldado a tres cuartos de la distancia de siempre; detrás de cobertura alta, a la mitad.",
                "Esconderse no se suma a la cobertura: escondido, a la mitad, tenga cobertura o no.",
            };
        }

        /// <summary>
        /// La Horda (note 9, Arturo 28/11: «más descriptivo pero simple»; cuadro 209: «Más corta»): what it is, that the
        /// squad's noise fills the meter, and that at 90 dB a wave comes (Rules.CallHorde, Content.Horde). A line each, for the
        /// noise meter's help (Tip, a line under another) and the Glossary.
        /// </summary>
        public static class HordeText
        {
            public static readonly IReadOnlyList<string> Lines = new[]
            {
                "La horda son los muertos que llegan de fuera del mapa: cada turno entran unos pocos por los bordes.",
                "Vuestro ruido llena el medidor, y no se vacía solo. Disparar lo llena mucho; andar, nada.",
                "A 90 dB se oye venir una oleada: un grupo grande que entra por un borde en el siguiente turno de los muertos.",
            };
            public static string Tip => string.Join("\n", Lines);
        }

        /// <summary>
        /// Defence and dodge as the player sees them (M6, Arturo 23/11: «No me queda claro que aporta la esquiva exactamente ni
        /// defensa»; Gameplay's rule, gameplay/notas-23-11/M5-M7.md): defence takes its points off the attacker's odds
        /// (Aim.PreviewShot, as cover does), dodge turns its percent of what hits into grazes at half damage, crits first
        /// (ResolveShot). Both against whatever rolls (shots, overwatch, blows, bites, El Toro's fist), neither against
        /// explosions, gas, fire, falls or the scream. With the number, under the pointer, wherever the figure is: the
        /// soldier's sheet, the battle's card, an enemy's file, the board's totals (cuadro 116).
        /// </summary>
        public static class GuardText
        {
            /// <summary>
            /// Note 6 (Arturo, 28/11) and note 7 of 29/11 («No se entiende nada»): cuadro 215, «Una palabra cada una», his own
            /// two sentences with their figures. And then (Arturo, 29/11: «Esquiva es que te den menos y Defensa que te hagan la
            /// mitad de daño»): the names swapped where the player sees them, the rules and the code's names as they were. So
            /// Defense (the code's, Unit.Defense) is shown as «Esquiva»: «Te dan menos veces. −10 a la puntería de quien te ataca.»
            /// </summary>
            public static string Defense(int n) => n > 0
                ? $"Te dan menos veces. −{n} a la puntería de quien te ataca."
                : n < 0 ? $"Te dan más veces. +{-n} a la puntería de quien te ataca."
                : "Sin esquiva propia: cuentan la cobertura y «Cubrirse».";
            /// <summary>Dodge (the code's), shown as «Defensa» since 29/11: «Te duele menos. 20 % de recibir solo medio daño cuando te dan.»</summary>
            public static string Dodge(int n) => n > 0
                ? $"Te duele menos. {n} % de recibir solo medio daño cuando te dan."
                : "Sin defensa: se gana con las barras de Forma física y en el tablero.";
            /// <summary>Armour in the same tone (cuadro 215): «Cada golpe te hace menos daño. −1 de daño a cada golpe que te llega.»</summary>
            public static string Armor(int n) => n <= 0 ? "Sin blindaje." : $"Cada golpe te hace menos daño. −{n} de daño a cada golpe que te llega.";
            /// <summary>The line under either: what they count against.</summary>
            public const string Against = "Vale contra disparos, golpes y mordiscos. No contra explosiones, fuego ni caídas.";
        }
    }
}

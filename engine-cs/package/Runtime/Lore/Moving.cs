using System.Collections.Generic;

namespace Bastion.Engine
{
    public static partial class Lore
    {
        // ------------------------------------------------------------------ moving

        /// <summary>
        /// The movement apart from the actions (docs/PRUEBA-2026-11-05-ARTURO.md #14): points a turn, a tile each and
        /// never a diagonal (Arturo, 7/11), spent in stretches before and after acting; running is all of it at once, in one stretch
        /// (Paths.IsRun; Arturo, 6/11), and the stretch that spends it all, at once or after others, teaches Forma física
        /// (Paths.SpendsAll); whatever ends the turn spends what is left. A soldier stays in play while it has anything left, or
        /// till its turn is ended (DoneCommand; Arturo, 7/11). The help's title and its rules, a line each,
        /// as NightText.
        /// </summary>
        public static class MoveText
        {
            public const string Label = "Moverse";
            public static readonly IReadOnlyList<string> Rules = new[]
            {
                $"Cada turno, un soldado tiene {Content.ApPerTurn} acciones ({Content.ApPerTurn + 1} desde Veterano) y {Content.SoldierMobility} puntos de movimiento. Cada casilla cuesta un punto, y nadie se mueve en diagonal.",
                $"Mientras la escuadra está oculta, cada soldado tiene {Content.ConcealedMobility} puntos más: {Content.SoldierMobility + Content.ConcealedMobility}. Al romperse la ocultación, pierde {Content.ConcealedMobility} de los que le queden ese turno.",
                $"Moverse no gasta acciones, y el movimiento se reparte en tramos, antes y después de actuar: mover 3, disparar y mover los {Content.SoldierMobility - 3} que quedan.",
                "Correr es gastar todo el movimiento de una vez, en un solo tramo, y se oye. Repartido en tramos, no se corre.",
                // N2 (Arturo, 22/11, cuadros 119 and 122); cuadro 189 (28/11): the health it takes, Paths.FallDamageOf.
                $"Bajar de una planta por una ventana, sin escalera, es saltar. Quita salud aunque lleve blindaje: {FallRange(1)} desde la planta 1, y {FallRange(2)} desde la planta 2. Puede matar. No hace ruido.",
                "Si el soldado llega por la escalera con el movimiento que le queda, baja por ella. Si solo llega saltando, se avisa antes y hay que hacer clic otra vez. Cargando a alguien no se salta.",
                // Cuadros 189 and 195 (Arturo, 28/11: the steps are tiles, for the dead too; Flights.CanStopAt); cuadro 196: whatever
                // is done by hand to one on a step, only along the flight (Aim.InMeleeReach, Paths.StepBetween).
                "En la escalera, cada peldaño es una casilla: se puede parar en él y disparar desde él, sin cobertura. Se entra solo por el pie o por el rellano. A quien está en un peldaño solo se le golpea, se le cura o se le pasa algo a lo largo de la escalera, nunca por encima de la barandilla. Y la cierra: nadie pasa por su lado, sea soldado o muerto.",
                "Forma física se llena con el tramo que gasta todo el movimiento, de una vez o tras otros tramos.",
                "Solo Vigilancia (también la de cuerpo a cuerpo), Nadie pasa, Cubrirse y Esconderse acaban el turno, y gastan también el movimiento que quede.",
                "Un soldado sigue en juego mientras le queden acciones o movimiento. Para dejarlo antes, termina su turno: pierde lo que le quede.",
                "Entre dos jugadores, se juega un soldado cada vez: el mando pasa al otro cuando el tuyo ya no tiene nada o terminas su turno.",
                "El turno acaba solo cuando nadie tiene acciones ni movimiento. Si no, pulsa «Terminar turno».",
                $"Un zombi tiene {Content.UndeadActions} acción y {Content.ZombieMobility} puntos de movimiento: un mordisco por turno.",
                // Cuadros 190 and 195 (Arturo, 28/11: «Un turno siempre», «Frena al primero»; Rules.MoveAlong, Paths.BreaksDoors).
                "Un muerto que va a por alguien o hacia un ruido y llega a una puerta cerrada se para y la rompe: pierde el turno y hace ruido. Los de detrás pasan. Una puerta rota ya no se cierra.",
                "Los muertos que no van a por nadie ni hacia un ruido no cruzan puertas cerradas. Las puertas con llave no las rompe nadie.",
            };
        }

        /// <summary>Cuadro 189: «1 o 2», the health a fall off `storeys` takes (Paths.FallDamageOf), for MoveText and the Glossary's «Saltar».</summary>
        private static string FallRange(int storeys)
        {
            var (min, max) = Paths.FallDamageOf(storeys);
            return min == max ? $"{min}" : max == min + 1 ? $"{min} o {max}" : $"de {min} a {max}";
        }

        /// <summary>
        /// N2 (Arturo, 22/11, cuadros 119 and 122): a jump down off a storey without a ladder hurts, through armour, and may kill;
        /// cuadro 189 (28/11): from storeys × Content.FallDamage to Content.FallExtra more (Paths.FallDamageOf; along a way,
        /// Paths.FallDamageAlong). The way's note under the destination, as the fire's («Fuego en el camino: −2 de salud»;
        /// Paths.FallAlong), and the first click's warning: the jump goes on the second.
        /// </summary>
        public static class JumpText
        {
            /// <summary>
            /// Cuadro 189: «Salto de una planta: −1 o −2 de salud»; «…, y puede morir» when the most reaches `hp`, «…, y muere»
            /// when the least does (a «,», not a second «:»). Three or more values, «de −2 a −4 de salud».
            /// </summary>
            public static string Note(int storeys, int min, int max, int hp)
            {
                var n = System.Math.Max(1, storeys);
                var loss = min == max ? $"−{min}" : max == min + 1 ? $"−{min} o −{max}" : $"de −{min} a −{max}";
                var line = $"Salto de {(n == 1 ? "una planta" : $"{n} plantas")}: {loss} de salud";
                return min >= hp ? $"{line}, y muere" : max >= hp ? $"{line}, y puede morir" : line;
            }

            /// <summary>The first click's: «Salto de 2 plantas: −2 o −3 de salud. Haz clic otra vez para saltar.»</summary>
            public static string Ask(int storeys, int min, int max, int hp, bool touch) => $"{Note(storeys, min, max, hp)}. {(touch ? "Toca" : "Haz clic")} otra vez para saltar.";

            /// <summary>Carrying someone there is no jumping (cuadro 122): why a tile reached only by a jump is out of reach.</summary>
            public const string Carrying = "Cargando a alguien no se salta: hay que bajar por la escalera.";
        }

        /// <summary>
        /// Note 12 (Arturo, 28/11): a walk cut short because someone came into the way since it was planned (WalkBlockedEvent).
        /// The word over the soldier, as WoundedText.FellFloat; the log's line, with whoever cut it off as the log names them
        /// (a soldier's or a civilian's name, «un corredor»), or null when they aren't in sight; and, when the way not walked
        /// is given back (`back`: the event's Moves), that it is.
        /// </summary>
        public static class WalkText
        {
            public const string Float = "CAMINO CORTADO";
            public static string Blocked(string who, string? by, bool back) =>
                $"{who} se para: {(by != null ? by : "alguien que no se ve")} le corta el paso.{(back ? " Recupera el movimiento que no ha andado." : "")}";
        }

        /// <summary>
        /// Cuadros 190 and 195 (Arturo, 28/11): one of the dead breaks a shut door and its turn is over (DoorBrokenEvent). The
        /// log's line with it as the log names it («un corredor»), or, the door seen and not it, from the other side (no word
        /// over the door: cuadro 197); why a broken door doesn't close (Abilities.DoorBrokenRefusal); «Cerrar la puerta»'s
        /// help (Content's CloseDoor).
        /// </summary>
        public static class DoorText
        {
            public static string Broken(string? who) => who != null ? $"{Capital(who)} rompe la puerta y se le acaba el turno." : "Rompen la puerta desde el otro lado.";
            public const string Refusal = "Esa puerta está rota: ya no se cierra.";
            public const string CloseHelp = "Cierra una puerta abierta que tengas al lado, si no hay nadie en ella. El primer muerto que llega a ella se para y la rompe: pierde el turno y hace ruido. Los de detrás pasan. Rota, ya no se cierra.";
        }

        /// <summary>
        /// Cuadros 189 and 195: a flight shut by whoever stands on one of its steps (nobody goes by them), under the pointer on
        /// a tile of it out of reach for that: a soldier's name, «un corredor», or null when they aren't in sight.
        /// </summary>
        public static class StairText
        {
            public static string Closed(string? who) => who != null ? $"Escalera cerrada: {who} está en un peldaño." : "Escalera cerrada: hay alguien en un peldaño.";
        }

        /// <summary>
        /// The storey shown and how to change it (N4, cuadro 121): the fixed selector («▲ Planta 1 ▼») and, aiming something
        /// thrown, the line with the storey and its keys (the help's «RePág / AvPág»). «Planta», as the game says it everywhere
        /// («Subir de planta», RubbleText.FallLine), not «piso».
        /// </summary>
        public static class FloorText
        {
            public static string Name(int z) => z <= 0 ? "Planta baja" : $"Planta {z}";
            /// <summary>The keys that change it: on the Mac, whose keyboard has no RePág nor AvPág, Fn with the arrows (UI, 23/11).</summary>
            public static string Keys(bool mac) => mac ? "Fn + ↑ / Fn + ↓" : "RePág / AvPág";
            /// <summary>«Planta 1 · RePág / AvPág: cambiar de planta»; on the Mac, «Fn + ↑ / Fn + ↓»; with the finger, the selector's arrows.</summary>
            public static string Aim(int z, bool touch, bool mac = false) => $"{Name(z)} · {(touch ? "▲ ▼" : Keys(mac))}: cambiar de planta";
        }
    }
}

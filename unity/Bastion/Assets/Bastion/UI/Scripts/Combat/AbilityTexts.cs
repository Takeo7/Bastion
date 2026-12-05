using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Bastion.UI.Hud;

namespace Bastion.UI.Combat
{
    /// <summary>
    /// The bar's and the aim's words and figures (game.ts's helpers, UI's: docs/UNITY-UI.md §3.2), worked out from the
    /// engine's own rules so a card says what the server charges: what an ability costs, what is left of it, its damage,
    /// reach and noise, what armour does, whether a hit kills.
    /// </summary>
    public static class AbilityTexts
    {
        /// <summary>Out of rounds in the magazine, on the key itself (Ana, 20/10 #24); a magazine counts shots (Lore, 18/11).</summary>
        public const string ReloadFirst = "Cargador vacío: recarga";

        /// <summary>
        /// Why a choice of Lanzar is off when none are left (Lore, 28/10), instead of the engine's «No quedan usos.»: by
        /// the use it lacks; null for others.
        /// </summary>
        public static string NoneLeft(string charge) =>
            charge == ChargeIds.Grenade ? "No le quedan granadas."
            : charge == ChargeIds.Smoke ? "No le quedan granadas de humo."
            : charge == ChargeIds.Flashbang ? "No le quedan granadas aturdidoras."
            : null;

        /// <summary>Space with nothing armed: the first of these that can be used (game.ts PRIMARY_ATTACKS).</summary>
        public static readonly string[] PrimaryAttacks = { AbilityIds.Shoot, AbilityIds.Pistol, AbilityIds.SecondGun, AbilityIds.Slash };

        /// <summary>
        /// Done by hand on a tile beside the soldier: Registrar, opening or closing a door (playtest 13/10 #2), and the
        /// crowbar's boards off a window (Quitar las tablas: Arturo, 02/11 A11), and El herido's Dejar (U25: on a free tile
        /// beside, a frame on each, never at once).
        /// </summary>
        public static readonly HashSet<string> Hand = new HashSet<string> { AbilityIds.Search, AbilityIds.OpenDoor, AbilityIds.CloseDoor, AbilityIds.Pry, AbilityIds.SetDown };

        /// <summary>A key that folds several abilities into a menu (docs/FASE10.md §4).</summary>
        public sealed class Menu
        {
            public string Id;
            public string Name;
            public string Icon;
            public string[] Members;
            /// <summary>Whether a choice shows, with a box beside the soldier or not.</summary>
            public Func<AbilityView, bool, bool> Shows;
        }

        public static readonly Menu[] Menus =
        {
            // One key to shoot (Arturo, 28/11, note 17: «te aparezca pistola o arma principal como cuando te pones en
            // vigilancia»): pressed, the gun in hand or the pistol; with no pistol, the gun's key as before. «Segunda arma» (N11,
            // 0.14.27), the long gun in the pistol's place, as the pistol.
            new Menu { Id = "menu:shoot", Name = "Disparar", Icon = AbilityIds.Shoot, Members = new[] { AbilityIds.Shoot, AbilityIds.Pistol, AbilityIds.SecondGun }, Shows = (v, crate) => true },
            new Menu { Id = "menu:watch", Name = "Vigilancia", Icon = AbilityIds.Overwatch, Members = new[] { AbilityIds.Overwatch, AbilityIds.OverwatchMelee }, Shows = (v, crate) => true },
            // The molotov before the grenades, as it comes before them (Arturo, 01/11 #10).
            new Menu { Id = "menu:throw", Name = "Lanzar", Icon = AbilityIds.Stone, Members = new[] { AbilityIds.Stone, AbilityIds.Molotov, AbilityIds.Grenade, AbilityIds.Smoke, AbilityIds.Flashbang }, Shows = (v, crate) => true },
            new Menu { Id = "menu:investigate", Name = "Registrar", Icon = AbilityIds.SearchRoom, Members = new[] { AbilityIds.SearchRoom, AbilityIds.Search }, Shows = (v, crate) => v.Id == AbilityIds.SearchRoom || crate },
        };

        public static bool IsMenu(string id) => id != null && id.StartsWith("menu:", StringComparison.Ordinal);

        /// <summary>How a menu's choices read inside it: what the menu already says is left out.</summary>
        public static readonly Dictionary<string, string> MenuLabels = new Dictionary<string, string>
        {
            [AbilityIds.Overwatch] = "A distancia",
            [AbilityIds.OverwatchMelee] = "Cuerpo a cuerpo",
            [AbilityIds.Stone] = "Piedra",
            [AbilityIds.Molotov] = "Molotov",
            [AbilityIds.Grenade] = "Granada",
            [AbilityIds.Smoke] = "Humo",
            [AbilityIds.Flashbang] = "Aturdidora",
            [AbilityIds.SearchRoom] = "Habitación",
            [AbilityIds.Search] = "Caja",
        };

        /// <summary>
        /// What Registrar works on, by what it is (Looting.SearchSpot; Arturo, 02/11 A9, A13): its name in Investigar's menu
        /// and its card's words; a marked box keeps the engine's («Caja», Abrir la caja's description).
        /// </summary>
        public static (string label, string effect) SearchWords(string spot) =>
            spot == Looting.Body ? ("Cuerpo", "Registra el cuerpo de un enemigo muerto que tengas al lado o a tus pies: sale lo que llevaba encima. Hace un poco de ruido.")
            : spot == Looting.PoliceBoot ? ("Maletero", "Abre el maletero del coche de policía que tengas al lado: a veces hay un arma. Hace un poco de ruido.")
            : spot == Looting.CarBoot ? ("Maletero", "Abre el maletero del coche que tengas al lado. Hace un poco de ruido.")
            // A piece searched one by one (G19): its name without the article, as «Caja» (Producto, 18/11, U15), and Lore's words.
            : spot != null && SearchPieces.All.Contains(spot) ? (Bare(Lore.SearchSpots.TryGetValue(spot, out var piece) ? piece.Name : "el mueble"), Lore.SearchEffect(spot))
            : (MenuLabels[AbilityIds.Search], Content.Abilities[AbilityIds.Search].Description);

        /// <summary>A name with its article, as a choice of a menu reads it: «el armario de armas» → «Armario de armas».</summary>
        static string Bare(string name)
        {
            foreach (var article in new[] { "el ", "la ", "los ", "las " })
                if (name.StartsWith(article, StringComparison.Ordinal)) name = name.Substring(article.Length);
            return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
        }

        /// <summary>What attack variants do besides the odds shown in the panel.</summary>
        public static readonly Dictionary<string, string> AttackNotes = new Dictionary<string, string>
        {
            [AbilityIds.RapidFire] = "Dos disparos seguidos",
            [AbilityIds.ChainShot] = "Si acierta, dispara otra vez",
            [AbilityIds.AimedShot] = "+50 % de daño",
            [AbilityIds.Rupture] = "+3 de daño; el objetivo recibirá +3 de todos los ataques",
        };

        /// <summary>What a support ability does, where its description says less (game.ts targetPanel).</summary>
        public static readonly Dictionary<string, string> SupportEffects = new Dictionary<string, string>
        {
            [AbilityIds.Revival] = "Quita el aturdimiento, la desorientación y el pánico",
            [AbilityIds.Suppression] = "−50 de puntería al objetivo hasta tu próximo turno; si se mueve, le disparas",
            [AbilityIds.Takedown] = HudText.Takedown.Effect,
        };

        /// <summary>A blade that reaches further than alongside (the rake: Content.ReachOf), in words.</summary>
        public static string BladeReach(Unit u) => $"hasta {Content.ReachOf(u)} casillas, en línea o en diagonal";

        /// <summary>What a soldier's Tajo does besides one blow on the one at hand (Ana's #5 of 2/11), for the aim's panel; null, nothing.</summary>
        public static string BladeNote(Unit u, string ability) =>
            ability != AbilityIds.Slash ? null
            : Content.Sweeps(u) ? "Golpea a la vez a todos los enemigos que tenga al lado"
            : Content.ReachOf(u) > 1 ? $"Llega {BladeReach(u)}"
            : null;

        /// <summary>How a damage figure spreads, after «Daño 4–6»: per shot, over an area, on several enemies.</summary>
        static readonly Dictionary<string, string> DamageEach = new Dictionary<string, string>
        {
            [AbilityIds.RapidFire] = " por disparo",
            [AbilityIds.Faceoff] = " a cada uno",
            [AbilityIds.Grenade] = " en el área",
            [AbilityIds.Launch] = " en el área",
            [AbilityIds.Missiles] = " en el área",
        };

        static bool Watch(string id) => id == AbilityIds.Overwatch || id == AbilityIds.KillZone;

        /// <summary>«1 acción», «2 acciones», «Sin acción», «Acaba el turno»: one wording on every key (playtest 17/10 #52).</summary>
        public static string CostText(Unit u, string id)
        {
            var need = Abilities.ApNeeded(u, id);
            if (need == 0) return "Sin acción";
            if (Abilities.EndsTurn(u, id)) return "Acaba el turno";
            return need == 1 ? "1 acción" : $"{need} acciones";
        }

        /// <summary>What is left of an ability: its cooldown and its uses; null if nothing.</summary>
        public static string LimitsText(Unit u, string id)
        {
            var def = Content.Abilities[id];
            u.Cooldowns.TryGetValue(id, out var left);
            var parts = new List<string>();
            if (left > 0) parts.Add($"Disponible en {left} {(left == 1 ? "turno" : "turnos")}");
            else if (def.Cooldown is int cd && cd > 0) parts.Add($"Recarga en {cd} turnos");
            if (def.Charge != null) parts.Add($"Usos: {Charge(u, def.Charge)}");
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }

        public static int Charge(Unit u, string charge) => u.Charges.TryGetValue(charge, out var n) ? n : 0;

        /// <summary>«4–6», or «4» when it can't vary.</summary>
        public static string Span(DamageRange r) => r.Min == r.Max ? r.Min.ToString() : $"{r.Min}–{r.Max}";

        /// <summary>A critical next to the hit: «crítico +2» when it adds the same to every roll, else its own range.</summary>
        static string CritText(DamageRange hit, DamageRange crit)
        {
            var extra = crit.Min - hit.Min;
            return extra == crit.Max - hit.Max ? $"crítico +{extra}" : $"crítico {Span(crit)}";
        }

        /// <summary>The hover card's damage line: «Daño 4–6 · crítico +2»; null without damage.</summary>
        public static string DamageText(GameState s, Unit u, string id)
        {
            var value = DamageValue(s, u, id);
            return value != null ? $"Daño {value}" : null;
        }

        /// <summary>The damage alone, for the cards' figures (#18): «4–6 por disparo · crítico +2».</summary>
        public static string DamageValue(GameState s, Unit u, string id)
        {
            // A molotov's fire burns as the map's does (Arturo, 01/11 #10): a point as it falls, on stepping in, and at a turn's end there.
            if (id == AbilityIds.Molotov) return $"{Content.Flames.Damage} al caer, al entrar y al empezar el turno dentro";
            // Vigilancia fires the rifle at whoever moves: a reaction shot, which only crits with the talent.
            var watch = Watch(id);
            var d = Rules.AbilityDamage(s, u, watch ? AbilityIds.Shoot : id);
            if (d == null) return null;
            var crit = d.Crit != null && (!watch || Content.HasPerk(u, PerkIds.GuardCrit)) ? d.Crit : null;
            var parts = new[]
            {
                Span(d.Hit) + (watch ? " por disparo" : DamageEach.TryGetValue(id, out var each) ? each : ""),
                crit != null ? CritText(d.Hit, crit) : "",
                d.Shred > 0 ? $"destroza {d.Shred} de blindaje" : "",
            };
            return string.Join(" · ", parts.Where(p => p.Length > 0));
        }

        /// <summary>
        /// Where a weapon hits without losing aim, in tiles (Ana, 22/10 #54: not «medio»), from its range table up to how
        /// far the soldier sees: «hasta 11 casillas», «desde 11 casillas», «al lado».
        /// </summary>
        public static string ReachText(string table, int sight)
        {
            if (table == RangeTableIds.None) return "al lado";
            var values = Content.RangeTables[table];
            bool Ok(int d) => values[Math.Min(d, values.Count - 1)] >= 0;
            var first = 1;
            while (first < sight && !Ok(first)) first++;
            var last = first;
            while (last < sight && Ok(last + 1)) last++;
            return first > 1 ? $"desde {first} casillas" : $"hasta {last} casillas";
        }

        /// <summary>
        /// An ability's figures on its card (playtest 19/10 #18: «siempre igual»), each a name and its value, in this order
        /// and only those that apply: actions, reach, damage, noise, uses, recharge.
        /// </summary>
        public static List<StatPair> AbilityStats(GameState s, Unit u, string id)
        {
            var def = Content.Abilities[id];
            var need = Abilities.ApNeeded(u, id);
            var watch = Watch(id);
            var weapon = Content.IsAttack(id) ? Content.AttackWeapon(u, id) : watch ? Content.AttackWeapon(u, AbilityIds.Shoot) : null;
            var range = Abilities.AbilityRange(u, id);
            // Up to as far as it sees in this weather (Los.SightIn: a storm or a blizzard cuts it); the rake's Tajo two tiles
            // off in a straight line or a diagonal (Content.ReachOf: Ana's #5 of 2/11).
            var reach = id == AbilityIds.Slash && Content.ReachOf(u) > 1 ? BladeReach(u)
                : weapon != null ? ReachText(weapon.Range, Los.SightIn(s, u)) : range > 0 ? $"{Number(range)} casillas" : null;
            var noise = watch ? Content.AttackWeapon(u, AbilityIds.Shoot).Noise : Abilities.NoiseOf(s, u, id);
            var rise = noise > 0 ? MeterRise(s, u, noise) : null;
            u.Cooldowns.TryGetValue(id, out var left);
            var stats = new List<(string, string)>
            {
                ("Acciones", need == 0 ? "ninguna" : Abilities.EndsTurn(u, id) ? "acaba el turno" : need.ToString()),
                ("Alcance", reach),
                // A long blade's Tajo, every enemy alongside (Content.Sweeps: the katana, the sword, the chainsaw).
                ("Golpea", id == AbilityIds.Slash && Content.Sweeps(u) ? "a todos los que tenga al lado" : null),
                ("Daño", DamageValue(s, u, id)),
                // How far it is heard, in tiles as on the weapons' sheet (Lore, 19/10), and apart what it raises the meter by
                // (Arturo's proposal of 15/11: «12 casillas al disparar» read as the meter).
                ("Se oye", noise > 0 ? $"hasta {HeardTiles(s, u, noise)}{(watch ? " al disparar" : "")}" : null),
                ("Ruido", rise != null ? $"{rise}{(watch ? " por disparo" : "")}" : noise == 0 && Content.IsAttack(id) ? "ninguno" : null),
                ("Usos", def.Charge != null ? Charge(u, def.Charge).ToString() : null),
                // Ready, how often; waiting, when (Lore: not to mix them up).
                ("Recarga", left > 0 ? $"lista en {left} {(left == 1 ? "turno" : "turnos")}" : def.Cooldown is int cd && cd > 0 ? $"cada {cd} turnos" : null),
            };
            return stats.Where(x => !string.IsNullOrEmpty(x.Item2)).Select(x => new StatPair { Key = x.Item1, Value = x.Item2 }).ToList();
        }

        /// <summary>
        /// What using it is heard (docs/FASE2.md): «se oye hasta 13 casillas · ruido +2 dB» (NoiseEstimate), or «sin ruido» for a
        /// silent attack; Vigilancia when it fires.
        /// </summary>
        public static string NoiseText(GameState s, Unit u, string id)
        {
            if (Watch(id))
            {
                var w = Content.AttackWeapon(u, AbilityIds.Shoot).Noise;
                return w > 0 ? $"al disparar, {NoiseEstimate(s, u, w)}" : null;
            }
            var n = Abilities.NoiseOf(s, u, id);
            if (n > 0) return NoiseEstimate(s, u, n);
            return Content.IsAttack(id) ? "sin ruido" : null;
        }

        /// <summary>What `by`'s move sounds like: running, a door, a window's glass; null when it is quiet.</summary>
        public static string MoveNoise(GameState s, Unit by, IList<Pos> path, bool dash)
        {
            var parts = new List<(int, string)>();
            var kinds = path.Select(p => Grid.KindAt(s, p)).ToList();
            if (dash) parts.Add((Content.Noise.Dash, "corre"));
            if (kinds.Contains("window")) parts.Add((Content.Noise.Breach, "rompe un cristal"));
            if (kinds.Contains("door")) parts.Add((Content.Noise.Door, "abre una puerta"));
            if (parts.Count == 0) return null;
            parts = parts.OrderByDescending(p => p.Item1).ToList();
            return $"Se oye hasta {HeardTiles(s, by, parts[0].Item1)}: {string.Join(", ", parts.Select(p => p.Item2))}";
        }

        /// <summary>
        /// How far a noise of `n` that `by` makes is heard, in whole tiles: what the dead hear (Rules.SquadNoiseRadius, as
        /// Rules.MakeNoise: the squad's SQUAD_LOUDER, then the weather), rounded down so it never promises too much (Gameplay,
        /// 15/11: they hear one 13,8 tiles off or nearer): «13 casillas».
        /// </summary>
        public static string HeardTiles(GameState s, Unit by, int n)
        {
            var tiles = (long)Math.Floor(Rules.SquadNoiseRadius(s, n, by));
            return tiles == 1 ? "1 casilla" : $"{tiles} casillas";
        }

        /// <summary>
        /// How much a noise of `n` that `by` makes raises the meter (Rules: Content.HordePoints of the radius heard, a wave's
        /// points over the meter's 50 dB), or null in a mission without one: «+2 dB». The squad's noise only (Arturo, 02/11).
        /// </summary>
        public static string MeterRise(GameState s, Unit by, int n)
        {
            if (by?.Team != Teams.Xcom || Rules.HordeFill(s) == null) return null;
            var db = (int)Math.Round(Content.HordePoints(Rules.SquadNoiseRadius(s, n, by)) * 50.0 / Content.Horde.Wave);
            return $"+{db} dB";
        }

        /// <summary>
        /// A noise before it is made (Arturo's proposal of 15/11): how far it is heard and how much it raises the meter, which
        /// are two things: «se oye hasta 13 casillas · ruido +2 dB» (Lore's words); without a meter, how far alone. `capital`: each
        /// part with its capital, as the aim panel's and the throw's lines are («Se oye hasta 13 casillas · Ruido +2 dB»).
        /// </summary>
        public static string NoiseEstimate(GameState s, Unit by, int n, bool capital = false)
        {
            var rise = MeterRise(s, by, n);
            var heard = $"{(capital ? "Se" : "se")} oye hasta {HeardTiles(s, by, n)}";
            return rise == null ? heard : $"{heard} · {(capital ? "Ruido" : "ruido")} {rise}";
        }

        /// <summary>The weapon an attack is made with, by name: a found weapon carried as the main one keeps its own (docs/FASE4.md).</summary>
        public static string WeaponLabel(Unit u, string ability)
        {
            var weapon = Content.AttackWeapon(u, ability);
            return u.WeaponName != null && weapon.Id == Content.Templates[u.Template].Weapon ? u.WeaponName : weapon.Name;
        }

        /// <summary>
        /// Whether `a` shoots: an attack on an enemy with a weapon that isn't for close quarters. Only then does cover count
        /// against it: a bite or a blow ignores cover and never flanks (aim.ts).
        /// </summary>
        public static bool ShootsFromRange(Unit a)
        {
            return Abilities.AbilitiesOf(a).Any(id =>
            {
                var def = Content.Abilities[id];
                return def.Target == AbilityTargets.Enemy && def.Weapon != null && !Content.AttackWeapon(a, id).Melee;
            });
        }

        /// <summary>Whether what `d` takes off kills `t`: surely, or only with a critical (playtest 19/10 #20: not «Puede matarlo»).</summary>
        public static string Lethality(DamagePreview d, Unit t, bool critCounts = true)
        {
            if (d.Hit.Min >= t.Hp) return "Lo mata";
            if (critCounts && d.Hit.Max < t.Hp && d.Crit != null && d.Crit.Max >= t.Hp) return "Un crítico lo mata";
            return null;
        }

        /// <summary>What armour does to a hit on `t`: soaks, is pierced, is stripped.</summary>
        public static List<string> ArmorNotes(DamagePreview d, Unit t)
        {
            var notes = new List<string>();
            if (d.Armor > 0) notes.Add($"Blindaje {d.Armor}: −{d.Armor} por impacto");
            if (t.Armor > d.Armor) notes.Add($"Perfora {t.Armor - d.Armor} de blindaje");
            if (d.Shred > 0 && t.Armor > 0) notes.Add($"Destroza {Math.Min(d.Shred, t.Armor)} de blindaje");
            if (t.Ruptured > 0) notes.Add($"Ruptura: +{t.Ruptured} a cada impacto");
            return notes;
        }

        /// <summary>
        /// Where a throw aimed at `tile` lands: the tile itself if it is in range, else the farthest tile in range on the way
        /// there (as in XCOM, the aim stops at the edge of the circle instead of losing the preview).
        /// </summary>
        public static Pos ThrowTile(Unit u, string ability, Pos tile)
        {
            var range = Abilities.AbilityRange(u, ability);
            var far = Grid.Distance(u.Pos, tile);
            if (far <= range) return tile;
            for (var k = range / far; k > 0; k -= 0.01)
            {
                // On the floor that was aimed at (docs/FASE6.md).
                var p = new Pos { X = (int)Math.Round(u.Pos.X + (tile.X - u.Pos.X) * k, MidpointRounding.AwayFromZero), Y = (int)Math.Round(u.Pos.Y + (tile.Y - u.Pos.Y) * k, MidpointRounding.AwayFromZero), Z = tile.Z };
                if (Grid.Distance(u.Pos, p) <= range) return p;
            }
            return u.Pos;
        }

        /// <summary>
        /// Players with a soldier that still has actions or movement, as the room counts them (Rules.HasActions,
        /// Paths.HasTurnLeft; Arturo, 5/11 #14): one with movement alone may still take the command (Red, app 0.12.0).
        /// </summary>
        public static HashSet<int> BusySlots(GameState s)
        {
            var busy = new HashSet<int>();
            foreach (var u in Grid.Combatants(s, Teams.Xcom))
                if (Paths.HasTurnLeft(u) && u.Owner is int o) busy.Add(o);
            return busy;
        }

        /// <summary>Players with a soldier that still has actions (the strip's «Con acciones»; movement alone, «Con movimiento»).</summary>
        public static HashSet<int> ActingSlots(GameState s)
        {
            var acting = new HashSet<int>();
            foreach (var u in Grid.Combatants(s, Teams.Xcom))
                if (u.Ap > 0 && u.Owner is int o) acting.Add(o);
            return acting;
        }

        /// <summary>A number as JavaScript writes it: 8, 7.5.</summary>
        public static string Number(double n) => n == Math.Floor(n) ? ((long)n).ToString() : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}

#nullable enable
// rules.ts: the host's rules. Sim runs every change through `emit` (applyEvent, and the event recorded for the
// clients); executeCommand checks a player's order and plays it; the enemy turn runs on from the squad's end of turn.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>Why pods come alive (podActivated), and who was involved.</summary>
    public sealed class Activation
    {
        public string Cause { get; set; } = ""; // PodCauses
        /// <summary>The soldier they saw, or who attacked them.</summary>
        public string? Unit { get; set; }
        /// <summary>The alien that saw the soldier, or that was attacked.</summary>
        public string? By { get; set; }
    }

    /// <summary>Sim.alienBudget: `{ explosives: number; psi: number }`.</summary>
    public sealed class AlienBudget
    {
        public int Explosives { get; set; } = 1;
        public int Psi { get; set; } = 1;
    }

    public sealed class CommandContext
    {
        public int Slot { get; set; } // Slot
        /// <summary>Seats that count for the end of turn; dropped players stop counting after a grace period.</summary>
        public IReadOnlyList<int> Connected { get; set; } = new int[0];
        public Rng Rng { get; set; } = new Rng(0);
    }

    /// <summary>
    /// Mutable simulation over a GameState. Every change goes through `emit`, which
    /// applies the event and records it for broadcasting.
    /// </summary>
    public sealed partial class Sim
    {
        /// <summary>Reinforcements drop this far (in tiles) from the nearest soldier.</summary>
        private const int DropMin = 7;
        private const int DropMax = 13;
        /// <summary>The horde comes in this close to the map's edge, and at least this far from every soldier (fallbacks after).</summary>
        private const int EdgeBand = 2;
        /// <summary>Where a whole horde has no room that close (a narrow way in through the outline, docs/MAPAS.md §5.10), this close.</summary>
        private const int EdgeDeep = 4;
        private static readonly IReadOnlyList<int> EdgeGap = new[] { 12, 8, 0 };
        /// <summary>Nor this close to the evac zone.</summary>
        private const int EdgeEvacGap = 3;

        /// <summary>What leaves the dead's ways as they were (Sim.ways): neither the ground nor where the living stand changes.</summary>
        private static readonly HashSet<string> KeepsWays = new HashSet<string>
        {
            "abilityUsed", "noise", "forgot", "hunting", "turned", "smashed", "shot", "damaged", "stunned", "disoriented", "psi", "overwatch", "trapSprung",
        };

        /// <summary>How many more times in an enemy turn those waiting behind their own get to go on (Sim.runAlienTurn).</summary>
        private const int JamPasses = 2;

        /// <summary>The Chillón's scream (docs/FASE2.md): out of 100, this many disorient and the rest panic. It never takes control.</summary>
        private const int ScreamDisorient = 60;

        /// <summary>What an explosion leaves of each kind of tile (null: unaffected).</summary>
        private static readonly IReadOnlyDictionary<string, string> BlastResult = new Dictionary<string, string>
        {
            [TileKinds.Low] = TileKinds.Floor,
            [TileKinds.High] = TileKinds.Low,
            [TileKinds.Door] = TileKinds.DoorOpen,
            [TileKinds.Window] = TileKinds.WindowBroken,
        };

        private static readonly IReadOnlyDictionary<string, string> Exposure = new Dictionary<string, string>
        {
            [PodCauses.Sighted] = ConcealReasons.Spotted,
            [PodCauses.Patrol] = ConcealReasons.Patrol,
            [PodCauses.Attacked] = ConcealReasons.Attack,
            [PodCauses.Noise] = ConcealReasons.Explosive,
        };

        public List<GameEvent> Events { get; } = new List<GameEvent>();
        /// <summary>
        /// Team-wide limits for the alien turn (XCOM 2's global cooldowns): one
        /// explosive and one Mindspin per turn, so a pod can't stack area attacks.
        /// </summary>
        public AlienBudget AlienBudget { get; set; } = new AlienBudget();
        /// <summary>Enemies left waiting behind their own this enemy turn (ai.ts walk): they go again once the others have moved.</summary>
        public HashSet<string> Jammed { get; } = new HashSet<string>();
        /// <summary>
        /// The living whose turn without the squad in sight has been counted this enemy turn (Ai.Remember): a second go, jammed
        /// behind their own, doesn't count another (Producto's review of 0.14.7).
        /// </summary>
        public HashSet<string> Remembered { get; } = new HashSet<string>();
        /// <summary>
        /// In a siege, where the dead get to from each place, their own aside (ai.ts breachPlan), while nothing changes
        /// that would change it: what stands where (a door gives way), or the living (one falls). Their own moving doesn't.
        /// </summary>
        public Dictionary<int, Reach> Ways { get; } = new Dictionary<int, Reach>();

        public GameState S { get; }
        public Rng Rng { get; }
        public IReadOnlyList<int> Connected { get; }

        public Sim(GameState s, Rng rng, IReadOnlyList<int> connected)
        {
            S = s;
            Rng = rng;
            Connected = connected;
        }

        public void Emit(GameEvent e)
        {
            Engine.Events.ApplyEvent(S, e);
            Events.Add(e);
            if (Ways.Count == 0 || KeepsWays.Contains(e.T)) return;
            var mover = e is MovedEvent moved ? Grid.GetUnit(S, moved.Unit) : null;
            if (!(mover != null && Content.Templates[mover.Template].Undead)) Ways.Clear();
        }

        public bool Over => S.Outcome != null;

        // ------------------------------------------------------------- abilities

        /// <summary>Pays for an ability: actions (all of them if it ends the turn), cooldown and charge.</summary>
        public void Pay(Unit u, string ability)
        {
            var def = Content.Abilities[ability];
            var need = Abilities.ApNeeded(u, ability);
            // In real time nothing counts actions: its time is what an ability costs (realtime.ts).
            var ap = S.Realtime != null ? 0 : ability == AbilityIds.RunAndGun ? -1 : Abilities.EndsTurn(u, ability) ? Math.Max(u.Ap, need) : need;
            Emit(new AbilityUsedEvent { Unit = u.Id, Ability = ability, Ap = ap, Cooldown = def.Cooldown ?? 0, Charge = def.Charge ?? (Content.RunsChainsaw(u, ability) ? ChargeIds.Fuel : Abilities.QuickLook(u, ability) ? ChargeIds.QuickLook : null) });
        }

        /// <summary>
        /// Runs an ability that has already been validated. Player commands and the
        /// alien AI both come through here, so every rule applies to both sides.
        /// </summary>
        public void Perform(Unit u, string ability, Unit? target = null, Pos? tile = null, MeleeOption? melee = null)
        {
            hushed = loud = false;
            Pay(u, ability);
            bool Loaded() => Content.LoadedFor(u, AbilityIds.Shoot);
            switch (ability)
            {
                case AbilityIds.Shoot:
                case AbilityIds.Pistol:
                case AbilityIds.SecondGun:
                case AbilityIds.AimedShot:
                case AbilityIds.Rupture:
                case AbilityIds.LightningHands:
                    Attack(u, target!, ability);
                    break;
                case AbilityIds.RapidFire:
                    Attack(u, target!, ability);
                    if (!Felled(u) && target!.Alive && !Over && Loaded()) Attack(u, target, ability);
                    break;
                case AbilityIds.ChainShot:
                {
                    var first = Attack(u, target!, ability);
                    if (first != null && first != ShotResults.Miss && !Felled(u) && target!.Alive && !Over && Loaded()) Attack(u, target, ability);
                    break;
                }
                case AbilityIds.Faceoff:
                    foreach (var t in Abilities.RangedTargets(S, u, AbilityIds.Faceoff))
                    {
                        if (Felled(u) || Over) break;
                        if (t.Alive) Attack(u, t, AbilityIds.Faceoff);
                    }
                    break;
                case AbilityIds.Slash:
                case AbilityIds.StunLance:
                case AbilityIds.Claw:
                case AbilityIds.Pound:
                    MeleeAttack(u, melee!, ability);
                    break;
                // El Toro's (H6).
                case AbilityIds.Charge:
                    Charge(u, target!);
                    break;
                case AbilityIds.Roar:
                    Roar(u);
                    break;
                case AbilityIds.Takedown:
                    Takedown(u, target!);
                    break;
                case AbilityIds.ElbowRoom:
                    // Hacerse sitio (docs/FASE9.md): a Slash at every enemy alongside, without a step; one spin (nota 5, cuadro
                    // 205): whom it reaches first, their blows after it, to be shown at once.
                    Emit(new SpunEvent { Unit = u.Id, Targets = Abilities.BesideEnemies(S, u).Where((t) => t.Alive).Select((t) => t.Id).ToList() });
                    foreach (var t in Abilities.BesideEnemies(S, u))
                    {
                        if (Felled(u) || Over) break;
                        if (t.Alive) MeleeAttack(u, new MeleeOption { Target = t, Tile = u.Pos, Path = new List<Pos>() }, AbilityIds.Slash, false);
                    }
                    break;
                case AbilityIds.Suppression:
                    Emit(new SuppressedEvent { Unit = u.Id, Target = target!.Id });
                    if (u.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Attack, u.Id, target.Id);
                    ActivatePodOf(target, u);
                    break;
                case AbilityIds.Revival:
                    Emit(new CleansedEvent { Unit = u.Id, Target = target!.Id });
                    break;
                case AbilityIds.PatchUp:
                    // Rebuscar (Arturo, 16/11; Apaños till then): the room the soldier stands in, searched or not.
                    SearchRoom(u, true);
                    break;
                case AbilityIds.Restoration:
                    Restoration(u);
                    break;
                case AbilityIds.Grenade:
                case AbilityIds.Launch:
                case AbilityIds.Missiles:
                    Explode(u, tile!, ability);
                    break;
                case AbilityIds.Smoke:
                    Emit(new ExplosiveEvent { Unit = u.Id, Ability = ability, Target = tile! });
                    Emit(new SmokeDeployedEvent { Unit = u.Id, Pos = tile!, Radius = Content.Abilities[AbilityIds.Smoke].Radius ?? 2, Turns = Content.SmokeTurns });
                    break;
                case AbilityIds.Flashbang:
                    Flashbang(u, tile!);
                    break;
                case AbilityIds.Molotov:
                    Molotov(u, tile!);
                    break;
                case AbilityIds.FirstAid:
                    // What Curar has grown and the board's cells heal more (docs/FASE10.md); Primeros auxilios and the rest also shelter.
                    // Entre los dos (board.ts): 2 more on the other player's soldiers.
                    Emit(new HealedEvent { Unit = u.Id, Target = target!.Id, Amount = Math.Min(Content.MedkitHeal + u.Mods.Heal + (Rules.Bridged(S, u, target) ? 2 : 0), target.MaxHp - target.Hp) });
                    if (u.Mods.Aid > target.Aided) Emit(new AidedEvent { Unit = u.Id, Target = target.Id, Amount = u.Mods.Aid });
                    break;
                case AbilityIds.Overwatch:
                case AbilityIds.KillZone:
                    Emit(new OverwatchEvent { Unit = u.Id, KillZone = ability == AbilityIds.KillZone });
                    break;
                case AbilityIds.OverwatchMelee:
                    // With Muro de acero it strikes everyone that comes alongside, once each, as Nadie pasa does with the gun.
                    Emit(new OverwatchEvent { Unit = u.Id, KillZone = Content.HasPerk(u, PerkIds.BladeWall), Melee = true });
                    break;
                case AbilityIds.Stone:
                    Stone(u, tile!);
                    break;
                case AbilityIds.Hunker:
                    Emit(new HunkerEvent { Unit = u.Id });
                    break;
                case AbilityIds.Hide:
                    Emit(new HiddenEvent { Unit = u.Id });
                    break;
                case AbilityIds.Pry:
                    Emit(new BoardsRemovedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile!) });
                    break;
                case AbilityIds.Reload:
                    Emit(new ReloadEvent { Unit = u.Id });
                    break;
                case AbilityIds.Hack:
                    Hack(u);
                    break;
                case AbilityIds.Talk:
                {
                    // A run's Rescate (N2): they join, the talker's player's to command; with no seat for them on La Lata (nota 2,
                    // 0.14.19), they offer § for what the talker carries, and go after.
                    var vip = Abilities.TalkTarget(S, u)!;
                    if (Rules.NoSeatFor(S)) Emit(new SurvivorOffersEvent { Unit = vip.Id, By = u.Id });
                    else Emit(new VipRescuedEvent { Unit = vip.Id, By = u.Id, Owner = u.Owner });
                    break;
                }
                case AbilityIds.Carry:
                {
                    // G23.3 El herido: on its back; the first time, found and joined too, no Talk (Producto, cuadro 92).
                    var w = Abilities.CarryTarget(S, u)!;
                    // (La Camilla's downed is of the squad already: neither.)
                    if (w.Downed != true)
                    {
                        if (S.Mission.SurvivorFound != true) Emit(new SurvivorFoundEvent { Unit = w.Id, By = u.Id });
                        // Joined the first time (found, they are no captive any more: Events.SurvivorFound; nobody's till now).
                        if (w.Captive || w.Owner == null) Emit(new VipRescuedEvent { Unit = w.Id, By = u.Id, Owner = u.Owner });
                    }
                    Emit(new CarriedEvent { Unit = u.Id, Target = w.Id });
                    break;
                }
                case AbilityIds.SetDown:
                {
                    var set = u.Carrying!;
                    Emit(new SetDownEvent { Unit = u.Id, Target = set, Tile = Engine.Events.CopyPos(tile!) });
                    // On a tile of La Lata's (T24): in at once, with no seat taken (Arturo, cuadro 92); La Camilla's downed too.
                    if (Grid.GetUnit(S, set) is Unit down && down.Alive && Rules.LaLataHere(S) && Abilities.InEvacZone(S, down.Pos))
                    {
                        Emit(new BoardedEvent { Unit = down.Id });
                        CheckOutcome();
                    }
                    break;
                }
                case AbilityIds.Pass:
                    Emit(new CarriedEvent { Unit = target!.Id, Target = u.Carrying!, From = u.Id });
                    break;
                // G23 Las cargas.
                case AbilityIds.PlaceCharge:
                    PlaceCharge(u);
                    break;
                case AbilityIds.Search:
                    Search(u, tile!);
                    break;
                case AbilityIds.SearchRoom:
                    SearchRoom(u);
                    break;
                case AbilityIds.OpenDoor:
                case AbilityIds.CloseDoor:
                    // A locked one (G23.1): the key turned and spent.
                    if (ability == AbilityIds.OpenDoor && Looting.LockedAt(S, tile!) && Looting.KeyOf(u) is Gear key) Emit(new UnlockedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile!), Gear = key.Id });
                    Emit(new TileChangedEvent { Pos = Engine.Events.CopyPos(tile!), Kind = ability == AbilityIds.OpenDoor ? TileKinds.DoorOpen : TileKinds.Door });
                    if (ability == AbilityIds.OpenDoor && Rules.SurvivorSeen(S, u, u.Pos) is Unit found) Emit(new SurvivorFoundEvent { Unit = found.Id, By = u.Id });
                    // G23.6: the civilians it sees now the door is open.
                    if (ability == AbilityIds.OpenDoor) foreach (var c in Rules.CiviliansSeen(S, u, u.Pos)) Emit(new CivilianFoundEvent { Unit = c.Id, By = u.Id });
                    break;
                case AbilityIds.RunAndGun:
                    break;
                case AbilityIds.Mindspin:
                    Psionic(u, target!);
                    break;
                case AbilityIds.Reanimate:
                    Reanimate(u, target!);
                    break;
                case AbilityIds.Burst:
                    Burst(u);
                    break;
                case AbilityIds.Smash:
                    Smash(u, tile!);
                    break;
            }
            // Then it is heard (docs/FASE2.md): where a tile ability lands, or where the user stands.
            // Whoever fell doing it made no more noise than what already sounded (the Hinchado sounds as it bursts).
            // N18: but La Viuda's crit, none (Attack); with another shot of it that wasn't, as ever.
            if (u.Alive && !(hushed && !loud)) MakeNoise(tile ?? u.Pos, Abilities.NoiseOf(S, u, ability), u);
            hushed = loud = false;
        }

        /// <summary>N18: the ability being performed fired a crit of La Viuda's (hushed), and a shot that wasn't (loud).</summary>
        private bool hushed, loud;

        /// <summary>
        /// One of the dead beats on a door or a barricade (docs/FASE12.md §4): its
        /// blow's damage off what it still holds. At nothing it gives way, and the
        /// way in is open ground.
        /// </summary>
        private void Smash(Unit u, Pos tile)
        {
            var left = Abilities.HoldsAt(S, Grid.NodeOf(S, tile));
            var amount = Math.Min(left, Content.AttackWeapon(u, AbilityIds.Claw).Damage);
            Emit(new SmashedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile), Amount = amount, Left = left - amount });
            if (left - amount <= 0) Emit(new TileChangedEvent { Pos = Engine.Events.CopyPos(tile), Kind = TileKinds.Floor });
        }

        // ---------------------------------------------------------------- combat

        /// <summary>
        /// One shot (or blade strike): roll, damage and its side effects. Covering
        /// Fire overwatchers react before the attack goes off.
        /// </summary>
        public string? Attack(Unit attacker, Unit target, string ability, bool reaction = false)
        {
            if (!reaction) CoveringFire(attacker);
            if (Felled(attacker) || !target.Alive || Over) return null;
            var preview = Aim.PreviewShot(S, attacker, target, new ShotOptions { Ability = ability, Reaction = reaction });
            if (preview == null) return null;
            var shot = Aim.ResolveShot(preview, Rng);
            var result = shot.Result;
            // Its damage terms before the shot spends its rounds (N18: La Abuela's both barrels are the shells it had).
            var dm = Aim.ShotDamageModsOf(attacker, ability, preview.Flanked, preview.Distance);
            // N18: La Viuda's crit makes no noise (Uniques.SilentCrit).
            var hush = result == ShotResults.Crit && Uniques.SilentCrit(attacker, ability);
            Emit(new ShotEvent
            {
                Unit = attacker.Id,
                Target = target.Id,
                Ability = ability,
                From = preview.Origin,
                Result = result,
                Chance = preview.Hit,
                Roll = shot.Roll,
                Reaction = reaction,
            });
            var weapon = Content.AttackWeapon(attacker, ability);
            var primary = (Content.Abilities[ability].Weapon ?? AbilityWeapons.Primary) == AbilityWeapons.Primary && !weapon.Melee;
            if (primary && Content.HasPerk(attacker, PerkIds.HoloTargeting) && target.Alive) Emit(new MarkedEvent { Unit = target.Id, Amount = Content.HoloAim + attacker.Mods.HoloAim });
            if (result != ShotResults.Miss)
            {
                var before = target.Hp;
                Damage(target, Aim.RollDamage(weapon, result, Rng, dm.Bonus, dm.Mult, dm.CritBonus), dm.Shred, attacker, dm.Pierce);
                // (A bite is only its damage now: it doesn't infect. Arturo, 7/11: «quitamos el efecto de mordisco en general,
                // solo daño»; whoever of the squad falls rises, RiseFallen.)
                if (ability == AbilityIds.Rupture && target.Alive) Emit(new RupturedEvent { Unit = target.Id, Amount = Content.RuptureDamage });
                if (!target.Alive && !reaction) AfterKill(attacker, target, ability, preview.Origin);
                // Segundo aliento: a blade kill heals 1.
                if (!target.Alive && weapon.Melee && Content.HasPerk(attacker, PerkIds.SecondWind) && !Felled(attacker) && attacker.Hp < attacker.MaxHp)
                {
                    Emit(new HealedEvent { Unit = attacker.Id, Target = attacker.Id, Amount = 1 });
                }
            }
            // Arco y ballesta (cuadro 102): a kill with arrows doesn't give the squad away nor wake the dead one's group, as the
            // Golpe silencioso; whoever else sees the shooter does what the rules have them do after any order (AfterXcomAction).
            // N18: La Viuda's crit that kills, as an arrow's kill.
            var silent = (Content.FiresArrows(attacker, ability) || hush) && !target.Alive;
            if (!reaction)
            {
                if (hush) hushed = true;
                else loud = true;
            }
            if (!silent && attacker.Team == Teams.Xcom && string.IsNullOrEmpty(attacker.ControlledBy)) BreakConcealment(ConcealReasons.Attack, attacker.Id, target.Id);
            if (!silent && target.Team == Teams.Alien) ActivatePodOf(target, attacker);
            CheckOutcome();
            // Shots on someone else's move (overwatch, suppression, covering fire) are heard on their own; the rest with their ability.
            // A silencer's, none (0.14.22: it was heard whole till then).
            if (reaction && attacker.Alive && !hush) MakeNoise(preview.Origin, Abilities.NoiseOf(S, attacker, ability), attacker);
            return result;
        }

        /// <summary>
        /// Golpe silencioso (Arturo, 16/11: with a blade, «por detrás de un zombi que no te ha visto», it always kills, and
        /// silently; whom, Abilities.TakedownRefusal): no roll, it dies. A blade's blow all the same, through the same events (the
        /// shot, a hit at 100 with no roll, its damage, the death), so the kill counts and teaches as one; but it makes no
        /// noise (AbilityDef.noise 0), doesn't give the squad away and doesn't wake its pod. Whoever else sees it does what
        /// the rules have them do after any order (AfterXcomAction).
        /// </summary>
        private void Takedown(Unit u, Unit target)
        {
            Emit(new ShotEvent
            {
                Unit = u.Id,
                Target = target.Id,
                Ability = AbilityIds.Takedown,
                From = Engine.Events.CopyPos(u.Pos),
                Result = ShotResults.Hit,
                Chance = 100,
                Roll = 0,
            });
            // All it has left, through any armour.
            Damage(target, target.Hp, 0, u, target.Armor, guarded: false);
            if (!target.Alive) AfterKill(u, target, AbilityIds.Takedown, u.Pos);
            // Segundo aliento, as after any kill with the blade.
            if (!target.Alive && Content.HasPerk(u, PerkIds.SecondWind) && !Felled(u) && u.Hp < u.MaxHp) Emit(new HealedEvent { Unit = u.Id, Target = u.Id, Amount = 1 });
            CheckOutcome();
        }

        /// <summary>Implacable, Death From Above and La Chivata (N18) give an action back after a kill, once per turn.</summary>
        private void AfterKill(Unit killer, Unit victim, string ability, Pos from)
        {
            if (killer.Refunded || Felled(killer)) return;
            var melee = Content.AttackWeapon(killer, ability).Melee;
            if (melee && Content.HasPerk(killer, PerkIds.Implacable)) Emit(new RefundEvent { Unit = killer.Id, Reason = RefundReasons.Implacable });
            else if (!melee && Content.HasPerk(killer, PerkIds.DeathFromAbove) && Grid.HeightAt(S, from) > Grid.HeightAt(S, victim.Pos))
            {
                Emit(new RefundEvent { Unit = killer.Id, Reason = RefundReasons.DeathFromAbove });
            }
            // N18: La Chivata's kill.
            else if (Uniques.Refunds(killer, ability)) Emit(new RefundEvent { Unit = killer.Id, Reason = RefundReasons.Snitch });
        }

        /// <summary>Covering Fire: overwatchers with the perk shoot at anyone who attacks.</summary>
        private void CoveringFire(Unit attacker)
        {
            var watchers = S.Units.Where((o) =>
                o.Alive &&
                Content.HostileTo(o, attacker) &&
                o.Overwatch &&
                Content.HasPerk(o, PerkIds.CoveringFire) &&
                !(o.KillZone && o.ReactedTo.Contains(attacker.Id)) &&
                Content.LoadedFor(o, AbilityIds.Shoot) &&
                Los.CanSee(S, o, attacker)).ToList();
            foreach (var o in watchers)
            {
                if (Felled(attacker) || Over) break;
                Attack(o, attacker, AbilityIds.Shoot, true);
            }
        }

        /// <summary>
        /// Whether `u` can't go on with what it was doing (a walk, a strike, a sweep, what a kill gives back): dead, or La
        /// Camilla's downed, alive but out of the fight (Producto's review of 26/11, B1 and C2).
        /// </summary>
        private static bool Felled(Unit u) => !u.Alive || u.Downed == true;

        /// <summary>
        /// Armour absorbs up to its value per hit (unless the attack pierces it), then
        /// shred wears it down. Rupture adds to every hit. Then Defensa (0.14.23, `guarded`: attacks and blasts, not falls,
        /// fire, traps nor a takedown) takes its percent off what is left, the part short of a whole point at random.
        /// </summary>
        public void Damage(Unit u, int raw, int shred, Unit? source = null, int pierce = 0, bool guarded = true)
        {
            if (!u.Alive) return;
            var taken = Aim.DamageTakenBy(u, raw, pierce);
            var left = taken.Total - taken.Mitigated;
            var guard = guarded && left > 0 ? Characteristics.GuardOf(u) : 0;
            var cut = 0;
            if (guard > 0)
            {
                var exact = left * guard / 100.0;
                cut = (int)Math.Floor(exact);
                if (exact - cut > 1e-9 && Rng.Next() < exact - cut) cut++;
            }
            // N18: El chaleco del cabo takes 1 off the fight's first wound.
            var braced = left - cut > 0 && Uniques.Braces(u) ? 1 : 0;
            Emit(new DamagedEvent { Unit = u.Id, Amount = left - cut - braced, Mitigated = taken.Mitigated, Shred = Math.Min(shred, u.Armor), Guarded = cut > 0 ? cut : (int?)null, Braced = braced > 0 ? braced : (int?)null });
            if (u.Hp > 0) return;
            // Off a flight of stairs, at its nearer end (flights.ts): somewhere one can stop to pick it up.
            if (S.Mission.Item?.Carrier == u.Id) Emit(new ItemDroppedEvent { Pos = Flights.RestingPlace(S, u.Pos) });
            // G23.3 El herido: on the floor where their carrier falls, unhurt.
            if (u.Carrying != null) Emit(new SetDownEvent { Unit = u.Id, Target = u.Carrying, Tile = Flights.RestingPlace(S, u.Pos), Fell = true });
            // La Camilla (cuadros 164 and 165): the expedition's first soldier to fall lives, on the floor where it is.
            if (Rules.StretcherTakes(S, u))
            {
                Emit(new DownedEvent { Unit = u.Id, By = source?.Id });
                return;
            }
            Emit(new DiedEvent { Unit = u.Id, By = source?.Id });
            // A patrol car's or an ambulance's siren silenced: the car stays, over its tile as over its nose's (19/10), solid. Without
            // an alarm said (a skirmish, older saves), a car but in a facility, as the client draws it (unitViews.ts ALARM_BY_MAP).
            var alarm = S.Mission.Alarm;
            var car = !string.IsNullOrEmpty(alarm) ? alarm != Alarms.Factory : S.Biome != Biomes.Facility;
            if (u.Objective && S.Mission.Kind == MissionKinds.Sabotage && car && Grid.CanStandOn(Grid.KindAt(S, u.Pos)))
            {
                // Its tile a part of the car beside it (docs/MAPAS.md, phase 1: the rest of its footprint), facing it; without one, the car's own.
                var decor = u.Pos.Z != 0 ? Grid.LevelOf(S, u.Pos.Z - 1)?.Decor : S.Decor;
                var toCar = -1;
                for (var k = 0; k < Grid.Dirs4.Count; k++)
                {
                    var d = Grid.Dirs4[k];
                    var x = u.Pos.X + d.X;
                    var y = u.Pos.Y + d.Y;
                    if (decor != null && Grid.InBounds(S, x, y) && Decor.ObjectAt(decor, S.Width, Grid.TileIndex(S, x, y))?.Kind == DecorKinds.SirenCar)
                    {
                        toCar = k;
                        break;
                    }
                }
                Emit(toCar >= 0
                    ? new TileChangedEvent { Pos = Engine.Events.CopyPos(u.Pos), Kind = TileKinds.High, Decor = DecorKinds.Part, Facing = toCar }
                    : new TileChangedEvent { Pos = Engine.Events.CopyPos(u.Pos), Kind = TileKinds.High, Decor = DecorKinds.SirenCar });
            }
            // A sectoid's death frees the minds it held.
            for (var i = 0; i < S.Units.Count; i++)
            {
                var v = S.Units[i];
                if (v.Alive && v.ControlledBy == u.Id) Emit(new ReleasedEvent { Unit = v.Id });
            }
            if (Content.Templates[u.Template].Abilities.Contains(AbilityIds.Burst)) Burst(u);
        }

        /// <summary>
        /// The Hinchado bursts where it stands (docs/FASE2.md), when it dies or of its
        /// own will beside a soldier: it is gone, and everyone beside it takes the blast.
        /// </summary>
        public void Burst(Unit u)
        {
            if (u.Alive) Emit(new DiedEvent { Unit = u.Id });
            Explode(u, u.Pos, AbilityIds.Burst);
            MakeNoise(u.Pos, Content.Weapons[WeaponIds.BloaterBurst].Noise, u);
        }

        /// <summary>
        /// A stone (docs/FASE10.md §4): heard where it lands (perform makes the
        /// noise), and whoever stands there takes its damage, if Canto afilado or the
        /// rest give it any (Arturo, 2/11). Only a hit gives the squad away.
        /// </summary>
        private void Stone(Unit u, Pos at)
        {
            var hit = Grid.UnitAt(S, at);
            var struck = hit != null && hit.Alive && hit.Id != u.Id && !hit.Objective ? hit : null;
            Emit(new StoneThrownEvent { Unit = u.Id, Target = Engine.Events.CopyPos(at), Hit = struck?.Id });
            if (struck == null) return;
            var damage = Content.StoneDamage + u.Mods.StoneDamage;
            if (damage > 0) Damage(struck, damage, 0, u);
            if (u.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Attack, u.Id, struck.Id);
            if (struck.Team == Teams.Alien) ActivatePodOf(struck, u);
            CheckOutcome();
        }

        /// <summary>
        /// Nota 2: `u` gives the survivor of the trade its gear `gear` (RunPack.Refusal let it): its § (Content.SellPrice, as
        /// the Trade pays, without Regateo) into its pack, where the gear was too, as a search's; with no room, at its feet.
        /// As the Trade, never scaled as what is found (RunLoot.SuppliesScale: the row's, the modifier's, the level's; the
        /// 0.14.19 paid 19 for 15 at row 2): what is offered is what comes in.
        /// </summary>
        public void Trade(Unit u, string gear)
        {
            var placed = RunPack.InPack(u, gear)!;
            var price = Content.SellPrice(placed.Gear, false);
            var maker = new RunLoot.Maker(S.Run!.NextGear);
            var pack = Gears.CloneGrid(u.Pack!);
            pack.Items.RemoveAll((p) => p.Gear.Id == gear);
            var (inPack, onFloor) = RunLoot.Stow(pack, maker.Make(GearKinds.Supplies, null, price));
            Emit(new TradedEvent { Unit = u.Id, To = S.Mission.Trade!.Survivor, Gear = gear, Supplies = price, Packed = inPack.Count > 0 ? inPack : null, Floor = onFloor.Count > 0 ? onFloor : null, NextGear = maker.Next });
        }

        public void MeleeAttack(Unit u, MeleeOption option, string ability, bool sweep = true)
        {
            if (option.Path.Count > 0) MoveAlong(u, option.Path, 0);
            var target = Grid.GetUnit(S, option.Target.Id);
            if (Felled(u) || target == null || !target.Alive || Over || !Aim.InReachOf(S, u, u.Pos, target.Pos)) return;
            var result = Attack(u, target, ability);
            if (ability == AbilityIds.StunLance && result != null && result != ShotResults.Miss && target.Alive) Emit(new StunnedEvent { Unit = target.Id });
            // Golpe al oído (board.ts): a blade that strikes leaves the enemy reeling.
            if (ability == AbilityIds.Slash && u.Mods.SlashDisorient != 0 && result != null && result != ShotResults.Miss && target.Alive && !Content.Templates[target.Template].Robotic) Emit(new DisorientedEvent { Unit = target.Id });
            // N12 (cuadro 237, A): the Tajo's second blow, with the other hand's blade, −10 (AbilityIds.Offhand), at the same one
            // if it still stands; it doesn't sweep (`sweep` false on the others) nor reach two tiles.
            if (sweep && ability == AbilityIds.Slash && Content.Offhand(u) && target.Alive && !Felled(u) && !Over && Grid.Distance(u.Pos, target.Pos) < 2) Attack(u, target, AbilityIds.Offhand);
            // A long blade's Tajo goes on through everyone else alongside (Ana's #5 of 2/11), as Hacerse sitio does.
            if (!sweep || ability != AbilityIds.Slash || !Content.Sweeps(u)) return;
            foreach (var t in Abilities.BesideEnemies(S, u).Where((t) => t.Id != target.Id))
            {
                if (Felled(u) || Over) break;
                if (t.Alive) MeleeAttack(u, new MeleeOption { Target = t, Tile = u.Pos, Path = new List<Pos>() }, AbilityIds.Slash, false);
            }
        }

        public void Explode(Unit source, Pos center, string ability)
        {
            // The Hinchado's burst is its death: nobody gets to fire first, and it goes off without it.
            var bursting = ability == AbilityIds.Burst;
            if (!bursting) CoveringFire(source);
            if ((Felled(source) && !bursting) || Over) return;
            var weapon = Content.Weapons[Content.Abilities[ability].Explosive!];
            Emit(new ExplosiveEvent { Unit = source.Id, Ability = ability, Target = center });
            var tiles = Abilities.BlastTiles(S, ability, center, source);
            var grenade = ability == AbilityIds.Grenade || ability == AbilityIds.Launch;
            // Controlled detonation: the grenadier's own squad is left out of the blast.
            bool Spared(Unit u) => grenade && Content.HasPerk(source, PerkIds.SafeBlast) && u.Team == source.Team;
            var victims = tiles.Select((p) => Grid.UnitAt(S, p)).Where((u) => u != null && !Spared(u)).Select((u) => u!).ToList();
            var mods = Rules.BlastMods(source, ability);
            foreach (var v in victims)
            {
                var before = v.Hp;
                Damage(v, Aim.RollDamage(weapon, ShotResults.Hit, Rng, mods.Bonus), mods.Shred, source);
            }
            // The Hinchado's burst is only gas: it leaves the scenery alone.
            if (!bursting)
            {
                // An object over several tiles goes as one (a car, a bed, a lorry): all of it as the tile the blast reached.
                var done = new HashSet<int>();
                foreach (var p in tiles)
                {
                    var kind = Grid.KindAt(S, p);
                    foreach (var q in kind == TileKinds.Low || kind == TileKinds.High ? Rules.ObjectPlaces(S, p) : new List<Pos> { p })
                    {
                        var node = Grid.NodeOf(S, q);
                        if (done.Contains(node)) continue;
                        done.Add(node);
                        var now = Grid.KindAt(S, q);
                        if (now != null && BlastResult.TryGetValue(now, out var next)) Emit(new TileChangedEvent { Pos = q, Kind = next });
                    }
                }
                // The frag grenades breach the walls they reach (docs/FASE7.md §4): rubble, low cover, on that floor only.
                foreach (var p in Abilities.BreachedWalls(S, ability, center, source)) Emit(new TileChangedEvent { Pos = p, Kind = TileKinds.Low, Decor = DecorKinds.Breach });
                // Upstairs, the slab it went off on gives way (docs/FASE7.md §5).
                if (Abilities.BreaksFloor(S, ability, center)) BreakFloor(center);
            }
            if (source.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Explosive, source.Id);
            // Pods caught in the blast were attacked; the rest only hear it (the noise, after the action).
            var hit = new List<string>();
            foreach (var v in victims) if (!string.IsNullOrEmpty(v.PodId) && !hit.Contains(v.PodId!)) hit.Add(v.PodId!);
            ActivatePods(hit, new Activation { Cause = PodCauses.Attacked, Unit = source.Team == Teams.Xcom ? source.Id : null });
            CheckOutcome();
        }

        /// <summary>
        /// A grenade breaks the slab of storey place `p` (docs/FASE7.md §5): whoever
        /// stands on it falls to the floor below (the nearest free place to stand
        /// there), hurt as by a jump (Paths.RollFall) through the armour, and the objective
        /// lying on it drops too. If someone would have nowhere to land, the floor
        /// holds.
        /// </summary>
        private void BreakFloor(Pos p)
        {
            var taken = new HashSet<int>();
            Pos? Land()
            {
                var to = Rules.LandingBelow(S, p, taken);
                if (to != null) taken.Add(Grid.NodeOf(S, to));
                return to;
            }
            var falling = S.Units.Where((u) => u.Alive && Grid.SamePos(u.Pos, p)).ToList().Select((u) => (u, to: Land())).ToList();
            var item = S.Mission.Item;
            var onIt = item != null && string.IsNullOrEmpty(item.Carrier) && item.Pos != null && Grid.SamePos(Grid.ToPos(item.Pos), p);
            var lying = onIt ? Land() : null;
            if (falling.Any((f) => f.to == null) || (onIt && lying == null)) return;
            Emit(new FloorBrokenEvent { Pos = Engine.Events.CopyPos(p) });
            if (lying != null) Emit(new ItemDroppedEvent { Pos = lying });
            foreach (var (u, to) in falling)
            {
                Emit(new FellEvent { Unit = u.Id, From = Engine.Events.CopyPos(p), To = to! });
                Damage(u, Paths.RollFall(Math.Max(1, p.Z - Grid.HeightAt(S, to!)), Rng), 0, null, u.Armor, guarded: false);
            }
        }

        /// <summary>Disorients every enemy in the area; no damage, the scenery is untouched.</summary>
        private void Flashbang(Unit u, Pos center)
        {
            Emit(new ExplosiveEvent { Unit = u.Id, Ability = AbilityIds.Flashbang, Target = center });
            var hit = Abilities.BlastTiles(S, AbilityIds.Flashbang, center, u)
                .Select((p) => Grid.UnitAt(S, p))
                .Where((v) => v != null && v.Team != u.Team && !Content.Templates[v.Template].Robotic && !v.Objective)
                .Select((v) => v!)
                .ToList();
            foreach (var v in hit) Emit(new DisorientedEvent { Unit = v.Id });
            if (u.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Explosive, u.Id);
            var pods = new List<string>();
            foreach (var v in hit) if (!string.IsNullOrEmpty(v.PodId) && !pods.Contains(v.PodId!)) pods.Add(v.PodId!);
            ActivatePods(pods, new Activation { Cause = PodCauses.Attacked, Unit = u.Id, By = hit.Count > 0 ? hit[0].Id : null });
        }

        /// <summary>
        /// The cóctel molotov (Arturo, 1/11): the ground round where it lands on fire, the 3×3 one can step on, for
        /// MOLOTOV_TURNS of the squad's turns, lighting the night as the map's fires do; whoever is in it burns once now, and
        /// then as on any fire (Burn). The scenery is left alone, and nobody is spared.
        /// </summary>
        private void Molotov(Unit u, Pos center)
        {
            CoveringFire(u);
            if (Felled(u) || Over) return;
            Emit(new ExplosiveEvent { Unit = u.Id, Ability = AbilityIds.Molotov, Target = center });
            // N4 (Arturo, 22/11, cuadro 120): on whatever floor it lands, and only there (a floor stops it: BlastTiles).
            var tiles = Abilities.BlastTiles(S, AbilityIds.Molotov, center, u)
                .Where((p) => Grid.IsWalkable(Grid.KindAt(S, p)))
                .Select((p) => Grid.NodeOf(S, p))
                .ToList();
            var victims = S.Units.Where((v) => v.Alive && !v.Evacuated && !v.Objective && tiles.Contains(Grid.NodeOf(S, v.Pos))).ToList();
            if (tiles.Count > 0)
            {
                // Its own id, after the molotovs still burning: «m1», «m2»…, the light's the same.
                var n = 1 + (S.Fires ?? new List<Fire>()).Where((f) => f.Id.StartsWith("m")).Select((f) => int.TryParse(f.Id.Substring(1), out var k) ? k : 0).DefaultIfEmpty(0).Max();
                var at = new Pos { X = center.X, Y = center.Y, Z = center.Z };
                Emit(new FireLitEvent { Unit = u.Id, Fire = new Fire { Id = $"m{n}", Source = Grid.NodeOf(S, center), Tiles = tiles, Turns = Content.MolotovTurns } });
                Emit(new LightOnEvent { Light = new Light { Id = $"m{n}", Tile = at, Radius = Content.Flames.Light, Turns = Content.MolotovTurns, Tiles = Los.LightTiles(S, at, Content.Flames.Light, Content.Flames.LightHeight) } });
            }
            foreach (var v in victims)
            {
                if (Over) break;
                if (v.Alive) Burn(v, v.Pos);
            }
            if (u.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Explosive, u.Id);
            var hit = new List<string>();
            foreach (var v in victims) if (!string.IsNullOrEmpty(v.PodId) && !hit.Contains(v.PodId!)) hit.Add(v.PodId!);
            ActivatePods(hit, new Activation { Cause = PodCauses.Attacked, Unit = u.Team == Teams.Xcom ? u.Id : null });
            CheckOutcome();
        }

        private void Restoration(Unit u)
        {
            var range = Content.Abilities[AbilityIds.Restoration].Range ?? 0;
            for (var i = 0; i < S.Units.Count; i++)
            {
                var a = S.Units[i];
                if (!a.Alive || a.Team != u.Team || a.Captive || Grid.Distance(a.Pos, u.Pos) > range || !Grid.SameSpace(S, a.Pos, u.Pos)) continue;
                // La Camilla's downed: never healed on the field.
                var heal = a.Downed == true ? 0 : Math.Min(Content.RestorationHeal, a.MaxHp - a.Hp);
                if (heal > 0) Emit(new HealedEvent { Unit = u.Id, Target = a.Id, Amount = heal });
                if (Abilities.HasBadStatus(a)) Emit(new CleansedEvent { Unit = u.Id, Target = a.Id });
            }
        }

        /// <summary>Mindspin: will resists; a hit disorients, panics or (rarely) takes control.</summary>
        private void Psionic(Unit caster, Unit target)
        {
            CoveringFire(caster);
            if (!caster.Alive || !target.Alive || Over) return;
            var chance = Abilities.PsiChance(target, S);
            var success = Rng.Int(100) < chance;
            string? effect = null;
            if (success)
            {
                // The scream confuses or frightens; it never takes control (docs/FASE2.md).
                effect = Rng.Int(100) < ScreamDisorient ? PsiEffects.Disoriented : PsiEffects.Panicked;
                // «Nervios de acero» keeps panic out («Serenidad» is out of its reach: psiChance).
                if (effect == PsiEffects.Panicked && target.Mods.PsiGuard >= 1) effect = PsiEffects.Disoriented;
            }
            Emit(new PsiEvent { Unit = caster.Id, Target = target.Id, Success = success, Effect = effect, Chance = chance });
            CheckOutcome();
        }

        /// <summary>The corpse gets up where it lies, or beside it if somebody stands there (riseSpot): never on top of anyone.</summary>
        private void Reanimate(Unit caster, Unit corpse)
        {
            var at = Abilities.RiseSpot(S, corpse);
            if (at == null) return;
            var zombie = Rules.RisenUnit(ZombieId(), corpse, at, caster.PodId);
            Emit(new ReanimatedEvent { Unit = caster.Id, Corpse = corpse.Id, Zombie = zombie });
        }

        /// <summary>A fresh id for a zombie that rises (`z` and a number no unit has used).</summary>
        private string ZombieId()
        {
            return $"z{S.Units.Count((x) => x.Template == TemplateIds.Zombie) + 1}";
        }

        /// <summary>
        /// The squad's fallen rise as the zombies' turn begins, as the Chillón's corpses do but by themselves: each a group
        /// of its own, alert. Every soldier who falls, whoever killed them (Arturo, 7/11: no more bites that infect, «se
        /// transforman cuando se mueren»; in the box, «cualquier soldado que muera»; it used to be the infected only,
        /// docs/FASE3.md). Not a turret, the VIP nor one held captive. One whose tile is taken rises beside it (riseSpot),
        /// or waits for a free one.
        /// </summary>
        private void RiseFallen()
        {
            bool Rises(Unit x)
            {
                var t = Content.Templates[x.Template];
                // G23.3: never the wounded on someone's back (off the field, not dead).
                if (x.CarriedBy != null) return false;
                return !x.Alive && !x.Evacuated && !x.Reanimated && x.Team == Teams.Xcom && !t.Robotic && !t.Undead && x.Automaton == null && !x.Objective && !x.Captive && x.Template != TemplateIds.Vip;
            }
            foreach (var corpse in S.Units.Where(Rises).ToList())
            {
                if (Over) return;
                var at = Abilities.RiseSpot(S, corpse);
                if (at == null) continue;
                var zombie = Rules.RisenUnit(ZombieId(), corpse, at, null);
                var pod = new Pod { Id = $"p{zombie.Id}", Active = true, UnitIds = new List<string>(), Patrol = new List<Pos>(), PatrolIndex = 0 };
                zombie.PodId = pod.Id;
                Emit(new ReanimatedEvent { Corpse = corpse.Id, Zombie = zombie, Pod = pod });
            }
        }

        /// <summary>
        /// G23.2 Mordido (Arturo, cuadro 87): the bitten's count out (MissionState.BiteTurns 0) and not cured, they turn as
        /// the dead's turn begins: dead on their tile, and up as one of the dead there, a group of its own, alert, as a
        /// fallen of the squad (RiseFallen). On the field only: La Lata never takes them uncured. With no room to get up,
        /// next turn.
        /// </summary>
        private void Bite()
        {
            var m = S.Mission;
            if (m.Bitten != true || m.Cured == true || m.BiteTurns != 0) return;
            var bitten = S.Units.FirstOrDefault((x) => x.Id == m.ObjectiveUnit);
            if (bitten == null || bitten.Reanimated || bitten.Evacuated || bitten.Aboard == true) return;
            if (bitten.Alive) Emit(new DiedEvent { Unit = bitten.Id });
            if (Over) return;
            var at = Abilities.RiseSpot(S, bitten);
            if (at == null) return;
            var zombie = Rules.RisenUnit(ZombieId(), bitten, at, null);
            var pod = new Pod { Id = $"p{zombie.Id}", Active = true, UnitIds = new List<string>(), Patrol = new List<Pos>(), PatrolIndex = 0 };
            zombie.PodId = pod.Id;
            Emit(new ReanimatedEvent { Corpse = bitten.Id, Zombie = zombie, Pod = pod });
        }

        /// <summary>Opens the loot box on `tile` (docs/FASE8.md §B): always what it is marked for; a car's boot, or a body (Arturo, 2/11).</summary>
        private void Search(Unit u, Pos tile)
        {
            // A run's Guarida (H5): its box, the reward.
            if (S.Run != null && S.Mission.Lair != null && Grid.SameTile(S.Mission.Lair, tile))
            {
                var maker = RunLoot.Finds(S);
                var (inPack, onFloor) = RunLoot.Stow(u.Pack ?? new GearGrid(), RunLoot.LairOf(Rng, maker));
                Emit(new SearchedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile), Packed = inPack.Count > 0 ? inPack : null, Floor = onFloor.Count > 0 ? onFloor : null, NextGear = maker.Next });
                return;
            }
            // La llave (G23.1): its holder's body fallen where something was searched already, the key alone.
            if (S.Run != null && Looting.WasSearched(S, tile) && Looting.KeyBodyAt(S, tile) != null)
            {
                var (keyPacked, keyFloor, keyNext) = FoundGear(u, null, 0, extra: false, with: new List<Gear> { Gears.CloneGear(S.Mission.Key!) });
                Emit(new SearchedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile), Packed = keyPacked, Floor = keyFloor, NextGear = keyNext });
                return;
            }
            var box = Looting.SearchSpot(S, tile);
            var pistols = S.Mission.Pistols == true;
            // A run scales its supplies its own way (RunLoot.SuppliesScale).
            var night = S.Run == null && S.Mission.Night == true;
            var body = box == Looting.Body ? Looting.BodyAt(S, Grid.ToPos(tile))! : null;
            // Armero (T2): a run's accessories twice as often.
            var times = S.Run != null ? 1 + Math.Max(0, u.Mods.ModFinds) : 1;
            // A piece searched one by one (G19): its own roll, a vest's chance with it, and nothing of the site's more.
            var piece = box != null && SearchPieces.All.Contains(box);
            var pieceVest = 0;
            Loot? Roll()
            {
                if (body != null) return Looting.RollBody(body, Rng, pistols);
                if (piece)
                {
                    // (A run's soldier always counts its magazines: gear in its pack, Producto 18/11.)
                    var (found, vestChance) = Looting.RollPiece(box!, Rng, S.Run != null || u.Mags != null, pistols, S.Mission.Difficulty ?? 2, night);
                    pieceVest = Math.Max(pieceVest, vestChance);
                    return found;
                }
                return box != null ? Looting.RollBox(box, Rng, u.Mags != null, pistols, S.Mission.Difficulty ?? 2, night, times) : null;
            }
            var loot = Roll();
            if (S.Run != null)
            {
                // A run's fight (H3): as gear, a vest now and then where the police or the army were.
                var vest = box == Looting.PoliceBoot || body?.Outfit == Outfits.Police || body?.Outfit == Outfits.Military ? RunLoot.VestChance : pieceVest;
                // «Suerte al registrar» (T2): something more, another roll; Ganzúa's more on a box, a boot or a piece.
                var more = Lucky(u, loot, body == null ? u.Mods.BoxLuck : 0) ? Roll() : null;
                // La llave (G23.1): its holder's body gives it too; Mordido (G23.2): its piece, the antiviral.
                var key = body != null && body.Id == S.Mission.KeyHolder && S.Mission.Key != null ? new List<Gear> { Gears.CloneGear(S.Mission.Key) } : null;
                if (piece && S.Mission.Antiviral != null && S.Mission.AntiviralAt == Grid.NodeOf(S, tile)) key = new List<Gear> { Gears.CloneGear(S.Mission.Antiviral) };
                // N18, the red: La llave's armoury's unique, if it holds one, in its first piece searched.
                if (RunLoot.ArmoryUnique(S, box) is Gear unique) (key ??= new List<Gear>()).Add(unique);
                var (packed, floor, next) = FoundGear(u, loot, vest, more, extra: !piece, with: key, up: RunLoot.GradedUp(S, box));
                Emit(new SearchedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile), Packed = packed, Floor = floor, NextGear = next });
                return;
            }
            Emit(new SearchedEvent { Unit = u.Id, Tile = Engine.Events.CopyPos(tile), Loot = loot });
        }

        /// <summary>Searches the room `u` stands in, once for the squad (docs/FASE8.md §B); `again`, Rebuscar's, searched or not.</summary>
        private void SearchRoom(Unit u, bool again = false)
        {
            var room = Looting.RoomAt(S, u.Pos);
            if (room == null) return;
            var times = S.Run != null ? 1 + Math.Max(0, u.Mods.ModFinds) : 1;
            Loot? Roll() => Looting.RollRoom(room, S.Mission.Difficulty ?? 2, Rng, S.Run == null && S.Mission.Night == true, u.Mags != null, Looting.MarketStock(S, room), S.Mission.Pistols == true, times);
            var loot = Roll();
            if (S.Run != null)
            {
                // «Suerte al registrar» (T2): something more, another roll; Buscavidas' more in a room.
                var more = Lucky(u, loot, u.Mods.RoomLuck) ? Roll() : null;
                var (packed, floor, next) = FoundGear(u, loot, 0, more);
                Emit(new RoomSearchedEvent { Unit = u.Id, Room = room.Id, Packed = packed, Floor = floor, NextGear = next, Again = again ? true : (bool?)null });
                return;
            }
            Emit(new RoomSearchedEvent { Unit = u.Id, Room = room.Id, Loot = loot, Again = again ? true : (bool?)null });
        }

        /// <summary>
        /// Whether a run's search that found something (`loot`) finds something more (T2, «Suerte al registrar»): one time in
        /// a hundred for each point of Content.SearchLuck, the soldier's UnitMods.SearchLuck and `extra` (a box's, a room's).
        /// Nothing found, no roll.
        /// </summary>
        private bool Lucky(Unit u, Loot? loot, int extra)
        {
            return loot != null && Rng.Int(100) < Content.SearchLuck + u.Mods.SearchLuck + extra;
        }

        /// <summary>
        /// A run's find (H3): today's roll as gear (RunLoot), and `more`'s (T2), where it goes, and the gear counter after it;
        /// a vest `vest` times in 100; the site's own more on a find, but on a piece's (`extra` false, G19); `with`, gear made
        /// already (the key, G23.1), first.
        /// </summary>
        private (List<Placed>? Packed, List<Gear>? Floor, int Next) FoundGear(Unit u, Loot? loot, int vest, Loot? more = null, bool extra = true, List<Gear>? with = null, int up = 0)
        {
            // N18: weapons and vests with their tiers, `up` higher (RunLoot.GradedUp).
            var maker = RunLoot.Finds(S, up);
            var found = RunLoot.GearOf(loot, S.Run, Rng, maker);
            // What it was carrying already made (G23.1: the key), first.
            if (with != null) found.InsertRange(0, with);
            if (more != null) found.AddRange(RunLoot.GearOf(more, S.Run, Rng, maker));
            // The offices' and the shed's own, on a find (H9).
            if (extra && found.Count > 0) found.AddRange(RunLoot.SiteExtra(S.Site, S.Run, Rng, maker));
            if (vest > 0) found.AddRange(RunLoot.VestOf(Rng, maker, vest));
            var (packed, floor) = RunLoot.Stow(u.Pack ?? new GearGrid(), found);
            return (packed.Count > 0 ? packed : null, floor.Count > 0 ? floor : null, maker.Next);
        }

        private void Hack(Unit u)
        {
            var chance = Abilities.HackChance(S, u);
            var success = Rng.Int(100) < chance;
            Emit(new HackedEvent { Unit = u.Id, Success = success, Chance = chance });
            if (!success) RaiseAlarm(u);
            else CheckOutcome();
        }

        // ------------------------------------------------------------- movement

        /// <summary>
        /// Walks the path tile by tile. Enemy overwatch, pod detection and picking up
        /// the objective interrupt the walk, so a move may be emitted as several
        /// `moved` segments. Nobody walks through anyone (Arturo, 19/10): one who came
        /// into the way since the walk was planned (a pod scampering to cover) stops
        /// it short of them, never in a window's frame (on a flight of stairs, yes:
        /// cuadro 189, its tiles are tiles to stop on since the 0.14.16).
        /// </summary>
        /// <remarks>
        /// `ap`, what the walk takes (Arturo, 5/11 #14: movement apart from the actions): 0, nothing (a patrol, a scamper, a
        /// follower, the step of a charge); 1, its movement, what the path costs (Paths.CostAlong); 2, all its movement and
        /// an action (one of the dead before a flight of stairs its movement alone doesn't clear, Ai.walk). `run`: the
        /// whole turn's movement in one go (Paths.IsRun). On the walk's first segment.
        /// </remarks>
        public void MoveAlong(Unit u, List<Pos> path, int ap, bool run = false)
        {
            var segment = new List<Pos>();
            var pendingAp = ap >= 2 ? 1 : 0;
            int? pendingMoves = ap >= 2 ? Paths.MoveBudget(S, u) : ap == 1 ? Math.Min(Paths.CostAlong(S, u, u.Pos, path), Paths.MoveBudget(S, u)) : (int?)null;
            bool? pendingRun = run ? true : (bool?)null;
            // What the first segment took off its movement for the whole way (ap 1): given back for the way not walked, cut short.
            var taken = 0;
            void Flush()
            {
                if (segment.Count == 0) return;
                if (ap == 1) taken += pendingMoves ?? 0;
                Emit(new MovedEvent { Unit = u.Id, Path = segment, Ap = pendingAp, Moves = pendingMoves, Run = pendingRun });
                pendingAp = 0;
                pendingMoves = null;
                pendingRun = null;
                segment = new List<Pos>();
            }

            var origin = Engine.Events.CopyPos(u.Pos);
            var patrolling = Paths.OnPatrol(S, u);
            // The dead a soldier went past and that tried to bite it, once each a walk (PassBiters).
            var bitAt = new HashSet<string>();
            // Who a patrol walking up or down a flight of stairs saw: it stops once off it.
            Unit? sighted = null;
            for (var i = 0; i < path.Count; i++)
            {
                var step = path[i];
                var blocker = Grid.UnitAt(S, step);
                if (blocker != null && blocker != u)
                {
                    Flush();
                    // Halted in a window's frame, where nobody stands: back the way it came, to the last place it could have
                    // stopped on (a flight's tile is one since cuadro 189).
                    if (u.Alive && !Flights.CanStopAt(S, u.Pos))
                    {
                        var back = new List<Pos>();
                        for (var j = i - 2; j >= -1; j--)
                        {
                            var q = j >= 0 ? path[j] : origin;
                            back.Add(Engine.Events.CopyPos(q));
                            if (Flights.CanStopAt(S, q)) break;
                        }
                        var end = back.Count > 0 ? back[back.Count - 1] : null;
                        if (end != null && Flights.CanStopAt(S, end) && Grid.UnitAt(S, end) == null) Emit(new MovedEvent { Unit = u.Id, Path = back, Ap = 0 });
                    }
                    // Note 12 (28/11): why it stopped, and the way it didn't walk given back (the steps back are free, as before).
                    if (u.Alive)
                    {
                        var unwalked = taken - Paths.CostAlong(S, u, origin, path.Take(i).ToList());
                        Emit(new WalkBlockedEvent { Unit = u.Id, By = blocker.Id, At = Engine.Events.CopyPos(step), Moves = unwalked > 0 ? unwalked : (int?)null });
                    }
                    return;
                }

                // Doors swing open and windows shatter before the unit steps in (19/10: it walked into the shut door, then the leaf
                // swung through it): the walk so far, the door, then on through it.
                var kind = Grid.KindAt(S, step);
                // Cuadro 190 (Arturo, 28/11: «Un turno siempre»; cuadro 195: «Frena al primero»): one of the dead stops before
                // a shut door and breaks it, loud; its turn is over. Whoever comes after goes through it.
                if (kind == TileKinds.Door && Paths.BreaksDoors(S, u))
                {
                    Flush();
                    Emit(new DoorBrokenEvent { Unit = u.Id, Pos = Engine.Events.CopyPos(step) });
                    Emit(new TileChangedEvent { Pos = step, Kind = TileKinds.DoorOpen });
                    MakeNoise(step, Content.Noise.Breach, u);
                    return;
                }
                if (kind == TileKinds.Door || kind == TileKinds.Window)
                {
                    Flush();
                    Emit(new TileChangedEvent { Pos = step, Kind = kind == TileKinds.Door ? TileKinds.DoorOpen : TileKinds.WindowBroken });
                    MakeNoise(step, kind == TileKinds.Door ? Content.Noise.Door : Content.Noise.Breach, u);
                }
                segment.Add(step);

                // N2 (Arturo, 22/11, cuadro 119): a jump down off a storey hurts, through armour; it may kill. Cuadro 189 (28/11):
                // 1–2 off the first floor, 2–3 off the second (Paths.RollFall), the dead's as the squad's.
                var fell = Paths.FallOf(S, i == 0 ? origin : path[i - 1], step);
                if (fell > 0)
                {
                    Flush();
                    Damage(u, Paths.RollFall(fell, Rng), 0, null, u.Armor, guarded: false);
                    if (Felled(u) || Over) return;
                }

                // A trap of the base under one of the dead (docs/FASE12.md §11.4): it stops there.
                if (u.Team == Teams.Alien && SpringTrap(u, step, Flush)) return;
                // Fire underfoot (Arturo, 1/11): every burning tile it steps on burns it, and it goes on if it can.
                if (Burning.At(S, step))
                {
                    Flush();
                    Burn(u, step);
                    if (Felled(u) || Over) return;
                }

                var item = S.Mission.Item;
                if (u.Team == Teams.Xcom && item != null && string.IsNullOrEmpty(item.Carrier) && item.Pos != null && Grid.SamePos(item.Pos, step))
                {
                    Flush();
                    Emit(new ItemPickedEvent { Unit = u.Id });
                }
                // Outside the runs; in them, the survivor is talked to (N2, AbilityIds.Talk).
                if (u.Team == Teams.Xcom && !u.Captive && S.Run == null)
                {
                    // Beside the VIP, on its level (a floor between them keeps them apart).
                    var vip = S.Units.Find((o) => o.Alive && o.Captive && Aim.Adjacent(o.Pos, step) && o.Pos.Z == step.Z);
                    if (vip != null)
                    {
                        Flush();
                        Emit(new VipRescuedEvent { Unit = vip.Id, By = u.Id, Owner = u.Owner });
                    }
                }
                // A run's survivor seen for the first time (N2): shown from now on.
                if (Rules.SurvivorSeen(S, u, step) is Unit found)
                {
                    Flush();
                    Emit(new SurvivorFoundEvent { Unit = found.Id, By = u.Id });
                }
                // G23.6: an Evacuación's civilians seen for the first time (or again, after hiding): shown and walking.
                var civilians = Rules.CiviliansSeen(S, u, step);
                if (civilians.Count > 0)
                {
                    Flush();
                    foreach (var c in civilians) Emit(new CivilianFoundEvent { Unit = c.Id, By = u.Id });
                }
                // A patrolling pod that walks into sight of the squad stops and takes cover; on a flight of stairs, once off it.
                var spotted = sighted ?? (patrolling ? SpottedFrom(u, step, Los.FacingTo(i != 0 ? path[i - 1] : u.Pos, step) ?? u.Facing) : null);
                if (spotted != null && !Flights.CanStopAt(S, step)) sighted = spotted;
                else if (spotted != null)
                {
                    Flush();
                    ActivatePods(new List<string> { u.PodId! }, new Activation { Cause = PodCauses.Patrol, Unit = spotted.Id, By = u.Id });
                    return;
                }

                // Shadowstep: nobody gets a reaction shot at this unit.
                var shadow = Content.HasPerk(u, PerkIds.Shadowstep);
                bool Loaded(Unit o) => Content.LoadedFor(o, AbilityIds.Shoot);
                // Overwatch with the blade (docs/FASE10.md §4) strikes whoever comes alongside; the gun's, whoever moves in sight.
                var reactors = shadow
                    ? new List<Unit>()
                    : S.Units.Where((o) =>
                        o.Alive &&
                        Content.HostileTo(o, u) &&
                        o.Overwatch &&
                        !(o.KillZone && o.ReactedTo.Contains(u.Id)) &&
                        // The squad hidden, only at one it notices (cone and detection, as a group notices; Producto's review of
                        // 0.14.7: one of the living on watch fired at a hidden soldier it couldn't have seen).
                        (!S.Concealed || u.Team != Teams.Xcom || Rules.Notices(S, o, u, step)) &&
                        (o.WatchMelee == true ? Aim.InMeleeReach(S, o.Pos, step) : Loaded(o) && Watches(o, step))).ToList();
                var suppressors = shadow ? new List<Unit>() : S.Units.Where((o) => o.Alive && Content.HostileTo(o, u) && o.Suppressing == u.Id && Loaded(o)).ToList();
                var biters = shadow ? new List<Unit>() : PassBiters(u, step, i < path.Count - 1, bitAt);
                var noticing = u.Team == Teams.Xcom ? PodsNoticing(step, u) : new List<string>();
                if (reactors.Count == 0 && suppressors.Count == 0 && biters.Count == 0 && noticing.Count == 0) continue;

                Flush();
                foreach (var r in reactors)
                {
                    if (Felled(u) || Over) break;
                    // Noticed, the squad is seen.
                    if (r.Alive && r.Overwatch && u.Team == Teams.Xcom) BreakConcealment(ConcealReasons.Spotted, u.Id, r.Id);
                    if (r.Alive && r.Overwatch) Attack(r, u, r.WatchMelee == true ? AbilityIds.Slash : AbilityIds.Shoot, true);
                }
                foreach (var r in suppressors)
                {
                    if (Felled(u) || Over) break;
                    if (!r.Alive || r.Suppressing != u.Id) continue;
                    Attack(r, u, AbilityIds.Shoot, true);
                    Emit(new SuppressionEndedEvent { Unit = r.Id });
                }
                foreach (var b in biters)
                {
                    if (Felled(u) || Over) break;
                    if (b.Alive) Attack(b, u, AbilityIds.Claw, true);
                }
                if (noticing.Count > 0 && !Over) ActivatePods(noticing, Sighting(noticing, u, step));
                if (Felled(u) || Over) return;
            }
            Flush();
            if (u.Team == Teams.Xcom && !Felled(u) && !Over)
            {
                // Its walk ended on a tile of La Lata's with a seat free: in, safe (T24); La Lata goes if all the living are.
                if (Rules.Boards(S, u))
                {
                    // G23.3: the wounded on its back, in after it, with no seat taken.
                    var carried = u.Carrying;
                    Emit(new BoardedEvent { Unit = u.Id });
                    if (carried != null) Emit(new BoardedEvent { Unit = carried });
                    CheckOutcome();
                    return;
                }
                HuntedBy(u);
            }
        }

        /// <summary>
        /// The dead a soldier goes past (Arturo's notes of 15/11, on a run; 18/11, T20: «cuando pasas al lado de un zombi
        /// siempre que te vea, no solo cuando corras»): walking or running, each of the dead alongside a tile it crosses (not
        /// the one it stops on: `passing`) that sees it there (Rules.PassBite) tries a bite once in the walk, as a reaction
        /// (Aim's reaction penalty, so it may miss), as hard as on a run before.
        /// </summary>
        private List<Unit> PassBiters(Unit u, Pos step, bool passing, HashSet<string> tried)
        {
            if (!passing || u.Team != Teams.Xcom) return new List<Unit>();
            var biters = S.Units.Where((o) => !tried.Contains(o.Id) && Rules.PassBite(S, o, u, step)).ToList();
            foreach (var b in biters) tried.Add(b.Id);
            return biters;
        }

        /// <summary>
        /// The dead awake that see `u` where it is go after it (Unit.hunting, ai.ts takeZombieTurn: Arturo, 22/10), even
        /// if it is out of their sight again before their turn.
        /// </summary>
        public void HuntedBy(Unit u)
        {
            for (var i = 0; i < S.Units.Count; i++)
            {
                var o = S.Units[i];
                if (!o.Alive || !Content.Templates[o.Template].Undead || !Content.HostileTo(o, u)) continue;
                if (!string.IsNullOrEmpty(o.PodId) && !S.Pods.Any((p) => p.Id == o.PodId && p.Active)) continue;
                if (o.Hunting?.Id == u.Id && o.Hunting.Missed == 0) continue;
                if (Los.CanSee(S, o, u)) Emit(new HuntingEvent { Unit = o.Id, Target = u.Id, Missed = 0 });
            }
        }

        /// <summary>
        /// One of the dead steps on a trap that is set (docs/FASE12.md §11.4): a mine
        /// blows up whoever is round it, the spikes hurt, a snare holds it (one action
        /// less next turn). It stops on the tile, if it is still standing; true when
        /// the walk ends there.
        /// </summary>
        private bool SpringTrap(Unit u, Pos step, Action flush)
        {
            var node = Grid.NodeOf(S, step);
            var trap = S.Traps?.Find((t) => t.Node == node && t.Charges > 0);
            if (trap == null) return false;
            flush();
            Emit(new TrapSprungEvent { Trap = trap.Piece, Unit = u.Id });
            if (trap.Kind == TrapKinds.Mine)
            {
                MakeNoise(step, Content.Weapons[WeaponIds.FragGrenade].Noise);
                foreach (var v in S.Units.Where((o) => o.Alive && Grid.Distance(o.Pos, step) <= Content.Traps.MineRadius && Grid.SameSpace(S, o.Pos, step)).ToList()) Damage(v, Content.Traps.Mine, 0);
            }
            else if (trap.Kind == TrapKinds.Spikes) Damage(u, Content.Traps.Spikes, 0, guarded: false);
            else if (u.Alive) Emit(new StunnedEvent { Unit = u.Id });
            CheckOutcome();
            return true;
        }

        /// <summary>Fire under `u` (GameState.fires; Arturo, 1/11: «alumbra y quema»): a point of health, armour or not.</summary>
        private void Burn(Unit u, Pos at)
        {
            Emit(new BurnedEvent { Unit = u.Id, Pos = Engine.Events.CopyPos(at) });
            Damage(u, Content.Flames.Damage, 0, null, 99, guarded: false);
            CheckOutcome();
        }

        /// <summary>
        /// Whoever of `team` begins its turn on fire burns (Arturo, 25/11, cuadro 152: «al empezar, no al acabar»), after its
        /// TurnBeganEvent: the squad's after the fires have counted down (one on its last turn went out as the dead's turn
        /// ended, and burns nobody), the dead's (and the living's) with the fires as the squad left them.
        /// </summary>
        private void BurnStanding(string team)
        {
            if (S.Fires == null || S.Fires.Count == 0) return;
            foreach (var u in S.Units.Where((x) => x.Alive && !x.Evacuated && !x.Objective && x.Team == team && Burning.At(S, x.Pos)).ToList())
            {
                if (Over) return;
                if (u.Alive) Burn(u, u.Pos);
            }
        }

        /// <summary>Whether an overwatcher covers `step`: with its own sight.</summary>
        private bool Watches(Unit o, Pos step)
        {
            return Los.SightOrigin(S, o.Pos, step, Los.SightTo(S, o, step), Los.WindowReachOf(o.Team)) != null;
        }

        // ------------------------------------------------------- pods & stealth

        /// <summary>Whether a patrolling alien standing on `p` spots any soldier (detection range while the squad is concealed).</summary>
        public bool PodSpotsSquad(Unit u, Pos p)
        {
            return SpottedFrom(u, p) != null;
        }

        /// <summary>How far `u` notices a soldier on `p`: its detection while the squad is hidden, its sight after (both shorter at night, unless lit).</summary>
        /// <remarks>`who`: the one going to `p` (a soldier on its move, not there yet); else whoever stands there. `from`: where `u` looks from, if not its place.</remarks>
        private double NoticeRange(Unit u, Pos p, Unit? who = null, Pos? from = null) => Rules.NoticeRange(S, u, p, who, from);

        /// <summary>The first soldier an alien standing on `p` would spot (`facing`: the dead see ahead of them, the way they walk).</summary>
        /// <remarks>Hidden, not one behind or beside one of the dead (Los.InNoticeCone; Arturo, 16/11).</remarks>
        public Unit? SpottedFrom(Unit u, Pos p, double? facing = null)
        {
            var face = facing ?? u.Facing;
            return Grid.Combatants(S, Teams.Xcom).Find((soldier) => Los.InNoticeCone(S, u, soldier.Pos, p, face) && Los.SightOrigin(S, p, soldier.Pos, NoticeRange(u, soldier.Pos, soldier, p), Los.WindowReachOf(u.Team)) != null);
        }

        /// <summary>The member of `pod` that would notice an XCOM soldier standing on `p`, if any.</summary>
        /// <remarks>
        /// Hidden, one of the dead doesn't notice a soldier come up behind or beside it, out of its cone (Los.InNoticeCone;
        /// Arturo, 16/11: «por detrás de un zombi que no te ha visto»): only ahead of it, however close.
        /// </remarks>
        private Unit? Noticer(Pod pod, Pos p, Unit? who = null)
        {
            foreach (var id in pod.UnitIds)
            {
                var m = Grid.GetUnit(S, id);
                if (m == null || !m.Alive) continue;
                if (Los.InNoticeCone(S, m, p) && Los.SightOrigin(S, m.Pos, p, NoticeRange(m, p, who), Los.WindowReachOf(m.Team)) != null) return m;
            }
            return null;
        }

        /// <summary>Inactive pods that would notice an XCOM soldier standing on `p`.</summary>
        /// <remarks>`who`: the soldier going there, if it is not there yet (on its move).</remarks>
        public List<string> PodsNoticing(Pos p, Unit? who = null)
        {
            return S.Pods.Where((pod) => !pod.Active && Noticer(pod, p, who) != null).Select((pod) => pod.Id).ToList();
        }

        /// <summary>`soldier`, standing on `p`, has been seen by these pods: by whom, for the players.</summary>
        private Activation Sighting(List<string> podIds, Unit soldier, Pos p)
        {
            var pod = S.Pods.Find((x) => podIds.Contains(x.Id));
            return new Activation { Cause = PodCauses.Sighted, Unit = soldier.Id, By = pod != null ? Noticer(pod, p, soldier)?.Id : null };
        }

        /// <summary>What gave the squad away (an Exposure: a concealmentBroken event without its tag).</summary>
        public void BreakConcealment(string reason, string? unit = null, string? by = null, double? range = null)
        {
            if (!S.Concealed) return;
            // G23.6: a civilian seen gives nobody of the squad away (EVACUACION.md); the dead go for them all the same.
            if (!string.IsNullOrEmpty(unit) && Grid.GetUnit(S, unit!) is Unit seen && Rules.IsCivilian(seen)) return;
            Emit(new ConcealmentBrokenEvent { Reason = reason, Unit = unit, By = by, Range = range });
            // A run's Sigilo seen (H5): the horde at once.
            if (S.Mission.Stealth == true) StealthSpotted();
        }

        // ----------------------------------------------------------------- noise

        /// <summary>
        /// A noise of `radius` tiles at `tile` (docs/FASE2.md): every enemy within it
        /// that isn't already fighting a soldier in sight remembers the spot and goes
        /// to look, inactive pods too, without waking up. It never breaks concealment.
        /// The one who made it, and its pod, know what it was. What the squad does is heard SQUAD_LOUDER farther (Ana, 23/10).
        /// </summary>
        public void MakeNoise(Pos tile, double radius, Unit? by = null)
        {
            if (radius <= 0 || Over) return;
            radius = Rules.SquadNoiseRadius(S, radius, by);
            // N3 (Red's R18, 22/11): one of the living's noise (a Cuervo at the dead, Ai.FendOff) only the dead go to look at; the
            // living don't come looking for the squad for it (one that heard something watches all round: Los.InNoticeCone).
            var living = by != null && by.Team == Teams.Alien && !Content.Templates[by.Template].Undead;
            var heard = S.Units.Where((o) =>
                o.Alive &&
                o.Team == Teams.Alien &&
                !(living && !Content.Templates[o.Template].Undead) &&
                !o.Objective &&
                string.IsNullOrEmpty(o.ControlledBy) &&
                o.Id != by?.Id &&
                !(!string.IsNullOrEmpty(by?.PodId) && o.PodId == by!.PodId) &&
                // A storey between them is one more tile to carry (decision 3 in FASE6-PLAN.md).
                Grid.Distance(o.Pos, tile) + Grid.StoreysApart(S, o.Pos, tile) <= radius &&
                !Engaged(o)).Select((o) => o.Id).ToList();
            Emit(new NoiseEvent { Tile = Engine.Events.CopyPos(tile), Radius = radius, By = by?.Id, Heard = heard });
        }

        /// <summary>
        /// N19: an Asedio's La Lata come at its turn makes its noise (MissionState.ArrivalNoise, as far as it is heard), at its
        /// zone, heard by the dead only, as it is at the start of any other stage (Setup.ArrivalHeard); not with the Motor
        /// silencioso (none then).
        /// </summary>
        private void LataComes()
        {
            var radius = S.Mission.ArrivalNoise;
            var at = Setup.LataTile(S);
            if (radius == null || radius <= 0 || at == null || Over) return;
            var heard = Setup.DeadHearing(S, at, radius.Value).Where((o) => !Engaged(o)).Select((o) => o.Id).ToList();
            Emit(new NoiseEvent { Tile = at, Radius = radius.Value, Heard = heard });
        }

        /// <summary>An alert enemy with a soldier in sight: a noise elsewhere doesn't turn its head.</summary>
        private bool Engaged(Unit o)
        {
            if (!S.Pods.Any((p) => p.Id == o.PodId && p.Active)) return false;
            return Grid.Combatants(S, Teams.Xcom).Any((e) => Los.CanSee(S, o, e));
        }

        /// <summary>`u` was attacked (by `attacker`): its pod comes alive.</summary>
        public void ActivatePodOf(Unit u, Unit? attacker = null)
        {
            // N3 (Red's R18, 22/11): a camp's guard the dead go for stays at its post, fending them off (Ai.FendOff), the camp
            // asleep: only the squad wakes it.
            if (u.Guard != null && attacker != null && Content.Templates[attacker.Template].Undead) return;
            if (!string.IsNullOrEmpty(u.PodId)) ActivatePods(new List<string> { u.PodId! }, new Activation { Cause = PodCauses.Attacked, Unit = attacker?.Team == Teams.Xcom ? attacker.Id : null, By = u.Id });
        }

        /// <summary>
        /// Activates pods and lets every member "scamper" to cover, XCOM 2 style. If
        /// that gives the squad away, the reason goes out first, then the contact.
        /// </summary>
        public void ActivatePods(IReadOnlyList<string> podIds, Activation why)
        {
            ActivatePods(podIds, (pod) => why);
        }

        public void ActivatePods(IReadOnlyList<string> podIds, Func<Pod, Activation> whyOf)
        {
            podIds = CampWakes(podIds);
            var pods = S.Pods.Where((p) => podIds.Contains(p.Id) && !p.Active).ToList();
            if (pods.Count == 0) return;
            var first = whyOf(pods[0]);
            var spotter = !string.IsNullOrEmpty(first.By) ? Grid.GetUnit(S, first.By!) : null;
            var spotted = !string.IsNullOrEmpty(first.Unit) ? Grid.GetUnit(S, first.Unit!) : null;
            var seen = first.Cause == PodCauses.Sighted || first.Cause == PodCauses.Patrol;
            double? range = spotter != null && spotted != null ? Los.DetectionTo(S, spotter, spotted.Pos) : spotter != null ? Content.Templates[spotter.Template].Detection : (double?)null;
            // Woken by the dead (18/10 #47: they fight the living too), not by the squad: it stays hidden.
            if (first.Cause != PodCauses.Attacked || !string.IsNullOrEmpty(first.Unit)) BreakConcealment(Exposure[first.Cause], first.Unit, first.By, seen && spotter != null ? range : null);
            // Each of the dead with its own eyes and ears (Ana's #4 of 1/11): of a group, only those who saw or heard it wake.
            var whys = new Dictionary<string, Activation>();
            for (var k = 0; k < pods.Count; k++)
            {
                var why = whyOf(pods[k]);
                var woken = Perceivers(pods[k], why);
                if (woken != null)
                {
                    var into = SplitPodId(pods[k]);
                    Emit(new PodSplitEvent { Pod = pods[k].Id, Into = into, Units = woken });
                    pods[k] = S.Pods.Find((p) => p.Id == into)!;
                }
                whys[pods[k].Id] = why;
            }
            Activation WhyOf(Pod pod) => whys[pod.Id];
            foreach (var pod in pods)
            {
                var why = WhyOf(pod);
                Emit(new PodActivatedEvent { Pod = pod.Id, Cause = why.Cause, Unit = why.Unit, By = why.By });
            }
            foreach (var pod in pods) Scamper(pod.UnitIds);
            // Woken by a soldier, seen or striking: the whole pod of the dead turns to them and goes after them, not only
            // whoever saw (Ana, 23/10 #25: one of a group came, the rest stood by).
            foreach (var pod in pods)
            {
                var id = WhyOf(pod).Unit;
                var prey = !string.IsNullOrEmpty(id) ? Grid.GetUnit(S, id!) : null;
                if (prey?.Team != Teams.Xcom || !prey.Alive || Over) continue;
                foreach (var m in pod.UnitIds.Select((x) => Grid.GetUnit(S, x)).ToList())
                {
                    if (m == null || !m.Alive || !Content.Templates[m.Template].Undead || !Content.HostileTo(m, prey)) continue;
                    var facing = Los.FacingTo(m.Pos, prey.Pos);
                    if (facing != null && (m.Facing == null || facing.Value != m.Facing.Value)) Emit(new TurnedEvent { Unit = m.Id, Facing = facing.Value });
                    if (m.Hunting?.Id != prey.Id || m.Hunting.Missed != 0) Emit(new HuntingEvent { Unit = m.Id, Target = prey.Id, Missed = 0 });
                }
            }
            // The living: the one who saw the soldier, or was struck by them, follows them (Ai.Remember; Producto's review of
            // 0.14.7: woken on the squad's turn, out of sight by the enemy's, it knew nothing). The rest of its group, what it sees.
            foreach (var pod in pods)
            {
                var why = WhyOf(pod);
                var prey = !string.IsNullOrEmpty(why.Unit) ? Grid.GetUnit(S, why.Unit!) : null;
                var by = !string.IsNullOrEmpty(why.By) ? Grid.GetUnit(S, why.By!) : null;
                if (prey?.Team != Teams.Xcom || !prey.Alive || by == null || !by.Alive || Content.Templates[by.Template].Undead || !pod.UnitIds.Contains(by.Id) || Over) continue;
                if (by.Hunting?.Id != prey.Id || by.Hunting.Missed != 0) Emit(new HuntingEvent { Unit = by.Id, Target = prey.Id, Missed = 0 });
            }
            // Woken by the sight of a soldier: whoever else of the dead sees them goes after them.
            if (seen && spotted?.Team == Teams.Xcom && spotted.Alive && !Over) HuntedBy(spotted);
        }

        /// <summary>
        /// G23.5 Saqueadores (SAQUEADORES.md: «al ver a un soldado, el campamento despierta»): one of a camp's guards woken,
        /// all of them are (each is a group of its own, Unit.Guard). Else `podIds` as they are.
        /// </summary>
        private IReadOnlyList<string> CampWakes(IReadOnlyList<string> podIds)
        {
            if (S.Mission.Raiders == null) return podIds;
            bool Camp(Pod p) => p.UnitIds.Any((id) => Grid.GetUnit(S, id) is Unit g && g.Guard != null);
            // Only the groups of those alive (Producto's review of 21/11: one taken down woke as an empty group).
            bool Alive(Pod p) => p.UnitIds.Any((id) => Grid.GetUnit(S, id) is Unit g && g.Alive);
            if (!S.Pods.Any((p) => podIds.Contains(p.Id) && Camp(p))) return podIds;
            return podIds.Concat(S.Pods.Where((p) => Camp(p) && Alive(p) && !podIds.Contains(p.Id)).Select((p) => p.Id)).ToList();
        }

        /// <summary>
        /// Of the dead of `pod`, those that a soldier's sight or strike wakes (Ana's #4 of 1/11): the one that saw or was struck
        /// and whoever else of them sees that soldier. Null for the whole group: a blast, a noise, the living, or all of them.
        /// </summary>
        private List<string>? Perceivers(Pod pod, Activation why)
        {
            if (why.Cause == PodCauses.Noise || string.IsNullOrEmpty(why.By)) return null;
            var members = pod.UnitIds.Select((id) => Grid.GetUnit(S, id)).Where((m) => m != null && m.Alive).Select((m) => m!).ToList();
            if (members.Any((m) => !Content.Templates[m.Template].Undead)) return null;
            var prey = !string.IsNullOrEmpty(why.Unit) ? Grid.GetUnit(S, why.Unit!) : null;
            var woken = members.Where((m) => m.Id == why.By || (prey != null && Los.InNoticeCone(S, m, prey.Pos) && Los.SightOrigin(S, m.Pos, prey.Pos, NoticeRange(m, prey.Pos), Los.WindowReachOf(m.Team)) != null)).Select((m) => m.Id).ToList();
            return woken.Count == 0 || woken.Count == members.Count ? null : woken;
        }

        /// <summary>The id of a group split off `pod`: «p3.1», «p3.2»…, after those split off it already.</summary>
        private string SplitPodId(Pod pod)
        {
            var n = 1;
            while (S.Pods.Any((p) => p.Id == $"{pod.Id}.{n}")) n++;
            return $"{pod.Id}.{n}";
        }

        /// <summary>Free move to the best nearby cover, without spending actions. The dead don't take cover.</summary>
        public void Scamper(IReadOnlyList<string> unitIds)
        {
            foreach (var id in unitIds.ToList())
            {
                var m = Grid.GetUnit(S, id);
                if (m == null || !m.Alive || Over || Content.Templates[m.Template].Undead) continue;
                var dest = Ai.ChooseScamperTile(S, m);
                if (dest == null) continue;
                var path = Paths.BuildPath(S, m, Paths.ComputeReach(S, m, Paths.FullMoves(m)), dest);
                if (path != null) MoveAlong(m, path, 0);
            }
        }

        // -------------------------------------------------------- reinforcements

        /// <summary>
        /// Picks open tiles for a drop: not too close to the squad, not too far, on
        /// the ground. The horde (`edge`) comes in by the map's edges instead, well
        /// away from the squad and the evac zone; a siege's wave, by the middle half
        /// of its `side` (a DIRS4 index), off the corners, where it would be by two.
        /// </summary>
        public List<Pos>? ChooseDropZone(int count, bool edge = false, int? side = null, bool alongTrack = false)
        {
            var s = S;
            var soldiers = Grid.Combatants(s, Teams.Xcom);
            if (soldiers.Count == 0) return null;
            // Never into a police station's cell (H9): nobody could go in to finish them. Nor into a pit (cuadro 122: nobody
            // could get them out).
            var pits = s.Mission.Pits != null ? new HashSet<int>(s.Mission.Pits) : null;
            // Nor into the alley round a map that is one building (cuadro 194: the waves come as they did).
            var alley = s.Mission.Alley != null ? new HashSet<int>(s.Mission.Alley) : null;
            bool Free(int x, int y) =>
                Grid.InBounds(s, x, y) && Flights.CanPlaceAt(s, new Pos { X = x, Y = y, Z = 0 }) && Js.At(s.Elev, Grid.TileIndex(s, x, y), 0) == 0 && Grid.UnitAt(s, new Pos { X = x, Y = y, Z = 0 }) == null &&
                (s.Interiors == null || InteriorSite.UseAt(s, new Pos { X = x, Y = y, Z = 0 }) != PoliceUses.Cells) && (pits == null || !pits.Contains(Grid.TileIndex(s, x, y))) &&
                (alley == null || !alley.Contains(Grid.TileIndex(s, x, y)));
            bool[] Sides(int x, int y, int band) => new[] { y < band, x >= s.Width - band, y >= s.Height - band, x < band };
            bool Middle(int along, int span) => along >= span / 4.0 && along < (span * 3) / 4.0;
            // In a siege, never in a glade the pines close off: only where the way to the squad is open, or opened by breaking what was built.
            var open = edge && s.Mission.Siege != null ? OpenToSquad() : null;
            // Nor on the base's track: the dead come out from between the pines, by its ways (Ana's playtest 28/10); down the
            // track only when there's nowhere else (`alongTrack`), so that a wave always lands.
            var track = edge && s.Mission.Siege != null && s.Base != null && !alongTrack;
            bool OnEdge(int x, int y, int band) =>
                (side == null ? Sides(x, y, band).Any((b) => b) : Sides(x, y, band)[side.Value] && (side.Value % 2 == 0 ? Middle(x, s.Width) : Middle(y, s.Height))) &&
                !s.Mission.EvacZone.Any((z) => Grid.Distance(z, new Vec2 { X = x, Y = y }) < EdgeEvacGap) &&
                (open == null || open.Contains(Grid.TileIndex(s, x, y))) &&
                !(track && Base.OnTrack(s.Width, s.Height, x, y));
            // Further off on a bigger map (docs/MAPAS.md §6: 16 and 10 at 64).
            var scale = Math.Max(1, Math.Max(s.Width, s.Height) / 48.0);
            var bands = edge
                ? EdgeGap.Select((lo) => (lo: Js.Round(lo * scale), hi: double.PositiveInfinity)).ToList()
                : new List<(double lo, double hi)> { (DropMin, DropMax), (4, 20), (2, 60) };
            foreach (var (lo, hi) in bands)
            {
                foreach (var band in edge ? new[] { EdgeBand, EdgeDeep } : new[] { EdgeBand })
                {
                    var candidates = new List<Pos>();
                    for (var y = 0; y < s.Height; y++)
                    {
                        for (var x = 0; x < s.Width; x++)
                        {
                            if (!Free(x, y) || (edge && !OnEdge(x, y, band))) continue;
                            var at = new Vec2 { X = x, Y = y };
                            var d = soldiers.Min((o) => Grid.Distance(o.Pos, at));
                            if (d >= lo && d <= hi) candidates.Add(new Pos { X = x, Y = y, Z = 0 });
                        }
                    }
                    while (candidates.Count > 0)
                    {
                        var k = Rng.Int(candidates.Count);
                        var anchor = candidates[k];
                        candidates.RemoveAt(k);
                        var zone = new List<Pos> { anchor };
                        for (var r = 1; r <= 2 && zone.Count < count; r++)
                        {
                            for (var dy = -r; dy <= r && zone.Count < count; dy++)
                            {
                                for (var dx = -r; dx <= r && zone.Count < count; dx++)
                                {
                                    var p = new Pos { X = anchor.X + dx, Y = anchor.Y + dy, Z = 0 };
                                    // The horde stays by the edge, all of it.
                                    if (Free(p.X, p.Y) && (!edge || OnEdge(p.X, p.Y, band)) && !zone.Any((z) => Grid.SameTile(z, p))) zone.Add(p);
                                }
                            }
                        }
                        if (zone.Count >= count) return zone;
                    }
                }
            }
            return track ? ChooseDropZone(count, edge, side, true) : null;
        }

        /// <summary>The ground tiles joined to a soldier's by ground one can walk, or by what can be broken down (GameState.breakables).</summary>
        private HashSet<int> OpenToSquad()
        {
            var s = S;
            var seen = new HashSet<int>();
            var queue = new List<Vec2>();
            foreach (var o in Grid.Combatants(s, Teams.Xcom))
            {
                if (seen.Contains(Grid.TileIndex(s, o.Pos.X, o.Pos.Y))) continue;
                seen.Add(Grid.TileIndex(s, o.Pos.X, o.Pos.Y));
                queue.Add(o.Pos);
            }
            while (queue.Count > 0)
            {
                var p = queue[queue.Count - 1];
                queue.RemoveAt(queue.Count - 1);
                foreach (var d in Grid.Dirs4)
                {
                    var x = p.X + d.X;
                    var y = p.Y + d.Y;
                    var i = Grid.TileIndex(s, x, y);
                    if (!Grid.InBounds(s, x, y) || seen.Contains(i) || (!Grid.CanStandOn(Grid.TileAt(s, x, y)) && !(s.Breakables?.ContainsKey(i) ?? false))) continue;
                    seen.Add(i);
                    queue.Add(new Vec2 { X = x, Y = y });
                }
            }
            return seen;
        }

        /// <summary>
        /// Raises the flare for every reinforcement due at the end of alien turn
        /// `turn`: only drops from missions saved before the playtest of 2026-10-13.
        /// The horde comes in by an edge, with no flare.
        /// </summary>
        public void AnnounceReinforcements(int turn)
        {
            var list = S.Mission.Reinforcements;
            for (var i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Landed || r.Pos != null || r.Horde == true || r.Turn != turn) continue;
                var zone = ChooseDropZone(r.Units.Count);
                if (zone != null)
                {
                    var copy = Engine.Events.CopyReinforcement(r);
                    copy.Units = r.Units;
                    copy.Pos = zone[0];
                    Emit(new ReinforcementsIncomingEvent { R = copy });
                }
            }
        }

        /// <summary>
        /// The alarm went off (`hacker` failed the hack): it gives the squad away,
        /// the terminal blares (NOISE.alarm), and a horde drawn by it comes in by an
        /// edge at the end of this enemy turn (playtest 2026-10-13: nobody drops in
        /// from nowhere).
        /// </summary>
        public void RaiseAlarm(Unit? hacker = null)
        {
            BreakConcealment(ConcealReasons.Alarm, hacker?.Id);
            var terminal = S.Mission.Terminal;
            if (terminal != null) MakeNoise(terminal, Content.Noise.Alarm, hacker);
            var id = $"r{S.Mission.Reinforcements.Count + 1}";
            var r = new Reinforcement { Id = id, Turn = S.Turn, Pos = null, Units = Setup.HordeWave(S.Mission.Difficulty ?? 2), Landed = false, Horde = true };
            Emit(new ReinforcementsIncomingEvent { R = r });
        }

        /// <summary>`facingTo(a, b)` toward a point that need not be a tile's (the middle of the map).</summary>
        private static double? FacingToward(Vec2 a, double bx, double by)
        {
            return a.X == bx && a.Y == by ? (double?)null : Js.Atan2(by - a.Y, bx - a.X);
        }

        /// <summary>
        /// Brings in every arrival that is due. The horde comes in by the map's
        /// edge, where it lands, on the prowl: an inactive pod heading for the
        /// soldier nearest to it, which only wakes up (and gives the squad away) on
        /// seeing someone. A drop with a flare (only in missions saved before the
        /// playtest of 2026-10-13) lands where it was announced, already alert. A
        /// siege's wave comes in by its side, alert, looking at the soldier nearest
        /// (docs/FASE12.md §4): it goes for the soldiers (ai.ts takeZombieTurn).
        /// </summary>
        public void LandReinforcements(int turn, ICollection<string>? only = null)
        {
            var siege = S.Mission.Siege;
            var list = S.Mission.Reinforcements;
            for (var ri = 0; ri < list.Count; ri++)
            {
                var r = list[ri];
                if (r.Landed || (r.Horde != true && r.Pos == null) || r.Turn > turn || Over) continue;
                // Only these (a Sigilo seen, H5: its wave now, the rest at their turn).
                if (only != null && !only.Contains(r.Id)) continue;
                var zone = r.Horde == true ? ChooseDropZone(r.Units.Count, true, r.Side) : ChooseDropZoneAround(r.Pos!, r.Units.Count);
                // No edge free today, or no room for all of them round a flare: they come next turn. Nobody lands on anyone.
                if (zone == null || zone.Count < r.Units.Count) continue;
                var at = zone[0];
                var pod = new Pod { Id = $"p{r.Id}", Active = r.Horde != true || siege != null, UnitIds = new List<string>(), Patrol = new List<Pos>(), PatrolIndex = 0 };
                Unit? near = null;
                if (r.Horde == true)
                {
                    var squad = new List<Unit>(Grid.Combatants(S, Teams.Xcom));
                    Js.Sort(squad, (a, b) => Math.Sign(Grid.Distance(a.Pos, at) - Grid.Distance(b.Pos, at)));
                    near = squad.Count > 0 ? squad[0] : null;
                }
                var goal = r.Horde == true ? near?.Pos : null;
                var units = new List<Unit>();
                for (var i = 0; i < r.Units.Count; i++)
                {
                    var template = r.Units[i];
                    var id = $"{r.Id}u{i + 1}";
                    pod.UnitIds.Add(id);
                    var u = Setup.MakeUnit(id, template, Content.Templates[template].Name, null, zone[i], pod.Id);
                    // They come in looking the way they come: to what they heard, or to the middle of the map (Arte, 17/10).
                    var facing = goal != null ? Los.FacingTo(u.Pos, goal) : FacingToward(u.Pos, (S.Width - 1) / 2.0, (S.Height - 1) / 2.0);
                    u.Facing = facing ?? u.Facing;
                    if (goal != null && siege == null) u.Heard = Engine.Events.CopyPos(goal);
                    units.Add(u);
                }
                Emit(new SpawnedEvent { Units = units, Pod = pod, Reinforcement = r.Id });
                if (r.Horde == true) continue;
                BreakConcealment(ConcealReasons.Reinforcements, null, units.Count > 0 ? units[0].Id : null);
                Scamper(pod.UnitIds);
            }
        }

        /// <summary>
        /// Saqueo (docs/FASE2.md): the horde's clock winds up with every turn and
        /// every noise the squad makes (HORDE in content.ts). When a wave is due, it
        /// is announced for the end of the next alien turn, by the map's edge; one a
        /// turn at most, and none while the field is already full.
        /// </summary>
        public void CallHorde(int turn)
        {
            var m = S.Mission;
            if (m.Horde == null || m.Horde.Count == 0 || Grid.Combatants(S, Teams.Alien).Count >= Content.Horde.Cap) return;
            // Evacuación (R1 of 21/11): none of it before Setup.CivilianHordeFrom; with the Motor afinado, before its turn.
            if (m.Civilians != null && turn < Setup.CivilianHordeFrom) return;
            if (m.HordeFrom != null && turn < m.HordeFrom.Value) return;
            // A few every turn, always (playtest 2026-10-15, #11); twice as many while a sabotage's alarm still sounds (#14).
            var alarm = m.Kind == MissionKinds.Sabotage && !m.ObjectiveDone ? 2 : 1;
            // A bigger map, more edge to come in by (docs/MAPAS.md §6): as many more as it is longer a side than 48.
            var few = (int)Js.Round(Content.Horde.Trickle[Math.Max(1, Math.Min(4, m.Difficulty ?? 2))] * alarm * Math.Max(1, Math.Max(S.Width, S.Height) / 48.0) * (m.HordeScale ?? 1));
            // N9's level (Producto's review of 23/11): its share of the trickle for real, spread over the turns (what turn t
            // adds to the whole so far, floor(rate × t) − floor(rate × (t − 1))): a half comes one turn in two. A hard
            // game's, as it was.
            if (m.HordeScale != null && m.HordeScale != 1)
            {
                var rate = Content.Horde.Trickle[Math.Max(1, Math.Min(4, m.Difficulty ?? 2))] * alarm * Math.Max(1, Math.Max(S.Width, S.Height) / 48.0) * m.HordeScale.Value;
                few = (int)(Math.Floor(rate * turn + 1e-9) - Math.Floor(rate * (turn - 1) + 1e-9));
            }
            // Not in a Limpieza (Arturo, 29/10): there only the noise brings them, or the map would never be cleared.
            if (few != 0 && m.Kind != MissionKinds.Elimination)
            {
                var r = new Reinforcement { Id = $"r{m.Reinforcements.Count + 1}", Turn = turn + 1, Pos = null, Units = Enumerable.Repeat(TemplateIds.Zombie, few).ToList(), Landed = false, Horde = true, Trickle = true, Side = m.HordeSide };
                Emit(new ReinforcementsIncomingEvent { R = r });
            }
            // And a whole wave now and then, sooner the more noise the squad makes.
            var sent = S.Mission.Reinforcements.Count((r) => r.Horde == true && r.Trickle != true);
            var due = (int)Math.Floor((double)Rules.HordeClock(m) * (m.HordeScale ?? 1) / Content.Horde.Wave);
            if (due <= sent) return;
            // Heard coming: they're in by an edge at the end of the next enemy turn, and nobody knows where.
            var wave = new Reinforcement { Id = $"r{S.Mission.Reinforcements.Count + 1}", Turn = turn + 1, Pos = null, Units = new List<string>(m.Horde), Landed = false, Horde = true, Side = m.HordeSide };
            Emit(new ReinforcementsIncomingEvent { R = wave });
        }

        /// <summary>Free tiles around a landing point (the flare tile first).</summary>
        private List<Pos> ChooseDropZoneAround(Pos center, int count)
        {
            var s = S;
            var zone = new List<Pos>();
            for (var r = 0; r <= 3 && zone.Count < count; r++)
            {
                for (var dy = -r; dy <= r && zone.Count < count; dy++)
                {
                    for (var dx = -r; dx <= r && zone.Count < count; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var p = new Pos { X = center.X + dx, Y = center.Y + dy, Z = center.Z };
                        if (Grid.InBounds(s, p.X, p.Y) && Flights.CanPlaceAt(s, p) && Grid.UnitAt(s, p) == null && !zone.Any((z) => Grid.SamePos(z, p))
                            && (s.Mission.Pits == null || !s.Mission.Pits.Contains(Grid.NodeOf(s, p)))) zone.Add(p);
                    }
                }
            }
            return zone;
        }

        // ------------------------------------------------------------ turn flow

        /// <summary>
        /// Elimination ends when one side is gone. Objective missions are won once the
        /// objective is secured and then either the hostiles are dead or the squad has
        /// left the map (with someone evacuated).
        /// </summary>
        public void CheckOutcome()
        {
            // Everyone alive of the squad inside La Lata (T24): it goes.
            if (S.Outcome == null && S.Mission.EvacDone != true && Rules.AllAboard(S))
            {
                // N19 (cuadro 236): not before its turn; till then they wait in it, nobody wiped.
                if (Rules.LataLeavesOn(S) == null) DepartEvac();
                return;
            }
            if (Over) return;
            var s = S;
            var m = s.Mission;
            // G23.3: the wounded alone on the field is nobody to fight on (they never act); G23.6, nor are the civilians.
            var squad = Grid.Combatants(s, Teams.Xcom).Where((u) => u.Lame != true && !Rules.IsCivilian(u)).ToList();
            var hostiles = Grid.Combatants(s, Teams.Alien);
            void End(string outcome, string reason)
            {
                // La Camilla: the squad fallen, nobody left to carry its downed: dead with them.
                if (reason == EndReasons.Wiped && Rules.DownedOf(s) is Unit down && down.Alive) Emit(new DiedEvent { Unit = down.Id });
                Emit(new MissionEndedEvent { Outcome = outcome, Reason = reason });
            }

            // A siege (docs/FASE12.md §4): the base falls with nobody left to defend it (turrets don't count); it holds once every wave is in and down.
            if (m.Siege != null)
            {
                if (!squad.Any((u) => u.Automaton == null)) End(Outcomes.Defeat, EndReasons.Wiped);
                else if (hostiles.Count == 0 && m.Reinforcements.All((r) => r.Landed)) End(Outcomes.Victory, EndReasons.Objective);
                return;
            }
            // G23.3: everyone in La Lata waiting for the wounded (WoundedOut) isn't wiped: they may get down for them.
            // G23.6: nor waiting for a civilian found walking to it (AllAboard): one aboard calls it to leave, or waits (Producto's
            // review of 21/11).
            // La Camilla: nor waiting for its downed out of it (AllAboard: alive, of the squad), who may still be fetched; in a
            // Limpieza too (Producto's review of 26/11, B2).
            var waiting = (Rules.WoundedOut(s) || Rules.DownedOf(s) != null || s.Units.Any((u) => u.Alive && Rules.IsCivilian(u) && !u.Captive))
                && s.Units.Any((u) => u.Aboard == true && u.Lame != true && !Rules.IsCivilian(u));
            // The Limpieza is won clearing the map; leaving it by the bus is a retreat.
            if (m.Kind == MissionKinds.Elimination)
            {
                if (hostiles.Count == 0) End(Outcomes.Victory, EndReasons.Objective);
                else if (m.EvacDone == true) End(Outcomes.Defeat, EndReasons.Abandoned);
                else if (squad.Count == 0 && !waiting) End(Outcomes.Defeat, EndReasons.Wiped);
                return;
            }
            var target = !string.IsNullOrEmpty(m.ObjectiveUnit) ? Grid.GetUnit(s, m.ObjectiveUnit!) : null;
            // In a run the fight goes on as a Saqueo, only the recruit lost (N2, Gameplay 17/11).
            if (m.Kind == MissionKinds.Rescue && target != null && !target.Alive && !target.Evacuated && s.Run == null)
            {
                End(Outcomes.Defeat, EndReasons.ObjectiveLost);
                return;
            }
            // Every other mission is won only back on the bus (docs/PRUEBA-2026-10-14.md P1), with the
            // objective done (the item or the VIP on it); a Saqueo, by just getting somebody out.
            if (m.EvacDone == true)
            {
                var someoneOut = s.Units.Any((u) => u.Team == Teams.Xcom && u.Evacuated);
                var won = someoneOut && (Rules.FreeExit(m) || m.ObjectiveDone || Rules.RunsRescue(s) || Rules.BittenSafe(s) || Rules.WoundedSafe(s) || Rules.SplitSafe(s) || Rules.CiviliansSafe(s) || Rules.ChargesSet(s));
                End(won ? Outcomes.Victory : Outcomes.Defeat, won ? EndReasons.Objective : EndReasons.Abandoned);
                return;
            }
            if (squad.Count == 0 && !waiting) End(Outcomes.Defeat, EndReasons.Wiped);
        }

        /// <summary>
        /// A player asks to evacuate from `u`, in the bus (docs/PRUEBA-2026-10-14.md
        /// P1). With the partner on the field and connected it waits for their yes;
        /// alone, or answering the partner's own call, the bus leaves now.
        /// </summary>
        public void CallEvac(int slot, Unit u)
        {
            var partner = slot == 0 ? 1 : 0;
            var partnerOnField = Connected.Contains(partner) && S.Units.Any((o) => o.Alive && o.Team == Teams.Xcom && o.Owner == partner);
            if (!partnerOnField || S.EvacCall?.By == partner) DepartEvac();
            else Emit(new EvacCalledEvent { Slot = slot, Unit = u.Id });
        }

        /// <summary>
        /// The bus leaves: whoever is in it gets out (first), everyone else is lost;
        /// then the mission is decided. `timeUp`: it leaves because time ran out
        /// (playtest 18/10, #8); without the objective on board, the mission is lost
        /// to the clock.
        /// </summary>
        public void DepartEvac(bool timeUp = false)
        {
            Emit(new EvacDepartedEvent());
            // A run's survivor nobody talked to isn't of the squad: they stay where they were, not left behind (T24; Red, 18/11).
            var squad = S.Units.Where((o) => o.Alive && o.Team == Teams.Xcom && !(S.Run != null && o.Captive)).ToList();
            // In the zone and with a seat (N2: a run's La Lata takes MissionState.Seats; who doesn't fit is lost).
            var noSeat = Rules.NoSeat(S);
            // Never the bitten not cured (G23.2): they would turn in it.
            bool Boards(Unit o) => Abilities.InEvacZone(S, o.Pos) && !noSeat.Contains(o) && !Rules.BittenUncured(S, o);
            foreach (var u in squad.Where(Boards).ToList())
            {
                // G23.3: the wounded on its back goes with it.
                var carried = u.Carrying;
                Emit(new EvacuatedEvent { Unit = u.Id });
                if (carried != null) Emit(new EvacuatedEvent { Unit = carried });
            }
            foreach (var u in squad.Where((o) => !Boards(o)).ToList())
            {
                var carried = u.Carrying;
                if (carried != null) Emit(new SetDownEvent { Unit = u.Id, Target = carried, Tile = Engine.Events.CopyPos(u.Pos), Fell = true });
                Emit(new LeftBehindEvent { Unit = u.Id, NoSeat = noSeat.Contains(u) ? true : (bool?)null });
                // Whoever was on its back stays out with it (Producto's review of 26/11, C1): off the field as it was, it wasn't
                // counted with the rest.
                if (carried != null && Grid.GetUnit(S, carried) is Unit w && w.Alive) Emit(new LeftBehindEvent { Unit = w.Id });
            }
            var m = S.Mission;
            var won = S.Units.Any((u) => u.Team == Teams.Xcom && u.Evacuated) && (Rules.FreeExit(m) || m.ObjectiveDone || Rules.RunsRescue(S) || Rules.BittenSafe(S) || Rules.WoundedSafe(S) || Rules.SplitSafe(S) || Rules.CiviliansSafe(S) || Rules.ChargesSet(S));
            if (timeUp && !won) Emit(new MissionEndedEvent { Outcome = Outcomes.Defeat, Reason = EndReasons.Timer });
            else CheckOutcome();
        }

        /// <summary>Ends the XCOM turn once every player with soldiers able to act is ready.</summary>
        public void MaybeEndXcomTurn()
        {
            if (Over || S.ActiveTeam != Teams.Xcom) return;
            // A Set of Slot | 'pool': null for the pool.
            var pending = new List<int?>();
            // Movement left keeps a player in the turn too (Arturo, 5/11: it is spent in stretches, after acting as well). A
            // partner's who isn't here are whoever is here's to move (CommandsFor), so they wait as the shared ones do, for all
            // of those here: they used to be let go, and the turn ended under the one left with them still to move (Arturo,
            // 7/11, alone in a mission opened again: «no esperar nunca» for the partner, whose soldiers are the one here's at once).
            foreach (var u in Grid.Combatants(S, Teams.Xcom))
            {
                var k = u.Owner != null && !Connected.Contains(u.Owner.Value) ? null : u.Owner;
                if (Paths.HasTurnLeft(u) && !pending.Contains(k)) pending.Add(k);
            }
            // The shared ones wait for whoever here has a turn (Fielded; 0.14.22), for all of those here if none has.
            var turnHolders = Connected.Where(Fielded).ToList();
            var allConnectedReady = (turnHolders.Count > 0 ? turnHolders : Connected.ToList()).All((slot) => S.Ready[slot]);
            var done = pending.All((k) => k == null ? allConnectedReady : S.Ready[k.Value]);
            if (done) RunAlienTurn();
        }

        /// <summary>
        /// Active aliens act, inactive pods patrol, due reinforcements land, and the
        /// flares for the next drop go up so the squad gets a turn to prepare.
        /// </summary>
        public void RunAlienTurn()
        {
            var turn = S.Turn;
            AlienBudget = new AlienBudget { Explosives = 1, Psi = 1 };
            // Nota 2: a survivor still trading goes as the squad's turn ends.
            if (S.Mission.Trade != null) Emit(new SurvivorLeftEvent { Unit = S.Mission.Trade.Survivor });
            // G23.6 Evacuación: the civilians' step, as the squad's turn ends, before the dead's.
            CivilianStep();
            if (Over) return;
            Emit(new TurnBeganEvent { Team = Teams.Alien, Turn = turn });
            // The enemies that begin their turn on fire burn (cuadro 152).
            BurnStanding(Teams.Alien);
            if (Over) return;
            // Mordido (G23.2): the bitten's count out, they turn.
            Bite();
            if (Over) return;
            // The base's turrets keep watch through the enemy's turn: each of the dead that moves in sight, once (docs/FASE12.md §11.4).
            // (Not an Evacuación's civilians: they go by themselves too, but never shoot; Producto's review of 21/11.)
            foreach (var t in S.Units.Where((x) => x.Alive && x.Automaton != null && !Rules.IsCivilian(x) && Content.LoadedFor(x, AbilityIds.Shoot)).ToList()) Emit(new OverwatchEvent { Unit = t.Id, KillZone = true });
            // They rise now, but only act from the next turn on (they had no turn to begin).
            RiseFallen();
            var active = S.Units.Where((u) => u.Alive && u.Team == Teams.Alien && !u.Objective && (S.Pods.Find((p) => p.Id == u.PodId)?.Active ?? false)).ToList();
            // Whoever is going for the squad acts first, one by one; then the dead with nobody to reach, all together (playtest 2026-10-16),
            // the nearest to the living first: those behind follow them, instead of finding the way taken (nobody walks through anyone, 19/10).
            var walkers = Ai.FrontFirst(S, active.Where((u) => Ai.OnlyWalks(S, u)).ToList());
            var actors = active.Where((u) => !walkers.Contains(u)).Concat(walkers).Select((u) => u.Id).ToList();
            Jammed.Clear();
            Remembered.Clear();
            foreach (var id in actors)
            {
                var u = Grid.GetUnit(S, id)!;
                if (Over) return;
                if (u.Alive) Ai.TakeAlienTurn(this, u);
            }
            // Those who waited behind their own (nobody walks through anyone, 19/10) go on with what they have left, now that the
            // ones ahead have moved: again while somebody gets further.
            for (var pass = 0; pass < JamPasses && Jammed.Count > 0; pass++)
            {
                var waiting = actors.Where((id) => Jammed.Contains(id)).ToList();
                Jammed.Clear();
                var before = Events.Count;
                foreach (var id in waiting)
                {
                    var u = Grid.GetUnit(S, id)!;
                    if (Over) return;
                    if (u.Alive && u.Ap > 0) Ai.TakeAlienTurn(this, u);
                }
                if (Events.Count == before) break;
            }
            // N3: the dead asleep that see one of the living (not of the squad) wake for them, the squad still hidden; they go
            // for them from the next turn, as those who rise. And the living still unaware of the squad shoot at the dead they see
            // close, from where they stand.
            WakeForTheLiving();
            if (Over) return;
            foreach (var id in S.Units.Where((x) => x.Alive && x.Team == Teams.Alien && !Content.Templates[x.Template].Undead && !x.Objective && !x.Captive
                && x.Caged != true && !(S.Pods.Find((p) => p.Id == x.PodId)?.Active ?? false)).Select((x) => x.Id).ToList())
            {
                if (Over) return;
                Ai.FendOff(this, Grid.GetUnit(S, id)!);
            }
            // What the squad did on the enemy's move (overwatch, the blade on guard) fills bars too.
            SettleBars();
            // Pods still unaware walk their round, or go to look where they heard something; with neither, they look about (ai.ts lookRound).
            foreach (var pod in S.Pods.Where((p) => !p.Active).ToList())
            {
                if (Over) return;
                Ai.PatrolPod(this, pod);
            }
            if (Over) return;
            LandReinforcements(turn);
            if (Over) return;
            CallHorde(turn);
            AnnounceReinforcements(turn + 1);
            // Mind control wears off with time. Nothing takes control any more (the scream never does): only missions saved before.
            foreach (var u in S.Units.Where((x) => x.Alive && !string.IsNullOrEmpty(x.ControlledBy)).ToList())
            {
                Emit(u.ControlTurns <= 1 ? (GameEvent)new ReleasedEvent { Unit = u.Id } : new ControlTickEvent { Unit = u.Id });
            }
            CheckOutcome();
            if (Over) return;
            // A siege ends only once every one of the dead is down (Ana, 23/10 #36: no falling back after a set turn).
            var left = S.Mission.TurnsLeft;
            if (left != null && left.Value - 1 <= 0 && !S.Mission.ObjectiveDone)
            {
                // Time's up: La Lata leaves with whoever is in it (playtest 18/10, #8); the objective on board, it is a win.
                if (S.Mission.EvacZone.Count > 0) DepartEvac(true);
                else Emit(new MissionEndedEvent { Outcome = Outcomes.Defeat, Reason = EndReasons.Timer });
                return;
            }
            // G23 Las cargas: the count, and at 0 the blast and La Lata.
            if (ChargesCount()) return;
            // Bengalas and fires on their last turn burn out; the rest burn down as the squad's turn begins.
            foreach (var l in (S.Lights ?? new List<Light>()).ToList()) if (l.Turns != null && l.Turns <= 1) Emit(new LightOffEvent { Id = l.Id });
            foreach (var f in (S.Fires ?? new List<Fire>()).ToList()) if (f.Turns != null && f.Turns <= 1) Emit(new FireOutEvent { Id = f.Id });
            Emit(new TurnBeganEvent { Team = Teams.Xcom, Turn = turn + 1, Command = OpeningCommander(turn + 1) });
            // Whoever of the squad begins its turn on fire burns (cuadro 152).
            BurnStanding(Teams.Xcom);
            if (Over) return;
            // Knocked down by El Toro (H6): up first, for one of the actions.
            GetUp();
            // An Asedio's La Lata come (T24; Red, 18/11): whoever waits on a tile of it gets in, as many as its seats.
            if (S.Mission.HoldUntil == turn + 1)
            {
                LataComes();
                foreach (var u in S.Units.Where((x) => x.Team == Teams.Xcom).ToList())
                {
                    if (Over) break;
                    if (!Rules.Boards(S, u)) continue;
                    var carried = u.Carrying;
                    Emit(new BoardedEvent { Unit = u.Id });
                    if (carried != null) Emit(new BoardedEvent { Unit = carried });
                }
            }
            CheckOutcome();
        }

        /// <summary>
        /// N3 (Arturo, 22/11): of the dead asleep, whoever sees one of the living that isn't of the squad (a Cuervo), within its
        /// detection, wakes and goes for them (its HuntingEvent): woken by them, not by the squad, which stays hidden
        /// (ActivatePods, attacked by nobody of it: Perceivers wakes only the one who saw).
        /// </summary>
        private void WakeForTheLiving()
        {
            foreach (var pod in S.Pods.Where((p) => !p.Active).ToList())
            {
                var members = pod.UnitIds.Select((id) => Grid.GetUnit(S, id)).Where((m) => m != null && m.Alive && m.Caged != true).Select((m) => m!).ToList();
                if (members.Count == 0 || members.Any((m) => !Content.Templates[m.Template].Undead)) continue;
                foreach (var m in members)
                {
                    var living = S.Units.Where((o) => o.Alive && o.Team == Teams.Alien && !o.Captive && !o.Objective && !Content.Templates[o.Template].Undead
                        && Grid.Distance(m.Pos, o.Pos) <= Content.Templates[m.Template].Detection && Los.CanSee(S, m, o)).OrderBy((o) => Grid.Distance(m.Pos, o.Pos)).ThenBy((o) => o.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (living == null) continue;
                    ActivatePods(new List<string> { pod.Id }, new Activation { Cause = PodCauses.Attacked, Unit = null, By = m.Id });
                    Emit(new HuntingEvent { Unit = m.Id, Target = living.Id, Missed = 0 });
                    break;
                }
                if (Over) return;
            }
        }

        /// <summary>
        /// Players take turns opening the squad's turn, skipping one who isn't here or has nobody left; the first turn the
        /// mission's opener's (J07, cuadro 232: MissionState.Opener; slot 0 without one).
        /// </summary>
        public int OpeningCommander(int turn)
        {
            var first = ((S.Mission.Opener ?? 0) + turn + 1) % 2 == 0 ? 0 : 1;
            var order = new[] { first, first == 0 ? 1 : 0 };
            foreach (var slot in order) if (Connected.Contains(slot) && Fielded(slot)) return slot;
            foreach (var slot in order) if (Connected.Contains(slot)) return slot;
            return first;
        }

        /// <summary>
        /// Whether `slot` has soldiers of their own on the field, a turn (Fielded is Rules.Fielded): one aboard La Lata with
        /// actions too, to come down (T24; Red and Producto, 18/11); never one who can't act (La Camilla's downed, El herido's
        /// wounded: Lame; Producto's review of 26/11, C4). One with none has no turn (Arturo, 29/11, 0.14.22: «Si en
        /// multiplayer uno de los dos jugadores no tiene soldados no tiene turno»): the command doesn't come to them, nor does
        /// the turn wait on them.
        /// </summary>
        public bool Fielded(int slot) => Rules.Fielded(S, slot);

        /// <summary>
        /// Whether `slot` has a soldier (or a shared unit, with a soldier of their own on the field: Fielded) that can still
        /// act or move; or one aboard La Lata with an action, to come down (T24: it has a turn, and the command comes to it; it
        /// doesn't hold the turn: MaybeEndXcomTurn).
        /// </summary>
        public bool HasActions(int slot)
        {
            return Grid.Combatants(S, Teams.Xcom).Any((u) => Paths.HasTurnLeft(u) && (u.Owner == slot || u.Owner == null && Fielded(slot)))
                || S.Units.Any((u) => u.Aboard == true && u.Owner == slot && u.Ap > 0 && Rules.LaLataHere(S));
        }

        /// <summary>Whether turns go one soldier at a time (playtest 2026-10-15, #9): the partner is here, not done, and has someone to move.</summary>
        public bool Alternates(int partner)
        {
            return CanReceiveCommand(partner) && HasActions(partner);
        }

        /// <summary>
        /// After a soldier's order (#9): while it has actions or movement left it is the one in play; once it has neither
        /// (or is down, or gone, or left: DoneCommand), the partner plays one of theirs.
        /// </summary>
        /// <remarks>
        /// `movesBefore`: its movement before a move (Arturo, 5/11 #14): having moved, it is the one in play too. One with
        /// only movement left stays in play (Arturo, 7/11: «que acabe el turno del soldado cuando acaba los PM y las
        /// acciones o cuando pase el turno manualmente»; it used to let the command go on with that movement waiting).
        /// </remarks>
        public void AfterSoldier(Unit u, int apBefore, int? movesBefore = null)
        {
            if (Over || S.ActiveTeam != Teams.Xcom || u.Owner == null) return;
            var live = Grid.GetUnit(S, u.Id);
            if (live != null && live.Alive && !live.Evacuated && Paths.HasTurnLeft(live))
            {
                var spent = live.Ap < apBefore || (movesBefore != null && Paths.MoveBudget(S, live) < movesBefore);
                if (spent && S.ActiveUnit != live.Id) Emit(new UnitActiveEvent { Unit = live.Id });
                return;
            }
            if (!string.IsNullOrEmpty(S.ActiveUnit)) Emit(new UnitActiveEvent { Unit = null });
            var partner = u.Owner == 0 ? 1 : 0;
            if (S.Command == u.Owner && Alternates(partner)) PassCommand(partner);
        }

        /// <summary>The partner can take the command: connected and not done with the turn.</summary>
        public bool CanReceiveCommand(int slot)
        {
            return Connected.Contains(slot) && !S.Ready[slot];
        }

        public void PassCommand(int to)
        {
            if (S.Command != to) Emit(new CommandPassedEvent { To = to });
        }

        /// <summary>
        /// A holder with nothing left to do hands the command over by itself, so the
        /// partner isn't left waiting for a click.
        /// </summary>
        public void AutoPassCommand()
        {
            if (Over || S.ActiveTeam != Teams.Xcom) return;
            var holder = S.Command;
            if (holder == null) return;
            var partner = holder == 0 ? 1 : 0;
            if (!HasActions(holder.Value) && CanReceiveCommand(partner) && HasActions(partner)) PassCommand(partner);
        }

        /// <summary>A backpack order already checked (backpackRefusal).</summary>
        public void UseBackpack(ItemCommand cmd)
        {
            // A run's fight (H3): the pack is a grid of gear.
            if (S.Run != null)
            {
                RunPack.Act(this, cmd);
                return;
            }
            var u = Grid.GetUnit(S, cmd.Unit)!;
            switch (cmd.Action)
            {
                case ItemActions.Drop:
                    Emit(new LootDroppedEvent { Unit = u.Id, Index = cmd.Index!.Value });
                    break;
                case ItemActions.Take:
                    Emit(new LootTakenEvent { Unit = u.Id, Id = cmd.Id! });
                    break;
                case ItemActions.Give:
                    Emit(new LootGivenEvent { Unit = u.Id, To = cmd.To!, Index = cmd.Index!.Value });
                    break;
                case ItemActions.Use:
                {
                    var target = !string.IsNullOrEmpty(cmd.To) ? Grid.GetUnit(S, cmd.To!)! : u;
                    Emit(new MedicineUsedEvent { Unit = u.Id, Target = target.Id, Index = cmd.Index!.Value, Free = Rules.FreeMedicine(u) ? true : (bool?)null });
                    var amount = Math.Min(Content.MedicineHeal + u.Mods.Heal, target.MaxHp - target.Hp);
                    if (amount > 0) Emit(new HealedEvent { Unit = u.Id, Target = target.Id, Amount = amount });
                    break;
                }
                case ItemActions.Equip:
                {
                    var loot = u.Backpack != null && cmd.Index != null && cmd.Index.Value >= 0 && cmd.Index.Value < u.Backpack.Count ? u.Backpack[cmd.Index.Value] : null;
                    if (!string.IsNullOrEmpty(loot?.Weapon)) Emit(new WeaponEquippedEvent { Unit = u.Id, Index = cmd.Index!.Value });
                    else if (!string.IsNullOrEmpty(loot?.Item) && Rules.Wearable(loot!.Item!)) Emit(new VestWornEvent { Unit = u.Id, Index = cmd.Index!.Value });
                    else Emit(new BeltEquippedEvent { Unit = u.Id, Index = cmd.Index!.Value });
                    break;
                }
            }
        }

        /// <summary>
        /// Bars filled by what was just done (docs/FASE10.md §2): each one rolls its
        /// 5–10 % and its stat goes up there and then. After the whole action, so it
        /// is seen entire first; a bar the mission's last blow fills rolls at home.
        /// </summary>
        public void SettleBars()
        {
            if (Over) return;
            for (var i = 0; i < S.Units.Count; i++)
            {
                var u = S.Units[i];
                if (u.Lines == null || !u.Alive || u.Team != Teams.Xcom) continue;
                foreach (var bar in Bars.PendingBars(u.Lines, u.Deeds))
                    Emit(new BarFilledEvent { Unit = u.Id, Skill = bar.Skill, Filled = bar.Filled, Growth = Bars.RollGrowth(Rng), From = u.Lines.Growth.TryGetValue(bar.Skill, out var g) && g != 0 ? g : (int?)null });
            }
        }

        public void AfterXcomAction()
        {
            SettleBars();
            if (Over) return;
            foreach (var u in Grid.Combatants(S, Teams.Xcom))
            {
                var noticing = PodsNoticing(u.Pos);
                if (noticing.Count > 0) ActivatePods(noticing, Sighting(noticing, u, u.Pos));
                if (Over) return;
            }
            CheckOutcome();
            MaybeEndXcomTurn();
            AutoPassCommand();
        }
    }

    public static partial class Rules
    {
        /// <summary>
        /// Whether `slot` holds the squad's command: theirs, nobody's, or of one not here (`connected`: the room's, a seat
        /// dropped in its grace too). Who holds it acts (ExecuteCommand).
        /// </summary>
        /// <summary>
        /// Nota 2 del 28/11 (cuadro 205): whether a run's survivor talked to now has no seat on La Lata: the squad standing (and
        /// aboard) fills its seats (MissionState.Seats). Not Mordido's bitten, who must be brought out (EvacWins).
        /// </summary>
        public static bool NoSeatFor(GameState s)
        {
            if (s.Run == null || s.Mission.Seats == null || s.Mission.Bitten == true) return false;
            return s.Units.Count((u) => u.Team == Teams.Xcom && u.CampaignId != null && (u.Alive || u.Aboard == true) && u.Lost != true) >= s.Mission.Seats.Value;
        }

        public static bool HoldsCommand(GameState s, int slot, IReadOnlyList<int> connected) => s.Command == slot || s.Command == null || !connected.Contains(s.Command.Value);

        /// <summary>Whether `slot` has a turn in `s`: a soldier of their own on the field who can act, or aboard La Lata with actions (Sim.Fielded).</summary>
        public static bool Fielded(GameState s, int slot)
        {
            return Grid.Combatants(s, Teams.Xcom).Any((u) => u.Owner == slot && u.Lame != true) || s.Units.Any((u) => u.Aboard == true && u.Owner == slot && u.Ap > 0);
        }

        /// <summary>
        /// «Terminar turno» (note 10, Arturo, cuadro 189: «solo con el mando en tu mano»): the squad's turn, the fight going
        /// on, and the command in `slot`'s hand (HoldsCommand). No turn waits on one without it: the one who holds it passes
        /// it on, ending (EndTurnCommand) or once they have nothing left to do (AutoPassCommand); their clock run out, it goes
        /// (RunOutOfTime); one gone, theirs pass to who is here (SyncTurn); and with nothing left to anyone the turn ends by
        /// itself (MaybeEndXcomTurn). The rules still take the order from anyone (a click as the command passes; the bots).
        /// </summary>
        public static bool MayEndTurn(GameState s, int slot, IReadOnlyList<int> connected) => s.Outcome == null && s.ActiveTeam == Teams.Xcom && s.Realtime == null && HoldsCommand(s, slot, connected);

        /// <summary>Everything the squad does makes this much more noise than its table says (Ana, 23/10: «un 15 % más de ruido»).</summary>
        public const double SquadLouder = 1.15;

        /// <summary>
        /// How far the dead hear a noise of `noise` tiles that `by` makes (Sim.MakeNoise): the squad's louder by SquadLouder,
        /// rain muffles it (Content.Weather), each to a tenth. For the noise shown before acting too (Arturo's notes of 15/11).
        /// </summary>
        public static double SquadNoiseRadius(GameState s, double noise, Unit? by)
        {
            var radius = noise;
            if (by?.Team == Teams.Xcom) radius = Js.Round(radius * SquadLouder * 10) / 10;
            // Rain muffles it (Content.Weather; Arturo, 1/11).
            var muffle = Content.Weather.NoiseOf(s.Weather);
            if (muffle < 1) radius = Js.Round(radius * muffle * 10) / 10;
            return radius;
        }

        /// <summary>
        /// Where the horde's clock stands (Sim.CallHorde): the noise the squad has made, a wave every Horde.Wave. The turns
        /// gone by no longer wind it, by day or by night (Arturo, 2/11: «el nivel de ruido no debería subir por los turnos»).
        /// </summary>
        public static int HordeClock(MissionState m) => m.Noise ?? 0;

        /// <summary>
        /// The noise meter (Ana's notes, 29/10): how near the next wave is, from 0 to 1 (at 1 it is called at the end of the
        /// squad's turn, unless the field is full); null without a horde.
        /// </summary>
        public static double? HordeFill(GameState s)
        {
            var m = s.Mission;
            if (m.Horde == null || m.Horde.Count == 0) return null;
            var sent = m.Reinforcements.Count((r) => r.Horde == true && r.Trickle != true);
            return Math.Max(0, Math.Min(1, (HordeClock(m) * (m.HordeScale ?? 1) - sent * Content.Horde.Wave) / Content.Horde.Wave));
        }

        /// <summary>
        /// The places of the whole object standing on place `p` (decor.ts objectAt: a car over three tiles, a bed over two,
        /// a lorry's block), on its storey; `p` alone for anything on one tile. In the base every piece stands alone: the
        /// players build log piles side by side, and one grenade isn't a whole row of them.
        /// </summary>
        internal static List<Pos> ObjectPlaces(GameState s, Pos p)
        {
            if (s.Base != null) return new List<Pos> { p };
            var decor = p.Z != 0 ? Grid.LevelOf(s, p.Z - 1)?.Decor : s.Decor;
            var o = decor != null ? Decor.ObjectAt(decor, s.Width, Grid.TileIndex(s, p.X, p.Y)) : null;
            return o != null && o.Tiles.Count > 1 ? o.Tiles.Select((i) => new Pos { X = i % s.Width, Y = (int)Math.Floor((double)i / s.Width), Z = p.Z }).ToList() : new List<Pos> { p };
        }

        /// <summary>
        /// Where someone (or something) on storey place `p` lands when its slab gives
        /// way (docs/FASE7.md §5): on the next slab down in that column, or the ground,
        /// on `p`'s own tile if one can stand there, else the nearest free place to
        /// stand at that height (two tiles away at most). Null if there is none.
        /// </summary>
        internal static Pos? LandingBelow(GameState s, Pos p, HashSet<int> taken)
        {
            var z = p.Z - 1;
            while (z > 0 && !Grid.SlabAt(s, p.X, p.Y, z)) z--;
            for (var r = 0; r <= 2; r++)
            {
                for (var dy = -r; dy <= r; dy++)
                {
                    for (var dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !Grid.InBounds(s, p.X + dx, p.Y + dy)) continue;
                        var q = new Pos { X = p.X + dx, Y = p.Y + dy, Z = z };
                        if (Flights.CanPlaceAt(s, q) && Grid.UnitAt(s, q) == null && !taken.Contains(Grid.NodeOf(s, q))) return q;
                    }
                }
            }
            return null;
        }

        /// <summary>What a corpse is called once it rises: a soldier keeps its name («Zombi · Clara Bosch»), anyone else is a Zombi.</summary>
        public static string RisenName(Unit corpse)
        {
            return Content.Templates[corpse.Template].Team == Teams.Xcom ? $"{Content.Templates[TemplateIds.Zombie].Name} · {corpse.Name}" : Content.Templates[TemplateIds.Zombie].Name;
        }

        /// <summary>
        /// The zombie a corpse rises as. A soldier's keeps its look (playtest
        /// 2026-10-16): `risenFrom` says whose, and the client draws that soldier dead.
        /// </summary>
        internal static Unit RisenUnit(string id, Unit corpse, Pos at, string? podId)
        {
            // It gets up looking where it fell (Arte, 17/10).
            var zombie = Setup.MakeUnit(id, TemplateIds.Zombie, RisenName(corpse), null, at, podId);
            if (corpse.Facing != null) zombie.Facing = corpse.Facing;
            if (Content.Templates[corpse.Template].Team != Teams.Xcom || corpse.Appearance == null) return zombie;
            zombie.RisenFrom = corpse.Id;
            var a = corpse.Appearance;
            zombie.Appearance = new Appearance { Primary = a.Primary, Secondary = a.Secondary, Visor = a.Visor, Head = a.Head, Build = a.Build, Sex = a.Sex, Helmet = a.Helmet, Torso = a.Torso, Arms = a.Arms, Legs = a.Legs, Character = a.Character, Wardrobe = a.Wardrobe };
            return zombie;
        }

        /// <summary>blastMods's `{ bonus: number; shred: number }`.</summary>
        internal sealed class BlastBonus
        {
            public int Bonus;
            public int Shred;
        }

        /// <summary>What the thrower adds to an explosion: damage (grenade talents) and shred.</summary>
        internal static BlastBonus BlastMods(Unit u, string ability)
        {
            var weapon = Content.Weapons[Content.Abilities[ability].Explosive!];
            var grenade = ability == AbilityIds.Grenade || ability == AbilityIds.Launch;
            var bonus = grenade ? u.Mods.GrenadeDamage : 0;
            return new BlastBonus { Bonus = bonus, Shred = weapon.Shred + (grenade ? u.Mods.GrenadeShred : 0) };
        }

        /// <summary>
        /// What a damaging ability would take off `target` (or, with none, its own
        /// numbers, for the ability cards): attacks and explosives. `shot` is the
        /// attack's preview against that target (flank and distance). Null for
        /// abilities that do no damage.
        /// </summary>
        public static DamagePreview? AbilityDamage(GameState s, Unit u, string ability, Unit? target = null, ShotPreview? shot = null)
        {
            if (Content.IsAttack(ability)) return Aim.ShotDamage(u, ability, target, shot);
            switch (ability)
            {
                case AbilityIds.Grenade:
                case AbilityIds.Launch:
                case AbilityIds.Missiles:
                {
                    var mods = BlastMods(u, ability);
                    return new DamagePreview { Hit = Aim.RangeOn(target, Aim.DamageRangeOf(Content.Weapons[Content.Abilities[ability].Explosive!], ShotResults.Hit, mods.Bonus)), Crit = null, Graze = null, Armor = target?.Armor ?? 0, Shred = mods.Shred };
                }
            }
            return null;
        }

        // ------------------------------------------------------------- commands

        /// <summary>Entre los dos (board.ts): the botiquín does more for the other player's soldiers; playing alone, any comrade's (T2).</summary>
        internal static bool Bridged(GameState s, Unit u, Unit target)
        {
            return Content.HasPerk(u, PerkIds.Bridge) && u.Owner != null && target.Owner != null && (s.Solo == true ? u.Id != target.Id : u.Owner != target.Owner);
        }

        /// <summary>commandUnit: the unit `slot` may order, or (`error`) why not.</summary>
        private static Unit? CommandUnit(GameState s, string id, int slot, IReadOnlyList<int> connected, out string? error)
        {
            error = null;
            var u = Grid.GetUnit(s, id);
            if (u == null || !u.Alive) error = "Esa unidad no existe o está fuera de combate.";
            // A captive, or an objective, is nobody's to order: the VIP has no owner, so it would be everyone's (review of 10/11, #12).
            else if (u.Team != Teams.Xcom || u.Captive || u.Objective) error = "No puedes dar órdenes a esa unidad.";
            else if (u.Automaton != null) error = "Va sola: nadie le da órdenes.";
            else if (!Content.CommandsFor(slot, u.Owner, connected)) error = "Es de la escuadra del otro jugador.";
            else if (!Paths.HasTurnLeft(u)) error = "Ese soldado no tiene acciones ni movimiento.";
            return error == null ? u : null;
        }

        /// <summary>
        /// Why a backpack order can't go through (docs/FASE8.md §C), or null. Dropping and taking are free, even with no
        /// actions left; giving, using a medicine and equipping a weapon take one.
        /// </summary>
        private static string? BackpackRefusal(GameState s, ItemCommand cmd, int slot, IReadOnlyList<int> connected)
        {
            var u = Grid.GetUnit(s, cmd.Unit);
            if (u == null || !u.Alive) return "Esa unidad no existe o está fuera de combate.";
            if (u.Team != Teams.Xcom || u.Captive || u.Objective || u.Automaton != null) return "No puedes dar órdenes a esa unidad.";
            if (!Content.CommandsFor(slot, u.Owner, connected)) return "Es de la escuadra del otro jugador.";
            if (!string.IsNullOrEmpty(u.ControlledBy) || u.Panicked) return "Ese soldado no responde.";
            var free = cmd.Action == ItemActions.Drop || cmd.Action == ItemActions.Take || (cmd.Action == ItemActions.Use && FreeMedicine(u));
            if (!free && u.Ap <= 0) return "Ese soldado no tiene acciones.";
            if (cmd.Action == ItemActions.Take)
            {
                var left = s.Dropped?.Find((d) => d.Id == cmd.Id);
                if (left == null || !Grid.SamePos(left.Pos, u.Pos)) return "Aquí no hay nada que coger.";
                if (!Looting.Fits(u, left.Loot)) return "La mochila está llena: suelta algo antes.";
                return null;
            }
            var loot = cmd.Index == null || u.Backpack == null || cmd.Index.Value < 0 || cmd.Index.Value >= u.Backpack.Count ? null : u.Backpack[cmd.Index.Value];
            if (loot == null) return "No lleva eso en la mochila.";
            switch (cmd.Action)
            {
                case ItemActions.Drop:
                    return null;
                case ItemActions.Give:
                {
                    var to = !string.IsNullOrEmpty(cmd.To) ? Grid.GetUnit(s, cmd.To!) : null;
                    if (to == null || !to.Alive || to.Team != Teams.Xcom || to.Captive || to.Objective || to.Id == u.Id) return "Solo a un compañero.";
                    if (!Aim.InMeleeReach(s, u.Pos, to.Pos)) return "Tiene que estar a tu lado.";
                    if (!Looting.Fits(to, loot)) return "No le cabe: lleva la mochila llena.";
                    return null;
                }
                case ItemActions.Use:
                {
                    if ((loot.Medicines ?? 0) == 0) return "Solo se usan las medicinas.";
                    var to = !string.IsNullOrEmpty(cmd.To) ? Grid.GetUnit(s, cmd.To!) : u;
                    if (to == null || !to.Alive || to.Team != Teams.Xcom || to.Objective) return "Solo en ti o en un compañero.";
                    if (to != u && !Aim.InMeleeReach(s, u.Pos, to.Pos)) return "Tiene que estar a tu lado.";
                    if (to.Downed == true) return Lore.StretcherText.NoMedicine(to.Appearance?.Sex);
                    if (to.Hp >= to.MaxHp) return to == u ? "No tienes heridas." : "No tiene heridas.";
                    return null;
                }
                case ItemActions.Equip:
                    // A vest found is put on there and then (playtest 16/10 #18); one at a time.
                    if (!string.IsNullOrEmpty(loot.Item) && Wearable(loot.Item!)) return u.Worn != null && u.Worn.Count > 0 ? "Ya lleva un chaleco puesto." : null;
                    // A belt thing goes on the belt, to use there and then (playtest 18/10 #5); what only gives, once.
                    if (!string.IsNullOrEmpty(loot.Item) && Beltable(loot.Item!)) return Content.Items[loot.Item!].Charges == null && u.Gear.Contains(loot.Item!) ? "Ya lleva eso puesto." : null;
                    if (!string.IsNullOrEmpty(loot.Item)) return "La munición se monta en el arma, en la Armería.";
                    if (string.IsNullOrEmpty(loot.Weapon)) return "Solo se equipan las armas, los chalecos y lo del cinturón.";
                    if (u.Arms == null) return "Las armas encontradas son para el Bastion.";
                    return null;
            }
            return null;
        }

        /// <summary>A found accessory that goes on the belt, out there (playtest 18/10 #5): grenades, the medkit, ear plugs; not ammunition, which is the weapon's.</summary>
        public static bool Beltable(string item)
        {
            var def = Content.Items[item];
            return def.Slot == ItemSlots.Utility && !Wearable(item);
        }

        /// <summary>A found accessory worn over the clothes, out there: what only gives health (the Chaleco antibalas).</summary>
        public static bool Wearable(string item)
        {
            var def = Content.Items[item];
            return (def.Hp ?? 0) != 0 && def.Charges == null && string.IsNullOrEmpty(def.Ability);
        }

        /// <summary>Whether `u` uses a medicine without spending an action: Manos de enfermero (Arturo, 7/11, in the box; it stopped a bite's contagion).</summary>
        public static bool FreeMedicine(Unit u)
        {
            return Content.HasPerk(u, PerkIds.LightHands);
        }

        /// <summary>Why a support ability can't go to that ally: the reason, not just "no".</summary>
        private static string AllyRefusal(Unit u, string ability, Unit? target)
        {
            if (target == null || !target.Alive) return "Aliado no válido.";
            var range = Content.Abilities[ability].Range;
            if (Grid.Distance(u.Pos, target.Pos) > (range ?? double.PositiveInfinity)) return range != null && range.Value != 0 && range.Value <= 1.5 ? "Tiene que estar a tu lado." : "Está demasiado lejos.";
            switch (ability)
            {
                case AbilityIds.FirstAid:
                    return "No tiene heridas.";
                case AbilityIds.Revival:
                    return "No sufre aturdimiento, desorientación ni pánico.";
                case AbilityIds.PatchUp:
                    return !string.IsNullOrEmpty(target.Arms?.Primary) ? "Su arma está como nueva." : "No lleva arma que arreglar.";
            }
            return "Aliado no válido.";
        }

        /// <summary>The command of `slot`, or why not (rules.ts executeCommand; the arguments of net/Rules.cs IRules).</summary>
        public static CommandResult ExecuteCommand(GameState s, Command cmd, int slot, IReadOnlyList<int> connected, Rng rng)
        {
            return ExecuteCommand(s, cmd, new CommandContext { Slot = slot, Connected = connected, Rng = rng });
        }

        public static CommandResult ExecuteCommand(GameState s, Command cmd, CommandContext ctx)
        {
            if (s.Outcome != null) return CommandResult.Failure("La misión ha terminado.");
            // In real time the clock runs the mission, and the players give standing orders (docs/TIEMPO-REAL.md).
            // Real time (realtime.ts, executeRealtimeCommand) was not brought to C# (Arturo, 29/10: docs/UNITY.md): a mission
            // of the 0.8.3 started with it is refused.
            if (s.Realtime != null) return CommandResult.Failure("El modo en tiempo real no está en esta versión.");
            if (cmd is RtOrderCommand || cmd is RtPauseCommand || cmd is RtSlowCommand) return CommandResult.Failure("Eso es del modo en tiempo real.");
            if (s.ActiveTeam != Teams.Xcom) return CommandResult.Failure("Espera a que termine el turno enemigo.");

            var sim = new Sim(s, ctx.Rng, ctx.Connected);

            var partner = ctx.Slot == 0 ? 1 : 0;
            // Whoever holds the command acts; if it's held by nobody here, the first to act takes it.
            var holds = Rules.HoldsCommand(s, ctx.Slot, ctx.Connected);

            if (cmd is EndTurnCommand end)
            {
                var turn = s.Turn;
                if (s.Ready[ctx.Slot] != end.Ready) sim.Emit(new ReadyEvent { Slot = ctx.Slot, Ready = end.Ready });
                sim.MaybeEndXcomTurn();
                // Done for this turn (and it goes on): the partner, if still playing, gets the command.
                var goesOn = s.Turn == turn && s.ActiveTeam == Teams.Xcom && s.Outcome == null;
                if (end.Ready && holds && goesOn && sim.CanReceiveCommand(partner) && sim.Fielded(partner)) sim.PassCommand(partner);
                return CommandResult.Success(sim.Events);
            }

            // Evacuating (docs/PRUEBA-2026-10-14.md P1): either player calls it from a soldier in the bus, the
            // other answers; neither needs the command, nor actions left.
            if (cmd is EvacAnswerCommand answer)
            {
                if (s.EvacCall == null || s.EvacCall.By == ctx.Slot) return CommandResult.Failure("No hay ninguna petición de evacuar que contestar.");
                if (answer.Accept && Rules.WoundedOut(s)) return CommandResult.Failure(Lore.WoundedText.NotWithout(s.Mission.SurvivorFound == true ? Rules.WoundedOf(s)?.Name : null));
                if (answer.Accept) sim.DepartEvac();
                else sim.Emit(new EvacRefusedEvent { Slot = ctx.Slot });
                return CommandResult.Success(sim.Events);
            }
            if (cmd is EvacCommand evac)
            {
                var u = Grid.GetUnit(s, evac.Unit);
                // A run's, only from inside La Lata (T24; Producto, 18/11: as its help says, whatever the stage).
                if (u == null || !(u.Alive || u.Aboard == true) || u.Team != Teams.Xcom || u.Captive) return CommandResult.Failure("Esa unidad no puede evacuar.");
                if (!Content.CommandsFor(ctx.Slot, u.Owner, ctx.Connected)) return CommandResult.Failure("Es de la escuadra del otro jugador.");
                // A run's Asedio (H5): La Lata isn't here yet.
                if (s.Mission.HoldUntil != null && s.Turn < s.Mission.HoldUntil) return CommandResult.Failure($"La Lata llega en el turno {s.Mission.HoldUntil}."); // Lore: provisional
                if (s.Run != null && s.Mission.Seats != null && u.Aboard != true) return CommandResult.Failure("Solo desde dentro de " + Lore.Bus.Name + ".");
                if (u.Aboard != true && !Abilities.InEvacZone(s, u.Pos)) return CommandResult.Failure("Solo desde el autobús, en la zona de evacuación.");
                if (s.EvacCall?.By == ctx.Slot) return CommandResult.Failure("Ya has pedido evacuar: falta que conteste el otro jugador.");
                // G23.3 El herido (Arturo, cuadro 73: «No se sale sin él»).
                if (Rules.WoundedOut(s)) return CommandResult.Failure(Lore.WoundedText.NotWithout(s.Mission.SurvivorFound == true ? Rules.WoundedOf(s)?.Name : null));
                // N19 (Arturo, cuadro 236): a run's La Lata, not before turn 3.
                if (Rules.LataLeavesOn(s) is int leaves) return CommandResult.Failure($"{Lore.Bus.Name} no sale hasta el turno {leaves}."); // Lore: provisional
                sim.CallEvac(ctx.Slot, u);
                return CommandResult.Success(sim.Events);
            }

            if (cmd is PassCommand)
            {
                if (!holds) return CommandResult.Failure("No tienes el mando.");
                if (!ctx.Connected.Contains(partner)) return CommandResult.Failure("El otro jugador no está conectado.");
                if (s.Ready[partner]) return CommandResult.Failure("El otro jugador ya ha terminado el turno.");
                if (!sim.HasActions(partner)) return CommandResult.Failure("Al otro jugador no le quedan acciones ni movimiento.");
                sim.PassCommand(partner);
                return CommandResult.Success(sim.Events);
            }

            // N6 (0.14.26): one's own pack arranged in the other player's turn, free, the command left where it is.
            if (!holds && cmd is ItemCommand tidy && s.Run != null)
            {
                var no = RunPack.TheirTurnRefusal(s, tidy, ctx.Slot, ctx.Connected);
                if (no != null) return CommandResult.Failure(no);
                sim.UseBackpack(tidy);
                return CommandResult.Success(sim.Events);
            }
            if (!holds) return CommandResult.Failure("Tiene el mando el otro jugador: espera a que te lo ceda.");
            // Down out of La Lata (T24): one aboard, an action, to a free tile of its zone; it plays on from there. With the
            // command, as any order: one aboard with actions has a turn (HasActions, OpeningCommander; Producto, 18/11).
            if (cmd is AbilityCommand down && down.Ability == AbilityIds.Alight)
            {
                var who = Grid.GetUnit(s, down.Unit);
                var no = Rules.AlightRefusal(s, who, ctx.Slot, ctx.Connected, down.Tile);
                if (no != null) return CommandResult.Failure(no);
                sim.Emit(new AlightedEvent { Unit = who!.Id, Tile = Engine.Events.CopyPos(down.Tile!) });
                return CommandResult.Success(sim.Events);
            }
            // Turns go one soldier at a time (playtest 2026-10-15, #9): the one in play is finished before another of yours.
            string? InPlay(string id)
            {
                var busy = !string.IsNullOrEmpty(s.ActiveUnit) && s.ActiveUnit != id ? Grid.GetUnit(s, s.ActiveUnit!) : null;
                return busy != null && busy.Alive && Paths.HasTurnLeft(busy) && busy.Owner == ctx.Slot && sim.Alternates(partner) ? $"Primero termina el turno de {busy.Name}, o cede el mando." : null;
            }
            if (cmd is ItemCommand item)
            {
                // A run's fight (H3): the pack is a grid of gear (RunPack).
                var refusal = s.Run != null ? RunPack.Refusal(s, item, ctx.Slot, ctx.Connected) : BackpackRefusal(s, item, ctx.Slot, ctx.Connected);
                if (refusal != null) return CommandResult.Failure(refusal);
                var free = item.Action == ItemActions.Drop || item.Action == ItemActions.Take || item.Action == ItemActions.Arrange || (item.Action == ItemActions.Use && Grid.GetUnit(s, item.Unit) is Unit medic && FreeMedicine(medic));
                var busyItem = free ? null : InPlay(item.Unit);
                if (busyItem != null) return CommandResult.Failure(busyItem);
                var holder = Grid.GetUnit(s, item.Unit)!;
                var apBeforeItem = holder.Ap;
                sim.PassCommand(ctx.Slot);
                sim.UseBackpack(item);
                if (!free) sim.AfterSoldier(holder, apBeforeItem);
                sim.AfterXcomAction();
                return CommandResult.Success(sim.Events);
            }
            var unitId = cmd is MoveCommand mc ? mc.Unit : cmd is AbilityCommand ac ? ac.Unit : cmd is DoneCommand dc ? dc.Unit : "";
            var unit = CommandUnit(s, unitId, ctx.Slot, ctx.Connected, out var why);
            if (unit == null) return CommandResult.Failure(why!);
            var busyUnit = InPlay(unit.Id);
            if (busyUnit != null) return CommandResult.Failure(busyUnit);
            var apBefore = unit.Ap;
            // The command changes hands only once the order is sure to go through: a refused one changes nothing
            // (it used to pass first, and the host kept a holder the partner never heard of).

            if (cmd is DoneCommand)
            {
                if (!Paths.HasTurnLeft(unit)) return CommandResult.Failure("Ya no le queda nada este turno.");
                sim.PassCommand(ctx.Slot);
                sim.Emit(new UnitDoneEvent { Unit = unit.Id });
                sim.AfterSoldier(unit, apBefore);
                sim.AfterXcomAction();
                return CommandResult.Success(sim.Events);
            }

            if (cmd is MoveCommand move)
            {
                // A place without its level is on the ground (docs/FASE6-PLAN.md).
                var to = Grid.ToPos(move.To);
                // Within the movement it has left, apart from its actions (Arturo, 5/11 #14): in stretches, before and after acting.
                // Hidden, 3 tiles more (Paths.ConcealedBonus), and a run is all of it.
                var movesBefore = Paths.MoveBudget(s, unit);
                if (movesBefore <= 0) return CommandResult.Failure("No le queda movimiento.");
                var reach = Paths.ComputeReach(s, unit, movesBefore);
                var path = Paths.BuildPath(s, unit, reach, to);
                if (path == null) return CommandResult.Failure("No le queda movimiento para llegar ahí.");
                var run = Paths.IsRun(s, unit, reach.Cost.Get(Grid.NodeOf(s, to), 0));
                sim.PassCommand(ctx.Slot);
                sim.MoveAlong(unit, path, 1, run);
                // Running is heard (docs/FASE2.md): the whole turn's movement at once (Paths.IsRun).
                if (run && unit.Alive) sim.MakeNoise(unit.Pos, Content.Noise.Dash, unit);
                sim.AfterSoldier(unit, apBefore, movesBefore);
                sim.AfterXcomAction();
                return CommandResult.Success(sim.Events);
            }

            var command = (AbilityCommand)cmd;
            var blocker = Abilities.AbilityBlocker(s, unit, command.Ability);
            if (blocker != null) return CommandResult.Failure(blocker);
            var def = Content.Abilities[command.Ability];
            var target = !string.IsNullOrEmpty(command.Target) ? Grid.GetUnit(s, command.Target!) : null;

            switch (def.Target)
            {
                case AbilityTargets.Enemy:
                case AbilityTargets.Ally:
                case AbilityTargets.Corpse:
                    if (target == null || !Abilities.AbilityTargets(s, unit, command.Ability).Contains(target))
                    {
                        return CommandResult.Failure(def.Target == AbilityTargets.Ally ? AllyRefusal(unit, command.Ability, target) : "Objetivo fuera de alcance o sin línea de visión.");
                    }
                    sim.PassCommand(ctx.Slot);
                    sim.Perform(unit, command.Ability, target: target);
                    break;
                case AbilityTargets.Melee:
                {
                    // Golpe silencioso: its own targets, and why not each (Abilities.TakedownRefusal).
                    if (command.Ability == AbilityIds.Takedown)
                    {
                        var refusal = Abilities.TakedownRefusal(s, unit, target);
                        if (refusal != null) return CommandResult.Failure(refusal);
                        sim.PassCommand(ctx.Slot);
                        sim.Perform(unit, command.Ability, target: target);
                        break;
                    }
                    var option = Content.IsAttack(command.Ability) ? Abilities.MeleeTargets(s, unit, command.Ability).Find((o) => o.Target.Id == command.Target) : null;
                    if (option == null) return CommandResult.Failure("No puede alcanzar a ese enemigo este turno.");
                    sim.PassCommand(ctx.Slot);
                    sim.Perform(unit, command.Ability, melee: option);
                    break;
                }
                case AbilityTargets.Tile:
                {
                    var tile = command.Tile != null ? Grid.ToPos(command.Tile) : null;
                    if (tile == null || !Abilities.CanTargetTile(s, unit, command.Ability, tile))
                    {
                        var whyTile = command.Ability == AbilityIds.Search ? "No hay ninguna caja que abrir ahí."
                            : command.Ability == AbilityIds.OpenDoor ? (Looting.LockedAt(s, tile ?? new Pos()) ? "Está cerrada. Hace falta la llave." : "Esa casilla no es una puerta cerrada contigua.")
                            : command.Ability == AbilityIds.CloseDoor ? (Abilities.Broken(s, tile ?? new Pos()) ? Abilities.DoorBrokenRefusal : "Esa casilla no es una puerta abierta, libre y contigua.")
                            : "Fuera de alcance o fuera de la vista de la escuadra.";
                        return CommandResult.Failure(whyTile);
                    }
                    sim.PassCommand(ctx.Slot);
                    sim.Perform(unit, command.Ability, tile: tile);
                    break;
                }
                case AbilityTargets.Self:
                    sim.PassCommand(ctx.Slot);
                    sim.Perform(unit, command.Ability);
                    break;
            }

            sim.AfterSoldier(unit, apBefore);
            sim.AfterXcomAction();
            return CommandResult.Success(sim.Events);
        }

        /// <summary>
        /// `slot`'s clock ran out in the squad's turn (the host's turn clock: Arturo, 22/10): each of the soldiers they command
        /// with actions left takes cover where it has some (Cubrirse), the rest lose theirs, and they are done for the turn;
        /// the partner, if still playing, gets the command.
        /// </summary>
        public static List<GameEvent> RunOutOfTime(GameState s, int slot, IReadOnlyList<int> connected, Rng rng)
        {
            if (s.Outcome != null || s.Realtime != null || s.ActiveTeam != Teams.Xcom || s.Ready[slot]) return new List<GameEvent>();
            var sim = new Sim(s, rng, connected);
            var turn = s.Turn;
            foreach (var u in Grid.Combatants(s, Teams.Xcom))
            {
                if (sim.Over) return sim.Events;
                if (u.Ap > 0 && Content.CommandsFor(slot, u.Owner, connected) && Abilities.AbilityBlocker(s, u, AbilityIds.Hunker) == null) sim.Perform(u, AbilityIds.Hunker);
            }
            if (!string.IsNullOrEmpty(s.ActiveUnit)) sim.Emit(new UnitActiveEvent { Unit = null });
            sim.Emit(new ReadyEvent { Slot = slot, Ready = true });
            sim.MaybeEndXcomTurn();
            var partner = slot == 0 ? 1 : 0;
            if (s.Turn == turn && s.ActiveTeam == Teams.Xcom && s.Outcome == null && sim.CanReceiveCommand(partner) && sim.Fielded(partner)) sim.PassCommand(partner);
            return sim.Events;
        }

        /// <summary>Re-evaluates the end of turn, e.g. after a player disconnects. `back`: the player who has just come back, if that is why.</summary>
        public static List<GameEvent> SyncTurn(GameState s, IReadOnlyList<int> connected, Rng rng, int? back = null)
        {
            var sim = new Sim(s, rng, connected);
            // A call to evacuate whose answerer has gone: the bus leaves (docs/PRUEBA-2026-10-14.md P1).
            if (s.EvacCall != null && s.ActiveTeam == Teams.Xcom && s.Outcome == null && !connected.Contains(s.EvacCall.By == 0 ? 1 : 0)) sim.DepartEvac();
            sim.MaybeEndXcomTurn();
            // A holder who left hands the command to whoever is still here.
            var holder = s.Command;
            if (s.ActiveTeam == Teams.Xcom && s.Outcome == null && connected.Count > 0 && (holder == null || !connected.Contains(holder.Value))) sim.PassCommand(connected[0]);
            // One holding it with nothing to do hands it to a partner back with soldiers to move (Red, 3/11); never to one
            // not here yet, though they still count (a mission opened again: Gameplay, 3/11).
            if (back != null && s.Command != back) sim.AutoPassCommand();
            return sim.Events;
        }

        /// <summary>
        /// Whether the bus leaving now wins the mission (docs/PRUEBA-2026-10-14.md P1),
        /// for the prompt: a Limpieza is never won by leaving; a Saqueo, by anyone on
        /// board; the rest, with the objective done, or its item or VIP on board.
        /// </summary>
        public static bool EvacWins(GameState s)
        {
            var m = s.Mission;
            if (m.Kind == MissionKinds.Elimination) return false;
            // Those in its zone, and those inside it (T24).
            var aboard = s.Units.Where((u) => (u.Alive && u.Team == Teams.Xcom && Abilities.InEvacZone(s, u.Pos)) || u.Aboard == true).ToList();
            if (aboard.Count == 0) return false;
            if (Rules.FreeExit(m) || m.ObjectiveDone || RunsRescue(s)) return true;
            // Separados (G23.4): one of each group going.
            if (m.Split != null) return SplitShort(s) == null && !SplitLost(s);
            // Evacuación (G23.6): two civilians aboard.
            if (m.Civilians != null) return CiviliansAboard(s) >= CiviliansNeeded;
            // Las cargas: the three set.
            if (m.Charges != null) return ChargesSet(s);
            if (m.Kind == MissionKinds.Recovery) return !string.IsNullOrEmpty(m.Item?.Carrier) && aboard.Any((u) => u.Id == m.Item!.Carrier);
            if (m.Kind == MissionKinds.Rescue) return !string.IsNullOrEmpty(m.ObjectiveUnit) && aboard.Any((u) => u.Id == m.ObjectiveUnit) && (m.Bitten != true || m.Cured == true);
            return false;
        }

        /// <summary>
        /// Whether the mission may be abandoned: not a run's fight (Arturo, 22/11, cuadro 122: «quitamos el abandonar
        /// combate»: it ends on La Lata, by its clock or with the squad fallen), but one with no way out (Producto's review
        /// of 23/11): no La Lata (a fight saved half played before the 0.14.0, a Limpieza had none), or a soldier with no way
        /// to it (Paths.Cut). For the room and UI too.
        /// </summary>
        public static bool AbandonAllowed(GameState s)
        {
            return s.Outcome == null && (s.Run == null || s.Mission.EvacZone.Count == 0 || Paths.Cut(s).Count > 0);
        }

        /// <summary>Ends the mission early (either player can abandon, when it may be: AbandonAllowed).</summary>
        public static List<GameEvent> AbandonMission(GameState s)
        {
            if (!AbandonAllowed(s)) return new List<GameEvent>();
            var e = new MissionEndedEvent { Outcome = Outcomes.Defeat, Reason = EndReasons.Abandoned };
            Events.ApplyEvent(s, e);
            return new List<GameEvent> { e };
        }

        /// <summary>
        /// `slot` wants to abandon the mission (playtest 16/10): with the partner
        /// here it is asked first, as the bus is; alone, or the partner having asked
        /// already, it ends now.
        /// </summary>
        public static List<GameEvent> CallAbandon(GameState s, int slot, IReadOnlyList<int> connected)
        {
            if (!AbandonAllowed(s)) return new List<GameEvent>();
            var partner = slot == 0 ? 1 : 0;
            if (!connected.Contains(partner) || s.AbandonCall?.By == partner) return AbandonMission(s);
            if (s.AbandonCall?.By == slot) return new List<GameEvent>();
            var e = new AbandonCalledEvent { Slot = slot };
            Events.ApplyEvent(s, e);
            return new List<GameEvent> { e };
        }

        /// <summary>The partner answers a call to abandon: yes ends the mission, no keeps it going.</summary>
        public static List<GameEvent> AnswerAbandon(GameState s, int slot, bool accept)
        {
            if (s.Outcome != null || s.AbandonCall == null || s.AbandonCall.By == slot) return new List<GameEvent>();
            if (accept) return AbandonMission(s);
            var e = new AbandonRefusedEvent { Slot = slot };
            Events.ApplyEvent(s, e);
            return new List<GameEvent> { e };
        }
    }
}

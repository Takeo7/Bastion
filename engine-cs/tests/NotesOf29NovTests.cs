using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Arturo's notes of 29/11 for the 0.14.22 (cuadro 215, .dev-snapshots/producto/notas-2026-11-29-c/PLAN.md): a weapon
    /// takes every mod, one of each kind (nota 8); the pistol a scope and a silencer (nota 5); mods on and off a weapon in a
    /// fight, free, pack to weapon and back (nota 6); a shed's shelving searched one by one (nota 3).
    /// </summary>
    public class NotesOf29NovTests
    {
        private static Unit UnitOf(GameState s, CampaignSoldier soldier) => s.Units.First((u) => u.CampaignId == soldier.Id);

        private static ItemCommand Mod(Unit u, string action, string slot, string? gear = null, string? mod = null, int? x = null, int? y = null)
        {
            return new ItemCommand { Unit = u.Id, Action = action, Slot = slot, Gear = gear, Mod = mod, X = x, Y = y };
        }

        private static void Refused(string error, GameState s, Command cmd)
        {
            var r = Exec(s, cmd);
            Assert.Equal((false, error), (r.Ok, r.Error));
        }

        /// <summary>A fight with the first soldier's rifle bare, a pistol with a scope, and a silencer, a stock and an extended magazine in its pack.</summary>
        private static (CampaignState C, GameState S, Unit U) Armed()
        {
            CampaignSoldier? soldier = null;
            var (c, s) = LaunchAt(NodeKinds.Normal, 3, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Kit!.Pack.Items.Clear();
                InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
                InSlot(c0, soldier, KitSlots.Pistol, GearKinds.Weapon, FoundWeaponIds.Pistol).Mods = new List<string> { WeaponModIds.Scope };
                InPack(c0, soldier, GearKinds.Mod, WeaponModIds.Silencer, 0, 0);
                InPack(c0, soldier, GearKinds.Mod, WeaponModIds.Stock, 1, 0);
                InPack(c0, soldier, GearKinds.Mod, WeaponModIds.ExtMag, 2, 0);
            });
            var u = UnitOf(s, soldier!);
            Assert.True(u.Alive);
            return (c, s, u);
        }

        private static string PackId(Unit u, string mod) => u.Pack!.Items.First((p) => p.Gear.Kind == GearKinds.Mod && p.Gear.Type == mod).Gear.Id;

        // ---------------------------------------------------------------- nota 8

        [Fact(DisplayName = "nota 8: a long gun takes all the mods, one of each kind")]
        public void EveryModOneOfEach()
        {
            Assert.Equal(WeaponModIds.All.Count, Content.ModSlots);
            var c = Solo();
            var s = Soldier(c);
            var rifle = InSlot(c, s, KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
            var x = 0;
            foreach (var kind in WeaponModIds.All)
            {
                var mod = InStash(c, GearKinds.Mod, kind, x++, 0, 2);
                Ok(c, new MountCommand { Mod = mod.Id, Weapon = rifle.Id });
                Refused(RunTexts.ModOn, c, new MountCommand { Mod = mod.Id, Weapon = rifle.Id });
            }
            Assert.Equal(WeaponModIds.All, rifle.Mods);
        }

        private static void Refused(string error, CampaignState c, CampaignCommand cmd) => RunsHelpers.Refused(error, c, cmd);

        // ---------------------------------------------------------------- nota 5

        [Fact(DisplayName = "nota 5: the pistol takes a scope and a silencer, nothing else")]
        public void PistolScopeAndSilencer()
        {
            var c = Solo();
            var s = Soldier(c);
            var pistol = InSlot(c, s, KitSlots.Pistol, GearKinds.Weapon, FoundWeaponIds.Pistol);
            Assert.True(Content.TakesMods(pistol));
            var scope = InStash(c, GearKinds.Mod, WeaponModIds.Scope, 0, 0);
            var silencer = InStash(c, GearKinds.Mod, WeaponModIds.Silencer, 1, 0);
            var stock = InStash(c, GearKinds.Mod, WeaponModIds.Stock, 2, 0);
            var ext = InStash(c, GearKinds.Mod, WeaponModIds.ExtMag, 3, 0);
            Refused(RunTexts.PistolMods, c, new MountCommand { Mod = stock.Id, Weapon = pistol.Id });
            Refused(RunTexts.PistolMods, c, new MountCommand { Mod = ext.Id, Weapon = pistol.Id });
            Ok(c, new MountCommand { Mod = scope.Id, Weapon = pistol.Id });
            Ok(c, new MountCommand { Mod = silencer.Id, Weapon = pistol.Id });
            Assert.Equal(new[] { WeaponModIds.Scope, WeaponModIds.Silencer }, pistol.Mods);
            // Melee weapons still take none.
            Assert.False(Content.TakesMods(new Gear { Kind = GearKinds.Weapon, Type = FoundWeaponIds.Machete }));
        }

        [Fact(DisplayName = "nota 5: in a fight, the pistol's scope aims its shots, its silencer quiets them; not the rifle's")]
        public void PistolModsInTheFight()
        {
            var (_, s, u) = Armed();
            Assert.Equal(new[] { WeaponModIds.Scope }, u.Arms!.PistolMods);
            Assert.Null(u.Arms.Mods);
            Assert.True(Content.PistolHasMod(u, AbilityIds.Pistol, WeaponModIds.Scope));
            Assert.False(Content.PistolHasMod(u, AbilityIds.Shoot, WeaponModIds.Scope));
            var loud = Abilities.NoiseOf(s, u, AbilityIds.Pistol);
            // A silencer onto the pistol (nota 6), the pistol's shot silent (Arturo, 29/11: «no hace ruido»); the rifle's as before.
            var rifle = Abilities.NoiseOf(s, u, AbilityIds.Shoot);
            Assert.True(loud > 0 && rifle > 0);
            Assert.True(Exec(s, Mod(u, ItemActions.Mount, KitSlots.Pistol, PackId(u, WeaponModIds.Silencer))).Ok);
            Assert.Equal(0, Abilities.NoiseOf(s, u, AbilityIds.Pistol));
            Assert.Equal(rifle, Abilities.NoiseOf(s, u, AbilityIds.Shoot));
            // The scope in the shot's modifiers, the pistol's only.
            var enemy = s.Units.First((x) => x.Alive && x.Team == Teams.Alien);
            enemy.Pos = new Pos { X = u.Pos.X, Y = u.Pos.Y + 3, Z = u.Pos.Z };
            if (!Flights.CanStopAt(s, enemy.Pos)) enemy.Pos = new Pos { X = u.Pos.X + 3, Y = u.Pos.Y, Z = u.Pos.Z };
            var withPistol = Aim.PreviewShot(s, u, enemy, new ShotOptions { Ability = AbilityIds.Pistol });
            var withRifle = Aim.PreviewShot(s, u, enemy, new ShotOptions { Ability = AbilityIds.Shoot });
            Assert.NotNull(withPistol);
            Assert.NotNull(withRifle);
            Assert.Contains(withPistol!.Mods, (m) => m.Label == "Mira" && m.Value == Content.ModAim);
            Assert.DoesNotContain(withRifle!.Mods, (m) => m.Label == "Mira");
        }

        // ---------------------------------------------------------------- nota 6

        [Fact(DisplayName = "nota 6: in a fight, a mod from the pack onto the weapon and back, free, in its turn")]
        public void ModsOnAndOffInTheFight()
        {
            var (_, s, u) = Armed();
            var ap = u.Ap;
            var silencer = PackId(u, WeaponModIds.Silencer);
            // On the rifle: off the pack, on the weapon and its arms, no action spent.
            var r = Exec(s, Mod(u, ItemActions.Mount, KitSlots.Primary, silencer));
            Assert.True(r.Ok, r.Error);
            var on = Assert.Single(Of<ModMovedEvent>(r.Events!));
            Assert.Equal((u.Id, KitSlots.Primary, WeaponModIds.Silencer, true, silencer), (on.Unit, on.Slot, on.Mod, on.On, on.Gear));
            Assert.Null(RunPack.InPack(u, silencer));
            Assert.Equal(new[] { WeaponModIds.Silencer }, Gears.InSlot(u.Kit!, KitSlots.Primary)!.Mods);
            Assert.Equal(new[] { WeaponModIds.Silencer }, u.Arms!.Mods);
            Assert.True(Content.HasMod(u, WeaponModIds.Silencer));
            Assert.Equal(ap, u.Ap);
            // Again, nor what the pistol doesn't take, nor what isn't in the pack.
            var stock = PackId(u, WeaponModIds.Stock);
            Refused(RunTexts.PistolMods, s, Mod(u, ItemActions.Mount, KitSlots.Pistol, stock));
            Refused(RunPack.Texts.PackOnly, s, Mod(u, ItemActions.Mount, KitSlots.Primary, silencer));
            Refused(RunTexts.NotAWeapon, s, Mod(u, ItemActions.Mount, KitSlots.Melee, stock));
            Refused(RunTexts.ModOff, s, Mod(u, ItemActions.Unmount, KitSlots.Primary, mod: WeaponModIds.Stock));
            // An extended magazine on, the gun loaded to its new size; off, no more than the plain one holds.
            var plain = Content.ClipOf(u, AbilityIds.Shoot);
            Assert.True(Exec(s, Mod(u, ItemActions.Mount, KitSlots.Primary, PackId(u, WeaponModIds.ExtMag))).Ok);
            Assert.True(Content.ClipOf(u, AbilityIds.Shoot) > plain);
            u.Ammo = Content.ClipOf(u, AbilityIds.Shoot);
            var next = s.Run!.NextGear;
            r = Exec(s, Mod(u, ItemActions.Unmount, KitSlots.Primary, mod: WeaponModIds.ExtMag));
            Assert.True(r.Ok, r.Error);
            var off = Assert.Single(Of<ModMovedEvent>(r.Events!));
            Assert.False(off.On);
            Assert.Equal(plain, u.Ammo);
            // Into the pack as a gear of its own, made with the run's counter.
            var back = RunPack.InPack(u, off.Gear);
            Assert.NotNull(back);
            Assert.Equal((GearKinds.Mod, WeaponModIds.ExtMag), (back!.Gear.Kind, back.Gear.Type));
            Assert.Equal(next + 1, s.Run.NextGear);
            Assert.Equal(new[] { WeaponModIds.Silencer }, u.Arms.Mods);
            // The pistol's scope off and on again.
            Assert.True(Exec(s, Mod(u, ItemActions.Unmount, KitSlots.Pistol, mod: WeaponModIds.Scope)).Ok);
            Assert.Null(u.Arms.PistolMods);
            Assert.True(Exec(s, Mod(u, ItemActions.Mount, KitSlots.Pistol, PackId(u, WeaponModIds.Scope))).Ok);
            Assert.Equal(new[] { WeaponModIds.Scope }, u.Arms.PistolMods);
            Assert.Equal(ap, u.Ap);
            // No room in the pack, nothing comes off.
            for (var y = 0; y < u.Pack!.H; y++)
                for (var x = 0; x < u.Pack.W; x++)
                    if (Gears.Place(u.Pack, new Gear { Id = $"f{x}{y}", Kind = GearKinds.Medicine, Count = 1 }, x, y, false) == null) continue;
            Refused(RunPack.Texts.NoRoom, s, Mod(u, ItemActions.Unmount, KitSlots.Primary, mod: WeaponModIds.Silencer));
            // Not in the zombies' turn.
            s.ActiveTeam = Teams.Alien;
            Assert.False(Exec(s, Mod(u, ItemActions.Mount, KitSlots.Primary, stock)).Ok);
        }

        [Fact(DisplayName = "nota 6: a mod moved in a fight stays on the weapon after it")]
        public void ModsMovedStayAfterTheFight()
        {
            CampaignSoldier? soldier = null;
            var (c, s) = LaunchAt(NodeKinds.Normal, 3, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Kit!.Pack.Items.Clear();
                InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
                InPack(c0, soldier, GearKinds.Mod, WeaponModIds.Scope, 0, 0);
            });
            var u = UnitOf(s, soldier!);
            Assert.True(Exec(s, Mod(u, ItemActions.Mount, KitSlots.Primary, PackId(u, WeaponModIds.Scope))).Ok);
            EndFight(c, s, Outcomes.Victory, "test");
            var after = c.Soldiers.First((x) => x.Id == soldier!.Id);
            Assert.Equal(new[] { WeaponModIds.Scope }, after.Kit!.Primary!.Mods);
            Assert.DoesNotContain(after.Kit.Pack.Items, (p) => p.Gear.Kind == GearKinds.Mod);
        }

        // ---------------------------------------------------------------- nota 3

        private static GameState Shed(int seed) => LaunchAt(NodeKinds.Normal, seed, null, (n) => { n.Site = Places.Shed; n.Seed = seed * 7; }).S;

        [Fact(DisplayName = "nota 3: a shed's shelving is searched one by one, some of it holding something, its floor no longer whole")]
        public void ShedShelvingSearched()
        {
            for (var seed = 1; seed <= 8; seed++)
            {
                var s = Shed(seed);
                var site = Assert.Single(s.Interiors!, (x) => x.Kind == InteriorKinds.Shed);
                var shelves = site.Dressing.Where((d) => d.Kind == SearchPieces.Shelving).Select((d) => new Pos { X = d.X, Y = d.Y, Z = d.Z }).ToList();
                Assert.NotEmpty(shelves);
                Assert.All(shelves, (p) => Assert.Equal(SearchPieces.Shelving, Looting.PieceAt(s, p)));
                var held = shelves.Where((p) => s.Mission.Pieces!.Contains(Grid.NodeOf(s, p))).ToList();
                var standing = shelves.Count((p) => SearchPieces.Standing(s, p, SearchPieces.Shelving));
                var want = Math.Min(standing, Math.Max(Setup.ShelvingHeld[0], Math.Min(Setup.ShelvingHeld[1], standing / Setup.ShelvingShare)));
                Assert.Equal(want, held.Count);
                Assert.All(held, (p) => Assert.Equal(SearchPieces.Shelving, Looting.SearchSpot(s, p)));
                Assert.All(shelves.Except(held), (p) => Assert.Null(Looting.SearchSpot(s, p)));
                // The floor beside them isn't searched whole; the foreman's office and the lockers still are.
                var beside = Grid.Dirs4.Select((d) => new Pos { X = held[0].X + d.X, Y = held[0].Y + d.Y, Z = 0 }).Select((p) => Looting.RoomAt(s, p)).First((r) => r != null)!;
                Assert.True(beside.Pieces);
                var office = site.Rooms.First((r) => r.Use == ShedUses.Office);
                var inOffice = Enumerable.Range(office.X, office.W).SelectMany((x) => Enumerable.Range(office.Y, office.H).Select((y) => Looting.RoomAt(s, new Pos { X = x, Y = y, Z = 0 }))).FirstOrDefault((r) => r != null);
                if (inOffice != null) Assert.False(inOffice.Pieces);
            }
        }

        [Fact(DisplayName = "nota 3: searching a shelf gives what a warehouse keeps, once")]
        public void ShelfSearchedOnce()
        {
            var s = Shed(2);
            var shelf = Grid.PosOf(s, s.Mission.Pieces!.First((n) => Looting.PieceAt(s, Grid.PosOf(s, n)) == SearchPieces.Shelving));
            var u = s.Units.First((x) => x.Team == Teams.Xcom && x.Alive && x.CampaignId != null);
            var spot = Grid.Dirs4.Select((d) => new Pos { X = shelf.X + d.X, Y = shelf.Y + d.Y, Z = 0 }).First((p) => Flights.CanStopAt(s, p) && Grid.UnitAt(s, p) == null);
            u.Pos = spot;
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Search, Tile = shelf });
            Assert.True(r.Ok, r.Error);
            Assert.Single(Of<SearchedEvent>(r.Events!));
            Assert.False(Looting.IsSearchable(s, shelf));
            // Its outcomes: supplies, a magazine, a belt's thing, an improvement or nothing; never a gun, a vest nor a medicine.
            var rng = new Rng(5);
            var seen = new HashSet<string>();
            for (var k = 0; k < 2000; k++)
            {
                var (loot, vest) = Looting.RollPiece(SearchPieces.Shelving, rng, true);
                Assert.Equal(0, vest);
                if (loot == null) { seen.Add("nada"); continue; }
                Assert.Null(loot.Weapon);
                Assert.Null(loot.Medicines);
                if (loot.Supplies > 0) seen.Add("suministros");
                if (loot.Mags > 0) seen.Add("cargador");
                if (loot.Item != null) seen.Add("cinturón");
                if (loot.Mod != null) seen.Add("mejora");
            }
            Assert.Equal(new[] { "cargador", "cinturón", "mejora", "nada", "suministros" }, seen.OrderBy((x) => x, StringComparer.Ordinal));
        }

        // ------------------------------------------------- two players, one with no soldiers

        /// <summary>
        /// Two players at a fight of row 1 with a soldier each as a game begins (Runs.StartSoldiers), slot 0's dead: they watch,
        /// the partner's goes out (N8), none lent to them (half of one, RunRules.HandOver).
        /// </summary>
        private static (CampaignState C, GameState S) OneWithNone(int seed = 2)
        {
            var c = Seats4(Campaign.CreateRunsCampaign(Both, new Rng(seed), 2));
            var run = Start(c);
            // Fallen in a fight before (as ApplyFight leaves them).
            foreach (var x in c.Soldiers.Where((x) => x.Owner == 0)) x.Alive = false;
            run.Squad = c.Soldiers.Where((x) => x.Alive).Select((x) => x.Id).ToList();
            c.Squad = new List<string>(run.Squad);
            Assert.Single(run.Squad);
            var n = RunMap.Choices(run)[0];
            n.Kind = NodeKinds.Normal;
            n.Modifier = null;
            Assert.True(Agree(c, new ChooseNodeCommand { Node = n.Id }).Launch);
            var launched = new Bastion.Net.EngineCampaignRules().LaunchMission(c, new Rng(seed + 100));
            Assert.NotNull(launched);
            return (c, launched!.Value.state);
        }

        [Fact(DisplayName = "29/11: one with no soldiers has no turn: the command never comes to them, the turn never waits on them")]
        public void NoSoldiersNoTurn()
        {
            var (_, s) = OneWithNone();
            var both = new[] { 0, 1 };
            Assert.DoesNotContain(s.Units, (u) => u.Alive && u.Team == Teams.Xcom && u.Owner == 0);
            Assert.False(Rules.Fielded(s, 0));
            Assert.True(Rules.Fielded(s, 1));
            // The fight opens with the command in the hand of the one with soldiers, not in slot 0's.
            Assert.Equal(1, s.Command);
            Assert.False(Rules.MayEndTurn(s, 0, both));
            // A shared unit with its turn left doesn't give them one either.
            var shared = s.Units.First((u) => u.Alive && u.Team == Teams.Xcom && u.Owner == 1);
            shared.Owner = null;
            var sim = new Sim(s, new Rng(1), both);
            Assert.False(sim.HasActions(0));
            Assert.False(sim.Alternates(0));
            shared.Owner = 1;
            // The one with soldiers ends the turn: it ends, nobody waits for slot 0 to be ready.
            var turn = s.Turn;
            var r = Exec(s, new EndTurnCommand { Ready = true }, 1, connected: both);
            Assert.True(r.Ok, r.Error);
            Assert.DoesNotContain(Of<CommandPassedEvent>(r.Events!), (e) => e.To == 0);
            Assert.True(s.Turn > turn || s.ActiveTeam != Teams.Xcom || s.Outcome != null);
            if (s.ActiveTeam == Teams.Xcom && s.Outcome == null) Assert.Equal(1, s.Command);
        }

        [Fact(DisplayName = "29/11: a survivor brought out joins whoever has fewest soldiers, whoever talked to them on a tie")]
        public void SurvivorToTheFewest()
        {
            var c = Two();
            int Of(int p) => c.Soldiers.Count((x) => x.Owner == p && x.Alive);
            Assert.Equal(Of(0), Of(1));
            // A tie: whoever talked to them.
            Assert.Equal(0, Runs.SurvivorOwner(c, 0, null));
            Assert.Equal(1, Runs.SurvivorOwner(c, 1, null));
            // One fewer: theirs, whoever talked.
            c.Soldiers.First((x) => x.Owner == 0 && x.Alive).Alive = false;
            Assert.Equal(0, Runs.SurvivorOwner(c, 1, null));
            Assert.Equal(0, Runs.SurvivorOwner(c, 0, null));
            // None left: theirs too.
            foreach (var x in c.Soldiers.Where((x) => x.Owner == 0)) x.Alive = false;
            Assert.Equal(0, Runs.SurvivorOwner(c, 1, null));
        }

        [Fact(DisplayName = "nota 3: the offices, the police station and the hospital keep their pieces as they were")]
        public void OtherSitesAsBefore()
        {
            var (_, offices) = LaunchAt(NodeKinds.Normal, 4, null, (n) => { n.Site = Places.Offices; n.Seed = 28; });
            Assert.Null(offices.Mission.Pieces);
            Assert.DoesNotContain(SearchPieces.Shed, (k) => SearchPieces.Police.Contains(k) || SearchPieces.Medical.Contains(k) || SearchPieces.Camp.Contains(k));
        }
    }
}

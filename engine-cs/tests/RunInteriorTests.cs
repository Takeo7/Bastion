using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// The offices and the shed only inside (H9, .dev-snapshots/gameplay/runs/H9-INTERIORES.md; Mapgen.OfficesOnly, ShedOnly,
    /// InteriorSite): each the building and the strip at its main way in, closed; every room and La Lata reached; their
    /// rooms by use and their marks as the contract has them; found room by room (the shed's floor at once); what each
    /// gives more; and on the run's map, all the special maps together one fight in five, each where a place like it was.
    /// </summary>
    public class RunInteriorTests
    {
        private static readonly int[] Seeds = { 11, 12, 13, 14, 15, 16 };
        private static readonly string[] Both = { Places.Offices, Places.Shed, Places.Police };

        /// <summary>A run's fight of `kind` launched at `place` on map seed `seed`: the campaign and the mission.</summary>
        public static (CampaignState C, GameState S) At(string place, string kind = NodeKinds.Normal, int seed = 11)
        {
            return LaunchAt(kind, node: (n) =>
            {
                n.Site = place;
                n.Seed = seed;
            });
        }

        private static List<Unit> Squad(GameState s) => s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null).ToList();

        private static HashSet<int> Reached(GameState s) => new HashSet<int>(Paths.ComputeReach(s, Squad(s)[0], 1_000_000, ignore: (_) => true).Cost.Keys);

        // ------------------------------------------------------------------ the maps

        [Fact]
        public void TheBuildingAndItsStripOnly()
        {
            foreach (var place in Both)
            {
                foreach (var seed in Seeds)
                {
                    var (_, s) = At(place, NodeKinds.Normal, seed);
                    Assert.True(s.Mission.Inside);
                    Assert.Equal(place, Places.Of(RunMap.MapOf(new RunNode { Kind = NodeKinds.Normal, Site = place, Seed = seed })!));
                    var (w, h) = place == Places.Shed ? Mapgen.ShedOnlySize : place == Places.Police ? Mapgen.PoliceOnlySize : Mapgen.OfficesOnlySize;
                    Assert.True((s.Width, s.Height) == (w, h) || (s.Width, s.Height) == (h, w), $"{place} {seed}: {s.Width}×{s.Height}");
                    var ground = s.Ground!;
                    // Cuadro 194: round the offices and down the police station's sides, an alley, joined to the strip; not the shed's (one storey).
                    var alley = new HashSet<int>(s.Mission.Alley ?? new List<int>());
                    Assert.Equal(place != Places.Shed, alley.Count > 0);
                    Assert.All(alley, (i) => Assert.True(ground[i] == 3 && s.Tiles[i] == TileKinds.Floor));
                    Assert.All(alley, (i) => Assert.Contains(i, Reached(s)));
                    Assert.DoesNotContain(s.Units, (u) => u.Team == Teams.Alien && u.Pos.Z == 0 && alley.Contains(Grid.TileIndex(s, u.Pos.X, u.Pos.Y)));
                    var strip = Enumerable.Range(0, ground.Count).Where((i) => ground[i] != 2 && ground[i] != 4 && !alley.Contains(i)).ToList();
                    // (The police station's yard behind its back door too.)
                    Assert.InRange(strip.Count, 1, w * (place == Places.Shed ? Mapgen.ShedStrip : place == Places.Police ? Mapgen.PoliceStrip + Mapgen.PoliceYard : Mapgen.OfficesStrip));
                    Assert.All(Enumerable.Range(0, ground.Count).Where((i) => ground[i] == 4), (i) => Assert.False(Grid.IsWalkable(s.Tiles[i])));
                    // Storeys: the offices two or three, the shed one.
                    var top = s.Storeys!.Max();
                    if (place == Places.Shed) Assert.Equal(1, top);
                    else if (place == Places.Police) Assert.InRange(top, 1, 2);
                    else Assert.InRange(top, 2, 3);
                    // The squad and La Lata on the strip, its bus too; the dead all indoors.
                    Assert.All(Squad(s), (u) => Assert.Contains(Grid.TileIndex(s, u.Pos.X, u.Pos.Y), strip));
                    Assert.All(s.Mission.EvacZone, (z) => Assert.Contains((int)z.Y * s.Width + (int)z.X, strip));
                    Assert.NotNull(s.Mission.EvacBus);
                    Assert.Contains(s.Units, (u) => u.Team == Teams.Alien);
                    Assert.All(s.Units.Where((u) => u.Team == Teams.Alien), (u) => Assert.Equal(2, ground[Grid.TileIndex(s, u.Pos.X, u.Pos.Y)]));
                    // Closed: on foot, nowhere but the strip and the inside.
                    var area = s.Width * s.Height;
                    Assert.All(Reached(s), (n) => Assert.True(n >= area || ground[n] != 4, $"{place} {seed}: {Grid.PosOf(s, n)}"));
                }
            }
        }

        [Fact(DisplayName = "0.14.26 › a police station's cells found from the corridor, through the bars (N14)")]
        public void CellsSeenFromTheCorridor()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Police, NodeKinds.Normal, seed);
                var cells = s.Interiors!.Single().Rooms.Where((r) => r.Use == PoliceUses.Cells && r.Z == 0).ToList();
                Assert.NotEmpty(cells);
                // A tile of the corridor two from a cell's bars: walking by, not stopped at them.
                var cell = cells[0];
                var bar = Enumerable.Range(0, s.Width * s.Height).Select((i) => Grid.PosOf(s, i)).First((p) => s.Tiles[p.Y * s.Width + p.X] == TileKinds.Bars
                    && p.X >= cell.X - 1 && p.X <= cell.X + cell.W && p.Y >= cell.Y - 1 && p.Y <= cell.Y + cell.H);
                var away = Grid.Dirs4.Select((d) => new Pos { X = bar.X + 2 * d.X, Y = bar.Y + 2 * d.Y, Z = 0 })
                    .First((p) => Grid.InBounds(s, p.X, p.Y) && !(p.X >= cell.X && p.Y >= cell.Y && p.X < cell.X + cell.W && p.Y < cell.Y + cell.H) && Grid.IsWalkable(s.Tiles[p.Y * s.Width + p.X]));
                var inside = new Pos { X = cell.X, Y = cell.Y, Z = 0 };
                Assert.True(Buildings.Hidden(s, inside), $"{seed}: the cell known from the start");
                Buildings.Discover(s, away, false);
                Assert.False(Buildings.Hidden(s, inside), $"{seed}: the cell behind {bar.X},{bar.Y} not found from {away.X},{away.Y}");
            }
        }

        [Fact]
        public void EveryRoomAndLaLataAreReached()
        {
            foreach (var place in Both)
            {
                foreach (var seed in Seeds)
                {
                    var (_, s) = At(place, NodeKinds.Normal, seed);
                    var reached = Reached(s);
                    var rooms = Buildings.Rooms(s);
                    Assert.True(rooms.Count >= (place == Places.Shed ? 3 : 2), $"{place} {seed}: {rooms.Count} rooms");
                    // A police station's cells are shut: nobody goes in.
                    var cells = s.Interiors!.Single().Rooms.Where((r) => r.Use == PoliceUses.Cells).ToList();
                    bool InCell(int n) => cells.Any((r) => Grid.PosOf(s, n) is var p && p.Z == r.Z && p.X >= r.X && p.Y >= r.Y && p.X < r.X + r.W && p.Y < r.Y + r.H);
                    foreach (var room in rooms.Where((r) => !InCell(r[0]))) Assert.True(room.Any(reached.Contains), $"{place} {seed}: a room out of reach at {Grid.PosOf(s, room[0])}");
                    Assert.All(rooms.Where((r) => InCell(r[0])), (room) => Assert.DoesNotContain(room, reached.Contains));
                    Assert.All(s.Mission.EvacZone, (z) => Assert.Contains((int)z.Y * s.Width + (int)z.X, reached));
                    // Every storey of the offices.
                    var area = s.Width * s.Height;
                    Assert.Equal(Enumerable.Range(0, s.Storeys!.Max()), rooms.Select((r) => r[0] / area).Distinct().OrderBy((z) => z));
                }
            }
        }

        [Fact]
        public void TheirRoomsAndMarksAsTheContractHasThem()
        {
            foreach (var seed in Seeds)
            {
                // The offices: a reception behind the main door, the stairs on every storey but the top one (the flight up
                // stands on the storey below), the uses and marks of the contract only.
                var (_, o) = At(Places.Offices, NodeKinds.Normal, seed);
                var site = o.Interiors!.Single();
                Assert.Equal(InteriorKinds.Offices, site.Kind);
                Assert.All(site.Rooms, (r) => Assert.Contains(r.Use, OfficeUses.All));
                Assert.Contains(site.Rooms, (r) => r.Z == 0 && r.Use == OfficeUses.Reception);
                Assert.Contains(site.Rooms, (r) => r.Use == OfficeUses.Stairs);
                Assert.Contains(site.Rooms, (r) => r.Use == OfficeUses.OpenPlan || r.Use == OfficeUses.Office);
                Assert.All(site.Dressing, (d) => Assert.Contains(d.Kind, OfficeDetailKinds.All));
                Assert.Contains(site.Dressing, (d) => d.Kind == OfficeDetailKinds.Desk || d.Kind == OfficeDetailKinds.MeetingTable);
                // A desk's mark on its desk (the tile covers); a chair's and the papers' on free floor.
                var area = o.Width * o.Height;
                string? KindAt(InteriorDetail d) => d.Z == 0 ? o.Tiles[d.Y * o.Width + d.X] : o.Levels![d.Z - 1].Tiles[d.Y * o.Width + d.X];
                Assert.All(site.Dressing.Where((d) => d.Kind == OfficeDetailKinds.Desk), (d) => Assert.Equal(TileKinds.Low, KindAt(d)));
                Assert.All(site.Dressing.Where((d) => d.Kind == OfficeDetailKinds.DeskChair || d.Kind == OfficeDetailKinds.ScatteredPapers), (d) => Assert.Equal(TileKinds.Floor, KindAt(d)));
                // Inside the building.
                Assert.All(site.Dressing, (d) => Assert.True(d.X >= site.X && d.Y >= site.Y && d.X < site.X + site.W && d.Y < site.Y + site.H));

                // The shed: its floor, loading bay, office and lockers; shelving tall (a `high` tile under it).
                var (_, n) = At(Places.Shed, NodeKinds.Normal, seed);
                var shed = n.Interiors!.Single();
                Assert.Equal(InteriorKinds.Shed, shed.Kind);
                Assert.Equal(new[] { ShedUses.Floor, ShedUses.LoadingBay, ShedUses.Office, ShedUses.Lockers }, shed.Rooms.Select((r) => r.Use));
                Assert.All(shed.Dressing, (d) => Assert.Contains(d.Kind, ShedDetailKinds.All));
                Assert.Contains(shed.Dressing, (d) => d.Kind == ShedDetailKinds.Shelving);
                Assert.All(shed.Dressing.Where((d) => d.Kind == ShedDetailKinds.Shelving), (d) => Assert.Equal(TileKinds.High, n.Tiles[d.Y * n.Width + d.X]));
                Assert.Contains(shed.Dressing, (d) => d.Kind == ShedDetailKinds.LockerRow);
                // The loading bay inside the floor, along the front.
                var floor = shed.Rooms[0];
                var bay = shed.Rooms[1];
                Assert.True(bay.X >= floor.X && bay.Y >= floor.Y && bay.X + bay.W <= floor.X + floor.W && bay.Y + bay.H <= floor.Y + floor.H);
                Assert.Equal(3, Math.Min(bay.W, bay.H));

                // The police station: its rooms, 3–5 cells, the armoury (no box of its own since G19: its furniture is searched); its
                // marks, the counter on its window.
                var (_, c) = At(Places.Police, NodeKinds.Normal, seed);
                var station = c.Interiors!.Single();
                Assert.Equal(InteriorKinds.Police, station.Kind);
                Assert.All(station.Rooms, (r) => Assert.Contains(r.Use, PoliceUses.All));
                foreach (var use in new[] { PoliceUses.Reception, PoliceUses.Office, PoliceUses.Armory, PoliceUses.Evidence, PoliceUses.Interrogation, PoliceUses.Lockers, PoliceUses.Kitchen }) Assert.Contains(station.Rooms, (r) => r.Z == 0 && r.Use == use);
                Assert.InRange(station.Rooms.Count((r) => r.Use == PoliceUses.Cells), 3, 5);
                Assert.All(station.Dressing, (d) => Assert.Contains(d.Kind, PoliceDetailKinds.All));
                foreach (var kind in new[] { PoliceDetailKinds.Counter, PoliceDetailKinds.CellBed, PoliceDetailKinds.CellToilet, PoliceDetailKinds.WeaponRack, PoliceDetailKinds.EvidenceShelf, PoliceDetailKinds.InterrogationTable, PoliceDetailKinds.Bench }) Assert.Contains(station.Dressing, (d) => d.Kind == kind);
                var counter = station.Dressing.Single((d) => d.Kind == PoliceDetailKinds.Counter);
                Assert.Equal(TileKinds.Window, c.Tiles[counter.Y * c.Width + counter.X]);
                var armory = station.Rooms.Single((r) => r.Use == PoliceUses.Armory);
                Assert.DoesNotContain(Enumerable.Range(armory.Y, armory.H).SelectMany((y) => Enumerable.Range(armory.X, armory.W).Select((x) => y * c.Width + x)), (i) => Decor.DecorOf(c.Decor[i])?.Kind == DecorKinds.LootWeapons);
            }
        }

        [Fact]
        public void ThePoliceCellsBehindBars()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Police, NodeKinds.Normal, seed);
                var cells = s.Interiors!.Single().Rooms.Where((r) => r.Use == PoliceUses.Cells).ToList();
                foreach (var cell in cells)
                {
                    // Its front, two tiles of bars onto the corridor; solid walls to the other cells.
                    var ring = Enumerable.Range(cell.X - 1, cell.W + 2).SelectMany((x) => new[] { (x, cell.Y - 1), (x, cell.Y + cell.H) })
                        .Concat(Enumerable.Range(cell.Y, cell.H).SelectMany((y) => new[] { (cell.X - 1, y), (cell.X + cell.W, y) }))
                        .Select((p) => s.Tiles[p.Item2 * s.Width + p.Item1]).ToList();
                    Assert.Equal(2, ring.Count((k) => k == TileKinds.Bars));
                    Assert.Equal(ring.Count - 2, ring.Count((k) => k == TileKinds.Wall));
                    // Its floor (the rest a bed and a toilet), nobody's to walk to.
                    Assert.Contains(Enumerable.Range(cell.Y, cell.H).SelectMany((y) => Enumerable.Range(cell.X, cell.W).Select((x) => s.Tiles[y * s.Width + x])), (k) => k == TileKinds.Floor);
                }
            }
            // Sight and fire through bars, no cover, no way through.
            Assert.False(Grid.IsWalkable(TileKinds.Bars));
            var (_, t) = At(Places.Police);
            var one = t.Interiors!.Single().Rooms.First((r) => r.Use == PoliceUses.Cells);
            var bar = Enumerable.Range(one.X - 1, one.W + 2).SelectMany((x) => Enumerable.Range(one.Y - 1, one.H + 2).Select((y) => new Pos { X = x, Y = y })).First((p) => t.Tiles[p.Y * t.Width + p.X] == TileKinds.Bars);
            Assert.Equal(0, Grid.ObstacleHeight(TileKinds.Bars));
            Assert.False(Grid.BlocksSightAt(t, bar.X, bar.Y, Grid.BodyHeight));
            // In the corridor just before the bars, stopped: the cell is found; nobody in it shows till then.
            var inside = Grid.Dirs4.Select((d) => new Pos { X = bar.X + d.X, Y = bar.Y + d.Y }).First((p) => p.X >= one.X && p.Y >= one.Y && p.X < one.X + one.W && p.Y < one.Y + one.H);
            var before = new Pos { X = 2 * bar.X - inside.X, Y = 2 * bar.Y - inside.Y };
            var z = t.Units.First((x) => x.Team == Teams.Alien);
            z.Pos = Buildings.RoomAt(t, inside) != null ? Grid.PosOf(t, Buildings.RoomAt(t, inside)!.First((n) => t.Tiles[n] == TileKinds.Floor)) : inside;
            var u = t.Units.First((x) => x.Team == Teams.Xcom && x.CampaignId != null);
            u.Pos = new Pos { X = 0, Y = 0 };
            Assert.True(Buildings.Hidden(t, z.Pos, new[] { u.Pos }));
            u.Pos = before;
            Assert.False(Buildings.Hidden(t, z.Pos, new[] { before }));
            u.Facing = Los.FacingTo(u.Pos, z.Pos) ?? u.Facing;
            Assert.True(Los.CanSee(t, u, z));
        }

        [Fact]
        public void ThePoliceStationsWallsAreOneTileThick()
        {
            // Arte, 17/11: a wall two tiles thick the client can't draw. Nowhere four walls in a square, on any storey.
            for (var seed = 1; seed <= 40; seed++)
            {
                var (_, s) = At(Places.Police, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                for (var z = 0; z <= (s.Levels?.Count ?? 0); z++)
                {
                    string? KindAt(int x, int y) => z == 0 ? s.Tiles[y * s.Width + x] : s.Levels![z - 1].Tiles[y * s.Width + x];
                    for (var y = site.Y; y < site.Y + site.H - 1; y++)
                    {
                        for (var x = site.X; x < site.X + site.W - 1; x++)
                        {
                            var thick = new[] { (x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1) }.All((p) => KindAt(p.Item1, p.Item2) == TileKinds.Wall);
                            Assert.False(thick, $"seed {seed}, storey {z}: a thick wall at {x},{y}");
                        }
                    }
                }
            }
        }

        [Fact]
        public void EveryShedMarkTurnsUp()
        {
            // Arte, 17/11: in seeds 1–160 no container, crate nor drum ever came. Over seeds, every kind of the contract.
            var kinds = new HashSet<string>();
            var containers = 0;
            for (var seed = 1; seed <= 30; seed++)
            {
                var (_, s) = At(Places.Shed, NodeKinds.Normal, seed);
                var marks = s.Interiors!.Single().Dressing;
                kinds.UnionWith(marks.Select((d) => d.Kind));
                if (marks.Any((d) => d.Kind == ShedDetailKinds.Container)) containers++;
            }
            Assert.Empty(ShedDetailKinds.All.Except(kinds));
            // A container in most sheds.
            Assert.True(containers >= 25, $"{containers} of 30");
        }

        [Fact]
        public void AMeetingTableIsTwoTiles()
        {
            // Arte, 17/11: Office's meeting tables are 4 m long. One mark over two desks, its length 2, along across its facing.
            var tables = 0;
            for (var seed = 1; seed <= 40; seed++)
            {
                var (_, s) = At(Places.Offices, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                foreach (var d in site.Dressing.Where((x) => x.Kind == OfficeDetailKinds.MeetingTable))
                {
                    tables++;
                    Assert.Equal(2, d.Length);
                    var next = d.Facing % 2 == 0 ? (d.X + 1, d.Y) : (d.X, d.Y + 1);
                    foreach (var (x, y) in new[] { (d.X, d.Y), next })
                    {
                        var i = y * s.Width + x;
                        var code = d.Z == 0 ? s.Decor![i] : s.Levels![d.Z - 1].Decor![i];
                        Assert.Equal(DecorKinds.Desk, Decor.DecorOf(code)?.Kind);
                    }
                    // In the meeting room.
                    Assert.Contains(site.Rooms, (r) => r.Use == OfficeUses.Meeting && r.Z == d.Z && d.X >= r.X && d.Y >= r.Y && d.X < r.X + r.W && d.Y < r.Y + r.H);
                }
                // Every meeting room has its table.
                foreach (var r in site.Rooms.Where((x) => x.Use == OfficeUses.Meeting)) Assert.Contains(site.Dressing, (x) => x.Kind == OfficeDetailKinds.MeetingTable && x.Z == r.Z && x.X >= r.X && x.Y >= r.Y && x.X < r.X + r.W && x.Y < r.Y + r.H);
            }
            Assert.True(tables > 0);
        }

        // -------------------------------------------------------------- room by room

        [Fact]
        public void TheShedsFloorIsFoundAtOnceItsRoomsNot()
        {
            var (_, s) = At(Places.Shed);
            var site = s.Interiors!.Single();
            var floor = site.Rooms.Single((r) => r.Use == ShedUses.Floor);
            var office = site.Rooms.Single((r) => r.Use == ShedUses.Office);
            var u = Squad(s)[0];
            // In through the dock: the whole floor, at once.
            var inside = Buildings.Rooms(s).OrderByDescending((r) => r.Count).First();
            u.Pos = Grid.PosOf(s, inside[0]);
            Buildings.Discover(s, u.Pos, true);
            Assert.Equal(inside.OrderBy((n) => n), s.Discovered!.OrderBy((n) => n));
            Assert.True(inside.Count >= floor.W * floor.H / 2, $"{inside.Count} of {floor.W * floor.H}");
            // Not the office: one of the dead in it stays hidden.
            var z = s.Units.First((x) => x.Team == Teams.Alien);
            z.Pos = new Pos { X = office.X + 1, Y = office.Y + 1, Z = 0 };
            Assert.True(Buildings.Hidden(s, z.Pos, new[] { u.Pos }));
            // Nor anyone on the floor.
            z.Pos = Grid.PosOf(s, inside[inside.Count / 2]);
            Assert.False(Buildings.Hidden(s, z.Pos, new[] { u.Pos }));
        }

        [Fact]
        public void TheOfficesAreFoundRoomByRoom()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Offices, NodeKinds.Normal, seed);
                var reception = s.Interiors!.Single().Rooms.First((r) => r.Use == OfficeUses.Reception);
                var u = Squad(s)[0];
                u.Pos = new Pos { X = reception.X + reception.W / 2, Y = reception.Y + reception.H / 2, Z = 0 };
                var room = Buildings.RoomAt(s, u.Pos);
                if (room == null) continue;
                Buildings.Discover(s, u.Pos, true);
                Assert.Equal(room.OrderBy((n) => n), s.Discovered!.OrderBy((n) => n));
                // Upstairs, none of it.
                var area = s.Width * s.Height;
                Assert.DoesNotContain(s.Discovered, (n) => n >= area);
                var up = Buildings.Rooms(s).First((r) => r[0] >= area);
                Assert.True(Buildings.Hidden(s, Grid.PosOf(s, up[0]), new[] { u.Pos }));
                return;
            }
            Assert.Fail("no reception to stand in");
        }

        [Fact]
        public void TheDeadUpTheOffices()
        {
            var up = 0;
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Offices, NodeKinds.Normal, seed);
                var dead = s.Units.Where((u) => u.Team == Teams.Alien).ToList();
                up += dead.Count((u) => u.Pos.Z > 0);
                Assert.All(dead.Where((u) => u.Pos.Z > 0), (u) => Assert.True(Flights.CanStopAt(s, u.Pos)));
            }
            Assert.True(up > 0);
        }

        // ------------------------------------------------------------------ the plaza

        [Fact]
        public void ThePlazaItsSquareAndItsShops()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Plaza, NodeKinds.Normal, seed);
                // Out of doors: not one building, found as any town is.
                Assert.Null(s.Mission.Inside);
                Assert.Equal((Mapgen.PlazaSize, Mapgen.PlazaSize), (s.Width, s.Height));
                Assert.Equal(1, s.Storeys!.Max());
                var site = s.Interiors!.Single();
                Assert.Equal(InteriorKinds.Plaza, site.Kind);
                // Nine shops, one the cinema, a pharmacy among them, each its own use.
                Assert.Equal(9, site.Rooms.Count);
                Assert.All(site.Rooms, (r) => Assert.Contains(r.Use, ShopUses.All));
                Assert.Equal(1, site.Rooms.Count((r) => r.Use == ShopUses.Cinema));
                Assert.Contains(site.Rooms, (r) => r.Use == ShopUses.Pharmacy);
                Assert.Equal(site.Rooms.Count, site.Rooms.Select((r) => r.Use).Distinct().Count());
                Assert.True(site.Rooms.Single((r) => r.Use == ShopUses.Cinema).W * site.Rooms.Single((r) => r.Use == ShopUses.Cinema).H > site.Rooms.Where((r) => r.Use != ShopUses.Cinema).Max((r) => r.W * r.H));
                // Each front all glass but its double door: windows, some broken.
                foreach (var r in site.Rooms)
                {
                    var ring = Enumerable.Range(r.X - 1, r.W + 2).SelectMany((x) => new[] { (x, r.Y - 1), (x, r.Y + r.H) })
                        .Concat(Enumerable.Range(r.Y, r.H).SelectMany((y) => new[] { (r.X - 1, y), (r.X + r.W, y) }))
                        .Select((p) => s.Tiles[p.Item2 * s.Width + p.Item1]).ToList();
                    Assert.Equal(2, ring.Count((k) => k == TileKinds.Door));
                    Assert.True(ring.Count((k) => Grid.IsWindow(k)) >= 2, $"seed {seed}: {r.Use}");
                }
                Assert.Contains(s.Tiles, (k) => k == TileKinds.WindowBroken);
                // Its marks, those of the contract; an awning and a sign for each shop.
                Assert.All(site.Dressing, (d) => Assert.Contains(d.Kind, PlazaDetailKinds.All));
                Assert.Equal(9, site.Dressing.Count((d) => d.Kind == PlazaDetailKinds.ShopSign));
                Assert.Contains(site.Dressing, (d) => d.Kind == PlazaDetailKinds.Planter);
                Assert.Contains(site.Dressing, (d) => d.Kind == PlazaDetailKinds.Popcorn);
                // La Lata where the squad comes in (N19; before, on the access street at its other end); every shop and La Lata
                // reached, nothing out of play.
                var reached = Reached(s);
                var ground = s.Ground!;
                Assert.All(reached.Where((n) => n < s.Width * s.Height), (n) => Assert.NotEqual(4, ground[n]));
                Assert.All(site.Rooms, (r) => Assert.Contains(Enumerable.Range(r.Y, r.H).SelectMany((y) => Enumerable.Range(r.X, r.W).Select((x) => y * s.Width + x)), reached.Contains));
                Assert.All(s.Mission.EvacZone, (z) => Assert.Contains((int)z.Y * s.Width + (int)z.X, reached));
                Assert.NotNull(s.Mission.EvacBus);
                Assert.InRange(RunNearEvacTests.Walk(s), 0, Mapgen.EntryWalk[1] + 6);
            }
        }

        [Fact]
        public void APlazasShopsHoldOnlyWhatTheirUseNeeds()
        {
            // Arte, 17/11: a town shop's furniture was left in the plaza's (cafe tables in the toy shop and the cinema, a reading
            // table in the empty one, drinks fridges in clothes and electronics), and a closed window's boards against a wall.
            foreach (var seed in Seeds.Concat(new[] { 1, 2, 3, 4, 5 }))
            {
                var (_, s) = At(Places.Plaza, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                foreach (var shop in site.Rooms)
                {
                    var allowed = shop.Use == ShopUses.Empty ? new string[0]
                        : shop.Use == ShopUses.Cinema ? new[] { DecorKinds.Counter }
                        : shop.Use == ShopUses.Cafe ? new[] { DecorKinds.Counter, DecorKinds.CafeTable }
                        : shop.Use == ShopUses.Pharmacy ? new[] { DecorKinds.Counter, DecorKinds.MedicalShelf }
                        : new[] { DecorKinds.Counter, DecorKinds.Shelf };
                    for (var y = shop.Y; y < shop.Y + shop.H; y++)
                    {
                        for (var x = shop.X; x < shop.X + shop.W; x++)
                        {
                            var i = y * s.Width + x;
                            var kind = Decor.DecorOf(s.Decor![i])?.Kind;
                            if (s.Tiles[i] == TileKinds.Floor) Assert.True(kind == null, $"seed {seed}, {shop.Use}: {kind} on the floor at {x},{y}");
                            // (And the loot boxes, laid after: what is searched, not furniture; and the toy shop's and the lobby's
                            // own pieces, no decor but their marks.)
                            else Assert.True(allowed.Contains(kind) || Looting.LootBoxes.Contains(kind) || (kind == null && site.Dressing.Any((d) => (d.X, d.Y) == (x, y) && Pieces.Contains(d.Kind))), $"seed {seed}, {shop.Use}: {s.Tiles[i]} {kind} at {x},{y}");
                        }
                    }
                    // A shop that sells has its counter or its shelves still: what its marks stand on.
                    if (shop.Use != ShopUses.Empty) Assert.Contains(site.Dressing, (d) => d.X >= shop.X && d.Y >= shop.Y && d.X < shop.X + shop.W && d.Y < shop.Y + shop.H && s.Tiles[d.Y * s.Width + d.X] != TileKinds.Floor);
                }
                // No boards anywhere in the shops: none left against a closed window's wall.
                Assert.DoesNotContain(site.Rooms.SelectMany((r) => Enumerable.Range(r.Y, r.H).SelectMany((y) => Enumerable.Range(r.X, r.W).Select((x) => y * s.Width + x))), (i) => Decor.DecorOf(s.Decor![i])?.Kind == DecorKinds.WindowBarricade);
            }
        }

        private static readonly string[] Pieces = { PlazaDetailKinds.ToyShelf, PlazaDetailKinds.ToyBin, PlazaDetailKinds.LobbyBench, PlazaDetailKinds.TicketBooth };

        [Fact]
        public void TheToyShopAndTheLobbyFurnished()
        {
            // Producto, 17/11 (Arte's names): the toy shop two or three of toyShelf (against a wall, high) and toyBin (on the
            // floor, low), one of each at least; the cinema's lobby one or two lobbyBench (low) and a ticketBooth against a
            // wall (high). Each on its own tile of cover, with no decor; the shop's floor all of a piece from inside its door.
            foreach (var seed in Seeds.Concat(new[] { 1, 2, 3, 4, 5 }))
            {
                var (_, s) = At(Places.Plaza, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                foreach (var use in new[] { ShopUses.Toys, ShopUses.Cinema })
                {
                    var room = site.Rooms.Single((r) => r.Use == use);
                    bool In(int x, int y) => x >= room.X && y >= room.Y && x < room.X + room.W && y < room.Y + room.H;
                    var mine = site.Dressing.Where((d) => In(d.X, d.Y) && Pieces.Contains(d.Kind)).ToList();
                    if (use == ShopUses.Toys)
                    {
                        Assert.InRange(mine.Count, 2, 3);
                        Assert.Contains(mine, (d) => d.Kind == PlazaDetailKinds.ToyShelf);
                        Assert.Contains(mine, (d) => d.Kind == PlazaDetailKinds.ToyBin);
                    }
                    else
                    {
                        Assert.InRange(mine.Count((d) => d.Kind == PlazaDetailKinds.LobbyBench), 1, 2);
                        Assert.Single(mine, (d) => d.Kind == PlazaDetailKinds.TicketBooth);
                    }
                    Assert.All(mine, (d) => Assert.Contains(d.Kind, use == ShopUses.Toys ? new[] { PlazaDetailKinds.ToyShelf, PlazaDetailKinds.ToyBin } : new[] { PlazaDetailKinds.LobbyBench, PlazaDetailKinds.TicketBooth }));
                    foreach (var d in mine)
                    {
                        var i = d.Y * s.Width + d.X;
                        var high = d.Kind == PlazaDetailKinds.ToyShelf || d.Kind == PlazaDetailKinds.TicketBooth;
                        Assert.Equal(high ? TileKinds.High : TileKinds.Low, s.Tiles[i]);
                        Assert.Equal(0, s.Decor![i]);
                        // Against a wall, its back to it.
                        if (high) Assert.Equal(TileKinds.Wall, s.Tiles[(d.Y - Grid.Dirs4[d.Facing].Y) * s.Width + d.X - Grid.Dirs4[d.Facing].X]);
                        Assert.Single(site.Dressing, (x) => (x.X, x.Y) == (d.X, d.Y));
                    }
                    // A free way: every floor tile of the shop joined to the others.
                    var floor = Enumerable.Range(room.Y, room.H).SelectMany((y) => Enumerable.Range(room.X, room.W).Select((x) => (X: x, Y: y))).Where((p) => s.Tiles[p.Y * s.Width + p.X] == TileKinds.Floor).ToList();
                    var seen = new HashSet<(int, int)> { (floor[0].X, floor[0].Y) };
                    var todo = new Queue<(int X, int Y)>(new[] { floor[0] });
                    while (todo.Count > 0)
                    {
                        var q = todo.Dequeue();
                        foreach (var dd in Grid.Dirs4)
                        {
                            var n = (q.X + dd.X, q.Y + dd.Y);
                            if (In(n.Item1, n.Item2) && s.Tiles[n.Item2 * s.Width + n.Item1] == TileKinds.Floor && seen.Add(n)) todo.Enqueue(n);
                        }
                    }
                    Assert.Equal(floor.Count, seen.Count);
                }
            }
        }

        [Fact]
        public void APlazaTakesATravesia()
        {
            // Out of doors: a Travesía and a Sabotaje may go there (H9), and only there, of the special maps.
            var crossing = new RunNode { Kind = NodeKinds.Crossing, Site = Places.Town, Seed = 5 };
            Assert.Equal(Places.Plaza, RunMap.SpecialFor(crossing));
            var (_, s) = At(Places.Plaza, NodeKinds.Crossing, 11);
            Assert.NotNull(s.Mission.HordeSide);
            Assert.True(RunNearEvacTests.Walk(s) > 0);
        }

        [Fact]
        public void APlazasSabotageHasAPatrolCarsSiren()
        {
            // A sabotage (its place a factory) may go to the plaza; its alarm, a patrol car's (Lore, 17/11), a factory's elsewhere.
            Assert.Equal(Places.Plaza, RunMap.SpecialFor(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Factory, Seed = 10 }));
            Assert.Equal(Alarms.Police, Runs.AlarmOf(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Plaza }));
            Assert.Equal(Alarms.Factory, Runs.AlarmOf(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Factory }));
            Assert.Equal(Lore.StageLine(NodeKinds.Sabotage, alarm: Alarms.Police), Runs.StageLine(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Plaza }));
            var (_, s) = LaunchAt(NodeKinds.Sabotage, node: (n) =>
            {
                n.Site = Places.Plaza;
                n.Seed = 11;
            });
            Assert.Equal(MissionKinds.Sabotage, s.Mission.Kind);
            Assert.Contains(s.Decor!, (d) => Decor.DecorOf(d)?.Kind == DecorKinds.SirenCar);
        }

        // ---------------------------------------------------------------- the camping

        [Fact]
        public void TheCampingItsClearing()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                Assert.Null(s.Mission.Inside);
                Assert.Equal((Mapgen.CampingSize, Mapgen.CampingSize), (s.Width, s.Height));
                var site = s.Interiors!.Single();
                Assert.Equal(InteriorKinds.Camping, site.Kind);
                Assert.All(site.Rooms, (r) => Assert.Contains(r.Use, CampUses.All));
                Assert.Equal(1, site.Rooms.Count((r) => r.Use == CampUses.Military));
                Assert.Equal(1, site.Rooms.Count((r) => r.Use == CampUses.FirePit));
                Assert.InRange(site.Rooms.Count((r) => r.Use == CampUses.Trailer), 3, 5);
                Assert.True(site.Rooms.Count((r) => r.Use == CampUses.Pitch) >= 2, $"seed {seed}");
                Assert.All(site.Dressing, (d) => Assert.Contains(d.Kind, CampDetailKinds.All));
                Assert.Equal(site.Rooms.Count((r) => r.Use == CampUses.Trailer), site.Dressing.Count((d) => d.Kind == CampDetailKinds.Trailer));
                Assert.Equal(2, site.Dressing.Count((d) => d.Kind == CampDetailKinds.TentMilitary));
                Assert.Contains(site.Dressing, (d) => d.Kind == CampDetailKinds.TentDome || d.Kind == CampDetailKinds.TentLong);
                // A caravan is a building: inside it, a room one goes into by its door.
                var ground = s.Ground!;
                Assert.All(site.Rooms.Where((r) => r.Use == CampUses.Trailer), (r) => Assert.Equal(2, ground[(r.Y + 1) * s.Width + r.X]));
                // The pines round it; every part, La Lata and the caravans' rooms reached.
                Assert.True(s.Tiles.Count((k) => k == TileKinds.High) > s.Width * s.Height / 3);
                var reached = Reached(s);
                Assert.All(site.Rooms.Where((r) => r.Use != CampUses.Toilets), (r) => Assert.Contains(Enumerable.Range(r.Y, r.H).SelectMany((y) => Enumerable.Range(r.X, r.W).Select((x) => y * s.Width + x)), reached.Contains));
                Assert.All(s.Mission.EvacZone, (z) => Assert.Contains((int)z.Y * s.Width + (int)z.X, reached));
                Assert.NotNull(s.Mission.EvacBus);
                Assert.InRange(RunNearEvacTests.Walk(s), 0, Mapgen.EntryWalk[1] + 6);
            }
        }

        [Fact]
        public void ACampingsSabotageHasAnAmbulanceInItsQuarantine()
        {
            Assert.Equal(Places.Camping, RunMap.SpecialFor(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Factory, Seed = 5 }));
            Assert.Equal(Places.Camping, RunMap.SpecialFor(new RunNode { Kind = NodeKinds.Crossing, Site = Places.Country, Seed = 5 }));
            Assert.Equal(Alarms.Ambulance, Runs.AlarmOf(new RunNode { Kind = NodeKinds.Sabotage, Site = Places.Camping }));
            foreach (var seed in Seeds)
            {
                var (_, s) = LaunchAt(NodeKinds.Sabotage, node: (n) =>
                {
                    n.Site = Places.Camping;
                    n.Seed = seed;
                });
                Assert.Equal(MissionKinds.Sabotage, s.Mission.Kind);
                var zone = s.Interiors!.Single().Rooms.Single((r) => r.Use == CampUses.Military);
                // The siren to cut: its relay on its spot.
                var spot = s.Units.Single((u) => u.Id == "relay").Pos;
                Assert.True(spot.X >= zone.X && spot.Y >= zone.Y && spot.X < zone.X + zone.W && spot.Y < zone.Y + zone.H, $"seed {seed}: {spot.X},{spot.Y}");
                Assert.Contains(s.Decor!, (d) => Decor.DecorOf(d)?.Kind == DecorKinds.SirenCar);
            }
        }

        // ------------------------------------------------------------------ balance

        /// <summary>The dead at the start to the 100 tiles one reaches on foot (Networking's measure, R1).</summary>
        public static double Density(GameState s)
        {
            var u = s.Units.First((x) => x.Team == Teams.Xcom && x.CampaignId != null);
            var walk = Paths.ComputeReach(s, u, 1_000_000, ignore: (_) => true).Cost.Count;
            return 100.0 * s.Units.Count((x) => x.Team == Teams.Alien && x.Alive) / walk;
        }

        [Fact]
        public void ThePlazaAsDenseAsACityTheCampingAsATown()
        {
            // Networking, R1 (17/11): half a city's dead on a quarter of its ground; now by the ground (Places.WalkShare).
            double Mean(string site, int[] seeds, int difficulty) => seeds.Average((seed) => Density(LaunchAt(NodeKinds.Normal, node: (n) =>
            {
                n.Site = site;
                n.Seed = seed;
                n.Difficulty = difficulty;
            }).S));
            foreach (var d in new[] { 1, 2, 3 })
            {
                var plaza = Mean(Places.Plaza, new[] { 11, 12, 13, 14 }, d);
                var city = Mean(Places.City, new[] { 3, 4, 5, 9 }, d);
                var camping = Mean(Places.Camping, new[] { 11, 12, 13, 14 }, d);
                var town = Mean(Places.Town, new[] { 0, 1, 2, 6 }, d);
                Assert.InRange(plaza / city, 0.8, 1.2);
                Assert.InRange(camping / town, 0.75, 1.25);
            }
        }

        /// <summary>Steps on foot from La Lata to the nearest tile beside the Guarida's box (on the ground, every way); -1 if none.</summary>
        private static int ToTheBox(GameState s)
        {
            var box = s.Mission.Lair!;
            var steps = Enumerable.Repeat(-1, s.Width * s.Height).ToArray();
            var queue = new Queue<int>();
            foreach (var z in s.Mission.EvacZone)
            {
                var i = (int)z.Y * s.Width + (int)z.X;
                if (steps[i] >= 0) continue;
                steps[i] = 0;
                queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                int x = i % s.Width, y = i / s.Width;
                if (Math.Max(Math.Abs(x - box.X), Math.Abs(y - box.Y)) == 1) return steps[i];
                foreach (var d in Grid.Dirs8)
                {
                    if (Paths.StepCost(s, x, y, d.X, d.Y) == null) continue;
                    var j = (y + d.Y) * s.Width + x + d.X;
                    if (steps[j] >= 0) continue;
                    steps[j] = steps[i] + 1;
                    queue.Enqueue(j);
                }
            }
            return -1;
        }

        [Fact]
        public void AGuaridasBoxAtMidDistanceFromLaLata()
        {
            // Networking, R2 (17/11): at the far end, the box was opened and the squad never got back. Now some 15–25 on foot
            // from La Lata, still in a room.
            var walks = new List<int>();
            foreach (var site in new[] { Places.Town, Places.City, Places.Estate, Places.Factory, Places.Roadside, Places.Country, Places.Hospital, Places.Offices, Places.Shed, Places.Police })
            {
                foreach (var seed in new[] { 11, 12, 13 })
                {
                    var (_, s) = At(site, NodeKinds.Elite, seed);
                    var box = s.Mission.Lair!;
                    Assert.Equal(2, s.Ground![Grid.TileIndex(s, box.X, box.Y)]);
                    var w = ToTheBox(s);
                    Assert.True(w > 0, $"{site} {seed}: the box out of reach");
                    walks.Add(w);
                }
            }
            Assert.True(walks.Count((w) => w >= Setup.LairWalk[0] - 4 && w <= Setup.LairWalk[1] + 6) >= walks.Count * 3 / 4, string.Join(", ", walks));
        }

        [Fact]
        public void OnlyTheCagedInACell()
        {
            // Arturo, 17/11: the cells hold dead again, the caged, in every node (a Limpieza too); awake from the start. Nobody
            // else in a cell (the lone dead, Networking's seed 4), nor the waves.
            var caged = 0;
            foreach (var kind in new[] { NodeKinds.Elimination, NodeKinds.Normal, NodeKinds.Hold, NodeKinds.Stealth, NodeKinds.Elite })
            {
                for (var seed = 1; seed <= 12; seed++)
                {
                    var (_, s) = At(Places.Police, kind, seed);
                    var cells = s.Interiors!.Single().Rooms.Where((r) => r.Use == PoliceUses.Cells).ToList();
                    bool InCell(Pos p) => cells.Any((r) => p.Z == r.Z && p.X >= r.X && p.Y >= r.Y && p.X < r.X + r.W && p.Y < r.Y + r.H);
                    var inCells = s.Units.Where((u) => u.Team == Teams.Alien && InCell(u.Pos)).ToList();
                    Assert.NotEmpty(inCells);
                    Assert.All(inCells, (u) => Assert.True(u.Caged));
                    Assert.All(inCells, (u) => Assert.True(s.Pods.Single((p) => p.Id == u.PodId).Active));
                    Assert.All(s.Units.Where((u) => u.Caged == true), (u) => Assert.True(InCell(u.Pos)));
                    caged += inCells.Count;
                    var sim = Step2Helpers.NewSim(s);
                    sim.CallHorde(1);
                    foreach (var r in s.Mission.Reinforcements) r.Turn = Math.Min(r.Turn, 1);
                    sim.LandReinforcements(1);
                    Assert.All(s.Units.Where((u) => u.Team == Teams.Alien && InCell(u.Pos)), (u) => Assert.True(u.Caged));
                }
            }
            Assert.True(caged > 60);
        }

        /// <summary>A police station with a caged one: the state, it, a soldier and the tile across its bars the soldier goes to.</summary>
        private static (GameState S, Unit Caged, Unit Soldier, Pos Across) Cage(string kind = NodeKinds.Normal, int seed = 3)
        {
            var (_, s) = At(Places.Police, kind, seed);
            var caged = s.Units.First((u) => u.Caged == true);
            var reach = Rules.CagedReach(s, caged);
            Assert.NotEmpty(reach);
            var across = reach.Last();
            var soldier = Squad(s)[0];
            var there = Grid.UnitAt(s, across);
            if (there != null && there != soldier) there.Pos = soldier.Pos;
            soldier.Pos = across;
            return (s, caged, soldier, across);
        }

        [Fact]
        public void ACagedOneComesToTheBars()
        {
            var (s, caged, soldier, across) = Cage();
            // At the back of its cell to begin with, out of anyone's reach.
            Assert.DoesNotContain(Rules.CagedFront(s, caged), (p) => Grid.SamePos(p, caged.Pos) && Aim.AcrossBars(s, p, across));
            // The squad heard (or seen through the bars): to the bars, across from the soldier, and a bite.
            caged.Heard = across;
            caged.Ap = 2;
            var sim = Step2Helpers.NewSim(s);
            Ai.TakeAlienTurn(sim, caged);
            Assert.True(Aim.AcrossBars(s, caged.Pos, soldier.Pos), $"{caged.Pos.X},{caged.Pos.Y} / {across.X},{across.Y}");
            Assert.Contains(sim.Events.OfType<AbilityUsedEvent>(), (e) => e.Unit == caged.Id && e.Ability == AbilityIds.Claw);
            // What a bot fears of it: only the tiles across its bars.
            Assert.All(Rules.CagedReach(s, caged), (q) => Assert.Contains(Rules.CagedFront(s, caged), (p) => Aim.AcrossBars(s, p, q)));
            Assert.Empty(Rules.CagedReach(s, soldier));
            // Perceiving nobody, to its bars all the same.
            var (t, alone, mate, _) = Cage(NodeKinds.Normal, 5);
            mate.Pos = new Pos { X = 0, Y = 0 };
            alone.Heard = null;
            alone.Ap = 2;
            Ai.TakeAlienTurn(Step2Helpers.NewSim(t), alone);
            Assert.Contains(Rules.CagedFront(t, alone), (p) => Grid.SamePos(p, alone.Pos));
        }

        [Fact]
        public void MeleeThroughTheBarsBothWays()
        {
            var (s, caged, soldier, across) = Cage();
            caged.Heard = across;
            Ai.TakeAlienTurn(Step2Helpers.NewSim(s), caged);
            Assert.True(Aim.InMeleeReach(s, caged.Pos, soldier.Pos));
            Assert.True(Aim.InMeleeReach(s, soldier.Pos, caged.Pos));
            // Still no way through.
            Assert.Null(Paths.StepCost(s, soldier.Pos.X, soldier.Pos.Y, Math.Sign(caged.Pos.X - soldier.Pos.X), Math.Sign(caged.Pos.Y - soldier.Pos.Y)));
            // The soldier's knife through the bars.
            soldier.Ap = 2;
            s.Command = 0;
            s.ActiveUnit = null;
            var r = Step2Helpers.Exec(s, Step2Helpers.Ability(soldier.Id, AbilityIds.Slash, caged.Id));
            Assert.True(r.Ok, r.Error);
            Assert.Contains(r.Events!.OfType<AbilityUsedEvent>(), (e) => e.Unit == soldier.Id && e.Ability == AbilityIds.Slash);
        }

        [Fact]
        public void TakedownThroughTheBarsWhenAllowed()
        {
            var (s, caged, soldier, across) = Cage();
            caged.Heard = across;
            Ai.TakeAlienTurn(Step2Helpers.NewSim(s), caged);
            // Awake, as the caged are: no.
            Assert.Equal("Ya está alerta.", Abilities.TakedownRefusal(s, soldier, caged));
            // Unaware and its back to the bars: yes, through them; facing them: no.
            s.Pods.Single((p) => p.Id == caged.PodId).Active = false;
            caged.Heard = null;
            caged.Facing = Los.FacingTo(soldier.Pos, caged.Pos) ?? caged.Facing;
            Assert.Null(Abilities.TakedownRefusal(s, soldier, caged));
            caged.Facing = Los.FacingTo(caged.Pos, soldier.Pos) ?? caged.Facing;
            Assert.NotNull(Abilities.TakedownRefusal(s, soldier, caged));
        }

        [Fact]
        public void APoliceLimpiezaWithKnivesIsWon()
        {
            // Networking, R1: a Limpieza with one of the dead in a cell never ended. Now it comes to its bars and dies there.
            var (_, s) = At(Places.Police, NodeKinds.Elimination, 4);
            Assert.Equal(MissionKinds.Elimination, s.Mission.Kind);
            var caged = s.Units.Where((u) => u.Caged == true).ToList();
            Assert.NotEmpty(caged);
            var sim = Step2Helpers.NewSim(s);
            foreach (var z in s.Units.Where((u) => u.Team == Teams.Alien && u.Alive && u.Caged != true).ToList()) sim.Damage(z, 99, 0);
            Assert.Null(s.Outcome);
            var soldier = Squad(s)[0];
            Assert.Equal(FoundWeaponIds.Knife, soldier.Kit?.Melee?.Type);
            foreach (var z in caged)
            {
                var across = Rules.CagedReach(s, z).First((q) => Grid.UnitAt(s, q) == null || Grid.UnitAt(s, q) == soldier);
                soldier.Pos = across;
                // (Its bite tells: the soldier, whole for each of them.)
                soldier.Hp = soldier.MaxHp;
                z.Heard = across;
                z.Ap = 2;
                Ai.TakeAlienTurn(Step2Helpers.NewSim(s), z);
                Assert.True(Aim.AcrossBars(s, z.Pos, soldier.Pos));
                for (var blow = 0; blow < 40 && z.Alive; blow++)
                {
                    soldier.Ap = 2;
                    soldier.Hp = Math.Max(soldier.Hp, 1);
                    s.Command = 0;
                    s.ActiveUnit = null;
                    var r = Step2Helpers.Exec(s, Step2Helpers.Ability(soldier.Id, AbilityIds.Slash, z.Id), seed: blow + 1);
                    Assert.True(r.Ok, r.Error);
                }
                Assert.False(z.Alive);
            }
            Assert.Equal(Outcomes.Victory, s.Outcome);
        }

        [Fact]
        public void TheCaravansAsTheirModels()
        {
            // Arte, 17/11: counted along the room from the end nearest the door. A room of 6: on the door's side a window at 0,
            // the door at 1, a window at 3, the rest wall; its other side wall; the end by the door wall, the far end windows.
            // A room of 7: window 0, door 1, window 6; its other side wall; both ends windows.
            var seen = new HashSet<int>();
            for (var seed = 1; seed <= 20; seed++)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                string KindAt(int x, int y) => s.Tiles[y * s.Width + x];
                // Three to five of them still (away from La Lata), and three pitches at least.
                Assert.InRange(s.Interiors!.Single().Rooms.Count((r) => r.Use == CampUses.Trailer), 3, 5);
                Assert.True(s.Interiors!.Single().Rooms.Count((r) => r.Use == CampUses.Pitch) >= 3, $"seed {seed}");
                foreach (var r in s.Interiors!.Single().Rooms.Where((x) => x.Use == CampUses.Trailer))
                {
                    var alongX = r.W > r.H;
                    var len = Math.Max(r.W, r.H);
                    seen.Add(len);
                    // The two long sides and the two ends, outside the room, as lists from one end to the other.
                    List<string> Side(int k) => Enumerable.Range(0, len).Select((i) => alongX ? KindAt(r.X + i, k == 0 ? r.Y - 1 : r.Y + r.H) : KindAt(k == 0 ? r.X - 1 : r.X + r.W, r.Y + i)).ToList();
                    List<string> End(int k) => Enumerable.Range(0, 2).Select((j) => alongX ? KindAt(k == 0 ? r.X - 1 : r.X + r.W, r.Y + j) : KindAt(r.X + j, k == 0 ? r.Y - 1 : r.Y + r.H)).ToList();
                    var sides = new[] { Side(0), Side(1) };
                    var doorSide = sides.Single((x) => x.Contains(TileKinds.Door));
                    var other = sides.Single((x) => !x.Contains(TileKinds.Door));
                    // From the end nearest the door: the door at 1.
                    var near = doorSide.IndexOf(TileKinds.Door) == 1 ? 0 : 1;
                    var line = near == 0 ? doorSide : Enumerable.Reverse(doorSide).ToList();
                    Assert.Equal(TileKinds.Door, line[1]);
                    var windows = len == 6 ? new[] { 0, 3 } : new[] { 0, 6 };
                    for (var i = 0; i < len; i++) if (i != 1) Assert.Equal(windows.Contains(i) ? TileKinds.Window : TileKinds.Wall, line[i]);
                    Assert.All(other, (k) => Assert.Equal(TileKinds.Wall, k));
                    Assert.All(End(near), (k) => Assert.Equal(len == 7 ? TileKinds.Window : TileKinds.Wall, k));
                    Assert.All(End(1 - near), (k) => Assert.Equal(TileKinds.Window, k));
                }
            }
            Assert.Equal(new[] { 6, 7 }, seen.OrderBy((x) => x));
        }

        /// <summary>
        /// A caravan's room in the map's frame, as Arte counts it: (i, side) to its tile, i along the room from the end nearest
        /// the door, side 0 the door's long side and side 1 the other; and its length.
        /// </summary>
        private static (Func<int, int, (int X, int Y)> Tile, int Len) TrailerFrame(GameState s, InteriorRoom r)
        {
            string KindAt(int x, int y) => s.Tiles[y * s.Width + x];
            var alongX = r.W > r.H;
            var len = Math.Max(r.W, r.H);
            // The door's long side: the one with the door in the wall outside it.
            bool DoorOn(int k) => Enumerable.Range(0, len).Any((i) => (alongX ? KindAt(r.X + i, k == 0 ? r.Y - 1 : r.Y + r.H) : KindAt(k == 0 ? r.X - 1 : r.X + r.W, r.Y + i)) == TileKinds.Door);
            var doorSide = DoorOn(0) ? 0 : 1;
            var door = Enumerable.Range(0, len).First((i) => (alongX ? KindAt(r.X + i, doorSide == 0 ? r.Y - 1 : r.Y + r.H) : KindAt(doorSide == 0 ? r.X - 1 : r.X + r.W, r.Y + i)) == TileKinds.Door);
            int Along(int i) => door == 1 ? i : len - 1 - i;
            int Across(int side) => (side == 0) == (doorSide == 0) ? 0 : 1;
            return ((i, side) => alongX ? (r.X + Along(i), r.Y + Across(side)) : (r.X + Across(side), r.Y + Along(i)), len);
        }

        [Fact]
        public void TheCaravansInsideAsSyntys()
        {
            // Arte, 17/11: Synty's interior. A room of 6: the bed at 0 on side 0, the booth table over 3 and 4 on side 0. A room of
            // 7: the bed at 0 across both sides, the drawers at 1 on side 1, the counter at 5 and the table at 6 on side 1. All
            // low cover, the rest bare floor, no wall inside; the door's tile free and the room all of a piece.
            var seen = new HashSet<int>();
            var corpses = 0;
            for (var seed = 1; seed <= 20; seed++)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                foreach (var r in site.Rooms.Where((x) => x.Use == CampUses.Trailer))
                {
                    var (tile, len) = TrailerFrame(s, r);
                    seen.Add(len);
                    var pieces = len == 6
                        ? new[] { (CampDetailKinds.TrailerBed, new[] { (0, 0) }), (CampDetailKinds.TrailerTable, new[] { (3, 0), (4, 0) }) }
                        : new[] { (CampDetailKinds.TrailerBed, new[] { (0, 0), (0, 1) }), (CampDetailKinds.TrailerDrawers, new[] { (1, 1) }), (CampDetailKinds.TrailerCounter, new[] { (5, 1) }), (CampDetailKinds.TrailerTable, new[] { (6, 1) }) };
                    var low = pieces.SelectMany((x) => x.Item2).Select((q) => tile(q.Item1, q.Item2)).ToHashSet();
                    for (var i = 0; i < len; i++)
                    {
                        for (var side = 0; side < 2; side++)
                        {
                            var (x, y) = tile(i, side);
                            Assert.Equal(low.Contains((x, y)) ? TileKinds.Low : TileKinds.Floor, s.Tiles[y * s.Width + x]);
                            Assert.Equal(0, s.Decor![y * s.Width + x]);
                        }
                    }
                    var inRoom = site.Dressing.Where((d) => d.X >= r.X && d.Y >= r.Y && d.X < r.X + r.W && d.Y < r.Y + r.H).ToList();
                    foreach (var (kind, tiles) in pieces)
                    {
                        // One mark a piece, from its first tile, as long as it is across its facing.
                        var d = Assert.Single(inRoom, (x) => x.Kind == kind);
                        Assert.Equal(tiles.Length > 1 ? tiles.Length : (int?)null, d.Length);
                        var covered = Enumerable.Range(0, d.Length ?? 1).Select((k) => d.Facing % 2 == 0 ? (d.X + k, d.Y) : (d.X, d.Y + k)).ToHashSet();
                        Assert.True(covered.SetEquals(tiles.Select((q) => tile(q.Item1, q.Item2))), $"seed {seed}: {kind}");
                    }
                    // A dead camper now and then, on the bed.
                    foreach (var d in inRoom.Where((x) => x.Kind == CampDetailKinds.CorpseCamper))
                    {
                        Assert.Equal(tile(0, 0), (d.X, d.Y));
                        corpses++;
                    }
                    Assert.Equal(pieces.Length + inRoom.Count((x) => x.Kind == CampDetailKinds.CorpseCamper), inRoom.Count);
                    // The door's tile free, and from it every free tile of the room.
                    var at = tile(1, 0);
                    Assert.Equal(TileKinds.Floor, s.Tiles[at.Y * s.Width + at.X]);
                    var reach = new HashSet<(int, int)> { at };
                    var todo = new Queue<(int X, int Y)>(new[] { at });
                    while (todo.Count > 0)
                    {
                        var q = todo.Dequeue();
                        foreach (var dd in Grid.Dirs4)
                        {
                            var n = (q.X + dd.X, q.Y + dd.Y);
                            if (n.Item1 < r.X || n.Item2 < r.Y || n.Item1 >= r.X + r.W || n.Item2 >= r.Y + r.H || s.Tiles[n.Item2 * s.Width + n.Item1] != TileKinds.Floor || !reach.Add(n)) continue;
                            todo.Enqueue(n);
                        }
                    }
                    Assert.Equal(2 * len - low.Count, reach.Count);
                }
            }
            Assert.Equal(new[] { 6, 7 }, seen.OrderBy((x) => x));
            Assert.True(corpses > 0);
        }

        [Fact]
        public void TheInterrogationTableIsOneTileWithTwoChairs()
        {
            // Arte, 17/11: two tables side by side read as one long table with four chairs.
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Police, NodeKinds.Normal, seed);
                var site = s.Interiors!.Single();
                var room = site.Rooms.Single((r) => r.Use == PoliceUses.Interrogation);
                bool In(InteriorDetail d) => d.Z == room.Z && d.X >= room.X && d.Y >= room.Y && d.X < room.X + room.W && d.Y < room.Y + room.H;
                var table = Assert.Single(site.Dressing, (d) => d.Kind == PoliceDetailKinds.InterrogationTable);
                Assert.True(In(table));
                Assert.Null(table.Length);
                Assert.Equal(TileKinds.Low, s.Tiles[table.Y * s.Width + table.X]);
                Assert.Equal(1, Enumerable.Range(room.Y, room.H).SelectMany((y) => Enumerable.Range(room.X, room.W).Select((x) => y * s.Width + x)).Count((i) => Decor.DecorOf(s.Decor![i])?.Kind == DecorKinds.Table));
                // A chair in front of it and one behind, along its facing, on the floor, facing each other across it.
                var chairs = site.Dressing.Where((d) => d.Kind == PoliceDetailKinds.InterrogationChair).ToList();
                Assert.Equal(2, chairs.Count);
                foreach (var way in new[] { table.Facing, (table.Facing + 2) % 4 })
                {
                    var at = (table.X + Grid.Dirs4[way].X, table.Y + Grid.Dirs4[way].Y);
                    var chair = Assert.Single(chairs, (d) => (d.X, d.Y) == at);
                    Assert.True(In(chair));
                    Assert.Equal((way + 2) % 4, chair.Facing);
                    Assert.Equal(TileKinds.Floor, s.Tiles[chair.Y * s.Width + chair.X]);
                    Assert.DoesNotContain(site.Dressing, (d) => d != chair && d.Z == chair.Z && (d.X, d.Y) == at);
                }
            }
        }

        [Fact]
        public void LaLataNeverOnACaravan()
        {
            // Arte, 17/11: in seed 11 La Lata's zone took a caravan's corner.
            for (var seed = 1; seed <= 30; seed++)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                var caravans = s.Interiors!.Single().Rooms.Where((r) => r.Use == CampUses.Trailer).Select((r) => (X: r.X - 1, Y: r.Y - 1, W: r.W + 2, H: r.H + 2)).ToList();
                bool OnOne(int x, int y) => caravans.Any((r) => x >= r.X && y >= r.Y && x < r.X + r.W && y < r.Y + r.H);
                Assert.All(s.Mission.EvacZone, (z) => Assert.False(OnOne((int)z.X, (int)z.Y), $"seed {seed}: La Lata's zone at {z.X},{z.Y}"));
                Assert.All(s.Mission.EvacBus!.Tiles, (z) => Assert.False(OnOne((int)z.X, (int)z.Y), $"seed {seed}: the bus at {z.X},{z.Y}"));
            }
        }

        [Fact]
        public void TheQuarantineTentOffTheFence()
        {
            // Arte, 17/11: with the military tent of 6 the quarantine one stood on the fence and its gate.
            var sizes = new HashSet<int>();
            for (var seed = 1; seed <= 30; seed++)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                var area = s.Interiors!.Single().Rooms.Single((r) => r.Use == CampUses.Military);
                string KindAt(int x, int y) => s.Tiles[y * s.Width + x];
                var ring = Enumerable.Range(area.X - 1, area.W + 2).SelectMany((x) => new[] { (x, area.Y - 1), (x, area.Y + area.H) })
                    .Concat(Enumerable.Range(area.Y, area.H).SelectMany((y) => new[] { (area.X - 1, y), (area.X + area.W, y) })).ToList();
                // The fence whole but its gate of two; no tent on it.
                var gate = ring.Where((p) => KindAt(p.Item1, p.Item2) == TileKinds.Floor).ToList();
                Assert.Equal(2, gate.Count);
                Assert.All(ring.Except(gate), (p) => Assert.Equal(TileKinds.Low, KindAt(p.Item1, p.Item2)));
                // The gate free inside.
                foreach (var (x, y) in gate)
                {
                    var inside = new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) }.Where((q) => q.Item1 >= area.X && q.Item2 >= area.Y && q.Item1 < area.X + area.W && q.Item2 < area.Y + area.H).ToList();
                    Assert.All(inside, (q) => Assert.Equal(TileKinds.Floor, KindAt(q.Item1, q.Item2)));
                }
                sizes.Add(Math.Max(area.W, area.H));
                // The quarantine tent (Arte, 17/11): 5 × 4 or 4 × 5, its short side the way its mark faces, the gate's.
                var mark = s.Interiors!.Single().Dressing.Single((d) => d.Kind == CampDetailKinds.TentMilitary && d.Variant == 1);
                var tent = new HashSet<(int, int)> { (mark.X, mark.Y) };
                var todo = new Queue<(int X, int Y)>(new[] { (mark.X, mark.Y) });
                while (todo.Count > 0)
                {
                    var q = todo.Dequeue();
                    foreach (var d in Grid.Dirs4)
                    {
                        var n = (q.X + d.X, q.Y + d.Y);
                        if (n.Item1 >= area.X && n.Item2 >= area.Y && n.Item1 < area.X + area.W && n.Item2 < area.Y + area.H && KindAt(n.Item1, n.Item2) == TileKinds.High && tent.Add(n)) todo.Enqueue(n);
                    }
                }
                var w = tent.Max((t) => t.Item1) - tent.Min((t) => t.Item1) + 1;
                var h = tent.Max((t) => t.Item2) - tent.Min((t) => t.Item2) + 1;
                Assert.Equal(20, tent.Count);
                Assert.Equal(mark.Facing % 2 == 1 ? (5, 4) : (4, 5), (w, h));
                // Its door's side toward the gate.
                var gx = gate.Average((p) => p.Item1);
                var gy = gate.Average((p) => p.Item2);
                var face = Grid.Dirs4[mark.Facing];
                Assert.True(face.X * (gx - (tent.Min((t) => t.Item1) + tent.Max((t) => t.Item1)) / 2.0) + face.Y * (gy - (tent.Min((t) => t.Item2) + tent.Max((t) => t.Item2)) / 2.0) > 0, $"seed {seed}");
            }
            // Both military tents drawn: the area as wide as each asks.
            Assert.Equal(2, sizes.Count);
        }

        [Fact]
        public void TheCampfireLightsAtNight()
        {
            // Arturo, 17/11: the fire pit is one of the map's lights, as a street light: at night, whoever stands by it is seen
            // from afar, soldiers and the dead alike.
            foreach (var seed in Seeds)
            {
                var (_, s) = At(Places.Camping, NodeKinds.Normal, seed);
                var pit = s.Interiors!.Single().Dressing.Single((d) => d.Kind == CampDetailKinds.FirePit);
                var light = Assert.Single(s.Lights!, (l) => l.Tile.X == pit.X && l.Tile.Y == pit.Y);
                Assert.Equal(Content.Night.StreetLight, light.Radius);
                Assert.Null(light.Turns);
                s.Mission.Night = true;
                var by = Grid.Dirs4.Select((d) => new Pos { X = pit.X + d.X, Y = pit.Y + d.Y, Z = 0 }).First((p) => Grid.KindAt(s, p) == TileKinds.Floor);
                Assert.True(Los.IsLit(s, by));
                // Its light no further than a street light's; a tile 4 off in the dark (another fire of the map may light some).
                Assert.All(light.Tiles!, (n) => Assert.True(Grid.Distance(Grid.PosOf(s, n), light.Tile) <= Content.Night.StreetLight));
                var dark = Grid.Dirs8.Select((d) => new Pos { X = pit.X + 4 * d.X, Y = pit.Y + 4 * d.Y, Z = 0 }).First((p) => Grid.InBounds(s, p.X, p.Y) && !Los.IsLit(s, p));
                // One of the dead by the fire: seen by a soldier as by day; out of its light, from no further than at night.
                var soldier = Squad(s)[0];
                Assert.Equal(Los.SightOf(soldier), Los.SightTo(s, soldier, by));
                Assert.True(Los.SightTo(s, soldier, dark) < Los.SightOf(soldier));
                // A soldier by the fire: noticed by the dead as by day; out of its light, from half as far.
                var zombie = s.Units.First((u) => u.Team == Teams.Alien && u.Template == TemplateIds.Zombie);
                Assert.Equal(Content.Templates[TemplateIds.Zombie].Detection * Content.Weather.SightOf(s.Weather), Los.DetectionTo(s, zombie, by));
                Assert.True(Los.DetectionTo(s, zombie, dark) < Los.DetectionTo(s, zombie, by));
            }
        }

        // ------------------------------------------------------------- what they give

        [Fact]
        public void WhatEachGivesMore()
        {
            var run = new RunFight { Node = "n1-0", NodeKind = NodeKinds.Normal, Row = 1 };
            var offices = new List<Gear>();
            var shed = new List<Gear>();
            for (var seed = 1; seed <= 200; seed++)
            {
                Assert.Empty(RunLoot.SiteExtra(Sites.Hospital, run, new Rng(seed), new RunLoot.Maker(0)));
                Assert.Empty(RunLoot.SiteExtra(null, run, new Rng(seed), new RunLoot.Maker(0)));
                offices.AddRange(RunLoot.SiteExtra(Sites.Offices, run, new Rng(seed), new RunLoot.Maker(0)));
                shed.AddRange(RunLoot.SiteExtra(Sites.Shed, run, new Rng(seed), new RunLoot.Maker(0)));
            }
            // Half the time; the offices supplies and improvements, the shed magazines too.
            Assert.InRange(offices.Count, 70, 130);
            Assert.Equal(new[] { GearKinds.Mod, GearKinds.Supplies }, offices.Select((g) => g.Kind).Distinct().OrderBy((k) => k));
            Assert.Equal(new[] { GearKinds.Mags, GearKinds.Mod, GearKinds.Supplies }, shed.Select((g) => g.Kind).Distinct().OrderBy((k) => k));
            // The plaza: supplies and a belt's things (its pharmacy's medicines are its shelves', G19).
            var plaza = Enumerable.Range(1, 200).SelectMany((seed) => RunLoot.SiteExtra(Sites.Plaza, run, new Rng(seed), new RunLoot.Maker(0))).ToList();
            Assert.Equal(new[] { GearKinds.Item, GearKinds.Supplies }, plaza.Select((g) => g.Kind).Distinct().OrderBy((k) => k));
            Assert.All(plaza.Where((g) => g.Kind == GearKinds.Item), (g) => Assert.Contains(g.Type, Content.BeltItems));
            // The camping: a little of everything.
            var camping = Enumerable.Range(1, 300).SelectMany((seed) => RunLoot.SiteExtra(Sites.Camping, run, new Rng(seed), new RunLoot.Maker(0))).ToList();
            Assert.Equal(new[] { GearKinds.Item, GearKinds.Mags, GearKinds.Medicine, GearKinds.Mod, GearKinds.Supplies }, camping.Select((g) => g.Kind).Distinct().OrderBy((k) => k));
            // The police station: nothing more (G19, cuadro 67: its armoury and its lockers, searched piece by piece).
            Assert.All(Enumerable.Range(1, 200), (seed) => Assert.Empty(RunLoot.SiteExtra(Sites.Police, run, new Rng(seed), new RunLoot.Maker(0))));
        }

        // ------------------------------------------------------------- on the map

        [Fact]
        public void OneFightInFiveIsASpecialMap()
        {
            var maps = Enumerable.Range(0, 300).Select((seed) => (Off: RunMap.Generate(1, seed, false), On: RunMap.Generate(1, seed, true))).ToList();
            var fights = maps.SelectMany((m) => m.On).Where((n) => RunMap.IsFight(n.Kind) && n.Kind != NodeKinds.Boss).ToList();
            var special = fights.Where((n) => n.Site == Places.Hospital || n.Site == Places.Offices || n.Site == Places.Shed || n.Site == Places.Police || n.Site == Places.Plaza || n.Site == Places.Camping).ToList();
            // One in five of those whose place has a special map like it (the service area, none; a Travesía in a town, a
            // city or the country, the plaza's or the camping's).
            var like = maps.SelectMany((m) => m.Off).Where((n) => RunMap.IsFight(n.Kind) && n.Kind != NodeKinds.Boss && (n.Kind == NodeKinds.Sabotage || ((n.Kind != NodeKinds.Crossing || n.Site == Places.Town || n.Site == Places.City || n.Site == Places.Country) && new[] { Places.Town, Places.City, Places.Estate, Places.Factory, Places.Country }.Contains(n.Site)))).Count();
            Assert.InRange(special.Count / (double)like, 0.15, 0.25);
            // All of them; each where a place like it was; never the boss, a sabotage nor a Travesía.
            var order = new[] { Places.Hospital, Places.Offices, Places.Shed, Places.Police, Places.Plaza, Places.Camping };
            Assert.Equal(order, special.Select((n) => n.Site!).Distinct().OrderBy((x) => Array.IndexOf(order, x)));
            Assert.DoesNotContain(special, (n) => n.Kind == NodeKinds.Boss);
            Assert.DoesNotContain(special.Where((n) => n.Site != Places.Plaza && n.Site != Places.Camping), (n) => n.Kind == NodeKinds.Sabotage || n.Kind == NodeKinds.Crossing);
            foreach (var (off, on) in maps)
            {
                foreach (var (a, b) in off.Zip(on, (a, b) => (a, b)))
                {
                    if (a.Site == b.Site) continue;
                    if (b.Site == Places.Shed) Assert.Contains(a.Site, new[] { Places.Estate, Places.Factory });
                    // A sabotage's place is a factory: on the plaza or the camping it stands for it (H9).
                    else if (a.Kind == NodeKinds.Sabotage) Assert.Contains(b.Site, new[] { Places.Plaza, Places.Camping });
                    else if (b.Site == Places.Camping) Assert.Equal(Places.Country, a.Site);
                    else Assert.Contains(a.Site, new[] { Places.Town, Places.City });
                }
            }
            Assert.Equal("Saqueo · Oficinas", RunTexts.FightName(new RunNode { Kind = NodeKinds.Normal, Site = Places.Offices }, 1));
            Assert.Equal("Saqueo · Nave", RunTexts.FightName(new RunNode { Kind = NodeKinds.Normal, Site = Places.Shed }, 1));
            Assert.Equal("Saqueo · Comisaría", RunTexts.FightName(new RunNode { Kind = NodeKinds.Normal, Site = Places.Police }, 1));
            Assert.Equal("Saqueo · Centro comercial", RunTexts.FightName(new RunNode { Kind = NodeKinds.Normal, Site = Places.Plaza }, 1));
            Assert.Equal("Saqueo · Camping", RunTexts.FightName(new RunNode { Kind = NodeKinds.Normal, Site = Places.Camping }, 1));
        }
    }
}

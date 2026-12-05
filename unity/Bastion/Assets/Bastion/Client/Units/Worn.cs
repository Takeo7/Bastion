using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;

namespace Bastion.Client.Units
{
    /// <summary>
    /// What a soldier of the runs wears in sight beside its weapons (Arturo's N15 of 5/12, cuadro 231: «quiero que los
    /// objetos como chalecos y demás que te equipas aparezcan en el personaje igual que las armas»): its vest in place of
    /// its outfit's torso, its belt's two things on its hips, and always a rucksack, full or empty (cuadro 233 of 5/12: «Siempre puesta»). Each is a piece of
    /// the wardrobe («worn» in Wardrobe.json: a Sidekick part and its preset), so FigureCatalogMake.Trim keeps its part in
    /// the app. The figure is made with them (SoldierFigure) and made again when they change (UnitViews.Sync).
    /// </summary>
    public static class Worn
    {
        public const string Vest = "vest", HeavyVest = "heavyVest", CorporalVest = "corporalVest", Frag = "frag", Molotov = "molotov", Cans = "cans";
        public const string FirstAid = "firstAid", FirstAidSide = "firstAidSide", Medicine = "medicine", Pack = "pack";

        static readonly string[] None = new string[0];

        /// <summary>
        /// The worn pieces of a kit and its pack, in a fixed order (a Dress's key): the vest; the belt's things, each kind
        /// once (smoke and flashbangs are the same cans; the first aid's box rides the back of the belt, or the side when the
        /// molotovs have the back); the pack's medicine at the front when no grenade is there; the rucksack,
        /// always. `spent`: the unit whose used-up things don't count (Of(Unit)).
        /// </summary>
        public static string[] Of(IKitPlaces kit, GearGrid pack, Unit spent = null)
        {
            if (kit == null) return None;
            var worn = new List<string>();
            // (The corporal's, a unique: its own plates, olive with a red collar. Cuadro 244.)
            if (kit.Vest != null) worn.Add(Uniques.Of(kit.Vest) == UniqueIds.Corporal ? CorporalVest : kit.Vest.Type == VestIds.HeavyVest ? HeavyVest : Vest);
            var belt = (kit.Belt ?? new Gear[0]).Where(g => g != null && g.Count > 0 && !Spent(spent, g.Type)).Select(g => g.Type).ToList();
            bool Has(string item) => belt.Contains(item);
            if (Has(ItemIds.FragGrenade)) worn.Add(Frag);
            if (Has(ItemIds.Molotov)) worn.Add(Molotov);
            if (Has(ItemIds.SmokeGrenade) || Has(ItemIds.Flashbang)) worn.Add(Cans);
            if (Has(ItemIds.FirstAid)) worn.Add(Has(ItemIds.Molotov) ? FirstAidSide : FirstAid);
            bool any = pack?.Items != null && pack.Items.Count > 0;
            if (any && !Has(ItemIds.FragGrenade) && pack.Items.Any(p => p.Gear?.Kind == GearKinds.Medicine)) worn.Add(Medicine);
            worn.Add(Pack);
            return worn.ToArray();
        }

        /// <summary>
        /// A run's soldier's in a fight (Unit.Kit and Unit.Pack); none outside the runs. Its belt stays as it left home till it
        /// is back (RunPack): a thing all of whose uses are gone (Unit.Charges) is off the belt here.
        /// </summary>
        public static string[] Of(Unit u) => u?.Kit == null ? None : Of(u.Kit, u.Pack, u);

        static bool Spent(Unit u, string item)
        {
            if (u == null || item == null || !Content.Items.TryGetValue(item, out var def) || def.Charges == null || def.Charges.Count == 0) return false;
            return def.Charges.Keys.All(k => !u.Charges.TryGetValue(k, out int left) || left <= 0);
        }

        /// <summary>A soldier's at the base (CampaignSoldier.Kit, its pack in it).</summary>
        public static string[] Of(CampaignSoldier s) => s?.Kit == null ? None : Of(s.Kit, s.Kit.Pack);

        public static string KeyOf(Unit u) => string.Join(",", Of(u));

        /// <summary>The first aid's pieces: SoldierFigure paints a red cross on their box.</summary>
        public static bool Crossed(string id) => id == FirstAid || id == FirstAidSide;
    }
}

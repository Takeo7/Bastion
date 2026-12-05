using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Bastion.Client.Units
{
    /// <summary>A way of dying (syntyManifest.ts Death): `falls`, the way the body goes, in its own frame (0 ahead, π/2 to its left).</summary>
    public sealed class Death
    {
        public string id;
        public float falls;
        public float reach;
        public bool head;
        public bool close;
        /// <summary>
        /// Where in its clip the body falls to the floor at last (seconds: its head from under 60 % of its height standing to
        /// within a tenth of it lying; ClipProbe.Alone BASTION_CABEZA=1), for a death played backwards (UnitViews.Reanimate:
        /// the 3D review's A-26, 10/11). None, as linear.
        /// </summary>
        public float[] drop;
    }

    /// <summary>A hit taken (syntyManifest.ts Hit): `from`, the way the blow comes from in the body's frame; `hard`, a critical's.</summary>
    public sealed class Hit
    {
        public string id;
        public float from;
        public bool hard;
        public bool head;
        public bool close;
    }

    /// <summary>
    /// A gun or a blade (syntyManifest.ts WEAPONS), in its model's frame: the barrel along +z, the grip at the origin.
    /// `fore`: where the support hand holds a two-handed gun ([height, length]); `muzzle` where it is not the far end.
    /// </summary>
    public sealed class WeaponArt
    {
        public string fbx;
        /// <summary>A unique's paint (0.14.27): the parts of its model of one colour of its atlas, in another ("from>to", rrggbb): WeaponPaint.</summary>
        public string[] paint;
        public bool melee;
        public bool pistol;
        /// <summary>A bow (Arturo, cuadro 103: Synty's recurve): in the left hand on the rig's own prop bone, in the pack's own clips, its string drawn by the right (UnitViews.Bow).</summary>
        public bool bow;
        /// <summary>A crossbow: loaded by its string drawn back with the left hand, no clip (UnitViews.Bow's Cock).</summary>
        public bool cocked;
        public float[] fore;
        public float size;
        public float sight;
        public bool reflex;
        public float[] muzzle;
        /// <summary>
        /// Where its silencer and its scope go on it (Arturo's cuadro 145, M13: the mods put on a weapon are seen on it), each
        /// piece's own origin in the gun's frame, unscaled (AccesoriosLab.Tabla): the silencer's back on the muzzle, the
        /// scope's foot on its top. None: it shows none (the bow and the crossbow; a gun that comes with its own scope);
        /// scopeShort, the red dot instead of the tube, on the short guns. UnitViews.Mods.
        /// </summary>
        public float[] silencer;
        public float[] scope;
        public bool scopeShort;
        /// <summary>
        /// A blade's (Ana's #10, 29/10: the pan, the bat, the crowbar, the chainsaw): where the fist closes on it and which way
        /// from there it runs along the fingers, in its own frame, unscaled (none: its origin and +z, as the knife and the
        /// machete); where the left hand takes it too (none: in one hand); and across the back instead of at the belt.
        /// </summary>
        public float[] grip;
        public float[] along;
        public float[] two;
        public bool slung;
        /// <summary>
        /// Slung across the back, its hilt up over the shoulder and its blade down (a sword's: the katana, the long sword),
        /// not as a gun's barrel goes, up: Arturo, 25/11, «la katana está girada»: it hung by the hip, its blade up past the head.
        /// </summary>
        public bool hiltUp;
        /// <summary>
        /// A blade's (A1, 18/11): how far on along it from its grip the middle of the fist closes (metres, unscaled; AgarreLab's
        /// Mangos): the bat's knob and the crowbar's hook out of the fist under the little finger, the fingers inside the
        /// machete's bow, the hand by the guard of the swords. Its grip is still where it hangs from at the belt.
        /// </summary>
        public float fist;
        /// <summary>
        /// At rest the fist this much further on along it (metres, unscaled), and it slides back to fight with it (A1): the
        /// rake, two-handed, carried at the trail in the right hand alone, about its balance; the swords, by the guard
        /// (Producto, 18/11: held by the pommel's end at rest they read as picked up by the tip of the handle). And a blade's
        /// turn about the way it runs, in the fist (degrees: the crowbar's hook away from the wrist).
        /// </summary>
        public float trail;
        public float roll;
        /// <summary>A two-handed one's (the chainsaw; A1): at rest in the right hand alone, by its back handle (the left one did not reach its front handle by the right leg).</summary>
        public bool alone;
        /// <summary>Its blow: "chop", from above (macheteChop: the pan, the crowbar); none, the knife's stab or the machete's swing across.</summary>
        public string stroke;
        /// <summary>
        /// A long gun's: how far ahead of the feet its muzzle comes shouldered (tiles; CombatLab.Agarres with
        /// BASTION_LOG_ALCANCE=1, aimed ahead), for the step back at point blank before its own is measured (UnitViews
        /// StepBack; the 3D review's A-15, 10/11). 0: none, it waits for the measure as before.
        /// </summary>
        public float reach;
        /// <summary>
        /// A long gun's: the point of it (its model's frame, unscaled) that sits in the middle of the right palm at rest,
        /// running and hidden (none: its origin, the grip; the 3D review's F-12, 10/11: the hunting rifle's and the
        /// shotgun's wooden stocks went 6–15 cm through the right forearm). Aimed, none: what was passed aimed stays.
        /// </summary>
        public float[] palm;
        /// <summary>
        /// A gun slung across the back (UnitViews.Draw): how much further out from the back and how much lower along its line
        /// it hangs than by its middle ([out, down], metres of the figure; none, by its middle). The 3D review's F-18, 10/11:
        /// the machine gun stood a palm over the head, its carrying handle in the nape.
        /// </summary>
        public float[] back;
        /// <summary>
        /// A straight-stocked long gun's (UnitViews.HoldTucked, T22): held at rest with its butt under the right arm, by three
        /// points of its model's frame, unscaled: its butt plate's top (x, y, z), its stock's wrist where the right palm goes,
        /// its handguard's underside where the left does (AgarreLab.Perfil's profiles). None: the clips' own hold.
        /// </summary>
        public float[] tuck;
        /// <summary>
        /// A pistol-gripped long gun's, away from a battle (UnitViews.HoldAtRest, T22): where the middle of the right palm goes
        /// on it once it is placed (its model's frame, unscaled: the middle of its pistol grip, by AgarreLab.Perfil's
        /// profiles), the hand closed round it. None: where `palm` has it. (Seen at real size in Personalizar, the assault
        /// rifle's grip showed behind the heel of the hand, and the machine gun's whole and empty under it: its `palm` has the
        /// gun 8 cm ahead in the hands, for its stock and the chest.)
        /// </summary>
        public float[] hand;
    }

    /// <summary>
    /// Which clip plays each part, for each build ("masc", "femn"), as 0.10.1's syntyManifest.ts said
    /// (Resources/Anims.json, unity/tools/anims-json.mts); the clips themselves are FigureCatalog's.
    /// </summary>
    public static class Anims
    {
        /// <summary>The clips a figure blends as it stands and moves (syntyAnims.ts MOTION_ORDER).</summary>
        public static readonly string[] MotionOrder = { "idle", "crouchIdle", "walk", "run", "crouchWalk", "sprint" };

        sealed class Tables
        {
            public Dictionary<string, Dictionary<string, string>> motions = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, string> deadMotions = new Dictionary<string, string>();
            public Dictionary<string, string[]> idleVariations = new Dictionary<string, string[]>();
            public Dictionary<string, Dictionary<string, string>> stances = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, Dictionary<string, string>> gestures = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, Death[]> deaths = new Dictionary<string, Death[]>();
            public Dictionary<string, Hit[]> hits = new Dictionary<string, Hit[]>();
            public string[] actions = Array.Empty<string>();
            public Dictionary<string, Dictionary<string, string>> armedMotions = new Dictionary<string, Dictionary<string, string>>();
            public string[] rifleRests = Array.Empty<string>();
            public Dictionary<string, object[]> feedClips = new Dictionary<string, object[]>();
            public Dictionary<string, WeaponArt> weapons = new Dictionary<string, WeaponArt>();
            public Dictionary<string, string[]> unitWeapons = new Dictionary<string, string[]>();
            public Dictionary<string, Dictionary<string, string>> campLoops = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, string[]> campVariations = new Dictionary<string, string[]>();
            public Dictionary<string, Dictionary<string, string>> campMoves = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, CampPart> campParts = new Dictionary<string, CampPart>();
            public Dictionary<string, float[]> campSpans = new Dictionary<string, float[]>();
            public string[] campFree = Array.Empty<string>();
            public Dictionary<string, string> campItems = new Dictionary<string, string>();
        }

        /// <summary>
        /// A clip that is more than one thing (syntyManifest.ts CAMP_PARTS: Mixamo's kneeling by a fire kneels, warms the
        /// hands, gets up): the seconds of the part stayed in (played back and forth: its ends meet only so) and of those into
        /// it and out of it (`id`In, `id`Out among the camp's).
        /// </summary>
        public sealed class CampPart
        {
            public float[] loop;
            public float[] into;
            public float[] @out;
        }

        static Tables tables;

        static Tables T
        {
            get
            {
                if (tables != null) return tables;
                var text = Resources.Load<TextAsset>("Anims") ?? throw new InvalidOperationException("Resources/Anims.json is missing");
                return tables = JsonConvert.DeserializeObject<Tables>(text.text);
            }
        }

        /// <summary>The clip a build stands or moves in (`dead`: the dead's walk, run and sprint, Goblin Locomotion's).</summary>
        public static string Motion(string build, string motion, bool dead) =>
            dead && T.deadMotions.TryGetValue(motion, out var d) ? d : T.motions.TryGetValue(build, out var m) && m.TryGetValue(motion, out var id) ? id : null;

        /// <summary>A way of standing in place of the idle (syntyManifest.ts STANCES: "drunk" the dead, "aggressive" the living enemy, "slumped" the wounded).</summary>
        public static string Stance(string build, string stance) => stance != null && T.stances.TryGetValue(build, out var s) && s.TryGetValue(stance, out var id) ? id : null;

        /// <summary>
        /// The camp's (clearingLife.ts, syntyManifest.ts CAMP_LOOPS): the clip a build stays in instead of the idle
        /// (sitChair, warmHands, leanLeft, drink…), an id or a part of one (CampPart).
        /// </summary>
        public static string CampLoop(string build, string loop) => loop != null && T.campLoops.TryGetValue(build, out var l) && l.TryGetValue(loop, out var id) ? id : null;

        /// <summary>The clips a build plays once now and then at the camp in the plain variations' place (CAMP_VARIATIONS: a stretch, a yawn).</summary>
        public static IReadOnlyList<string> CampVariations(string build) => T.campVariations.TryGetValue(build, out var v) ? v : Array.Empty<string>();

        /// <summary>A camp move's clip (CAMP_MOVES: sitting down and getting up, leaning, kneeling, a sip, into La Lata): an id, or `id`In / `id`Out of a CampPart.</summary>
        public static string CampMove(string build, string move) => move != null && T.campMoves.TryGetValue(build, out var m) && m.TryGetValue(move, out var id) ? id : null;

        /// <summary>Clip `id`'s parts, if it is more than one thing (CAMP_PARTS); null if not.</summary>
        public static CampPart CampPartOf(string id) => id != null && T.campParts.TryGetValue(id, out var p) ? p : null;

        /// <summary>The seconds of clip `id` the camp plays (CAMP_SPANS: into a car from at its door, a step up), or null for all of it.</summary>
        public static (float from, float to)? CampSpan(string id) => id != null && T.campSpans.TryGetValue(id, out var s) && s.Length >= 2 ? (s[0], s[1]) : ((float, float)?)null;

        /// <summary>Whether move `move`'s hips go as high as the clip has them, not kept on the feet (CAMP_FREE: into a car, up a step).</summary>
        public static bool CampFree(string move) => Array.IndexOf(T.campFree, move) >= 0;

        /// <summary>What is held drinking or eating at the camp (CAMP_ITEMS: drink a canteen's cup, eat a ration bar), a prop's id.</summary>
        public static string CampItem(string loop) => loop != null && T.campItems.TryGetValue(loop, out var id) ? id : null;

        /// <summary>A gesture made over the upper body (syntyManifest.ts GESTURES: point, nod, chin, shrug, calm).</summary>
        public static string Gesture(string build, string gesture) => gesture != null && T.gestures.TryGetValue(build, out var g) && g.TryGetValue(gesture, out var id) ? id : null;

        public static IReadOnlyList<Death> Deaths(string build) => T.deaths.TryGetValue(build, out var d) ? d : Array.Empty<Death>();

        public static IReadOnlyList<Hit> Hits(string build) => T.hits.TryGetValue(build, out var h) ? h : Array.Empty<Hit>();

        public static IReadOnlyList<string> IdleVariations(string build) => T.idleVariations.TryGetValue(build, out var v) ? v : Array.Empty<string>();

        /// <summary>A soldier moving with a gun in the hands ("rifle", "pistol"): the motion's clip of its own, "own" (Synty's), or null.</summary>
        public static string Armed(string kind, string motion) => T.armedMotions.TryGetValue(kind, out var m) && m.TryGetValue(motion, out var id) ? id : null;

        public static IReadOnlyList<string> RifleRests => T.rifleRests;

        public static WeaponArt Weapon(string id) => id != null && T.weapons.TryGetValue(id, out var w) ? w : null;

        public static IEnumerable<WeaponArt> Weapons => T.weapons.Values;

        /// <summary>
        /// The model of one of the Armería's weapons (FoundWeaponIds) at a weapon tier (syntyFigures.ts foundModel); null,
        /// none (no weapon in the hand: the pistol).
        /// </summary>
        public static string FoundModel(string kind, int tier = 1)
        {
            if (kind == null || !FoundModels.TryGetValue(kind, out var m)) return null;
            return m[Mathf.Clamp(tier - 1, 0, m.Length - 1)];
        }

        static readonly Dictionary<string, string[]> FoundModels = new Dictionary<string, string[]>
        {
            ["assaultRifle"] = new[] { "rifle", "rifle2", "rifle3" },
            // (Police Station's pump with its pistol grip, Arturo's choice of 18/11 in T22; Apocalypse's short one with its taped
            // stock for the sawn-off alone.)
            ["pumpShotgun"] = new[] { "shotgunPump" },
            ["precisionRifle"] = new[] { "sniper", "sniper2", "sniper2" },
            ["machineGun"] = new[] { "machineGun" },
            ["machete"] = new[] { "machete" },
            ["pan"] = new[] { "pan" },
            ["bat"] = new[] { "bat" },
            ["crowbar"] = new[] { "crowbar" },
            ["chainsaw"] = new[] { "chainsaw" },
            ["katana"] = new[] { "katana" },
            ["longsword"] = new[] { "longsword" },
            ["rake"] = new[] { "rake" },
            ["stick"] = new[] { "stick" },
            ["huntingRifle"] = new[] { "boltRifle" },
            ["sawnOff"] = new[] { "shotgun" },
            ["scopedRifle"] = new[] { "sniper2" },
            ["lightMachineGun"] = new[] { "machineGun2" },
            // (The quiet ones, Arturo's cuadros 101–105: Apocalypse's crossbow, in the hands as a long gun.)
            ["crossbow"] = new[] { "crossbow" },
            ["bow"] = new[] { "bow" },
        };

        /// <summary>The weapon a template carries at a weapon tier (1–3; syntyManifest.ts UNIT_WEAPONS); null, none.</summary>
        public static string UnitWeapon(string template, int? tier) =>
            template != null && T.unitWeapons.TryGetValue(template, out var w) && w.Length > 0 ? w[Mathf.Clamp((tier ?? 1) - 1, 0, w.Length - 1)] : null;

        /// <summary>A part of the dead's feeding ("bite", "down", "loop", "up"): its clip and the seconds of it played.</summary>
        public static (string id, float from, float to)? Feed(string part) =>
            T.feedClips.TryGetValue(part, out var f) && f.Length >= 3 ? ((string)f[0], Convert.ToSingle(f[1]), Convert.ToSingle(f[2])) : ((string, float, float)?)null;
    }
}

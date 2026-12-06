using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bastion.Client.Effects;
using Bastion.Client.Units;
using Bastion.Engine;
using Bastion.UI.Hud;
using UnityEngine;
using Grid = Bastion.Engine.Grid;

namespace Bastion.UI.Combat
{
    /// <summary>
    /// The host's events played one by one (game.ts pump, settle and play; UI's, Gameplay 24/10): each is seen on the
    /// state as it was before it (View), with the figures' animations and the effects (Arte's UnitViews and Fx, awaited:
    /// «each action is seen whole before the next»), its line in the log, what rises over whom it touches, its stamp, and
    /// the camera on it while the player hasn't taken the camera; then it is applied to View, the figures follow (Sync)
    /// and so does the HUD. The squad's turn is the player's at once (orders go by State); the enemy's is seen at its pace.
    /// The enemy's turn (docs/UX-RITMO.md): a pause between those who act, the camera to each one acting in sight and a
    /// still moment, each attack's result read before what follows; the dead that only walk, all at once under one
    /// framing; arrivals and contacts of the same moment, and a blast's results, together. It plays at the chosen speed,
    /// «Rápida» while the space bar is held (Time.timeScale; the camera keeps unscaled time, it is the player's).
    /// Without Arte's figures in the scene (the lab), an event takes only its pause to be read.
    /// The attack that kills is seen over the shoulder (ShotCam), and one of ours falling, close (Ana, 22/10 #21); a dead's
    /// blow on one of ours, over its shoulder too (Ana, Arturo 29/10).
    /// The dead walking together are planned so nobody walks through anybody (WalkPlan, walkPlan.ts).
    /// Since Ana's notes of the 01/11 (#10, Arturo; before, the 31/10's #4): in the enemy's turn the dead already beside one
    /// of ours bite first, one by one, each whole; then every walk of the dead goes at once, those who then attack too,
    /// under a framing that takes in all of them the squad sees; then the attacks of those who arrived, one by one
    /// (Choreograph). Only the order on screen: what happens is the engine's.
    /// </summary>
    public sealed class EventPlayer
    {
        /// <summary>
        /// A walk's gait for the figures (Arte's UnitViews: 2 runs, else it walks): the stretch that runs, the whole turn's
        /// movement at once (MovedEvent.Run; Arturo, 6/11), now that moving takes no actions; two actions' walk in a
        /// recording of before.
        /// </summary>
        static int Gait(MovedEvent m) => m.Run == true || m.Ap >= 2 ? 2 : 1;

        readonly CombatController control;
        readonly CancellationToken stop;
        readonly Queue<(GameEvent e, int? by, int epoch)> queue = new Queue<(GameEvent, int?, int)>();
        bool playing;

        /// <summary>What the squad sees of the ground (los.ts teamVisibility), from View: the fog's, for what to show.</summary>
        bool[] sight;

        // What earlier events leave for later ones (game.ts): the last shot's result for its damage, who struck.
        (string target, string result)? lastShot;
        string lastAttacker;
        (string unit, string ability)? lastUsed;
        /// <summary>Who has just been burnt (`burned`): their `damaged`, next, is said as the burn.</summary>
        readonly HashSet<string> burnt = new HashSet<string>();
        bool medicineHeal;
        bool itemFell;
        bool alarmRaised;
        bool risenSeen;
        bool departedOnTime;
        /// <summary>
        /// Groups of which only some woke (PodSplitEvent; Ana's #4 of 1/11, each of the dead with its own eyes and ears): the
        /// new group's id → the one the rest stay in, asleep.
        /// </summary>
        readonly Dictionary<string, string> splitFrom = new Dictionary<string, string>();
        /// <summary>The enemies already marked as seen in this mission (Arturo's B2 of 2/11): one coming back into sight isn't again.</summary>
        readonly HashSet<string> announced = new HashSet<string>();

        /// <summary>A partner's moment (game.ts moment): where it happened, for «Ver» (F) while its notice is up.</summary>
        Vector3? moment;

        static readonly System.Random dice = new System.Random();

        // docs/UX-RITMO.md's times (game.ts): a still moment once the camera is on an enemy, an attack's result read,
        // the pause between two enemies acting, how near the camera counts as there, how long a camera the player moved is
        // theirs, how much quicker the dead walk together. The first four a little shorter than the web's (0.35, 0.9, 0.7,
        // 0.5: Ana, Arturo 31/10 #4, «tarda mucho el turno enemigo»).
        const float SettleTime = 0.25f;
        const float ReadHit = 0.75f;
        const float ReadMiss = 0.55f;
        const float Between = 0.35f;
        const float NearEnough = 5 * Board.Tile;
        const float PlayerCamera = 2.5f;
        const float WalkersPace = 1.25f;
        /// <summary>«Rápida»: everything takes 0.6 of the time (tween.ts FAST_RATE).</summary>
        const float FastRate = 1 / 0.6f;
        /// <summary>
        /// The shot over the shoulder stays this long once the target has fallen; on one of ours, longer; eaten, a moment
        /// (Arte's FeedSeen has shown it eating already: 0.5 s more till Arturo's 01/11 #6, «too long eating»).
        /// </summary>
        const float KillHold = 0.5f;
        const float DeathHold = 1.2f;
        const float FeedHold = 0.2f;
        /// <summary>
        /// A blow that kills: the death goes on this long after it, its reaction playing on under it (the review of 10/11,
        /// A-04: the body went back to its stand between the two, and fell 1.5 s after the blow).
        /// </summary>
        const float LethalBeat = 0.1f;
        /// <summary>A shooter stepping out onto a tile something takes leans this far towards it instead.</summary>
        const float LeanOut = 0.35f * Board.Tile;

        /// <summary>The one whose fall the shot over the shoulder waits for, and how long it stays after.</summary>
        string killCam;
        float? killHold;

        /// <summary>What starts something new: the shot over the shoulder of the last one ends before it.</summary>
        static bool NewAction(GameEvent e) => e is ShotEvent || e is MovedEvent || e is AbilityUsedEvent || e is ExplosiveEvent || e is StoneThrownEvent || e is TurnBeganEvent || e is MissionEndedEvent || e is WalksEvent;

        /// <summary>
        /// Who acts in the event being played, and on whom (the review of 10/11, E-08): the cutaway shows their storey while it
        /// plays, not the picked soldier's; null between actions. Not for the groups walking at once, which go as before.
        /// </summary>
        public (string actor, string target)? Acting => acting;
        (string actor, string target)? acting;

        /// <summary>The shot over a shoulder on now, and who is in it (the attacker, the target): the buildings' cutaway leaves its room whole.</summary>
        public (string attacker, string target)? CloseFocus => control.Rig != null && control.Rig.CloseUp ? (lastAttacker, killCam) : ((string, string)?)null;

        /// <summary>The shot on now is a dead's blow, not a kill: the next blow on the same one, whoever's, keeps it.</summary>
        bool biting;

        /// <summary>A blow of an enemy's at hand (a bite, a claw, a slash): what keeps the shot over a shoulder on its target.</summary>
        bool DeadsBlow(ShotEvent e) => Unit(e.Unit) is Unit by && by.Team != Teams.Xcom && Content.AttackWeapon(by, e.Ability).Melee;

        /// <summary>
        /// Whether `e` is (or starts: the `abilityUsed` a blow comes after) another blow at hand on the one the shot over a
        /// shoulder is on (#5).
        /// </summary>
        bool BlowOnKillCam(GameEvent e)
        {
            if (e is AbilityUsedEvent used) e = queue.Select(q => q.e).FirstOrDefault(NewAction) is ShotEvent next && next.Unit == used.Unit ? next : null;
            return e is ShotEvent blow && blow.Target == killCam && DeadsBlow(blow);
        }

        void StartKillCam(string id, (Vector3 pos, Vector3 look) shot, bool bite = false, bool cut = false)
        {
            killCam = id;
            biting = bite;
            control.Rig?.CloseShot(shot.pos, shot.look, cut);
        }

        /// <summary>
        /// Till the shot over a shoulder is there (CameraRig.CloseLeft), at most a second, so the blow or the shot is seen from
        /// it whole (the review of 10/11, A-01: the blow went at 0.2 s of the camera's 0.8). Not if the player takes the camera.
        /// </summary>
        async Awaitable ShotIn(Func<bool> cam)
        {
            // On the camera's clock (unscaled, as it moves), a frame at a time, the pause not counted (the camera waits in it).
            var waited = 0f;
            while (waited < 1f && cam() && control.Rig != null && control.Rig.CloseLeft > 0.05f)
            {
                await Awaitable.NextFrameAsync(stop);
                if (Time.timeScale > 0) waited += Time.unscaledDeltaTime;
            }
            if (CameraRig.Logging) Debug.Log($"[camara] espera {waited:0.00} s, close={(control.Rig != null ? control.Rig.Closeness : 0):0.00}");
        }

        /// <summary>
        /// `seconds` on the camera's and the banner's clock (unscaled: a stamp's time and the camera's move are), a frame at
        /// a time, the pause not counted; sooner if `done` says so or the player takes the camera (El Toro, H6).
        /// </summary>
        async Awaitable WaitUnscaled(float seconds, Func<bool> cam, Func<bool> done = null)
        {
            var waited = 0f;
            while (waited < seconds && cam() && (done == null || !done()))
            {
                await Awaitable.NextFrameAsync(stop);
                if (Time.timeScale > 0) waited += Time.unscaledDeltaTime;
            }
        }

        /// <summary>Back from the shot over the shoulder to where the camera was.</summary>
        void EndKillCam()
        {
            if (killCam == null) return;
            killCam = null;
            biting = false;
            control.Rig?.EndCloseShot();
        }

        /// <summary>
        /// One of ours about to fall (Ana, 22/10 #21): close on them, from in front and a little aside, out towards whoever
        /// does it (or where the camera was), so the fall is seen whole and the one doing it in the frame where there is
        /// room; null where there is none.
        /// </summary>
        (Vector3 pos, Vector3 look)? DeathShot(Unit victim, Unit by, bool fallen = false)
        {
            var chest = fallen ? (Units != null ? Units.BodyPos(victim.Id) : Feet(victim.Id)) + Vector3.up * (0.25f * Board.Tile) : Chest(victim.Id);
            var toward = by != null && by.Id != victim.Id ? Feet(by.Id) : control.Rig != null ? control.Rig.Camera.transform.position : chest + Vector3.back;
            var away = new Vector3(toward.x - chest.x, 0, toward.z - chest.z);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away = Quaternion.Euler(0, -0.6f * Mathf.Rad2Deg, 0) * away.normalized;
            var from = chest + away * (2.6f * Board.Tile);
            from.y = chest.y + (fallen ? 1.1f : 0.4f) * Board.Tile;
            return by != null ? ShotCam.OverShoulder(V, from, chest, victim.Id, by.Id) : ShotCam.OverShoulder(V, from, chest, victim.Id);
        }

        /// <summary>
        /// El Toro roaring, close (Gameplay, 16/11: as a blow that kills, seen whole from near): from in front of him and a
        /// little aside, towards the nearest soldier he sees (else where the camera is), his chest and head in the frame;
        /// null where there is no room.
        /// </summary>
        (Vector3 pos, Vector3 look)? RoarShot(Unit boss)
        {
            var v = V;
            var seen = Grid.Combatants(v, Teams.Xcom).Where(t => Los.CanSee(v, boss, t)).OrderBy(t => Grid.Distance(t.Pos, boss.Pos)).FirstOrDefault();
            var look = Vector3.Lerp(Feet(boss.Id), Head(boss.Id), 0.7f);
            var toward = seen != null ? Feet(seen.Id) : control.Rig != null ? control.Rig.Camera.transform.position : look + Vector3.back;
            var away = new Vector3(toward.x - look.x, 0, toward.z - look.z);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away = Quaternion.Euler(0, -0.5f * Mathf.Rad2Deg, 0) * away.normalized;
            var from = look + away * (2.4f * Board.Tile);
            from.y = look.y - 0.1f * Board.Tile;
            return seen != null ? ShotCam.OverShoulder(v, from, look, boss.Id, seen.Id) : ShotCam.OverShoulder(v, from, look, boss.Id);
        }

        /// <summary>
        /// El Toro's charge seen whole (Gameplay, 16/11): from the side of his line the camera is on, far enough for the run
        /// and whom it reaches (`end`, at its feet) to be in the frame; null where there is no room.
        /// </summary>
        (Vector3 pos, Vector3 look)? ChargeShot(Unit boss, Vector3 end, string target)
        {
            var start = Chest(boss.Id);
            end.y = start.y;
            var mid = Vector3.Lerp(start, end, 0.5f);
            var line = new Vector3(end.x - start.x, 0, end.z - start.z);
            var length = line.magnitude;
            if (length < 0.01f) return null;
            var side = new Vector3(line.z, 0, -line.x) / length;
            var cam = control.Rig != null ? control.Rig.Camera.transform.position : mid + side;
            if (Vector3.Dot(cam - mid, side) < 0) side = -side;
            var from = mid + side * Mathf.Max(2.5f * Board.Tile, 0.65f * length);
            from.y = mid.y + 0.5f * Board.Tile;
            return target != null ? ShotCam.OverShoulder(V, from, mid, boss.Id, target) : ShotCam.OverShoulder(V, from, mid, boss.Id);
        }

        /// <summary>What follows an enemy's action and belongs to it: it doesn't end the action, nor start the next (game.ts FOLLOW_UP).</summary>
        static bool FollowUp(GameEvent e) => e is DamagedEvent || e is DiedEvent || e is DownedEvent || e is StunnedEvent || e is DisorientedEvent || e is NoiseEvent || e is TileChangedEvent || e is FloorBrokenEvent || e is FellEvent || e is ItemDroppedEvent;

        /// <summary>The pause after the last event of one of this player's own actions before the controls are back (game.ts HOLD_AFTER).</summary>
        static float HoldAfter(GameEvent e)
        {
            switch (e)
            {
                case DamagedEvent _: return 1;
                case DiedEvent _: return 0.6f;
                // (La Camilla's downed: a moment more, to read «MALHERIDO» over them.)
                case DownedEvent _: return 0.8f;
                case ShotEvent _: return 0.8f;
                case StunnedEvent _: return 0.6f;
                case TileChangedEvent _: return 0.6f;
                case ExplosiveEvent _: return 0.6f;
                case HackedEvent _: return 0.8f;
                case VipRescuedEvent _: return 0.5f;
                case SurvivorFoundEvent _: return 0.5f;
                case SuppressedEvent _: return 0.6f;
                case CleansedEvent _: return 0.4f;
                case RefundEvent _: return 0.4f;
                case AbilityUsedEvent _: return 0.3f;
                case HealedEvent _: return 0.5f;
                case AidedEvent _: return 0.5f;
                case EvacuatedEvent _: return 0.4f;
                case BoardedEvent _: return 0.4f;
                case AlightedEvent _: return UnitViews.AlightSeconds;
                case SearchedEvent _: return 0.7f;
                case MovedEvent _: return 0.25f;
                default: return 0.2f;
            }
        }

        /// <summary>
        /// Hacerse sitio's turn round playing (note 5, 28/11): who turns, and Arte's Whirl, till an event that isn't one of its
        /// blows nor what follows them.
        /// </summary>
        string whirling;
        bool whirlOver = true;

        async Awaitable WhirlThen(Awaitable turn)
        {
            try
            {
                await turn;
            }
            finally
            {
                whirlOver = true;
            }
        }

        /// <summary>El Toro that charged last: who a knockedDown falls away from (H6).</summary>
        string lastCharger;

        /// <summary>The enemy acting last (or «walkers»), the result still to be read, and the last group's framing.</summary>
        string lastActor;
        float resultHold;
        (HashSet<string> ids, Vector3 centre, float radius)? groupFrame;
        /// <summary>Playing several at once: no single one takes the camera.</summary>
        bool grouped;

        /// <summary>The group's walkers' plans (WalkPlan): when each stands before each step, where it swerves, how quick.</summary>
        Dictionary<string, WalkPlan.Plan> groupPlans;
        /// <summary>How many steps of its plan each walker has walked: a walk stopped by what befalls it goes on from there.</summary>
        readonly Dictionary<string, int> walked = new Dictionary<string, int>();
        /// <summary>The enemy's walks playing all at once (PlayWalks): what befalls a walker doesn't take the camera.</summary>
        bool walking;
        /// <summary>The command has come to this player: its planned routes are walked once what is queued has been seen.</summary>
        bool planDue;

        /// <summary>The events of this player's own orders still to be seen, and the pause owed after the last.</summary>
        int myPending;
        float holdAfter;
        bool hurry;

        /// <summary>The enemy turn's speed (Ajustes' «Velocidad del combate»: ×1/1.4, ×1, ×1/0.6), kept on this computer.</summary>
        public static float EnemySpeed
        {
            get => PlayerPrefs.GetFloat("bastion.enemySpeed", 1);
            set => PlayerPrefs.SetFloat("bastion.enemySpeed", value);
        }

        /// <summary>«Velocidad de los soldados» (settings.ts walkSpeed; Ana, 22/10 #32): how fast the squad walks on screen, ×0.5 to ×2, kept on this computer.</summary>
        public static float WalkSpeed
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat("bastion.walkSpeed", 1), 0.5f, 2f);
            set => PlayerPrefs.SetFloat("bastion.walkSpeed", value);
        }

        /// <summary>The space bar held in the enemy's turn: at least «Rápida» until it is let go.</summary>
        public void SetHurry(bool on)
        {
            hurry = on;
            Pace();
        }

        /// <summary>Whether the enemy's turn is on screen now (the space bar hurries it then, and gives no orders).</summary>
        public bool EnemyTurnPlaying => V != null && V.ActiveTeam == Teams.Alien && V.Outcome == null;

        /// <summary>Either player's menu open in the mission (CombatController.PauseTick): the battle's time stands still.</summary>
        public void SetHalted(bool on)
        {
            halted = on;
            Pace();
        }

        bool halted;

        /// <summary>The battle's time: stopped in the pause; the enemy's turn at its speed while it plays; the rest at 1.</summary>
        void Pace()
        {
            Time.timeScale = halted ? 0 : playing && EnemyTurnPlaying ? (hurry ? Math.Max(EnemySpeed, FastRate) : EnemySpeed) : 1;
        }

        public EventPlayer(CombatController control, CancellationToken stop)
        {
            this.control = control;
            this.stop = stop;
            control.Downing = Downs;
        }

        /// <summary>Events wait to be seen, or are being seen: the turn clock waits (game.ts reportIdle).</summary>
        public bool Busy => playing || queue.Count > 0;

        /// <summary>The event being seen now.</summary>
        GameEvent current;

        /// <summary>Whether `id` still has events to be seen (game.ts isBusy): its move's marks wait for them.</summary>
        public bool IsBusy(string id)
        {
            if (id == null) return false;
            if (current != null && UnitOf(current) == id) return true;
            foreach (var (e, _, _) in queue)
                if (UnitOf(e) == id) return true;
            return false;
        }

        GameState V => control.View;
        HudRoot Hud => control.Hud;
        static UnitViews Units => UnitViews.Current;
        static Fx Effects => Fx.Current;

        /// <summary>
        /// A whole state (a snapshot: the mission's start, a return, a resync): what is seen starts from it, the figures with
        /// it, and whatever was waiting goes. What was playing from before (an animation half way) ends on its own and then
        /// applies and touches nothing (Round.Load; Gameplay's review of 10/11, row 2: it applied its event on this state,
        /// which had it already); and what earlier events left for later ones is forgotten.
        /// </summary>
        public void Load(GameState state)
        {
            loads++;
            queue.Clear();
            playing = false;
            current = null;
            acting = null;
            Forget();
            control.Aboard.Clear();
            control.View = Events.CloneState(state);
            ShowSeen(true);
            See();
            Pace();
        }

        /// <summary>Which whole state what is seen comes from: each Load moves it on.</summary>
        int loads;

        /// <summary>What events leave for the ones after them (a whole state came, Load): nothing owed, no shot over a shoulder, no group.</summary>
        void Forget()
        {
            if (killCam != null)
            {
                killCam = null;
                control.Rig?.EndCloseShot();
            }
            killHold = null;
            biting = false;
            myPending = 0;
            holdAfter = 0;
            lastActor = null;
            resultHold = 0;
            groupFrame = null;
            grouped = false;
            walking = false;
            groupPlans = null;
            walked.Clear();
            lastShot = null;
            lastAttacker = null;
            lastUsed = null;
            burnt.Clear();
            medicineHeal = false;
            itemFell = false;
            enemyFrom = null;
            failed = 0;
        }

        /// <summary>The figures and the fog of war (Arte's) as `View` is now; `instant`, the fog at once (a snapshot), else fading.</summary>
        void ShowSeen(bool instant = false)
        {
            using var mark = MShowSeen.Auto();
            Units?.Sync(V);
            Bastion.Client.Map.Fog.Current?.Show(V, instant);
        }

        /// <summary>The host's events (already on State), to be seen in order.</summary>
        public void Push(IList<GameEvent> events, int? by)
        {
            var epoch = control.Rig != null ? control.Rig.Epoch : 0;
            foreach (var e in events) queue.Enqueue((e, by, epoch));
            if (by == control.MySlot) myPending += events.Count;
            if (!playing) _ = Pump();
        }

        /// <summary>
        /// The events in the queue, one go round after another (Step), till none is left. A go round that goes wrong is said
        /// and mended (Recover), and the next one plays: before (Gameplay's review of 10/11, row 1), only the event's own play
        /// was guarded (PlaySafe), and anything else that threw ended the pump without a word, the events left in the queue
        /// and the enemy's turn on screen for good, so nobody could give orders till they reconnected. A whole state coming
        /// (Load) ends it where it is: a new pump plays what comes after.
        /// </summary>
        async Awaitable Pump()
        {
            playing = true;
            var load = loads;
            // (BASTION_RITMO: how long what came was on screen, in the battle's time, for the review of 10/11's timings.)
            var from = Time.time;
            var rounds = 0;
            try
            {
                while (queue.Count > 0 && !stop.IsCancellationRequested && load == loads)
                {
                    Pace();
                    var r = new Round(load);
                    var item = Take(r);
                    rounds++;
                    try
                    {
                        await Step(r, item);
                        failed = 0;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception err)
                    {
                        // (A whole state came since it began: nothing of it is mended on that one.)
                        if (r.Load != loads)
                        {
                            Debug.LogException(err);
                            break;
                        }
                        Recover(r, item, err);
                    }
                }
                if (load != loads) return;
                Guarded(EndKillCam);
                // The last enemy attack of the turn is read too, before the turn changes hands.
                if (resultHold > 0)
                {
                    var hold = resultHold;
                    resultHold = 0;
                    await Wait(hold);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                // (After a Load, the pump that plays is the new state's.)
                if (load == loads)
                {
                    // Nothing left to see: the camera back at the player's own distance, whoever's action brought it near
                    // (Arturo, 29/11; a partner's shot or a walk cut short left it near till the turn changed).
                    control.Rig?.RestoreZoom();
                    playing = false;
                    current = null;
                    grouped = false;
                    Pace();
                }
            }
            if (stop.IsCancellationRequested || load != loads) return;
            if (Rhythm) Debug.Log($"[ritmo] en pantalla: {rounds} vueltas en {Time.time - from:0.00} s");
            Guarded(() =>
            {
                control.Refresh();
                // The routes planned without the command, walked one by one now that everything has been seen (18/10 #3).
                if (planDue)
                {
                    planDue = false;
                    control.StartFollowing();
                }
                control.FollowPlans();
            });
        }

        /// <summary>One go round the pump: `item` and whatever plays with it (a walk of the dead, a moment's arrivals, a blast's results), seen and settled.</summary>
        async Awaitable Step(Round r, (GameEvent e, int? by, int epoch) item)
        {
            // (The next blow of any of the dead on the same soldier stays over a shoulder, from one to the next: one way in at
            // the first and one out after the last; Ana, Arturo 01/11 #5.)
            if (killCam != null && NewAction(item.e) && !(biting && BlowOnKillCam(item.e))) EndKillCam();
            // The enemy's turn's walks, all at once (Choreograph).
            if (item.e is WalksEvent walks)
            {
                await PlayWalks(r, walks, item.by, item.epoch);
                return;
            }
            // The dead that only walk this turn come last (ai.ts), and walk all at once, under one framing.
            var walkers = WalkingWith(r, item);
            if (walkers.Count > 0)
            {
                walkers.Insert(0, item);
                await PlayGroup(r, walkers);
                return;
            }
            // Arrivals, or contacts, of the same moment play together too (playtest 18/10 #6).
            var moment = SameMoment(r, item);
            if (moment.Count > 0)
            {
                moment.Insert(0, item);
                await PlayTogether(r, moment);
                return;
            }
            var took = Time.time;
            // (Set before the camera goes to them, so their storey is open as it gets there; cleared once the result is read.)
            var actor = UnitOf(item.e);
            acting = actor != null ? (actor, item.e is ShotEvent aimed ? aimed.Target : null) : ((string, string)?)null;
            await BeforeActing(item.e);
            Fresh(r);
            var epoch = control.Rig != null ? control.Rig.Epoch : 0;
            current = item.e;
            await PlaySafe(item);
            Fresh(r);
            current = null;
            NoteResult(item.e);
            await Settle(r, item.e, item.by, epoch);
            acting = null;
            if (Rhythm && Time.time - took > 0.3f) Debug.Log($"[ritmo] {item.e.T} {UnitOf(item.e)}: {Time.time - took:0.0} s");
            // The enemy's turn begins: what follows it, in the order it is to be seen.
            if (item.e is TurnBeganEvent began && began.Team == Teams.Alien) Choreograph();
            // The one it killed has fallen: a moment more over the shoulder (on one of ours, longer), then back.
            if (killCam != null && item.e is DiedEvent fell && fell.Unit == killCam)
            {
                await Wait(killHold ?? (Unit(fell.Unit)?.Team == Teams.Xcom ? DeathHold : KillHold));
                Fresh(r);
                killHold = null;
                EndKillCam();
            }
            // What a blast does to everyone in it plays at once (playtest 15/10 #16).
            if (item.e is ExplosiveEvent)
            {
                // (BASTION_RITMO: what follows it as the engine gave it.)
                if (Rhythm) Debug.Log($"[ritmo] tras el estallido: {string.Join(", ", queue.Take(24).Select(q => q.e.T + (UnitOf(q.e) is string who && who != "" ? " " + who : "")))}");
                var blast = BlastResults(r);
                if (blast.Count > 0) await PlayBlast(r, blast);
                // The walls and floors it breaks: their dust at once, then settled together, as the doors on a walk are: the
                // map rebuilt, the fog and the figures done once, not once a wall (Arte, 24/11: a grenade at a house's front,
                // five SettleAll in one frame, the fog whole five times; RendimientoLab.Parones).
                var broken = new List<(GameEvent e, int? by, int epoch)>();
                while (queue.Count > 0 && (queue.Peek().e is TileChangedEvent || queue.Peek().e is FloorBrokenEvent)) broken.Add(Take(r));
                if (broken.Count > 0)
                {
                    foreach (var q in broken) await PlaySafe(q);
                    Fresh(r);
                    foreach (var q in broken) NoteResult(q.e);
                    await SettleAll(r, broken.Select(q => (q.e, q.by, (int?)q.epoch)).ToList(), false);
                }
            }
        }

        /// <summary>
        /// One go round the pump (Step): what it took off the queue, what of it View has already, what has been left behind
        /// (Leave) and settled whole (After), and the whole state it began on (Load: if another has come since, it stops at
        /// the next Fresh and touches nothing more).
        /// </summary>
        sealed class Round
        {
            public readonly int Load;
            public readonly List<(GameEvent e, int? by, int epoch)> Taken = new List<(GameEvent, int?, int)>();
            public readonly List<GameEvent> Applied = new List<GameEvent>();
            public readonly List<GameEvent> Left = new List<GameEvent>();
            public readonly List<GameEvent> Done = new List<GameEvent>();
            public Round(int load) => Load = load;
        }

        /// <summary>A whole state came while a go round was half way (Load): it ends there, as a cancel does.</summary>
        sealed class Reloaded : OperationCanceledException
        {
        }

        /// <summary>After something awaited in a go round: on, unless a whole state has come since.</summary>
        void Fresh(Round r)
        {
            if (r.Load != loads) throw new Reloaded();
        }

        /// <summary>The next event off the queue, for the go round `r`.</summary>
        (GameEvent e, int? by, int epoch) Take(Round r)
        {
            var q = queue.Dequeue();
            r.Taken.Add(q);
            return q;
        }

        /// <summary>An event on View, for the go round `r`.</summary>
        void Apply(Round r, GameEvent e)
        {
            Events.ApplyEvent(V, e);
            r.Applied.Add(e);
        }

        /// <summary>Go rounds gone wrong in a row (Recover); the second asks the host for the whole state.</summary>
        int failed;
        /// <summary>When the host was last asked for the whole state (AskWhole), on this machine's clock; at most once every AskEvery seconds.</summary>
        float askedAt = float.NegativeInfinity;
        const float AskEvery = 30;

        /// <summary>
        /// A go round went wrong outside the event's own play (the camera, the sight, the dead walking together, a blast, the
        /// enemy's turn's order): said, here and in red.log (the app's errors go to the host's), with the event; what of its
        /// events View hasn't got applied and left behind as it would have been, the figures, the map and the HUD with them;
        /// and the pump goes on. The second go round in a row that goes wrong, or a failure mending this one, asks the host
        /// for the whole state (its snapshot comes back as a Load).
        /// </summary>
        void Recover(Round r, (GameEvent e, int? by, int epoch) item, Exception err)
        {
            Debug.LogException(err);
            failed++;
            grouped = false;
            walking = false;
            groupPlans = null;
            walked.Clear();
            current = null;
            acting = null;
            resultHold = 0;
            var all = r.Taken.SelectMany(q => q.e is WalksEvent w ? w.Items : new List<(GameEvent e, int? by, int epoch)> { q }).ToList();
            var left = all.Where(q => !r.Left.Contains(q.e)).ToList();
            var whole = failed >= 2;
            var rebuild = false;
            foreach (var (e, by, _) in left)
            {
                try
                {
                    rebuild |= Leave(r, e, by, r.Applied.Contains(e));
                    if (e is TurnBeganEvent began) Began(began);
                }
                catch (Exception again)
                {
                    // View lacks it, or has it half: only the host's whole state mends that.
                    Debug.LogException(again);
                    whole = true;
                }
            }
            // One's own events that weren't settled whole: nothing is owed for them any more.
            myPending = Math.Max(0, myPending - all.Count(q => q.by == control.MySlot && !r.Done.Contains(q.e)));
            try
            {
                EndKillCam();
                if (rebuild) Bastion.Client.Map.MapView.Current?.Rebuild(Events.CloneState(V));
                ShowSeen();
                See();
                control.Refresh();
            }
            catch (Exception again)
            {
                Debug.LogException(again);
                whole = true;
            }
            var ask = whole && Time.realtimeSinceStartup - askedAt >= AskEvery;
            Debug.LogError($"[sucesos] Falló al enseñar {item.e.T} ({err.GetType().Name}; {failed} seguidas): {left.Count} de sus {all.Count} sucesos a la vista sin enseñar, y se sigue{(ask ? "; se pide al anfitrión el estado entero" : "")}");
            if (!ask) return;
            askedAt = Time.realtimeSinceStartup;
            control.AskWhole();
        }

        /// <summary>`act` with whatever it throws said, not lost (the pump's ends, outside its go rounds).</summary>
        static void Guarded(Action act)
        {
            try
            {
                act();
            }
            catch (Exception err)
            {
                Debug.LogException(err);
            }
        }

        /// <summary>BASTION_FALLO_SUCESOS=Settle (the labs): that step of the pump throws, every time, to see the turn come back (Recover).</summary>
        static readonly string FailAt = System.Environment.GetEnvironmentVariable("BASTION_FALLO_SUCESOS");

        static void Fail(string step)
        {
            if (FailAt == step) throw new InvalidOperationException($"fallo de prueba en {step} (BASTION_FALLO_SUCESOS)");
        }

        /// <summary>One event played, whatever goes wrong in it.</summary>
        async Awaitable PlaySafe((GameEvent e, int? by, int epoch) item)
        {
            try
            {
                // With the sound's trace on (BASTION_SONIDO_TRAZA), each event as it starts playing, beside what it sounds.
                Bastion.Client.Audio.Sound.Note($"se toca {item.e.GetType().Name.Replace("Event", "")}");
                await Play(item.e, item.by, item.epoch);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception err)
            {
                Debug.LogException(err);
            }
        }

        /// <summary>
        /// docs/UX-RITMO.md, before an event plays (game.ts beforeActing): the result of the last enemy attack is read first;
        /// and an enemy that starts acting in sight is shown before it does (a pause after the previous one, the camera to
        /// it unless it is near or the player has the camera, and a still moment).
        /// </summary>
        async Awaitable BeforeActing(GameEvent e)
        {
            Fail("BeforeActing");
            if (FollowUp(e)) return;
            var hold = resultHold;
            resultHold = 0;
            var actor = EnemyActor(e);
            if (actor == null || actor.Id == lastActor)
            {
                if (hold > 0) await Wait(hold);
                return;
            }
            var first = lastActor == null;
            lastActor = actor.Id;
            // One that was in the last group's framing is in view already: only what is left of reading the last result.
            if (InGroupFrame(actor))
            {
                if (hold > 0) await Wait(hold);
                return;
            }
            groupFrame = null;
            await Wait(Math.Max(first ? 0 : Between, hold));
            await ShowEnemy(new List<Vector3> { Feet(actor.Id) });
        }

        /// <summary>
        /// The enemy that `e` makes act in sight in the enemy's turn (it moves, attacks, shouts, throws, keeps watch); null for
        /// anything else, also what only changes its mind (whom it hunts, where it faces, what it forgets: 31/10 #4, they
        /// took the pause and the camera, 2.3 s each, showing nothing).
        /// </summary>
        Unit EnemyActor(GameEvent e)
        {
            if (V.ActiveTeam != Teams.Alien || FollowUp(e)) return null;
            if (!(e is MovedEvent || e is ShotEvent || e is AbilityUsedEvent || e is ExplosiveEvent || e is StoneThrownEvent || e is PsiEvent || e is OverwatchEvent || e is HunkerEvent)) return null;
            var u = Unit(UnitOf(e));
            if (u == null || u.Team != Teams.Alien || !u.Alive) return null;
            var seen = ShownToSquad(u) || (e is MovedEvent m && m.Path.Any(p => IsVisible(p.X, p.Y)));
            return seen ? u : null;
        }

        bool InGroupFrame(Unit u)
        {
            if (groupFrame == null || control.Rig == null) return false;
            var f = groupFrame.Value;
            var at = Feet(u.Id);
            var reach = Math.Max(NearEnough, f.radius + Board.Tile);
            return (f.ids.Contains(u.Id) || Vector3.Distance(at, f.centre) <= reach) && Vector3.Distance(at, control.Rig.Target) <= reach;
        }

        /// <summary>The camera to where `points` are (unless near, or the player has had it lately), there, and a still moment.</summary>
        async Awaitable ShowEnemy(List<Vector3> points)
        {
            var rig = control.Rig;
            if (rig != null && points.Count > 0)
            {
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                var centre = bounds.center;
                var theirs = Time.unscaledTime - rig.TakenAt < PlayerCamera;
                if (!theirs && Vector3.Distance(centre, rig.Target) > NearEnough)
                {
                    rig.Focus(centre);
                    // Most of the way is enough: the still moment that follows lets it arrive (31/10 #4: 1.2 s at most before).
                    for (var i = 0; i < 16 && !rig.Settled; i++) await Wait(0.05f);
                }
            }
            await Wait(SettleTime);
        }

        /// <summary>An enemy attack just played: its result is to be read before the next thing starts.</summary>
        void NoteResult(GameEvent e)
        {
            Fail("NoteResult");
            if (V.ActiveTeam != Teams.Alien) return;
            if (e is ShotEvent s)
            {
                var shooter = Unit(s.Unit);
                var target = Unit(s.Target);
                if (shooter?.Team == Teams.Alien && (ShownToSquad(shooter) || (target != null && ShownToSquad(target)))) resultHold = s.Result == "miss" ? ReadMiss : ReadHit;
            }
            else if ((e is ExplosiveEvent || e is PsiEvent) && EnemyActor(e) != null) resultHold = ReadHit;
        }

        /// <summary>Whether `e` is a walk of one of the dead in the enemy's turn (they only bite: docs/ZOMBIS-PRIMERO.md).</summary>
        bool DeadWalker(GameEvent e)
        {
            if (!(e is MovedEvent m) || V.ActiveTeam != Teams.Alien) return false;
            var u = Unit(m.Unit);
            return u != null && u.Team == Teams.Alien && u.Alive && !AbilityTexts.ShootsFromRange(u);
        }

        /// <summary>
        /// The walks of the dead right after `item`'s, taken off the queue (none if it walks alone): the engine moves the
        /// dead with nobody in reach after those going for the squad, so theirs come in one run at the end of the turn. A
        /// door one of them opens on its way (its tileChanged and its noise) stays in the run (playtest 17/10 #46).
        /// </summary>
        List<(GameEvent e, int? by, int epoch)> WalkingWith(Round r, (GameEvent e, int? by, int epoch) item)
        {
            var run = new List<(GameEvent, int?, int)>();
            if (!DeadWalker(item.e)) return run;
            var all = queue.ToList();
            var n = 0;
            var last = 0;
            while (n < all.Count)
            {
                var e = all[n].e;
                if (DeadWalker(e)) last = ++n;
                else if (e is TileChangedEvent || e is NoiseEvent) n++;
                else break;
            }
            for (var i = 0; i < last; i++) run.Add(Take(r));
            return run;
        }

        /// <summary>
        /// The dead walking in one run (game.ts playGroup; playtest 16/10 #6): one framing over where they are and where they
        /// go, a still moment, and they all walk at once, each one's actions as one stretch, a little quicker. The doors they
        /// open go first, at once; their noises go on the view with the walks, in the engine's order (OnTheWalks).
        /// </summary>
        async Awaitable PlayGroup(Round r, List<(GameEvent e, int? by, int epoch)> all)
        {
            Fail("PlayGroup");
            var v = V;
            var doors = all.Where(q => q.e is TileChangedEvent).ToList();
            var items = all.Where(q => q.e is MovedEvent).ToList();
            var shown = items.Where(q => EnemyActor(q.e) != null).ToList();
            var hold = resultHold;
            resultHold = 0;
            if (shown.Count > 0)
            {
                var first = lastActor == null;
                lastActor = "walkers";
                await Wait(Math.Max(first ? 0 : Between, hold));
                Fresh(r);
                var points = new List<Vector3>();
                foreach (var q in shown)
                {
                    var m = (MovedEvent)q.e;
                    points.Add(Feet(m.Unit));
                    points.Add(m.Path.Count > 0 ? Board.TileToWorld(v, m.Path[m.Path.Count - 1]) : Feet(m.Unit));
                }
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                groupFrame = (new HashSet<string>(items.Select(q => ((MovedEvent)q.e).Unit)), bounds.center, bounds.size.magnitude / 2);
                await ShowEnemy(points);
            }
            else if (hold > 0) await Wait(hold);
            await SettleAll(r, doors.Select(q => (q.e, q.by, (int?)q.epoch)).ToList(), false);
            // Each one's walks as one: its two actions a single stretch, no stop between.
            var walks = new Dictionary<string, MovedEvent>();
            var order = new List<string>();
            foreach (var q in items)
            {
                var m = (MovedEvent)q.e;
                if (walks.TryGetValue(m.Unit, out var had)) walks[m.Unit] = new MovedEvent { Unit = m.Unit, Path = had.Path.Concat(m.Path).ToList(), Ap = had.Ap + m.Ap, Run = had.Run == true || m.Run == true ? true : (bool?)null };
                else
                {
                    walks[m.Unit] = m;
                    order.Add(m.Unit);
                }
            }
            groupPlans = PlanGroup(order.Select(id => walks[id]).ToList());
            grouped = true;
            current = items[0].e;
            var playing = order.Select(id => PlaySafe((walks[id], items[0].by, items[0].epoch))).ToList();
            try
            {
                foreach (var w in playing) await w;
            }
            finally
            {
                if (r.Load == loads)
                {
                    grouped = false;
                    groupPlans = null;
                    current = null;
                }
            }
            Fresh(r);
            // All of them where they stopped before the view syncs (playtest 21/10 #21: they walked in, vanished, and came
            // back all at once).
            var rest = OnTheWalks(all, doors);
            foreach (var q in rest) Apply(r, q.e);
            await SettleAll(r, rest.Select(q => (q.e, q.by, (int?)q.epoch)).ToList(), true);
        }

        /// <summary>
        /// What of a run of walks goes on the view once they have been seen (PlayGroup, PlayWalks): all but the doors they
        /// opened (`opened`, on it first, to be seen opening), in the engine's order, the noises of those doors with them. A
        /// noise turns whoever hears it towards it (NoiseEvent: Facing): on the view before a walk that came first, the walk
        /// turned them back, and the view faced elsewhere than the state (review of 10/11, the 0.12.16's lab).
        /// </summary>
        static List<(GameEvent e, int? by, int epoch)> OnTheWalks(List<(GameEvent e, int? by, int epoch)> all, List<(GameEvent e, int? by, int epoch)> opened)
        {
            var first = new HashSet<(GameEvent, int?, int)>(opened);
            return all.Where(q => !first.Contains(q)).ToList();
        }

        /// <summary>
        /// When each of a group's walkers sets off and where it stands a moment (game.ts planGroup): the engine planned them
        /// one after another (in `walks`' order), each from where the ones before ended, and they are played at once, at
        /// their own paces. Only the walks the squad sees (the others are not played); none without Arte's figures.
        /// </summary>
        Dictionary<string, WalkPlan.Plan> PlanGroup(List<MovedEvent> walks)
        {
            var units = Units;
            if (units == null) return null;
            var v = V;
            var ids = new List<string>();
            var walkers = new List<WalkPlan.Walker>();
            var paced = new List<Func<float, float[]>>();
            foreach (var e in walks)
            {
                var u = Unit(e.Unit);
                if (u == null || e.Path.Count == 0 || !(ShownToSquad(u) || e.Path.Any(p => IsVisible(p.X, p.Y)))) continue;
                var tiles = new List<Pos> { u.Pos };
                tiles.AddRange(e.Path);
                var id = u.Id;
                var from = u.Pos;
                ids.Add(id);
                paced.Add(pace => units.StepSeconds(id, from, e.Path, Gait(e), pace));
                walkers.Add(new WalkPlan.Walker
                {
                    Tiles = tiles.Select(p => Grid.NodeOf(v, p)).ToArray(),
                    Steps = units.StepSeconds(id, from, e.Path, Gait(e), WalkersPace),
                    Corners = tiles.Select((p, k) =>
                    {
                        if (k + 1 >= tiles.Count) return ((int, int)?)null;
                        var next = tiles[k + 1];
                        return next.X != p.X && next.Y != p.Y && next.Z == p.Z ? (Grid.NodeOf(v, new Pos { X = next.X, Y = p.Y, Z = p.Z }), Grid.NodeOf(v, new Pos { X = p.X, Y = next.Y, Z = p.Z })) : ((int, int)?)null;
                    }).ToArray(),
                });
            }
            if (walkers.Count == 0) return null;
            // Quicker if they would take too long all together: each step as MoveAlong plays it at that pace.
            var plans = WalkPlan.PlanHasted(haste => haste == 1 ? walkers : walkers.Select((w, i) => new WalkPlan.Walker { Tiles = w.Tiles, Steps = paced[i](WalkersPace * haste), Corners = w.Corners }).ToList());
            var map = new Dictionary<string, WalkPlan.Plan>();
            for (var i = 0; i < ids.Count; i++) map[ids[i]] = plans[i];
            return map;
        }

        /// <summary>The enemy's turn's walks, to be played at once (Choreograph): each walker's events in order, and all of them in the engine's.</summary>
        sealed class WalksEvent : GameEvent
        {
            public override string T => "ui:walks";
            public List<List<(GameEvent e, int? by, int epoch)>> Chains = new List<List<(GameEvent, int?, int)>>();
            public List<(GameEvent e, int? by, int epoch)> Items = new List<(GameEvent, int?, int)>();
        }

        /// <summary>
        /// The enemy's turn as it is to be seen (Ana, Arturo 31/10 #4 and 01/11 #10), as it begins: only the order on screen,
        /// the engine's results as they are. First, one by one and each whole, the bites of the dead already beside one of
        /// ours (FrontBites). Then the walks of the dead (patrols too), all at once (a WalksEvent), also those of the dead
        /// who then attack, each with what befalls it on its way: an overwatch shot, a fall, a trap, a door it opens. Then,
        /// in their order, one by one and each whole, the attacks of those who arrived (bites, blows, the Chillón's scream, a
        /// door beaten) and everything else. In their order too, not at once: whoever belongs to a pod found in the turn or
        /// arrives in it, one that has already attacked, and a walk through a tile that one of ours, felled by an attack
        /// still to be seen, or one that moves later on screen, would be standing on then.
        /// </summary>
        void Choreograph()
        {
            ChoreographDead();
            LivingTogether();
        }

        /// <summary>
        /// N3 (Producto, 22/11): the walks of the living that don't know of the squad and only walk (to look at a noise, back
        /// to their post: the guards after a fight with the dead, 22 s one after another), all at once too, as the dead's
        /// (a WalksEvent), where the first of them came: runs of such walks with nothing else between but what only turns
        /// someone or makes a noise. One that then stops to fire, uses something, or sees the squad (its concealment broken
        /// by it), or is shot at on the way, leaves the group and is seen whole, in its order. «Don't know of the squad»: it is
        /// still hidden, or the walker's group hasn't woken (Paths.OnPatrol). Only the order on screen, as Choreograph's.
        /// </summary>
        void LivingTogether()
        {
            var v = V;
            var all = queue.ToList();
            var end = all.FindIndex(q => q.e is TurnBeganEvent || q.e is MissionEndedEvent);
            if (end < 0) end = all.Count;
            var hidden = v.Concealed;
            var awake = new HashSet<string>(v.Pods.Where(p => p.Active).Select(p => p.Id));
            var groups = new List<(List<string> ids, Dictionary<string, List<int>> chains)>();
            var apart = new List<string>();
            Dictionary<string, List<int>> chains = null;
            List<string> order = null;
            var left = new HashSet<string>();
            string last = null;
            void Close()
            {
                if (order != null)
                {
                    var ids = order.Where(id => !left.Contains(id)).ToList();
                    if (ids.Count >= 2) groups.Add((ids, chains));
                    else apart.AddRange(ids.Select(id => $"{id} solo"));
                    apart.AddRange(left.Select(id => $"{id} se para"));
                }
                chains = null;
                order = null;
                last = null;
                left.Clear();
            }
            for (var i = 0; i < end; i++)
            {
                var e = all[i].e;
                if (e is PodActivatedEvent woke) awake.Add(woke.Pod);
                if (e is MovedEvent m && Unit(m.Unit) is Unit u && u.Team == Teams.Alien && u.Alive && AbilityTexts.ShootsFromRange(u)
                    && (hidden || string.IsNullOrEmpty(u.PodId) || !awake.Contains(u.PodId)) && !left.Contains(u.Id))
                {
                    chains ??= new Dictionary<string, List<int>>();
                    order ??= new List<string>();
                    if (!chains.TryGetValue(u.Id, out var chain))
                    {
                        chains[u.Id] = chain = new List<int>();
                        order.Add(u.Id);
                    }
                    chain.Add(i);
                    last = u.Id;
                    continue;
                }
                // What only changes someone's mind or makes a noise goes with the walker before it; before any, it stays put.
                if (e is TurnedEvent || e is ForgotEvent || e is NoiseEvent || (last != null && !(e is ShotEvent) && OnTheWay(e, last)))
                {
                    if (last != null) chains[last].Add(i);
                    continue;
                }
                if (e is ConcealmentBrokenEvent seen)
                {
                    hidden = false;
                    if (seen.By != null && chains != null && chains.ContainsKey(seen.By)) left.Add(seen.By);
                }
                // Fired at on its way, or acting itself after its walk: seen whole, in its order.
                if (e is ShotEvent shot && shot.Reaction && chains != null && chains.ContainsKey(shot.Target)) left.Add(shot.Target);
                if (Starter(e) is string acts && chains != null && chains.ContainsKey(acts)) left.Add(acts);
                Close();
            }
            Close();
            if (Rhythm && (groups.Count > 0 || apart.Count > 0))
                Debug.Log($"[ritmo] vivos que solo andan: {(groups.Count > 0 ? string.Join("; ", groups.Select(g => $"{g.ids.Count} a la vez ({string.Join(" ", g.ids)})")) : "ninguno a la vez")}{(apart.Count > 0 ? $"; en su orden: {string.Join(", ", apart)}" : "")}");
            if (groups.Count == 0) return;
            // Each group where its first event was, the rest of its events taken from where they were.
            var place = new Dictionary<int, WalksEvent>();
            var taken = new HashSet<int>();
            foreach (var (ids, gc) in groups)
            {
                var items = ids.SelectMany(id => gc[id]).OrderBy(i => i).ToList();
                place[items[0]] = new WalksEvent
                {
                    Chains = ids.Select(id => gc[id].Select(i => all[i]).ToList()).ToList(),
                    Items = items.Select(i => all[i]).ToList(),
                };
                taken.UnionWith(items);
            }
            queue.Clear();
            for (var i = 0; i < all.Count; i++)
            {
                if (place.TryGetValue(i, out var walks)) queue.Enqueue((walks, walks.Items[0].by, walks.Items[0].epoch));
                else if (!taken.Contains(i)) queue.Enqueue(all[i]);
            }
        }

        void ChoreographDead()
        {
            Fail("Choreograph");
            var v = V;
            var all = queue.ToList();
            var end = all.FindIndex(q => q.e is TurnBeganEvent || q.e is MissionEndedEvent);
            if (end < 0) end = all.Count;
            // (BASTION_RITMO: the turn's events as the engine gave them, for the measure; N3 of 22/11.)
            if (Rhythm) Debug.Log($"[ritmo] sucesos del turno enemigo: {string.Join(", ", all.Take(end).Select(q => q.e.T + (UnitOf(q.e) is string id && id != "" ? " " + id : "") + (q.e is ShotEvent sh ? ">" + sh.Target + (sh.Reaction ? " (reacción)" : "") : "")))}");
            var kept = new List<string>();
            var front = FrontBites(all, end, kept, out var biters);
            var pre = new HashSet<int>();
            var chains = new Dictionary<string, List<int>>();
            var order = new List<string>();
            // A walk that can't go with the others, what one does once it has stopped walking, who came or was found.
            var broken = new HashSet<string>();
            var stopped = new HashSet<string>();
            var late = new HashSet<string>();
            // Those raised or arrived in the turn so far: a walk that names one (a noise they hear) waits for them (B8, z67).
            var born = new HashSet<string>();
            var waiting = new HashSet<string>();
            // Where each walker began the turn (its chain's start): one whose walk doesn't go with the others still stands there.
            var startOf = new Dictionary<string, Pos>();
            // Where someone still stands when the walks play: one of ours felled after, one whose own walk comes after.
            var held = new HashSet<int>();
            var at = new Dictionary<string, Pos>();
            Pos Where(string id) => at.TryGetValue(id, out var p) ? p : Unit(id)?.Pos;
            string actor = null;
            var chaining = false;
            var started = false;
            for (var i = 0; i < end; i++)
            {
                // (The bites seen first are out of it: the walk one of them takes after its bite goes with the others.)
                if (front.Contains(i))
                {
                    started = true;
                    continue;
                }
                var e = all[i].e;
                // One of the dead raised this turn (R22, B8: «Unknown unit z67»): late as the ones that come; and not on the view
                // until its rising plays, so no walk played before it may name it.
                if (e is ReanimatedEvent risen && !string.IsNullOrEmpty(risen.Zombie?.Id))
                {
                    late.Add(risen.Zombie.Id);
                    born.Add(risen.Zombie.Id);
                }
                if (e is PatrolEvent || e is PodActivatedEvent || e is PodSplitEvent || e is SpawnedEvent)
                {
                    if (e is PodActivatedEvent pa) late.UnionWith(Woken(all, i, pa.Pod));
                    if (e is SpawnedEvent sp)
                    {
                        late.UnionWith(sp.Units.Select(x => x.Id));
                        born.UnionWith(sp.Units.Select(x => x.Id));
                    }
                    actor = null;
                    chaining = false;
                    started = true;
                    continue;
                }
                var who = Starter(e);
                if (who != null && who != actor)
                {
                    actor = who;
                    var u = Unit(who);
                    chaining = u != null && u.Alive && !AbilityTexts.ShootsFromRange(u) && !stopped.Contains(who) && !late.Contains(who);
                    started = true;
                }
                if (!started)
                {
                    pre.Add(i);
                    continue;
                }
                var moved = e as MovedEvent;
                if (chaining && OnTheWay(e, actor))
                {
                    if (!chains.TryGetValue(actor, out var chain))
                    {
                        chains[actor] = chain = new List<int>();
                        order.Add(actor);
                        if (Where(actor) is Pos start) startOf[actor] = start;
                    }
                    chain.Add(i);
                    if (moved != null && moved.Path.Any(p => held.Contains(Grid.NodeOf(v, p)))) broken.Add(actor);
                    // (R22, B8: the reaction shot's noise on a32's way heard by z67, raised before it but played after the walks.)
                    if (Mentions(e).Any(born.Contains)) waiting.Add(actor);
                }
                else
                {
                    if (chaining)
                    {
                        chaining = false;
                        stopped.Add(actor);
                    }
                    if (e is DiedEvent died && Unit(died.Unit) is Unit dead && dead.Team == Teams.Xcom && Where(dead.Id) is Pos fell) held.Add(Grid.NodeOf(v, fell));
                    // A door one of the dead breaks (cuadro 190): shut till its blow, which plays in its order after the walks; who
                    // goes through it after walks in its order too, not through the door still shut.
                    if (e is DoorBrokenEvent breaks) held.Add(Grid.NodeOf(v, breaks.Pos));
                    if (moved != null && Where(moved.Unit) is Pos from) held.Add(Grid.NodeOf(v, from));
                }
                if (moved != null && moved.Path.Count > 0) at[moved.Unit] = moved.Path[moved.Path.Count - 1];
            }
            // Those whose walks go in order (their way through someone, or waiting for one raised) still stand where they began
            // while the others walk: a walk over such a tile goes in order too, and so on (the 0.14.3's independent review, 8:
            // one waiting for a raised one could be walked through).
            for (var changed = true; changed;)
            {
                changed = false;
                var standing = new HashSet<int>(order.Where(id => (broken.Contains(id) || waiting.Contains(id)) && startOf.ContainsKey(id)).Select(id => Grid.NodeOf(v, startOf[id])));
                foreach (var id in order)
                {
                    if (broken.Contains(id) || waiting.Contains(id)) continue;
                    if (!chains[id].Any(i => all[i].e is MovedEvent m && m.Path.Any(p => standing.Contains(Grid.NodeOf(v, p))))) continue;
                    broken.Add(id);
                    changed = true;
                }
            }
            var walkers = order.Where(id => !broken.Contains(id) && !waiting.Contains(id) && chains[id].Any(i => all[i].e is MovedEvent)).ToList();
            var taken = new HashSet<int>(walkers.SelectMany(id => chains[id]));
            // Why each of the dead that walk in their order does, for the log (Arturo, 01/11 #5: «why didn't they all move at once?»).
            string Why(string id) => late.Contains(id) ? "recién llegados o descubiertos" : waiting.Contains(id) ? "esperan a uno levantado o llegado antes"
                : broken.Contains(id) ? "su camino pasa por donde aún hay alguien"
                : Unit(id) is Unit u && AbilityTexts.ShootsFromRange(u) ? "disparan" : stopped.Contains(id) ? "andan después de atacar" : "otros";
            var apart = all.Take(end).Where((q, i) => !pre.Contains(i) && !taken.Contains(i) && q.e is MovedEvent m && Unit(m.Unit)?.Team == Teams.Alien)
                .Select(q => ((MovedEvent)q.e).Unit).Distinct().GroupBy(Why).Select(g => $"{g.Count()} {g.Key}").ToList();
            var why = apart.Count > 0 ? $"; andan en su orden: {string.Join(", ", apart)}" : "";
            // And why those beside one of ours who don't bite first bite in their order (01/11 #10).
            var inOrder = kept.GroupBy(k => k).Select(g => $"{g.Count()} {g.Key}").ToList();
            if (inOrder.Count > 0) why += $"; muerden en su orden, aunque ya estaban al lado: {string.Join(", ", inOrder)}";
            if (walkers.Count == 0 && front.Count == 0)
            {
                if (apart.Count > 0 || inOrder.Count > 0) Debug.Log($"[ritmo] turno enemigo: ninguno anda a la vez{why}");
                return;
            }
            var walks = walkers.Count > 0 ? new WalksEvent
            {
                Chains = walkers.Select(id => chains[id].Select(i => all[i]).ToList()).ToList(),
                Items = taken.OrderBy(i => i).Select(i => all[i]).ToList(),
            } : null;
            queue.Clear();
            foreach (var i in pre.OrderBy(i => i)) queue.Enqueue(all[i]);
            foreach (var i in front.OrderBy(i => i)) queue.Enqueue(all[i]);
            if (walks != null) queue.Enqueue((walks, walks.Items[0].by, walks.Items[0].epoch));
            for (var i = 0; i < all.Count; i++)
                if (!pre.Contains(i) && !front.Contains(i) && !taken.Contains(i)) queue.Enqueue(all[i]);
            Debug.Log($"[ritmo] turno enemigo: {biters} muerden primero ({front.Count} sucesos), {walkers.Count} andan a la vez ({walks?.Items.Count ?? 0} sucesos), {all.Count - taken.Count - pre.Count - front.Count} después en orden{why}");
        }

        /// <summary>
        /// The bites of the dead already beside one of ours as the turn begins (Ana, Arturo 01/11 #10), to be seen first: the
        /// events of each one that starts its turn with a blow at hand on one of ours, from its first one to what it does
        /// next (a walk, another acting). Only if what it jumps over in the engine's order doesn't change it: none on one
        /// who walks, fires or falls in it, nor a blow that fells one touched in it. Not those found or arrived in the turn.
        /// `kept`, why each of the others that start so bites in its order; `biters`, how many go first.
        /// </summary>
        HashSet<int> FrontBites(List<(GameEvent e, int? by, int epoch)> all, int end, List<string> kept, out int biters)
        {
            var front = new HashSet<int>();
            biters = 0;
            var seen = new HashSet<string>();
            var late = new HashSet<string>();
            // Those raised or arrived in the turn so far: a bite that names one (a noise they hear) can't go before them (B8).
            var born = new HashSet<string>();
            // Who the events jumped over touch, and those of them whose place matters: who walks, fires on overwatch or falls.
            var touched = new HashSet<string>();
            var fixedOnes = new HashSet<string>();
            var started = false;
            for (var i = 0; i < end; i++)
            {
                var e = all[i].e;
                if (e is PodActivatedEvent pa) late.UnionWith(Woken(all, i, pa.Pod));
                if (e is SpawnedEvent sp)
                {
                    late.UnionWith(sp.Units.Select(x => x.Id));
                    born.UnionWith(sp.Units.Select(x => x.Id));
                }
                // (One raised this turn: late too, as above.)
                if (e is ReanimatedEvent risen && !string.IsNullOrEmpty(risen.Zombie?.Id))
                {
                    late.Add(risen.Zombie.Id);
                    born.Add(risen.Zombie.Id);
                }
                var who = Starter(e);
                if (who != null && seen.Add(who) && !(e is MovedEvent) && Unit(who) is Unit u && u.Alive && !AbilityTexts.ShootsFromRange(u))
                {
                    var j = i + 1;
                    while (j < end && !(Starter(all[j].e) is string other && other != who) && !(all[j].e is PatrolEvent || all[j].e is PodActivatedEvent || all[j].e is PodSplitEvent || all[j].e is SpawnedEvent)
                        && !(all[j].e is MovedEvent own && own.Unit == who)) j++;
                    var block = all.Skip(i).Take(j - i).Select(q => q.e).ToList();
                    if (block.Any(x => x is ShotEvent s && !s.Reaction && s.Unit == who && DeadsBlow(s) && Unit(s.Target)?.Team != Teams.Alien))
                    {
                        // (La Camilla's downed fall too: a later bite on them isn't one at the same time; 0.14.11.)
                        var fell = new HashSet<string>(block.OfType<DiedEvent>().Select(d => d.Unit).Concat(block.OfType<DownedEvent>().Select(d => d.Unit)));
                        var clash = block.SelectMany(Touches).Where(touched.Contains).Distinct().ToList();
                        var fells = clash.Any(fell.Contains);
                        if (!late.Contains(who) && !fells && !clash.Any(fixedOnes.Contains) && !block.SelectMany(Mentions).Any(born.Contains))
                        {
                            for (var k = i; k < j; k++) front.Add(k);
                            biters++;
                            started = true;
                            i = j - 1;
                            continue;
                        }
                        kept.Add(late.Contains(who) ? "recién llegados o descubiertos" : fells ? "tumban a quien otro ataca antes" : "su presa anda, dispara o cae antes");
                    }
                }
                if (who != null || e is PatrolEvent || e is PodActivatedEvent || e is PodSplitEvent || e is SpawnedEvent) started = true;
                // (What comes before anybody acts stays before these bites: it isn't jumped over.)
                if (!started) continue;
                touched.UnionWith(Touches(e));
                if (e is MovedEvent || e is DiedEvent || e is DownedEvent || e is FellEvent || e is ReanimatedEvent || e is ShotEvent { Reaction: true }) fixedOnes.UnionWith(Touches(e).Take(1));
            }
            return front;
        }

        /// <summary>Whom `e` is about (its unit, and a shot's target); none for what only changes an enemy's mind or a noise.</summary>
        static IEnumerable<string> Touches(GameEvent e)
        {
            if (e is HuntingEvent || e is ForgotEvent || e is TurnedEvent || e is NoiseEvent) yield break;
            if (UnitOf(e) is string id && id != "") yield return id;
            if (e is ShotEvent s && !string.IsNullOrEmpty(s.Target)) yield return s.Target;
        }

        /// <summary>Every unit `e` names, a noise's hearers too: those the view must already have to take it (B8).</summary>
        static IEnumerable<string> Mentions(GameEvent e)
        {
            if (UnitOf(e) is string id && id != "") yield return id;
            if (e is ShotEvent s && !string.IsNullOrEmpty(s.Target)) yield return s.Target;
            if (e is NoiseEvent n && n.Heard != null)
                foreach (var heard in n.Heard) yield return heard;
        }

        /// <summary>
        /// Whom a contact in `all` before `upTo` wakes: those a split there gave the new group (PodSplitEvent: «p3» leaves «p3.1»
        /// with those who saw, not yet on the view; Ana's #4 of 1/11), else the group as the view has it.
        /// </summary>
        List<string> Woken(List<(GameEvent e, int? by, int epoch)> all, int upTo, string pod) =>
            all.Take(upTo).Select(q => q.e).OfType<PodSplitEvent>().LastOrDefault(x => x.Into == pod)?.Units ?? V.Pods.FirstOrDefault(p => p.Id == pod)?.UnitIds ?? new List<string>();

        /// <summary>The enemy that `e` starts something with (a walk, an attack, an ability, a throw); null for anything else.</summary>
        string Starter(GameEvent e)
        {
            var id = e is MovedEvent m ? m.Unit
                : e is ShotEvent s && !s.Reaction ? s.Unit
                : e is AbilityUsedEvent a ? a.Unit
                : e is ExplosiveEvent x ? x.Unit
                : e is StoneThrownEvent st ? st.Unit
                : e is PsiEvent p ? p.Unit
                : null;
            return id != null && Unit(id)?.Team == Teams.Alien ? id : null;
        }

        /// <summary>
        /// Whether `e` belongs to `walker`'s walk: a stretch of it, a shot at it on overwatch, what follows (a fall, a door, a
        /// trap, the fire), and what only changes its mind on the way (it forgets, it turns: one that walked, forgot and
        /// walked on went apart, «andan después de atacar», 01/11 #10).
        /// </summary>
        static bool OnTheWay(GameEvent e, string walker) =>
            e is MovedEvent m ? m.Unit == walker
            : e is ShotEvent s ? s.Reaction && s.Target == walker
            : FollowUp(e) || e is TrapSprungEvent || e is BurnedEvent || e is MarkedEvent || e is RupturedEvent || e is HealedEvent || e is RefundEvent || e is SuppressionEndedEvent || e is HuntingEvent
                || e is ForgotEvent || e is TurnedEvent;

        /// <summary>
        /// The enemy's turn's walks at once (Choreograph; Ana, Arturo 31/10 #4): the camera back over all the squad sees of
        /// them (the fog's don't count), the doors on their way open, and each walker plays its walk with what befalls it
        /// on the way, all at the same time, planned so nobody walks through anybody. All of them stand where they stopped
        /// before the view takes it; the newcomers are called out once; and the camera comes back for the attacks.
        /// </summary>
        async Awaitable PlayWalks(Round r, WalksEvent w, int? by, int epoch)
        {
            Fail("PlayWalks");
            var v = V;
            // Those of the dead that attack once arrived (their attacks come next, one by one: Choreograph) and whom: the
            // framing is theirs when there are any in sight, not every walker's far off (Arturo, 14/11: «Durante el
            // ataque la cámara se alejó… Acercar la cámara para encuadrar el ataque»).
            var walkers = new HashSet<string>(w.Items.Where(q => q.e is MovedEvent).Select(q => ((MovedEvent)q.e).Unit));
            var attacks = new List<(string unit, string target)>();
            foreach (var (next, _, _) in queue)
            {
                if (next is TurnBeganEvent || next is MissionEndedEvent) break;
                if (next is ShotEvent attack && walkers.Contains(attack.Unit)) attacks.Add((attack.Unit, attack.Target));
            }
            var striking = new HashSet<string>(attacks.Select(a => a.unit));
            var points = new List<Vector3>();
            var near = new List<Vector3>();
            foreach (var q in w.Items)
            {
                if (!(q.e is MovedEvent m) || Unit(m.Unit) is not Unit u) continue;
                var these = striking.Contains(u.Id) ? near : points;
                if (ShownToSquad(u)) these.Add(Feet(u.Id));
                these.AddRange(m.Path.Where(p => IsVisible(p.X, p.Y)).Select(p => Board.TileToWorld(v, p)));
            }
            var closer = near.Count > 0;
            if (closer)
            {
                foreach (var (_, whom) in attacks)
                    if (Unit(whom) is Unit struck && ShownToSquad(struck)) near.Add(Feet(struck.Id));
                points = near;
            }
            else points.AddRange(near);
            var hold = resultHold;
            resultHold = 0;
            var framed = false;
            var from = Time.time;
            if (points.Count > 0)
            {
                var first = lastActor == null;
                lastActor = "walkers";
                await Wait(Math.Max(first ? 0 : Between, hold));
                framed = await FrameAll(points, closer);
            }
            else if (hold > 0) await Wait(hold);
            Fresh(r);
            // The doors they open on their way, first and at once (playtest 17/10 #46); the noise each makes isn't played in a
            // walker's chain, and goes on the view with the walks, in the engine's order (OnTheWalks).
            var opened = w.Items.Where(q => q.e is TileChangedEvent).ToList();
            var doorTiles = opened.Select(q => ((TileChangedEvent)q.e).Pos).ToList();
            var doors = new HashSet<(GameEvent, int?, int)>(w.Items.Where(q => q.e is TileChangedEvent || q.e is NoiseEvent n && doorTiles.Any(t => Grid.SamePos(t, n.Tile))));
            await SettleAll(r, opened.Select(q => (q.e, q.by, (int?)q.epoch)).ToList(), false);
            // Each walker's whole walk for the plan; each plays its own stretches, with what befalls it between them.
            var whole = w.Chains.Select(c => c.Where(q => q.e is MovedEvent).Select(q => (MovedEvent)q.e).ToList())
                .Select(ms => new MovedEvent { Unit = ms[0].Unit, Path = ms.SelectMany(x => x.Path).ToList(), Ap = ms.Sum(x => x.Ap), Run = ms.Any(x => x.Run == true) ? true : (bool?)null }).ToList();
            using (MPlan.Auto()) groupPlans = PlanGroup(whole);
            walked.Clear();
            grouped = true;
            walking = true;
            current = w;
            var before = new HashSet<string>(v.Units.Where(a => a.Alive && a.Team == Teams.Alien && control.Visible(a)).Select(a => a.Id));
            var walkFrom = Time.time;
            var plays = w.Chains.Select(c => PlayChain(c, doors)).ToList();
            try
            {
                foreach (var p in plays) await p;
            }
            finally
            {
                if (r.Load == loads)
                {
                    grouped = false;
                    walking = false;
                    groupPlans = null;
                    walked.Clear();
                    current = null;
                }
            }
            Fresh(r);
            // All of them where they stopped before the view syncs (playtest 21/10 #21).
            var settleFrom = Time.time;
            var rest = OnTheWalks(w.Items, opened);
            foreach (var q in rest) Apply(r, q.e);
            await SettleAll(r, rest.Select(q => (q.e, q.by, (int?)q.epoch)).ToList(), true);
            await AnnounceSighted(rest.FirstOrDefault(q => q.e is MovedEvent).e ?? w, by, before, epoch);
            Fresh(r);
            Debug.Log($"[ritmo] paseos: encuadre {walkFrom - from:0.0} s, andar {settleFrom - walkFrom:0.0} s, después {Time.time - settleFrom:0.0} s");
            // The attacks next, one by one, the camera on each (BeforeActing): out of this framing, and nearer again.
            groupFrame = null;
            if (framed) control.Rig?.RestoreZoom();
        }

        /// <summary>One walker's part of the walks: its stretches with nothing between them as one, and what befalls it played where it does.</summary>
        async Awaitable PlayChain(List<(GameEvent e, int? by, int epoch)> chain, HashSet<(GameEvent, int?, int)> doors)
        {
            var mine = chain.Where(q => !doors.Contains(q)).ToList();
            for (var k = 0; k < mine.Count; k++)
            {
                var q = mine[k];
                if (q.e is MovedEvent m)
                {
                    var path = new List<Pos>(m.Path);
                    var ap = m.Ap;
                    var run = m.Run == true;
                    while (k + 1 < mine.Count && mine[k + 1].e is MovedEvent next)
                    {
                        path.AddRange(next.Path);
                        ap += next.Ap;
                        run |= next.Run == true;
                        k++;
                    }
                    await PlaySafe((new MovedEvent { Unit = m.Unit, Path = path, Ap = ap, Run = run ? true : (bool?)null }, q.by, q.epoch));
                }
                else await PlaySafe(q);
            }
        }

        /// <summary>
        /// The camera over all of `points` (unless the player has had it lately): to their middle and back until all are in
        /// view, there, and a still moment; whether it went back (to come nearer again after).
        /// </summary>
        async Awaitable<bool> FrameAll(List<Vector3> points, bool closer = false)
        {
            var rig = control.Rig;
            var moved = false;
            if (rig != null && Time.unscaledTime - rig.TakenAt >= PlayerCamera)
            {
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                rig.Focus(bounds.center);
                rig.FrameZoom(bounds.center, points, closer: closer);
                moved = true;
                for (var i = 0; i < 20 && !rig.Arrived; i++) await Wait(0.05f);
            }
            if (Rhythm) Debug.Log($"[ritmo] encuadre de los que andan: {(moved ? "la cámara va" : "la cámara es del jugador")} ({points.Count} puntos; tomada hace {(rig != null ? Time.unscaledTime - rig.TakenAt : -1):0.0} s)");
            await Wait(SettleTime);
            return moved;
        }

        /// <summary>
        /// The arrivals (`spawned`) or the contacts (`podActivated`) that follow `item`, of its kind: seen at once (playtest
        /// 18/10 #6); and those boarding La Lata, gone by its door at once (Arturo, 31/10 #1).
        /// </summary>
        List<(GameEvent e, int? by, int epoch)> SameMoment(Round r, (GameEvent e, int? by, int epoch) item)
        {
            var run = new List<(GameEvent, int?, int)>();
            var kind = item.e.GetType();
            if (!(item.e is SpawnedEvent) && !(item.e is PodActivatedEvent) && !(item.e is EvacuatedEvent)) return run;
            while (queue.Count > 0 && queue.Peek().e.GetType() == kind) run.Add(Take(r));
            return run;
        }

        /// <summary>A moment's arrivals or contacts at once: one framing over all of them in sight, then each plays at the same time.</summary>
        async Awaitable PlayTogether(Round r, List<(GameEvent e, int? by, int epoch)> all)
        {
            Fail("PlayTogether");
            var v = V;
            var points = new List<Vector3>();
            foreach (var q in all)
            {
                if (q.e is SpawnedEvent sp) points.AddRange(sp.Units.Where(u => IsVisible(u.Pos.X, u.Pos.Y)).Select(u => Board.TileToWorld(v, u.Pos)));
                else if (q.e is PodActivatedEvent pa)
                {
                    // Those of the pod the squad sees (PlayContact).
                    var pod = v.Pods.FirstOrDefault(p => p.Id == pa.Pod);
                    points.AddRange((pod?.UnitIds ?? new List<string>()).Select(Unit).Where(m => m != null && m.Alive && ShownToSquad(m)).Select(m => Board.TileToWorld(v, m.Pos)));
                }
            }
            if (points.Count > 0 && (v.ActiveTeam == Teams.Alien || all.Any(q => q.by == control.MySlot))) await ShowEnemy(points);
            Fresh(r);
            grouped = true;
            current = all[0].e;
            var plays = all.Select(PlaySafe).ToList();
            try
            {
                foreach (var p in plays) await p;
            }
            finally
            {
                if (r.Load == loads)
                {
                    grouped = false;
                    current = null;
                }
            }
            Fresh(r);
            // All of them aboard: La Lata goes, before the boarding is on the view (as one alone does: EvacuatedEvent).
            if (all[0].e is EvacuatedEvent && !NextBoards())
            {
                await LataLeaves();
                Fresh(r);
            }
            foreach (var q in all)
            {
                NoteResult(q.e);
                await Settle(r, q.e, q.by, q.epoch);
            }
        }

        /// <summary>
        /// The others of the dead round one of ours that one of them has started to eat (Ana, Arturo 01/11 #6; only on the
        /// screen, the rules move nobody): nearest first, those beside the body with room by it kneel and eat too (Arte's
        /// CanJoinFeed and JoinFeed, which keeps each one's place); those two tiles or less off who can't, reach for it from
        /// where they stand (ReachFor). Those the squad doesn't see, nothing. Each until it has been seen.
        /// </summary>
        List<Awaitable> Crowd(Unit body, Unit killer)
        {
            var units = Units;
            var joined = new List<Awaitable>();
            if (units == null) return joined;
            var near = V.Units.Where(z => z.Alive && z.Team == Teams.Alien && z.Id != killer.Id && Content.Templates[z.Template].Undead && z.Pos.Z == body.Pos.Z && ShownToSquad(z))
                .Select(z => (z, far: Math.Max(Math.Abs(z.Pos.X - body.Pos.X), Math.Abs(z.Pos.Y - body.Pos.Y)))).Where(n => n.far <= 2).OrderBy(n => n.far);
            foreach (var (z, _) in near)
                joined.Add(units.CanJoinFeed(z.Id, body.Id) ? units.JoinFeed(z.Id, body.Id, stop) : units.ReachFor(z.Id, body.Id, stop));
            return joined;
        }

        /// <summary>Whether the next event is another soldier boarding La Lata (then it waits for them).</summary>
        bool NextBoards() => queue.Count > 0 && queue.Peek().e is EvacuatedEvent;

        /// <summary>
        /// How long the camera follows La Lata pulling away (Arturo, 31/10 #1: 2 to 3 s), how far round it turns meanwhile,
        /// and how far from its bay it goes after it (tiles): no further, so that La Lata drives out of the picture and the
        /// camera isn't taken off the map with it, over roofs and into the fog.
        /// </summary>
        const float FollowLata = 2.5f;
        const float FollowTurn = 20f;
        const float FollowReach = 6;

        /// <summary>
        /// La Lata pulling away off the map (game.ts busLeaves: Arte's MapView.LataDeparts, 2.55 s; at once without it), the
        /// camera after it for a moment, turning a little as it goes to end up behind it (Arturo, 31/10 #1); a move of the
        /// player's lets it go.
        /// </summary>
        /// <summary>How many tiles beyond what the camera ends on after La Lata goes, to show it under the stage's card.</summary>
        const float UnderCard = 3.5f;

        async Awaitable LataLeaves()
        {
            var map = Bastion.Client.Map.MapView.Current;
            control.Film = true;
            if (map?.LataAt is Vector3 bus) control.Sfx.Vehicle(bus);
            if (map == null) return;
            var going = map.LataDeparts(stop);
            var rig = control.Rig;
            var from = map.LataAt;
            if (rig != null && map.LataAt is Vector3 start)
            {
                var epoch = rig.Epoch;
                // The way it turns, once it is on its way: round towards its back, whichever side of the screen it heads for.
                var turn = 0f;
                for (var t = 0f; t < FollowLata && rig.Epoch == epoch; t += Time.deltaTime)
                {
                    if (!(map.LataAt is Vector3 at)) break;
                    var went = new Vector3(at.x - start.x, 0, at.z - start.z);
                    rig.Focus(start + Vector3.ClampMagnitude(went, FollowReach * Board.Tile));
                    if (turn == 0 && went.sqrMagnitude > 0.09f) turn = Vector3.Dot(went, rig.Camera.transform.right) > 0 ? -FollowTurn : FollowTurn;
                    rig.Turn(turn * Time.deltaTime / FollowLata);
                    await Awaitable.NextFrameAsync(stop);
                }
            }
            await going;
            // Gone: the camera back on whoever stays outside, else where La Lata stood (Producto, 18/11: it ended over empty
            // rocks, where it had followed La Lata to; so since the 0.13.0).
            var outside = V.Units.FirstOrDefault(u => u.Alive && u.Team == Teams.Xcom && u.Automaton == null && !u.Captive);
            if (rig != null && (outside != null || from != null))
            {
                // A little beyond it, so it shows under the stage's card, which takes the screen's middle.
                var ahead = rig.Camera.transform.forward;
                ahead.y = 0;
                var spot = outside != null ? Feet(outside.Id) : from.Value;
                rig.Focus(spot + ahead.normalized * (UnderCard * Board.Tile));
            }
        }

        /// <summary>What a blast leaves on everyone it caught, right after its `explosive`, taken off the queue; none unless at least two.</summary>
        List<(GameEvent e, int? by, int epoch)> BlastResults(Round r)
        {
            var all = queue.ToList();
            var n = 0;
            while (n < all.Count && (all[n].e is DamagedEvent || all[n].e is DiedEvent || all[n].e is DownedEvent || all[n].e is StunnedEvent)) n++;
            var run = new List<(GameEvent, int?, int)>();
            if (n < 2) return run;
            for (var i = 0; i < n; i++) run.Add(Take(r));
            return run;
        }

        /// <summary>A blast's results at once (playtest 15/10 #16): everyone it caught is hit together, then all who die fall together.</summary>
        async Awaitable PlayBlast(Round r, List<(GameEvent e, int? by, int epoch)> items)
        {
            Fail("PlayBlast");
            grouped = true;
            try
            {
                foreach (var falls in new[] { false, true })
                {
                    var these = items.Where(q => (q.e is DiedEvent || q.e is DownedEvent) == falls).ToList();
                    if (these.Count == 0) continue;
                    current = these[0].e;
                    var plays = these.Select(PlaySafe).ToList();
                    foreach (var p in plays) await p;
                }
            }
            finally
            {
                if (r.Load == loads)
                {
                    grouped = false;
                    current = null;
                }
            }
            Fresh(r);
            foreach (var q in items)
            {
                NoteResult(q.e);
                await Settle(r, q.e, q.by, q.epoch);
            }
        }

        /// <summary>What a played event leaves behind (game.ts settle): View has it, the figures, the sight and the HUD follow.</summary>
        /// <remarks>`epoch`: the camera's as the event began to play (none: now); the player who moved it since keeps it.</remarks>
        Awaitable Settle(Round r, GameEvent e, int? by, int? epoch = null)
        {
            return SettleAll(r, new List<(GameEvent, int?, int?)> { (e, by, epoch) }, false);
        }

        /// <summary>
        /// Settle for events seen together (the walks' rest, a group's walkers, the doors on their way): what each one leaves
        /// behind, one by one, and the map, the sight and the HUD once for all of them. One by one, each did them all again:
        /// eighty of the dead walking were 3 s in one frame (Red and Arte, 7/11: RendimientoLab.Parones). Already applied
        /// (`applied`), the state is the same from one to the next, and so is what was seen: the newcomers' callout comes with
        /// the first, as it did. Otherwise each is applied in turn, and the callout says all that they showed.
        /// </summary>
        async Awaitable SettleAll(Round r, List<(GameEvent e, int? by, int? epoch)> items, bool applied)
        {
            Fresh(r);
            Fail("Settle");
            if (items.Count == 0) return;
            // Who was in sight until these events, for the newcomers' callouts (AnnounceSighted).
            var before = new HashSet<string>(V.Units.Where(a => a.Alive && a.Team == Teams.Alien && control.Visible(a)).Select(a => a.Id));
            var rebuild = false;
            foreach (var (e, by, _) in items) rebuild |= Leave(r, e, by, applied);
            // A door, a wall, a floor changed: the map rebuilds those tiles and what stood on them (Arte's MapView.Rebuild);
            // a siege's door or barricade struck, its wear (the bags knocked off, MapBuilder.DrawSiege); a search, what was
            // searched as it stays (mapView.ts searchedSeen: the furniture open, the crate, the boot, the shop's shelves).
            // A copy: the map keeps the state it drew to tell the next change, and the events change View in place (with
            // View itself, from the second change on it compared View with View and drew nothing). Once for all of them:
            // it tells every change since the last.
            if (rebuild)
                using (MRebuild.Auto()) Bastion.Client.Map.MapView.Current?.Rebuild(Events.CloneState(V));
            using (MSettle.Auto())
            {
                ShowSeen();
                See();
                control.Refresh();
            }
            var (first, firstBy, firstEpoch) = items[0];
            await AnnounceSighted(first, firstBy, before, firstEpoch ?? (control.Rig != null ? control.Rig.Epoch : 0));
            foreach (var (e, by, _) in items)
            {
                Fresh(r);
                await After(e, by);
                r.Done.Add(e);
            }
            Fresh(r);
        }

        /// <summary>El herido set down on La Lata's tile (U25): their Boarded, next, says nothing (Lore's SetDownAboard said it).</summary>
        string setDownAboard;

        /// <summary>La llave's key on the floor (U22; GameState.FloorGear), or null; in another fight, null.</summary>
        static DroppedGear KeyLying(GameState s) => s.Mission.KeyArmory == true ? (s.FloorGear ?? new List<DroppedGear>()).FirstOrDefault(d => d.Gear.Kind == GearKinds.Key) : null;

        /// <summary>«LLAVE AL SUELO»'s height over its tile (m): above the heads of whoever stands or crouches there.</summary>
        const float KeyFloatHeight = 2.3f;

        /// <summary>
        /// What one event leaves behind but the map, the sight and the HUD (SettleAll): View has it (unless `applied`), and
        /// what it says, the plans, the backpack. Whether the map has to be drawn again.
        /// </summary>
        bool Leave(Round r, GameEvent e, int? by, bool applied)
        {
            var call = V.EvacCall;
            var floorBefore = new HashSet<string>((V.Dropped ?? new List<DroppedLoot>()).Select(d => d.Id));
            var gearBefore = e is DiedEvent ? new HashSet<string>((V.FloorGear ?? new List<DroppedGear>()).Select(d => d.Gear.Id)) : null;
            var keyBefore = KeyLying(V) != null;
            // Mordido's (U23): cured, and the turns left, before the event; whether it is the bitten turning.
            var curedBefore = V.Mission.Cured == true;
            var biteBefore = V.Mission.BiteTurns;
            var turning = e is DiedEvent dies && V.Mission.Bitten == true && V.Mission.Cured != true && V.Mission.BiteTurns == 0 && dies.Unit == V.Mission.ObjectiveUnit;
            var splitLost = Rules.SplitLost(V);
            if (!applied) Apply(r, e);
            if (e is PodSplitEvent split) splitFrom[split.Into] = split.Pod;
            // A soldier falls and their rucksack stays on the floor (#49), said once; in a run, all they carried, on their
            // body (RunPack.Fallen; U12, Lore's line).
            if (e is DiedEvent died && (V.Dropped ?? new List<DroppedLoot>()).Any(d => d.From == died.Unit && !floorBefore.Contains(d.Id)) && Unit(died.Unit) is Unit fallen) Log(Lore.FallenPackLine(fallen.Name), "#ff8a78");
            else if (e is DiedEvent fell && (V.FloorGear ?? new List<DroppedGear>()).Any(d => d.From == fell.Unit && !gearBefore.Contains(d.Gear.Id)) && Unit(fell.Unit) is Unit kit) Log(Lore.FallenKitLine(kit.Name), "#ff8a78");
            // La llave's key come down to the floor (U22): with the pack of one of ours who fell (G16, the way it does in a
            // game), or a body risen. Said here, with the event on View, so the objective's card changes in the same
            // refresh (Producto, 19/11: not a while after); over it as the important ones are (a weapon found's plate),
            // above the heads of whoever stands there.
            if ((e is DiedEvent || e is ReanimatedEvent) && !keyBefore && KeyLying(V) is DroppedGear dropped)
            {
                Log(Lore.KeyText.Dropped, "#ffd23a");
                if (IsVisible(dropped.Pos.X, dropped.Pos.Y)) Float(Board.TileToWorld(V, dropped.Pos, KeyFloatHeight), Lore.KeyText.DroppedFloat, "callout", CombatController.KeyIcon);
            }
            // Mordido (U23), with the event on View so the objective's card changes in the same refresh: cured (the antiviral
            // used on them), the count's warning at 2 and 1, and turned. Over them as the important ones (La llave's plate).
            if (V.Mission.Bitten == true && Unit(V.Mission.ObjectiveUnit) is Unit bitten)
            {
                if (!curedBefore && V.Mission.Cured == true && e is GearUsedEvent used)
                {
                    Log(Lore.BiteText.Cured(Unit(used.Unit)?.Name ?? bitten.Name, bitten.Name), "#6dff9a");
                    if (IsVisible(bitten.Pos.X, bitten.Pos.Y)) Float(Board.TileToWorld(V, bitten.Pos, KeyFloatHeight), Lore.BiteText.CuredFloat, "callout", CombatController.AntiviralIcon);
                }
                if (V.Mission.Cured != true && V.Mission.BiteTurns != biteBefore && V.Mission.BiteTurns is int left && left >= 1 && left <= 2 && bitten.Alive)
                    Log(Lore.BiteText.Warn(bitten.Name, left), "#ff6b5a");
                if (turning)
                {
                    Log(Lore.BiteText.Turned(bitten.Name), "#ff6b5a");
                    if (IsVisible(bitten.Pos.X, bitten.Pos.Y)) Float(Board.TileToWorld(V, bitten.Pos, KeyFloatHeight), Lore.BiteText.TurnedFloat, "callout", Bastion.UI.Hud.UnitFlags.BiteIcon);
                }
            }
            // Separados (U27): a group all fallen, Lore's line with all their names, as the objective's card turns red in the
            // same refresh. Not those left behind as La Lata goes (EvacDepartedEvent comes first): the end says it.
            if (!splitLost && V.Mission.EvacDone != true && Rules.SplitLost(V) && FallenGroup(V) is List<Unit> gone) Log(Lore.SplitText.Lost(gone.Select(u => u.Name).ToList()), "#ff6b5a");
            // El herido (U25, Lore's words; with the event on View, so the card changes in the same refresh): carried, passed
            // on, set down (in La Lata, «sube a La Lata», and then not their own Boarded line too), and fallen with whoever
            // carried them, over the tile with the important plate.
            if (e is CarriedEvent carried && Unit(carried.Target) is Unit hurt && Unit(carried.Unit) is Unit bearer)
            {
                var from = carried.From != null ? Unit(carried.From) : null;
                Log(from != null ? Lore.WoundedText.Passed(from.Name, bearer.Name, hurt.Name) : Lore.WoundedText.Carried(bearer.Name, hurt.Name), PlayerColor(bearer.Owner ?? control.MySlot));
            }
            if (e is SetDownEvent down && Unit(down.Target) is Unit put && Unit(down.Unit) is Unit putter)
            {
                if (down.Fell == true)
                {
                    Log(Lore.WoundedText.Fell(putter.Name, put.Name), "#ffd23a");
                    if (IsVisible(down.Tile.X, down.Tile.Y)) Float(Board.TileToWorld(V, down.Tile, KeyFloatHeight), Lore.WoundedText.FellFloat, "callout");
                }
                else if (Rules.LaLataHere(V) && Abilities.InEvacZone(V, down.Tile))
                {
                    Log(Lore.WoundedText.SetDownAboard(putter.Name, put.Name), "#6dff9a");
                    setDownAboard = put.Id;
                }
                else Log(Lore.WoundedText.SetDown(putter.Name, put.Name), PlayerColor(putter.Owner ?? control.MySlot));
            }
            // The armoury opened with the key (U22): said over its door with the same plate, the other moment that changes
            // the mission (Producto, 19/11), and in the log; here, so the card ticks its step in the same refresh.
            if (e is UnlockedEvent opened)
            {
                if (Unit(opened.Unit) is Unit who) Log(Lore.KeyText.Unlocked(who.Name), "#6dff9a");
                if (IsVisible(opened.Tile.X, opened.Tile.Y)) Float(Board.TileToWorld(V, opened.Tile, KeyFloatHeight), Lore.KeyText.UnlockedFloat, "callout", CombatController.KeyIcon);
            }
            // A find with the backpack full stays on the floor (docs/FASE8.md §C).
            if ((e is SearchedEvent || e is RoomSearchedEvent) && by == control.MySlot)
            {
                var who = Unit(e is SearchedEvent se ? se.Unit : ((RoomSearchedEvent)e).Unit);
                var left = (V.Dropped ?? new List<DroppedLoot>()).FirstOrDefault(d => !floorBefore.Contains(d.Id) && who != null && d.Pos.X == who.Pos.X && d.Pos.Y == who.Pos.Y && d.Pos.Z == who.Pos.Z);
                if (left != null) control.PackFull(who.Id, left.Id, Lore.PackFullLine(left.Loot));
            }
            // The next thing of a rucksack being taken, a swap's find (CombatController.Pack).
            control.LootSettled(e, by, V);
            // A call nobody answered lapses with the squad's turn.
            if (e is TurnBeganEvent && call != null && V.EvacCall == null) Log(Lore.EvacText.Lapsed, "#ffc93a");
            // N19 (cuadro 236): an Asedio's La Lata come at its turn makes its noise, as any other stage's at its start (Intro).
            if (e is TurnBeganEvent came && came.Team == Teams.Xcom && V.Mission.HoldUntil is int comes && came.Turn == comes && V.Mission.ArrivalNoise is double heard && heard > 0)
                Log(Lore.ExpeditionText.ArrivalNoise, CombatController.ArrivalNoiseColor);
            // N19 (cuadro 236): everyone in before La Lata may go: it waits, the turns pass by themselves, nothing on the field.
            // Said as the last one gets in (the squad's next stamp says it again: LataLine).
            if (e is BoardedEvent && Rules.AllAboard(V) && Rules.LataLeavesOn(V) is int waits)
                Log(HudText.LataWait.Why(waits, true), "#6dff9a");
            // Plans (playtest 18/10 #3): the partner's go as a turn begins; one's own last until the command comes to this
            // player, who then walks them.
            if (e is TurnBeganEvent tb)
            {
                var mine = tb.Team == Teams.Xcom && (tb.Command ?? control.MySlot) == control.MySlot;
                control.PlansAtTurn(tb.Team == Teams.Xcom, mine);
                if (mine) planDue = true;
            }
            else if (e is CommandPassedEvent cp && cp.To == control.MySlot) planDue = true;
            // (La Camilla's downed too: they won't walk the plan; the 0.14.11's independent review, C7.)
            else if (e is MovedEvent || e is DiedEvent || e is DownedEvent || e is EvacuatedEvent || e is BoardedEvent) control.DropPlan(UnitOf(e));
            r.Left.Add(e);
            return e is TileChangedEvent || e is FloorBrokenEvent || e is SmashedEvent || e is SearchedEvent || e is RoomSearchedEvent || e is BoardsRemovedEvent;
        }

        /// <summary>After an event is settled (SettleAll): the hold after one's own, and a turn's beginning.</summary>
        async Awaitable After(GameEvent e, int? by)
        {
            // Let the player see the outcome of their own action before the pick moves on.
            if (by == control.MySlot && !(e is NoiseEvent)) holdAfter = HoldAfter(e);
            if (by == control.MySlot && myPending > 0 && --myPending == 0)
            {
                await Wait(holdAfter);
                control.Rig?.RestoreZoom();
                control.Refresh();
            }
            if (e is TurnBeganEvent began) Began(began);
        }

        /// <summary>A turn's beginning settled (After; or mended, Recover): nobody acting last, no framing, the space bar let go for ours.</summary>
        void Began(TurnBeganEvent began)
        {
            lastActor = null;
            groupFrame = null;
            // The space bar hurries the enemy's turn only.
            if (began.Team == Teams.Xcom) hurry = false;
            // How long the enemy's turn took on screen, in the battle's time (as at normal speed, «Rápida» or not), for the log.
            if (began.Team == Teams.Alien) enemyFrom = Time.time;
            else if (enemyFrom != null)
            {
                Debug.Log($"[ritmo] turno enemigo en pantalla: {Time.time - enemyFrom.Value:0.0} s");
                enemyFrom = null;
            }
        }

        /// <summary>When the enemy's turn began to play (Time.time), for the log.</summary>
        float? enemyFrom;

        /// <summary>BASTION_RITMO=1 (tests): each event that takes a while to be seen, and how long, in the log.</summary>
        static readonly bool Rhythm = System.Environment.GetEnvironmentVariable("BASTION_RITMO") == "1";

        /// <summary>
        /// Enemies that have just come into the squad's sight (`before`: who was in sight until this event) and weren't seen
        /// before in this mission, so nobody «appears out of nowhere» (game.ts announceSighted; playtest): a mark on each one's
        /// flag for 2 s, a grey eye if its group hasn't noticed the squad (the chance of an ambush), a red «!» if it has, and
        /// one line for all of them, «A la vista: 4 zombis» (Arturo's B2 of 2/11: marks, not a callout over each, which piled
        /// up). In the enemy's turn the camera holds on the first a moment, unless the player took it during the event
        /// (`epoch`); after one's own action a short pause; the partner's line has «Ver». Contacts, arrivals and the risen
        /// have their own show.
        /// </summary>
        async Awaitable AnnounceSighted(GameEvent e, int? by, HashSet<string> before, int epoch)
        {
            if (e is PodActivatedEvent || e is SpawnedEvent || e is ReanimatedEvent || e is MissionEndedEvent) return;
            var v = V;
            var fresh = v.Units.Where(a => a.Alive && a.Team == Teams.Alien && !a.Objective && control.Visible(a) && !before.Contains(a.Id) && !announced.Contains(a.Id)).ToList();
            if (fresh.Count == 0) return;
            foreach (var a in fresh)
            {
                announced.Add(a.Id);
                Hud?.Spot(a.Id, Aware(v, a));
            }
            // A group that hasn't noticed the squad yet: the chance to set up an ambush.
            var aware = fresh.Count(a => Aware(v, a));
            var noticed = aware == 0 ? v.Concealed ? fresh.Count == 1 ? " (aún no os ha visto)" : " (aún no os han visto)" : "" : aware == fresh.Count ? fresh.Count == 1 ? " (os ha visto)" : " (os han visto)" : aware == 1 ? " (uno os ha visto)" : $" ({aware} os han visto)";
            Log($"A la vista: {HeardCount(fresh)}{noticed}", aware > 0 ? "#ff6b5a" : "#b4bec6", Partners(by, Board.TileToWorld(v, fresh[0].Pos)));
            if (v.ActiveTeam == Teams.Alien)
            {
                if (control.Rig != null && control.Rig.Epoch == epoch) control.Rig.Focus(Feet(fresh[0].Id));
                await Wait(0.6f);
            }
            else if (by == control.MySlot) await Wait(0.5f);
        }

        /// <summary>
        /// The squad's sight of the ground, again (game.ts refreshView): the figures' (Arte's UnitViews.SightOf), when they
        /// have just worked it out for View as it is (ShowSeen, first), else worked out here (7/11: it was done twice).
        /// </summary>
        void See()
        {
            using (MSee.Auto()) sight = Units?.SightOf(V) ?? Los.TeamVisibility(V, Teams.Xcom);
        }

        // The stalls' markers (Red and Arte, 7/11: RendimientoLab.Parones picks up those with «Bastion» in the name).
        static readonly Unity.Profiling.ProfilerMarker MSee = new Unity.Profiling.ProfilerMarker("Bastion.UI.Player.See");
        static readonly Unity.Profiling.ProfilerMarker MShowSeen = new Unity.Profiling.ProfilerMarker("Bastion.UI.Player.ShowSeen");
        static readonly Unity.Profiling.ProfilerMarker MSettle = new Unity.Profiling.ProfilerMarker("Bastion.UI.Player.Settle");
        static readonly Unity.Profiling.ProfilerMarker MRebuild = new Unity.Profiling.ProfilerMarker("Bastion.UI.Player.MapRebuild");
        static readonly Unity.Profiling.ProfilerMarker MPlan = new Unity.Profiling.ProfilerMarker("Bastion.UI.Player.PlanGroup");

        // ------------------------------------------------------- helpers

        Unit Unit(string id) => id == null ? null : V.Units.FirstOrDefault(x => x.Id == id);

        bool ShownToSquad(Unit u) => (u.Team == Teams.Xcom && !control.Unfound(u)) || control.Visible(u);

        /// <summary>Whether the squad sees a node (Grid.NodeOf: a storey's place too), as the figures' sight has them.</summary>
        bool SeenNode(int node) => sight != null && node >= 0 && node < sight.Length && sight[node];

        /// <summary>Whether the squad sees tile (x, y) (mapView.isVisible).</summary>
        bool IsVisible(int x, int y) => sight != null && Grid.InBounds(V, x, y) && sight[y * V.Width + x];

        void Log(string text, string color = null, Action see = null) => Hud?.Log(text, color, see);

        /// <summary>Whether `a`'s group has noticed the squad (hunts it): its mark is a «!», else an eye (AnnounceSighted).</summary>
        static bool Aware(GameState v, Unit a) => v.Pods.FirstOrDefault(p => p.Id == a.PodId)?.Active == true;

        /// <summary>
        /// A line of what the partner's soldiers found (`by` the partner): «Ver» at its end takes the camera to `at` (Arturo's
        /// B2 of 2/11: in the log, no longer a notice over the bar); one's own and the enemy's, none.
        /// </summary>
        Action Partners(int? by, Vector3 at)
        {
            if (by == null || by == control.MySlot) return null;
            return () =>
            {
                if (control.Rig == null) return;
                control.Rig.TakeControl();
                control.Rig.Focus(at);
            };
        }

        /// <summary>A unit's feet: its figure's, else its tile's middle.</summary>
        Vector3 Feet(string id) => Units != null && Figures.FeetOf(id) != null ? Units.Feet(id) : Figures.FeetOf(id) is Transform t ? t.position : Unit(id) is Unit u ? Board.TileToWorld(V, u.Pos) : Vector3.zero;

        /// <summary>Its chest, where words rise from and shots go to (unitViews.ts chestPos).</summary>
        Vector3 Chest(string id) => Feet(id) + Vector3.up * 1.25f;

        Vector3 Head(string id) => Units != null ? Units.Head(id) : Feet(id) + Vector3.up * 1.75f;

        /// <summary>
        /// A heal's number, over its cross and its motes (Fx.Heal: the cross 0.7 of a tile over the chest, rising), so it
        /// reads from the first frame (Arturo, cuadro 246: it was born on the chest, among them).
        /// </summary>
        Vector3 OverHeal(string id) => Chest(id) + Vector3.up * 1.8f;

        void Float(Vector3 at, string text, string kind, string iconId = null, string over = null) => Hud?.Float(at, text, kind, iconId, over);

        static string Capitalize(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>«un Zombi», «una Alarma» (game.ts anEnemy).</summary>
        static string AnEnemy(Unit u) => u == null ? "un enemigo" : $"{(u.Template == "relay" ? "una" : "un")} {Content.Templates[u.Template].Name}";

        /// <summary>«3 zombis», «un enemigo»: the dead by their name, the living (or a mix) as enemies.</summary>
        static string HeardCount(List<Unit> units)
        {
            var dead = units.All(u => Content.Templates[u.Template].Undead);
            if (units.Count == 1) return dead ? "un zombi" : "un enemigo";
            return $"{units.Count} {(dead ? "zombis" : "enemigos")}";
        }

        /// <summary>How long the question and the answer of Hablar stay over their heads (N2), and the survivor's plate (a grey, nobody's colour).</summary>
        const float AskPin = 1.4f, YesPin = 2.2f;
        const string SurvivorPin = "#8c969c";

        string PlayerColor(int slot) => control.Players.FirstOrDefault(p => p.Slot == slot)?.Color ?? Content.PlayerColors[slot];
        string PlayerName(int? slot) => control.Players.FirstOrDefault(p => p.Slot == slot)?.Name ?? "el otro jugador";

        Awaitable Wait(float seconds) => Awaitable.WaitForSecondsAsync(seconds, stop);

        /// <summary>The longest the camera is waited for, to one of ours burnt as the turn opens, before the burn (O4).</summary>
        const float BurnLook = 1.5f;

        /// <summary>Something awaited that the event doesn't wait for (an animation that ends on its own, a bullet's sparks).</summary>
        static async void Loose(Awaitable a)
        {
            try
            {
                await a;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception err)
            {
                Debug.LogException(err);
            }
        }

        async Awaitable Later(float seconds, Action then)
        {
            await Wait(seconds);
            then();
        }

        static async Awaitable Then(Awaitable first, Action then)
        {
            try
            {
                await first;
            }
            finally
            {
                then();
            }
        }

        /// <summary>A bullet, and its sparks where it lands.</summary>
        async Awaitable BulletThen(Vector3 from, Vector3 to, Color colour, float speed, bool heavy, Color sparks, int count)
        {
            await Effects.Bullet(from, to, colour, speed, heavy, stop);
            Effects.Sparks(to, sparks, count);
        }

        /// <summary>Where a missed round ends up: past the target, off to one side (game.ts missPoint).</summary>
        static Vector3 MissPoint(Vector3 from, Vector3 chest, int i, float spread = 1)
        {
            var dir = chest - from;
            dir.y = 0;
            dir.Normalize();
            var side = new Vector3(-dir.z, 0, dir.x);
            var p = chest + side * ((i % 2 == 1 ? 1 : -1) * (0.45f + (float)dice.NextDouble() * 0.45f) * spread * Board.Tile) + dir * ((2 + (float)dice.NextDouble() * 2) * Board.Tile);
            p.y = chest.y - 1.25f + (0.25f + (float)dice.NextDouble() * 1.3f) * Board.Tile;
            return p;
        }

        /// <summary>
        /// A missed round's end, short of the wall beyond the target when there is one (the review of 10/11, L-09: its sparks
        /// came out on the far side of a building's wall): half a tile past it, in its room. In the open, MissPoint's.
        /// </summary>
        Vector3 MissPointIn(Vector3 from, Vector3 chest, Unit target, int i, float spread = 1)
        {
            var p = MissPoint(from, chest, i, spread);
            var t = Board.TileOf(p);
            if (target == null || t.x < 0 || t.y < 0 || t.x >= V.Width || t.y >= V.Height) return p;
            if (Los.LineClear(V, target.Pos, new Pos { X = t.x, Y = t.y, Z = target.Pos.Z })) return p;
            var past = p - chest;
            past.y = 0;
            return chest + past.normalized * (0.45f * Board.Tile) + Vector3.up * (p.y - chest.y);
        }

        static Vector3 Jitter(float amount) => new Vector3((float)(dice.NextDouble() - 0.5), (float)(dice.NextDouble() - 0.5), (float)(dice.NextDouble() - 0.5)) * (amount * Board.Tile);

        /// <summary>The soldier of ours nearest a tile, where a woken enemy turns to look.</summary>
        Vector3 ClosestSoldier(Pos p)
        {
            var best = V.Units.Where(u => u.Alive && u.Team == Teams.Xcom).OrderBy(u => Grid.Distance(u.Pos, p)).FirstOrDefault();
            return best != null ? Feet(best.Id) : Board.TileToWorld(V, p);
        }

        /// <summary>The abilities whose name rises over the one using it (game.ts SHOUTED).</summary>
        static readonly HashSet<string> Shouted = new HashSet<string> { AbilityIds.RunAndGun, AbilityIds.RapidFire, AbilityIds.ChainShot, AbilityIds.Rupture, AbilityIds.AimedShot, AbilityIds.LightningHands, AbilityIds.Faceoff, AbilityIds.Restoration };

        // ------------------------------------------------------- play

        /// <summary>
        /// One event seen (game.ts play), on View as it was before it. The camera goes to it (`look`) when it is this
        /// player's own action or the enemy's turn, and the player hasn't moved the camera since (Rig.Epoch).
        /// </summary>
        async Awaitable Play(GameEvent e, int? by, int epoch)
        {
            if (by != null && by != control.MySlot) NotePartner(e, by.Value);
            var v = V;
            var alienPhase = v.ActiveTeam == Teams.Alien;
            var cinematic = by == control.MySlot || alienPhase;
            var rig = control.Rig;
            var at = alienPhase && rig != null ? rig.Epoch : epoch;
            bool Cam() => cinematic && !walking && rig != null && rig.Epoch == at;
            void Look(Vector3 p)
            {
                if (Cam()) rig.Focus(p);
            }
            var units = Units;
            var fx = Effects;
            // Hacerse sitio's turn round over (its blows and what they did seen): the soldier back as it stood, first.
            if (whirling != null && !(e is ShotEvent ws && ws.Unit == whirling) && !FollowUp(e))
            {
                whirling = null;
                // (On the game's clock, a second and a half at most: an Awaitable is awaited once, and Loose has it.)
                var from = Time.time;
                while (!whirlOver && Time.time - from < 1.5f) await Awaitable.NextFrameAsync(stop);
            }

            switch (e)
            {
                case MovedEvent m:
                {
                    var u = Unit(m.Unit);
                    // In a group, where this stretch starts in its walker's plan (the steps before it, walked).
                    var offset = 0;
                    if (grouped)
                    {
                        walked.TryGetValue(u.Id, out offset);
                        walked[u.Id] = offset + m.Path.Count;
                    }
                    // Out of the fog (playtest 20/10 #10): shown from the step it takes into a tile the squad sees.
                    var into = ShownToSquad(u) ? 0 : m.Path.FindIndex(p => IsVisible(p.X, p.Y));
                    if (into < 0) return;
                    if (units == null)
                    {
                        if (!grouped) Look(Feet(u.Id));
                        await Wait(Math.Min(1.2f, 0.12f * m.Path.Count));
                        return;
                    }
                    // Up to there, its shade in the fog (Ana, 23/10 #26): dark, itself as it steps into sight.
                    if (into == 0) units.ForceVisible(u.Id);
                    else units.Shade(u.Id, true);
                    // In a group of the dead, the framing is the group's, they walk a little quicker, and each stands where its
                    // plan says so nobody walks through anybody. The squad, at the pace Ajustes sets (only how it looks).
                    WalkPlan.Plan plan = null;
                    if (grouped) groupPlans?.TryGetValue(u.Id, out plan);
                    var waits = plan?.Waits.Skip(offset).ToArray();
                    var passes = plan?.Passes.Skip(1 + offset).ToList();
                    var pace = grouped ? WalkersPace * (plan?.Haste ?? 1) : u.Team == Teams.Xcom ? WalkSpeed : 1;
                    var steps = units.StepSeconds(u.Id, u.Pos, m.Path, Gait(m), pace);
                    var reveal = 0f;
                    for (var k = 0; k < into && k < steps.Length; k++) reveal += steps[k] + (waits != null && k < waits.Length ? waits[k] : 0);
                    // Every other tile reached, a step heard (sfx.ts step), the shade in the fog's too. One of the squad walking
                    // opens the fog and shows whom it sees tile by tile, not only once there (Arturo, 18/11 T18): the view put
                    // on each tile as it gets to it (Gameplay's Events.MoveStep), the figures, and the fog's sight alone (Arte's
                    // sightOnly), which takes the line of sight the figures' Sync has just worked out (Arte: ~2 ms a tile); the
                    // whole event is applied after the last, as ever.
                    var stepped = 0;
                    var sees = !grouped && u.Team == Teams.Xcom && Los.IsViewer(u, Teams.Xcom);
                    Action<Vector3> step = foot =>
                    {
                        var at = stepped++;
                        if (at % 2 == 0) control.Sfx.Step(u, foot);
                        if (!sees) return;
                        Events.MoveStep(V, m, at);
                        units.Sync(V);
                        Bastion.Client.Map.Fog.Current?.Show(V, false, sightOnly: true);
                    };
                    var walk = plan != null
                        ? units.MoveAlong(u.Id, m.Path, Gait(m), pace, waits, passes, step, stop)
                        : units.MoveAlong(u.Id, m.Path, Gait(m), pace, step, stop);
                    var start = Time.time;
                    var shown = into == 0;
                    try
                    {
                        // The camera goes along with the walker frame by frame, not tile by tile (Arturo, 21/10 #4).
                        while (!walk.GetAwaiter().IsCompleted)
                        {
                            if (!shown && Time.time - start >= reveal)
                            {
                                shown = true;
                                units.ForceVisible(u.Id);
                                units.Shade(u.Id, false);
                            }
                            if (!grouped) Look(units.Feet(u.Id));
                            await Awaitable.NextFrameAsync(stop);
                        }
                        await walk;
                    }
                    finally
                    {
                        units.Shade(u.Id, false);
                    }
                    return;
                }
                case ShotEvent s when whirling != null && s.Unit == whirling:
                {
                    // One of Hacerse sitio's blows, landed with the turn round (above): what it did, no lunge of its own.
                    var by2 = Unit(s.Unit);
                    var hurt = Unit(s.Target);
                    lastShot = (s.Target, s.Result);
                    lastAttacker = s.Unit;
                    if (hurt == null || !ShownToSquad(hurt)) return;
                    var where = Chest(hurt.Id);
                    if (s.Result == "miss")
                    {
                        ShowMiss(s, by2, hurt);
                        return;
                    }
                    fx?.Slash(where, Fx.Hex(0xe8f6ff), false);
                    control.Sfx.Melee("sword", where, Content.AttackWeapon(by2, s.Ability).Id);
                    control.Sfx.Impact(Bastion.Client.Audio.CombatSound.Body(hurt), where, s.Result == "crit");
                    return;
                }
                case ShotEvent s:
                {
                    // One unseen striking at one we see (Ana, 23/10 #26): its shade for the attack, and on through the meal.
                    var shooter = Unit(s.Unit);
                    var shade = units != null && !ShownToSquad(shooter) && ShownToSquad(Unit(s.Target));
                    if (shade) units.Shade(shooter.Id, true);
                    try
                    {
                        await PlayAttack(s, Cam, Look);
                    }
                    finally
                    {
                        if (shade && !(Fells(s) && units.CanFeed(shooter.Id, s.Target))) units.Shade(shooter.Id, false);
                    }
                    return;
                }
                // A molotov's fire catching and going out (Arturo, 01/11 #10): said where the squad sees it; Arte draws it.
                case FireLitEvent lit:
                {
                    // Arte's fire, as the bottle has landed (its light is NightLights', from LightOnEvent).
                    Bastion.Client.Map.FireView.Current?.Light(V, lit.Fire);
                    // Fire.Tiles are nodes since N4 (a storey's floor burns too): seen as a node, not as a ground tile.
                    if (!lit.Fire.Tiles.Any(SeenNode)) return;
                    Log($"Arden {lit.Fire.Tiles.Count} casillas durante {lit.Fire.Turns ?? Content.MolotovTurns} turnos.", "#ff8a3c");
                    await Wait(0.2f);
                    return;
                }
                case FireOutEvent gone:
                {
                    Bastion.Client.Map.FireView.Current?.Out(gone.Id);
                    var fire = V.Fires?.FirstOrDefault(f => f.Id == gone.Id);
                    if (fire != null && fire.Tiles.Any(SeenNode)) Log("Se apaga el fuego del cóctel molotov.", "#c9a27a");
                    return;
                }
                case BurnedEvent b:
                {
                    // Fire underfoot (Arturo, 01/11): its point of health comes next, as any damage, said as the burn.
                    burnt.Add(b.Unit);
                    // One of ours burnt as the squad's turn opens (O4, cuadro 152: no longer as it ended): the camera, wherever the
                    // dead left it, to them first, while the player hasn't taken it, so the burn is seen whole.
                    var burning = Unit(b.Unit);
                    if (burning != null && burning.Team == Teams.Xcom && v.ActiveTeam == Teams.Xcom && rig != null && rig.Epoch == epoch && ShownToSquad(burning))
                    {
                        rig.Focus(Feet(b.Unit));
                        // (Till it is a tile off, BurnLook at most: the dead may have left it far.)
                        var since = Time.unscaledTime;
                        while (rig != null && rig.Epoch == epoch && rig.Left > Board.Tile && Time.unscaledTime - since < BurnLook)
                            await Awaitable.NextFrameAsync(stop);
                    }
                    return;
                }
                case DamagedEvent d:
                {
                    var target = Unit(d.Unit);
                    // Burnt (the fire's point of health): its own line; one of the dead's only if the squad sees it.
                    if (burnt.Remove(d.Unit))
                    {
                        var squad = target.Team == Teams.Xcom;
                        if (d.Amount > 0 && (squad || ShownToSquad(target))) Log($"{(squad ? target.Name : Capitalize(AnEnemy(target)))} pierde {d.Amount} de salud por el fuego.", squad ? "#ff6b5a" : "#54d1ff");
                        if (!ShownToSquad(target)) return;
                        var burning = Chest(target.Id);
                        if (d.Amount > 0) Float(burning, $"−{d.Amount}", "damage");
                        if (d.Amount > 0 && squad && target.Hp > d.Amount) control.Sfx.Hurt(target, burning, false);
                        if (units != null) await units.HitReact(target.Id, d.Amount > 0 ? 1 : 0.4f, stop);
                        else await Wait(0.4f);
                        return;
                    }
                    var shot = lastShot?.target == d.Unit ? lastShot?.result : null;
                    var crit = shot == "crit";
                    // Enemies fighting each other (18/10 #47): only what the squad sees of it.
                    var from = Unit(lastAttacker);
                    var feud = target.Team == Teams.Alien && from?.Team == Teams.Alien;
                    if (feud && !ShownToSquad(target)) return;
                    if (d.Amount > 0) Log($"{target.Name} recibe {d.Amount} de daño{(crit ? " (crítico)" : "")}", feud ? "#e8d8c0" : target.Team == Teams.Alien ? "#54d1ff" : "#ff6b5a");
                    if (!ShownToSquad(target)) return;
                    var chest = Chest(target.Id);
                    if (d.Amount > 0) Float(chest, crit ? $"CRÍTICO −{d.Amount}" : shot == "graze" ? $"ROZADURA −{d.Amount}" : $"−{d.Amount}", crit ? "crit" : "damage");
                    // One of ours hurt short of dying (the death has its own): a scream if the dead bit them.
                    if (d.Amount > 0 && target.Team == Teams.Xcom && target.Hp > d.Amount) control.Sfx.Hurt(target, chest, from != null && Content.Templates[from.Template].Undead);
                    if (d.Mitigated > 0)
                    {
                        Float(chest - Vector3.up * 0.45f, $"BLINDAJE −{d.Mitigated}", "info");
                        control.Sfx.Impact("armor", chest);
                    }
                    // What the defence took off the blow (0.14.23: a percent of the damage, after the armour; no grazes).
                    if ((d.Guarded ?? 0) > 0) Float(chest - Vector3.up * (d.Mitigated > 0 ? 0.9f : 0.45f), $"DEFENSA −{d.Guarded}", "info");
                    // El chaleco del cabo (a unique, cuadro 243): what it took off the fight's first blow, below the others, as
                    // La Chivata's (Lore's words).
                    if ((d.Braced ?? 0) > 0)
                        Float(chest - Vector3.up * (0.45f * (1 + (d.Mitigated > 0 ? 1 : 0) + ((d.Guarded ?? 0) > 0 ? 1 : 0))), $"EL CHALECO DEL CABO · −{d.Braced} DE DAÑO", "heal");
                    if (d.Shred > 0) Float(chest + Vector3.up * 0.45f, "BLINDAJE DAÑADO", "warn");
                    if (crit && Cam()) rig.Shake(0.18f * Board.Tile, 0.3f);
                    // (La Camilla's downed as one who dies: the stagger is GoDown's, the blow's reaction let go; 0.14.11.)
                    // (Hacerse sitio's blows: everyone staggers at once, none waited for.)
                    if (units != null && whirling != null) Loose(units.HitReact(target.Id, crit ? 1.5f : d.Amount > 0 ? 1 : 0.4f, stop));
                    else if (units != null && (Dies(target.Id) || Downs(target.Id)))
                    {
                        Loose(units.HitReact(target.Id, crit ? 1.5f : 1, stop));
                        await Wait(LethalBeat);
                    }
                    else if (units != null) await units.HitReact(target.Id, crit ? 1.5f : d.Amount > 0 ? 1 : 0.4f, stop);
                    else await Wait(0.4f);
                    return;
                }
                // Note 12 (Arturo, 28/11: «paradas al andar sin motivo»): a walk cut short because someone came into the way
                // since it was planned (Gameplay's WalkBlockedEvent, after the walk so far). The word over the soldier and why
                // in the log (Lore.WalkText); whoever it was is named only in sight (a pod scampering to cover may not be).
                // One of the dead's walks cut short says nothing.
                case WalkBlockedEvent blocked:
                {
                    var u = Unit(blocked.Unit);
                    if (u == null || u.Team != Teams.Xcom || !ShownToSquad(u)) return;
                    var cutter = Unit(blocked.By);
                    var named = cutter != null && cutter.Alive && ShownToSquad(cutter) ? (cutter.Team == Teams.Alien ? AnEnemy(cutter) : cutter.Name) : null;
                    Log(Lore.WalkText.Blocked(u.Name, named, blocked.Moves != null), "#ffd27a");
                    Float(Chest(u.Id), Lore.WalkText.Float, "callout", over: u.Id);
                    // (Its movement given back: the bar's number, now.)
                    control.Refresh();
                    await Wait(0.4f);
                    return;
                }
                // La Camilla (0.14.11): the first of ours to fall lies badly hurt, alive, to be carried to La Lata. The blow
                // played as a lethal one (DamagedEvent); here the word over them, what to do in the log, and the fall.
                case DownedEvent downed:
                {
                    var u = Unit(downed.Unit);
                    if (u == null) return;
                    // (Lore's words, Lore.StretcherText; the sex as the busts take it, a name's when there is no look.)
                    var sex = UnitWords.Female(u) ? Sexes.F : Sexes.M;
                    Log(Lore.StretcherText.Downed(u.Name, sex), "#ff8a78");
                    if (!ShownToSquad(u)) return;
                    Float(Chest(u.Id), Lore.StretcherText.Tag(sex), "alert", over: u.Id);
                    control.Refresh();
                    // Arte's fall (UnitViews.GoDown, under a second): the stagger, sinking as the Sync after settling sits them
                    // (Arturo, cuadro 169: sat with the splint). Played before the event is settled; never Die, no fading.
                    if (units != null) await units.GoDown(u.Id, stop);
                    else await Wait(0.8f);
                    return;
                }
                case DiedEvent died:
                {
                    var u = Unit(died.Unit);
                    var killer = Unit(died.By);
                    if (u.Team == Teams.Alien && killer?.Team == Teams.Alien)
                    {
                        if (!ShownToSquad(u) && !ShownToSquad(killer)) return;
                        Log($"{Capitalize(AnEnemy(killer))} acaba con {AnEnemy(u)}.", "#e8d8c0");
                    }
                    // A run's survivor (N2), a Rescate's or one loose on any map: the stage goes on without a recruit; nameless if
                    // nobody had seen them.
                    else if (V.Run != null && u.Id == SurvivorOf(V))
                    {
                        // (Mordido's bitten turning, U23: Leave says it, Lore's BiteText.Turned.)
                        if (!(V.Mission.Bitten == true && V.Mission.Cured != true && V.Mission.BiteTurns == 0)) Log(Lore.TalkText.Died(control.Unfound(u) ? null : u.Name), "#ff6b5a");
                    }
                    else Log(u.Team == Teams.Xcom ? $"{u.Name} ha caído en combate" : $"{u.Name} eliminado", u.Team == Teams.Xcom ? "#ff6b5a" : "#54d1ff");
                    if (!ShownToSquad(u)) return;
                    // One of ours falling with no attack framed first (the fire, a blast): close on them (#21).
                    if (u.Team == Teams.Xcom && killCam == null && Cam() && DeathShot(u, killer) is (Vector3, Vector3) close)
                    {
                        StartKillCam(u.Id, close);
                        await ShotIn(Cam);
                    }
                    control.Sfx.Death(u, Chest(u.Id), killer);
                    if (units == null)
                    {
                        await Wait(0.7f);
                        return;
                    }
                    // Felled by Hacerse sitio's turn round with another to fall after it: all at once, the last one waited for.
                    if (whirling != null && queue.Count > 0 && queue.Peek().e is DiedEvent)
                    {
                        Loose(units.Die(u.Id, stop));
                        return;
                    }
                    // The Hinchado bursts as it falls: the blast (the next event) doesn't wait for the body.
                    if (Content.Templates[u.Template].Abilities.Contains(AbilityIds.Burst))
                    {
                        Loose(units.Die(u.Id, stop));
                        await Wait(0.15f);
                        return;
                    }
                    // One of ours killed by one of the dead at hand: it goes down with the body and eats (#21).
                    var fall = units.Die(u.Id, stop);
                    var eat = killer != null && units.CanFeed(killer.Id, u.Id) ? units.Feed(killer.Id, u.Id, null, stop) : null;
                    var crowd = eat != null ? Crowd(u, killer) : new List<Awaitable>();
                    await fall;
                    // One of ours seen falling close: the camera comes down to the body on the ground, and whoever is over it.
                    if (u.Team == Teams.Xcom && killCam == u.Id && Cam() && DeathShot(u, killer, true) is (Vector3, Vector3) low) rig.CloseShot(low.Item1, low.Item2);
                    if (eat != null)
                    {
                        await eat;
                        foreach (var joined in crowd) await joined;
                        killHold = FeedHold;
                    }
                    if (killer != null && !ShownToSquad(killer)) units.Shade(killer.Id, false);
                    await Wait(0.2f);
                    return;
                }
                case StunnedEvent st:
                {
                    var u = Unit(st.Unit);
                    Log($"{u.Name} queda {UnitWords.Agree(u, "aturdido")}", "#6ad8ff");
                    if (!ShownToSquad(u)) return;
                    fx?.Sparks(Chest(u.Id), Fx.Hex(0x6ad8ff), 14);
                    control.Sfx.Stun(Chest(u.Id));
                    Float(Chest(u.Id), UnitWords.Agree(u, "ATURDIDO"), "warn");
                    await Wait(0.5f);
                    return;
                }
                case BarFilledEvent bar:
                {
                    var u = Unit(bar.Unit);
                    // From the line's growth before it (BarFilledEvent.From): Forma física's dodge depends on it (Lore, 6/11).
                    Log(Lore.BarLine(u.Name, bar.Skill, new[] { bar.Growth }, bar.From ?? 0), "#6dff9a");
                    if (!ShownToSquad(u)) return;
                    Look(Feet(u.Id));
                    Float(Chest(u.Id), Lore.BarFillFloat(bar.Skill, bar.Growth, bar.From ?? 0), "bar");
                    await Wait(1.1f);
                    return;
                }
                case StoneThrownEvent stone:
                {
                    var u = Unit(stone.Unit);
                    if (!ShownToSquad(u) && !IsVisible(stone.Target.X, stone.Target.Y)) return;
                    var to = Board.TileToWorld(v, stone.Target);
                    var struck = Unit(stone.Hit);
                    Look(Vector3.Lerp(Feet(u.Id), to, 0.5f));
                    if (units == null || fx == null)
                    {
                        await Wait(0.6f);
                        return;
                    }
                    var hand = await units.TossStone(u.Id, to, stop);
                    control.Sfx.StoneThrow(hand);
                    await fx.Stone(hand, struck != null ? Chest(struck.Id) : to, struck != null, stop);
                    control.Sfx.StoneLand(to, struck != null);
                    return;
                }
                case OverwatchEvent _:
                case HunkerEvent _:
                case HiddenEvent _:
                {
                    var u = Unit(e is OverwatchEvent ow ? ow.Unit : e is HiddenEvent hidden ? hidden.Unit : ((HunkerEvent)e).Unit);
                    if (!ShownToSquad(u)) return;
                    Look(Feet(u.Id));
                    // The blade's watch (docs/FASE10.md §4) is said as such: on guard, not watching with a gun. Esconderse, as its
                    // tag says it (Ana's #1 of 1/11).
                    var text = e is HunkerEvent ? "CUBRIÉNDOSE" : e is HiddenEvent ? UnitWords.Agree(u, "ESCONDIDO") : ((OverwatchEvent)e).KillZone ? "ZONA LETAL" : ((OverwatchEvent)e).Melee == true ? "HOJA EN ALTO" : "VIGILANCIA";
                    Float(Chest(u.Id), text, "info");
                    if (e is HunkerEvent || e is HiddenEvent) control.Sfx.Hunker(Feet(u.Id));
                    else control.Sfx.Overwatch(Chest(u.Id));
                    // Into hiding seen whole (Arte's UnitViews.Hide: turned to its cover, down on a knee) before what comes next.
                    if (e is HiddenEvent && units != null) await units.Hide(u.Id, stop);
                    else await Wait(0.45f);
                    return;
                }
                // Hacerse sitio (Arturo, 28/11, note 5: «un solo motion y daño a la vez»; Gameplay's SpunEvent, before its blows):
                // one turn round with the blade out (Arte's Whirl) and, as it lands, every blow's harm at once. The engine's
                // blows come one a target, each with what it did and woke: here they are put in the order they are seen, the
                // blows and their harm first, all together (no lunge of their own: ShotEvent and DamagedEvent while whirling),
                // then who falls, all at once but the last, then the rest as it came.
                case SpunEvent spun:
                {
                    var u = Unit(spun.Unit);
                    if (u == null || units == null || !ShownToSquad(u)) return;
                    var all = queue.ToList();
                    var last = all.FindLastIndex(q => q.e is ShotEvent b && b.Unit == u.Id && spun.Targets.Contains(b.Target));
                    if (last >= 0)
                    {
                        // (What follows the last blow is its own: its harm, its fall.)
                        var end = last + 1;
                        while (end < all.Count && (all[end].e is DamagedEvent || all[end].e is DiedEvent || all[end].e is DownedEvent) && spun.Targets.Contains(UnitOf(all[end].e))) end++;
                        var part = all.Take(end).ToList();
                        bool Blow((GameEvent e, int? by, int epoch) q) => (q.e is ShotEvent b && b.Unit == u.Id) || (q.e is DamagedEvent d && spun.Targets.Contains(d.Unit));
                        bool Fall((GameEvent e, int? by, int epoch) q) => q.e is DiedEvent d && spun.Targets.Contains(d.Unit);
                        queue.Clear();
                        foreach (var q in part.Where(Blow)) queue.Enqueue(q);
                        foreach (var q in part.Where(Fall)) queue.Enqueue(q);
                        foreach (var q in part.Where(q => !Blow(q) && !Fall(q))) queue.Enqueue(q);
                        foreach (var q in all.Skip(end)) queue.Enqueue(q);
                    }
                    control.Sfx.Melee("swing", Chest(u.Id), Content.AttackWeapon(u, AbilityIds.Slash).Id);
                    var landed = false;
                    whirling = u.Id;
                    whirlOver = false;
                    Loose(WhirlThen(units.Whirl(u.Id, spun.Targets, () => landed = true, stop)));
                    // Till the blow lands (0.44 s into the turn, Arte's), on the game's clock; no longer than a second.
                    var since = Time.time;
                    while (!landed && Time.time - since < 1f) await Awaitable.NextFrameAsync(stop);
                    return;
                }
                case AbilityUsedEvent used:
                {
                    lastUsed = (used.Unit, used.Ability);
                    var u = Unit(used.Unit);
                    // Hacerse sitio (note 5, 28/11): named at once; its one turn round comes with the SpunEvent that follows.
                    if (used.Ability == AbilityIds.ElbowRoom && u != null && ShownToSquad(u))
                    {
                        Look(Feet(u.Id));
                        Float(Chest(u.Id), Content.Abilities[used.Ability].Name.ToUpperInvariant(), "alert");
                        Log($"{u.Name}: {Content.Abilities[used.Ability].Name}");
                        return;
                    }
                    if (used.Ability == AbilityIds.Mindspin && ShownToSquad(u))
                    {
                        // The Chillón's scream (docs/FASE2.md): what it does to the soldier comes with the `psi` that follows.
                        Look(Feet(u.Id));
                        if (units != null)
                        {
                            units.ForceVisible(u.Id);
                            Loose(units.Scream(u.Id, stop));
                        }
                        fx?.Scream(Head(u.Id));
                        Float(Chest(u.Id), "¡GRITA!", "callout");
                        control.Sfx.Psi(Chest(u.Id));
                        Log($"¡{Capitalize(AnEnemy(u))} grita!", "#e8d8c0");
                        await Wait(Cam() ? 0.7f : 0.3f);
                        return;
                    }
                    if (!Shouted.Contains(used.Ability) || !ShownToSquad(u)) return;
                    Look(Feet(u.Id));
                    Float(Chest(u.Id), Content.Abilities[used.Ability].Name.ToUpperInvariant(), "alert");
                    Log($"{u.Name}: {Content.Abilities[used.Ability].Name}");
                    await Wait(0.45f);
                    return;
                }
                case CleansedEvent c:
                {
                    var target = Unit(c.Target);
                    fx?.Heal(Chest(target.Id));
                    Float(Chest(target.Id), "RECUPERADO", "heal");
                    Log($"{target.Name} se recupera", "#6dff9a");
                    await Wait(0.3f);
                    return;
                }
                case RefundEvent r:
                {
                    var u = Unit(r.Unit);
                    // (Lore, 0.14.27: the cell's name now, «Uno tras otro»; La Chivata's, a unique's, cuadro 240.)
                    Float(Chest(u.Id), r.Reason == RefundReasons.Implacable ? "UNO TRAS OTRO · +1 ACCIÓN"
                        : r.Reason == RefundReasons.Snitch ? "LA CHIVATA · +1 ACCIÓN" : "MUERTE DESDE ARRIBA · +1 ACCIÓN", "heal");
                    Log($"{u.Name} recupera una acción", "#6dff9a");
                    await Wait(0.4f);
                    return;
                }
                case SuppressedEvent sup:
                {
                    var u = Unit(sup.Unit);
                    var target = Unit(sup.Target);
                    Look(Vector3.Lerp(Feet(u.Id), Feet(target.Id), 0.5f));
                    var chest = Chest(target.Id);
                    if (units != null && fx != null)
                    {
                        var aim = await units.RaiseWeapon(u.Id, chest, false, stop);
                        var blue = Fx.Hex(0x9fe8ff);
                        for (var i = 0; i < 8; i++)
                        {
                            var from = units.Muzzle(u.Id);
                            units.Recoil(u.Id);
                            fx.MuzzleFlash(from, blue);
                            control.Sfx.Shot(u, Content.AttackWeapon(u).Id, from);
                            Loose(BulletThen(from, MissPointIn(from, chest, target, i, 1.2f), blue, 60, false, Fx.Hex(0xffd28a), 3));
                            await Wait(0.07f);
                        }
                        Loose(Later(0.8f, () => Loose(units.LowerWeapon(u.Id, aim, stop))));
                    }
                    else await Wait(0.6f);
                    Float(chest, UnitWords.Agree(target, "SUPRIMIDO"), "warn");
                    Log($"{u.Name} suprime a {target.Name}", "#ffc93a");
                    return;
                }
                case DisorientedEvent dis:
                {
                    var u = Unit(dis.Unit);
                    if (ShownToSquad(u)) Float(Chest(u.Id), UnitWords.Agree(u, "DESORIENTADO"), "crit");
                    Log($"{u.Name} queda {UnitWords.Agree(u, "desorientado")}", "#e8d8c0");
                    await Wait(0.15f);
                    return;
                }
                case MarkedEvent mk:
                    if (Unit(mk.Unit) is Unit marked && ShownToSquad(marked)) Float(Chest(marked.Id) + Vector3.up * 0.4f, "MARCADO", "info");
                    return;
                case RupturedEvent rp:
                    if (Unit(rp.Unit) is Unit ruptured && ShownToSquad(ruptured)) Float(Chest(ruptured.Id) + Vector3.up * 0.4f, "RUPTURA", "warn");
                    return;
                case PsiEvent psi:
                {
                    var u = Unit(psi.Unit);
                    var target = Unit(psi.Target);
                    Look(Vector3.Lerp(Feet(u.Id), Feet(target.Id), 0.5f));
                    if (units != null)
                    {
                        units.ForceVisible(u.Id);
                        units.Face(u.Id, Feet(target.Id));
                    }
                    // No second shriek: the scream ('mindspin') was just heard; this is what it does to the soldier.
                    if (fx != null) await fx.PsiBeam(Chest(u.Id) + Vector3.up * 0.35f, Chest(target.Id), null, stop);
                    else await Wait(0.4f);
                    var text = psi.Effect == "disoriented" ? UnitWords.Agree(target, "DESORIENTADO") : psi.Effect == "panicked" ? "PÁNICO" : psi.Effect == "controlled" ? "FUERA DE SÍ" : "RESISTE";
                    Float(Chest(target.Id), text, psi.Success ? "crit" : "info");
                    Log(psi.Success ? $"{target.Name}: {text.ToLowerInvariant()} ({AbilityTexts.Number(psi.Chance)}%)" : $"{target.Name} resiste el grito ({AbilityTexts.Number(psi.Chance)}%)", psi.Success ? "#e8d8c0" : null);
                    if (psi.Effect == "controlled") Hud?.Banner("¡FUERA DE SÍ!", "alien");
                    await Wait(0.7f);
                    return;
                }
                case ReleasedEvent rel:
                {
                    var u = Unit(rel.Unit);
                    fx?.Sparks(Chest(u.Id), Fx.Hex(0xf0e4d4), 14);
                    Float(Chest(u.Id), "LIBERADO", "heal");
                    Log($"{u.Name} vuelve en sí", "#6dff9a");
                    await Wait(0.5f);
                    return;
                }
                case ReanimatedEvent rise:
                {
                    // No `unit`: an infected soldier rising by itself (docs/FASE3.md), with no Chillón to shriek.
                    var u = Unit(rise.Unit);
                    var corpse = Unit(rise.Corpse);
                    // Out of sight it costs no time (docs/UX-RITMO.md): the body is just up when it comes into view. (La llave's
                    // key falling from a body risen, U22: Leave, as the pack of one of ours who fell.)
                    if (!IsVisible(corpse.Pos.X, corpse.Pos.Y) && !(u != null && ShownToSquad(u))) return;
                    var place = Board.TileToWorld(v, corpse.Pos, 0.75f);
                    Look(place);
                    if (u != null) units?.ForceVisible(u.Id);
                    // A fallen soldier of ours: the camera settles on the body a moment before it moves.
                    if (u == null && Cam()) await Wait(0.6f);
                    if (u != null) control.Sfx.Psi(Chest(u.Id));
                    control.Sfx.Moan(place);
                    if (u != null && fx != null) await fx.PsiBeam(Chest(u.Id) + Vector3.up * 0.35f, place, null, stop);
                    fx?.EvacBeam(Board.TileToWorld(v, corpse.Pos));
                    if (units != null) await units.Reanimate(corpse.Id, rise.Zombie.Id, stop);
                    else await Wait(0.6f);
                    // Mordido's bitten turned (U23): «SE CONVIERTE» and Lore's line said it as they fell (Leave); no second word
                    // over them, nor the squad's stamp («ya no es de los vuestros»: they may never have joined).
                    var turned = v.Mission.Bitten == true && corpse.Id == v.Mission.ObjectiveUnit;
                    if (!turned) Float(Board.TileToWorld(v, rise.Zombie.Pos, 0.75f), "SE LEVANTA", "crit");
                    // Whoever of the squad falls rises, bitten or not (Arturo, 7/11; Lore's words).
                    if (!turned) Log(u != null ? $"El grito de un Chillón levanta el cuerpo de {corpse.Name}" : $"{corpse.Name} se levanta", "#e8d8c0");
                    // The first of the squad to rise gets the stamp.
                    if (u == null && !risenSeen && !turned)
                    {
                        risenSeen = true;
                        Hud?.Banner("¡SE LEVANTA!", "alien", $"{corpse.Name} ya no es de los vuestros");
                    }
                    await Wait(u != null ? 0.6f : 1f);
                    return;
                }
                case ReloadEvent rl:
                {
                    var u = Unit(rl.Unit);
                    if (!ShownToSquad(u)) return;
                    // Drawn while it reloads, as one that attacks (PlayAttack): the engine's sight of a unit (Los.CanSee, the
                    // squad's «seen») and of its tile (TeamVisibility, the figures') part just behind tall cover (22/11).
                    Units?.ForceVisible(u.Id);
                    Look(Feet(u.Id));
                    Float(Chest(u.Id), "RECARGANDO", "info");
                    control.Sfx.Reload(Chest(u.Id), rifle: units == null || !units.PistolInHand(u.Id));
                    if (units != null) await units.Reload(u.Id, stop);
                    // Without figures, as long as theirs (UnitViews.ReloadSeconds, 1.3 s since Arturo's pick of 9/11).
                    else await Wait(1.3f);
                    return;
                }
                case ExplosiveEvent ex:
                    await PlayExplosive(ex, Cam, Look);
                    return;
                case HealedEvent _:
                case AidedEvent _:
                {
                    var healed = e as HealedEvent;
                    var aided = e as AidedEvent;
                    var u = Unit(healed?.Unit ?? aided.Unit);
                    var target = Unit(healed?.Target ?? aided.Target);
                    var amount = healed?.Amount ?? aided.Amount;
                    // A medicine from the backpack (docs/FASE8.md §C), like Restoration, heals at once.
                    var medicine = healed != null && medicineHeal;
                    if (medicine) medicineHeal = false;
                    if (healed != null && (medicine || (lastUsed?.unit == u.Id && lastUsed?.ability == AbilityIds.Restoration)))
                    {
                        fx?.Heal(Chest(target.Id));
                        control.Sfx.Heal(Chest(target.Id));
                        Float(OverHeal(target.Id), $"+{amount}", "heal");
                        if (!medicine) Log($"{target.Name} recupera {amount}", "#6dff9a");
                        await Wait(0.2f);
                        return;
                    }
                    Look(Vector3.Lerp(Feet(u.Id), Feet(target.Id), 0.5f));
                    await Wait(0.3f);
                    if (healed != null)
                    {
                        fx?.Heal(Chest(target.Id));
                        control.Sfx.Heal(Chest(target.Id));
                        Float(OverHeal(target.Id), $"+{amount}", "heal");
                        // One who treats themself «se cura» (Lore, 26/10).
                        Log(target.Id == u.Id ? $"{u.Name} se cura {amount}" : $"{u.Name} cura {amount} a {target.Name}", "#6dff9a");
                    }
                    else
                    {
                        fx?.Shield(Chest(target.Id));
                        control.Sfx.Shield(Chest(target.Id));
                        Float(Chest(target.Id), $"+{amount} ESQUIVA", "info");
                        Log($"{u.Name} protege a {target.Name}", "#54d1ff");
                    }
                    await Wait(0.45f);
                    return;
                }
                case RoomSearchedEvent room:
                {
                    var u = Unit(room.Unit);
                    var place = Feet(u.Id);
                    Look(place);
                    control.Sfx.Search(place);
                    if (units != null) await units.Rummage(u.Id, place + new Vector3(0.9f, 0.6f, 0), stop);
                    else await Wait(0.6f);
                    if (room.Packed != null || room.Floor != null)
                    {
                        FoundGear(Chest(u.Id), u.Name, room.Packed, room.Floor);
                        await Wait(0.5f);
                        return;
                    }
                    Float(Chest(u.Id), Lore.FindLabel(room.Loot), room.Loot?.Weapon != null ? "callout" : room.Loot != null ? "heal" : "info");
                    if (room.Loot != null) control.Sfx.Found(place);
                    // The seed comes from the event, so both players read the same line.
                    var spot = Looting.RoomAt(v, u.Pos)?.Spot ?? "home";
                    Log(Lore.RoomSearchLine(u.Name, spot, room.Loot, room.Room * 7 + v.Turn), room.Loot?.Weapon != null ? "#ffd23a" : room.Loot != null ? "#6dff9a" : null);
                    await Wait(0.5f);
                    return;
                }
                case LootDroppedEvent dropped:
                {
                    var u = Unit(dropped.Unit);
                    var loot = u.Backpack != null && dropped.Index < u.Backpack.Count ? u.Backpack[dropped.Index] : null;
                    if (loot != null) Log(Lore.LootDroppedLine(u.Name, loot));
                    await Wait(0.15f);
                    return;
                }
                case LootTakenEvent taken:
                {
                    var u = Unit(taken.Unit);
                    var left = v.Dropped?.FirstOrDefault(d => d.Id == taken.Id);
                    if (left != null)
                    {
                        Float(Chest(u.Id), Lore.FindLabel(left.Loot), "info");
                        // A fallen soldier's (#49): whose it was, in Lore's words.
                        var fallen = Unit(left.From);
                        Log(fallen != null ? Lore.FallenPackTakenLine(u.Name.Split(' ')[0], fallen.Name, Lore.LootName(left.Loot)) : Lore.LootTakenLine(u.Name, left.Loot), "#6dff9a");
                    }
                    await Wait(0.3f);
                    return;
                }
                case LootGivenEvent given:
                {
                    var u = Unit(given.Unit);
                    var to = Unit(given.To);
                    var loot = u.Backpack != null && given.Index < u.Backpack.Count ? u.Backpack[given.Index] : null;
                    units?.Face(u.Id, Feet(to.Id));
                    units?.Face(to.Id, Feet(u.Id));
                    Look(Vector3.Lerp(Feet(u.Id), Feet(to.Id), 0.5f));
                    if (loot != null)
                    {
                        Float(Chest(to.Id), Lore.FindLabel(loot), "info");
                        Log(Lore.LootGivenLine(u.Name, to.Name, loot), "#6dff9a");
                    }
                    await Wait(0.6f);
                    return;
                }
                case MedicineUsedEvent med:
                {
                    var u = Unit(med.Unit);
                    var target = Unit(med.Target);
                    if (target.Id != u.Id) units?.Face(u.Id, Feet(target.Id));
                    Look(Feet(target.Id));
                    // One line for the whole cure (Lore): what the `healed` that follows it does.
                    var after = queue.Take(3).Select(q => q.e).ToList();
                    var healed = after.OfType<HealedEvent>().FirstOrDefault(x => x.Target == target.Id)?.Amount ?? 0;
                    Log(Lore.MedicineLine(u.Name, target.Id == u.Id ? null : target.Name, healed), "#6dff9a");
                    medicineHeal = true;
                    // (Arte, 9/11: down by the one it treats, its hand with the syringe on them.)
                    if (units != null) await units.Treat(u.Id, target.Id, stop);
                    else await Wait(0.3f);
                    return;
                }
                case WeaponEquippedEvent we:
                {
                    var u = Unit(we.Unit);
                    var loot = u.Backpack != null && we.Index < u.Backpack.Count ? u.Backpack[we.Index] : null;
                    Look(Feet(u.Id));
                    if (loot?.Weapon != null)
                    {
                        Float(Chest(u.Id), Content.FoundWeapons[loot.Weapon].Name.ToUpperInvariant(), "callout", Ui.WeaponIcon(Content.FoundWeapons[loot.Weapon].Weapon));
                        Log(Lore.WeaponEquippedLine(u.Name, loot.Weapon), "#6dff9a");
                    }
                    control.Sfx.Reload(Feet(u.Id));
                    // The swap itself is seen as the figures sync after it.
                    await Wait(1f);
                    return;
                }
                case VestWornEvent vest:
                {
                    var u = Unit(vest.Unit);
                    var item = u.Backpack != null && vest.Index < u.Backpack.Count ? u.Backpack[vest.Index]?.Item : null;
                    Look(Feet(u.Id));
                    if (item != null)
                    {
                        var hp = Content.Items[item].Hp ?? 0;
                        Float(Chest(u.Id), $"+{hp} SALUD", "heal");
                        Log($"{u.Name} se pone {Lore.ItemFinds[item]}: +{hp} de salud.", "#6dff9a");
                    }
                    await Wait(0.6f);
                    return;
                }
                case BeltEquippedEvent belt:
                {
                    var u = Unit(belt.Unit);
                    var item = u.Backpack != null && belt.Index < u.Backpack.Count ? u.Backpack[belt.Index]?.Item : null;
                    if (item == null) return;
                    Log(Lore.BeltLine(u.Name, item), "#6dff9a");
                    if (!ShownToSquad(u)) return;
                    Look(Feet(u.Id));
                    Float(Chest(u.Id), Lore.BeltText.Float, "info");
                    await Wait(0.5f);
                    return;
                }
                case EvacCalledEvent call:
                    // The answer waits in the middle, with its clock (Cards), and on the bar.
                    Log(Lore.EvacAsk(PlayerName(call.Slot), Situation(v)).Title, PlayerColor(call.Slot));
                    return;
                case EvacRefusedEvent refused:
                {
                    var line = Lore.EvacRefusedLine(PlayerName(refused.Slot));
                    Log(line, PlayerColor(refused.Slot));
                    if (refused.Slot != control.MySlot) Hud?.Toast(line);
                    return;
                }
                case AbandonCalledEvent ab:
                    Log(Lore.AbandonAsk(PlayerName(ab.Slot)), PlayerColor(ab.Slot));
                    return;
                case AbandonRefusedEvent abr:
                {
                    var line = Lore.AbandonRefusedLine(PlayerName(abr.Slot));
                    Log(line, PlayerColor(abr.Slot));
                    if (abr.Slot != control.MySlot) Hud?.Toast(line);
                    return;
                }
                case EvacDepartedEvent _:
                {
                    // In the zone and with a seat, as the engine boards them (DepartEvac): who doesn't fit in a run's La Lata stays (N2).
                    var noSeat = Rules.NoSeat(v);
                    // Those inside already first (T24), then whoever is in the zone with a seat.
                    var aboard = v.Units.Where(u => u.Aboard == true).Concat(v.Units.Where(u => u.Alive && u.Team == Teams.Xcom && Abilities.InEvacZone(v, u.Pos) && !noSeat.Contains(u))).ToList();
                    // Leaving in the enemy turn is leaving on time (playtest 18/10 #8): nobody asked for it.
                    if (v.ActiveTeam == Teams.Alien)
                    {
                        departedOnTime = true;
                        Log(Lore.TimeText.Departs, "#ff6b5a");
                    }
                    // Everyone alive inside (T24): it goes by itself (Lore's line first).
                    else if (Rules.AllAboard(v)) Log(Lore.BoardText.AllAboard, "#6dff9a");
                    Log(Lore.EvacDepartLine(aboard.Select(u => u.Name).ToList()), "#6dff9a");
                    // The camera to La Lata (else the zone), everyone in it boards (the `evacuated` that follow), and then it
                    // pulls away (Arte's MapView.LataDeparts): filmed, without the zone nor any other (#1).
                    control.Film = true;
                    var zone = v.Mission.EvacZone;
                    var lata = Bastion.Client.Map.MapView.Current?.LataAt;
                    if (rig != null && (lata != null || zone.Count > 0))
                    {
                        rig.Focus(lata ?? Board.TileToWorld(v, new Pos { X = zone[zone.Count / 2].X, Y = zone[zone.Count / 2].Y }));
                        rig.CinematicZoom(16 * Board.Tile);
                    }
                    await Wait(0.5f);
                    if (!NextBoards()) await LataLeaves();
                    return;
                }
                case EvacuatedEvent evac:
                {
                    // Into the bus: no climbing in, they fade where they stand by its door (Arte's Board; Arturo, 31/10 #1),
                    // all those boarding at once (SameMoment). Their flag goes with them (the HUD's, not the figure's); after
                    // the last one aboard, La Lata goes (game.ts busLeaves), before the boarding is on the view, as the
                    // 0.10.1: their sight holds the fog off.
                    units?.Board(evac.Unit);
                    control.Aboard.Add(evac.Unit);
                    control.Refresh();
                    await Wait(UnitViews.BoardSeconds);
                    if (!grouped && !NextBoards()) await LataLeaves();
                    return;
                }
                case BoardedEvent board:
                {
                    // Into La Lata at the end of its walk (T24): it goes in by the door (Arte's, as at the departure), its
                    // flag with it; safe from now.
                    var u = Unit(board.Unit);
                    if (u == null) return;
                    units?.Board(board.Unit);
                    control.Aboard.Add(board.Unit);
                    // (El herido set down in La Lata, U25: Lore's SetDownAboard said it already.)
                    if (board.Unit == setDownAboard) setDownAboard = null;
                    else Log(Lore.BoardText.Boarded(u.Name), "#6dff9a");
                    control.Refresh();
                    await Wait(UnitViews.BoardSeconds);
                    return;
                }
                case AlightedEvent down:
                {
                    // Down out of La Lata on the tile chosen (T24): Arte's figure out by the door once View has it.
                    var u = Unit(down.Unit);
                    if (u == null) return;
                    control.Aboard.Remove(down.Unit);
                    Log(Lore.BoardText.Alighted(u.Name), PlayerColor(u.Owner ?? control.MySlot));
                    Look(Board.TileToWorld(V, down.Tile));
                    return;
                }
                case LeftBehindEvent lb:
                {
                    var u = Unit(lb.Unit);
                    Float(Chest(u.Id), "SE QUEDA FUERA", "callout");
                    // In the zone but with no seat in a run's La Lata (N2): said so, not as one who didn't get there.
                    Log(lb.NoSeat == true ? Lore.EvacNoSeatLine(new[] { u.Name }) : Lore.LeftBehindLine(u.Name), "#ff8a78");
                    await Wait(0.6f);
                    return;
                }
                case ItemPickedEvent picked:
                {
                    var u = Unit(picked.Unit);
                    var item = RecoveryItem();
                    Look(Feet(u.Id));
                    Log(Lore.ItemTakenLine(u.Name, item), "#6dff9a");
                    Float(Chest(u.Id), Lore.ItemTakenFloat(item), "callout");
                    control.Sfx.Data();
                    await Wait(0.9f);
                    return;
                }
                case ItemDroppedEvent itemDropped:
                {
                    var item = RecoveryItem();
                    Float(Board.TileToWorld(v, itemDropped.Pos, 1.5f), Lore.ItemDroppedFloat(item), "warn");
                    // Down with a broken floor, RubbleText.Item has said it already.
                    if (!itemFell) Log(Lore.ItemDroppedLine(item), "#ffc93a");
                    itemFell = false;
                    await Wait(0.4f);
                    return;
                }
                case SmashedEvent smashed:
                {
                    var u = Unit(smashed.Unit);
                    var kind = Grid.KindAt(v, smashed.Tile);
                    var door = kind == "door" || kind == "doorOpen";
                    var place = Board.TileToWorld(v, smashed.Tile, door ? 1.65f : 0.9f);
                    var gone = smashed.Left <= 0;
                    // What gives way is known even unseen: a breach in the wall is what matters (its line and marks).
                    if (gone) Log(Lore.GiveWayLine(door ? "door" : "barricade", CombatController.SideOf(v, smashed.Tile)), "#ff6b5a");
                    if (!ShownToSquad(u) && !IsVisible(smashed.Tile.X, smashed.Tile.Y)) return;
                    units?.ForceVisible(u.Id);
                    Look(place);
                    if (units != null) await units.Smash(u.Id, smashed.Tile, null, stop);
                    else await Wait(0.4f);
                    fx?.Smash(place, door ? "door" : "barricade", gone);
                    control.Sfx.Smash(place, door ? "door" : "barricade", gone);
                    Float(place, $"−{smashed.Amount}", "damage");
                    if (gone)
                    {
                        await Wait(0.2f);
                        Float(Board.TileToWorld(v, smashed.Tile, 2.4f), Lore.GiveWayFloat[door ? "door" : "barricade"], "warn");
                    }
                    await Wait(Cam() ? 0.35f : 0.15f);
                    return;
                }
                // Cuadro 190 (Arturo, 28/11): one of the dead stops before a shut door and breaks it, its turn gone with that. Its
                // blow as the siege's at a door (Arte's Smash), seen whole; the leaf opens with the TileChangedEvent that follows
                // (broken by then: no creak, below) and its noise after. Out of sight, only the noise.
                case DoorBrokenEvent broke:
                {
                    var u = Unit(broke.Unit);
                    if (u == null || (!ShownToSquad(u) && !IsVisible(broke.Pos.X, broke.Pos.Y))) return;
                    var place = Board.TileToWorld(v, broke.Pos, 1.65f);
                    // (The door seen from inside and not who is behind it: the blow on the door alone, its figure not drawn
                    // where the squad doesn't see.)
                    var seen = ShownToSquad(u);
                    if (seen) units?.ForceVisible(u.Id);
                    Look(place);
                    if (units != null) await units.Smash(u.Id, broke.Pos, null, stop);
                    else await Wait(0.4f);
                    fx?.Smash(place, "door", true);
                    control.Sfx.Smash(place, "door", true);
                    // (Lore's words: who, as the log names them, or from the other side when only the door is seen.)
                    // (No word over the door: Arturo, 28/11, cuadro 197, «Hoja en el suelo, sin palabra».)
                    Log(Lore.DoorText.Broken(seen ? AnEnemy(u) : null), "#ff6b5a");
                    await Wait(Cam() ? 0.35f : 0.15f);
                    return;
                }
                case TileChangedEvent tc:
                {
                    var before = Grid.KindAt(v, tc.Pos);
                    // A siege's barricade blown away by a grenade, not by blows: a breach all the same, said once (the blows' in
                    // Smashed, which leaves it at 0 before this). A door a grenade opens stays a door: it can be shut again.
                    if (v.Breakables != null && v.Breakables.TryGetValue(Grid.NodeOf(v, tc.Pos), out var held) && held > 0 && tc.Kind != "door" && tc.Kind != "doorOpen" && tc.Kind != "low")
                        Log(Lore.GiveWayLine(CombatController.BreakableOf(v, tc.Pos).kind, CombatController.SideOf(v, tc.Pos)), "#ff6b5a");
                    if (fx == null || !IsVisible(tc.Pos.X, tc.Pos.Y)) return;
                    if (tc.Kind == "doorOpen" && before == "door")
                    {
                        // (One the dead broke has sounded with its blow: DoorBrokenEvent, on the view by now.)
                        if (!Abilities.Broken(v, tc.Pos)) control.Sfx.Door(Board.TileToWorld(v, tc.Pos, Board.Tile));
                        return;
                    }
                    if (tc.Kind == "windowBroken")
                    {
                        fx.Shatter(Board.TileToWorld(v, tc.Pos, 1.7f));
                        control.Sfx.Glass(Board.TileToWorld(v, tc.Pos, 1.95f));
                        return;
                    }
                    if (before == "door" || before == "doorOpen" || tc.Decor == "sirenCar" || tc.Decor == "part") return;
                    if (before == "wall")
                    {
                        fx.Debris(Board.TileToWorld(v, tc.Pos, 1.8f), Fx.Hex(0x9a8a78), 12);
                        return;
                    }
                    fx.Debris(Board.TileToWorld(v, tc.Pos, before == "high" ? 1.65f : 0.7f), before == "low" ? Fx.Hex(0x8f6c45) : Fx.Hex(0x3f7480), 7);
                    return;
                }
                case HackedEvent hack:
                {
                    var u = Unit(hack.Unit);
                    var terminal = v.Mission.Terminal;
                    if (terminal == null) return;
                    var screen = Board.TileToWorld(v, terminal, 1.95f);
                    Look(Vector3.Lerp(Feet(u.Id), screen, 0.5f));
                    var aim = 0;
                    if (units != null)
                    {
                        units.Face(u.Id, screen);
                        aim = await units.RaiseWeapon(u.Id, screen, false, stop);
                    }
                    control.Sfx.Hack(screen);
                    fx?.Sparks(screen, hack.Success ? Fx.Hex(0x4dff9a) : Fx.Hex(0xff4a3a), 16);
                    await Wait(0.5f);
                    Float(screen, hack.Success ? "ARREGLADO" : "NO ARRANCA", hack.Success ? "heal" : "warn");
                    Log($"{u.Name} {(hack.Success ? "arregla el equipo" : "no consigue arreglarlo")} ({AbilityTexts.Number(hack.Chance)}%)", hack.Success ? "#6dff9a" : "#ffc93a");
                    control.Sfx.Hacked(hack.Success, screen);
                    if (hack.Success) Hud?.Banner("EQUIPO ARREGLADO", "xcom");
                    else
                    {
                        Hud?.Banner("¡ALARMA!", "alien");
                        alarmRaised = true;
                    }
                    if (units != null) Loose(units.LowerWeapon(u.Id, aim, stop));
                    return;
                }
                // A run's survivor seen (N2, 17/11): in a Rescate's zone, or turned up by a search on any map (one of six).
                case SurvivorFoundEvent found:
                {
                    var vip = Unit(found.Unit);
                    var finder = Unit(found.By)?.Name ?? "";
                    Look(Feet(vip.Id));
                    // Over the flag they get now, not through it (Producto, 18/11: «CON VIDA» under «CAUTIVO»).
                    Float(Chest(vip.Id), Lore.TalkText.SeenFloat, "heal", over: vip.Id);
                    Log(V.Mission.SearchArea != null ? Lore.TalkText.Spotted(finder) : Lore.TalkText.Found(finder), "#6dff9a");
                    control.Refresh();
                    await Wait(0.9f);
                    return;
                }
                case VipRescuedEvent vr:
                {
                    var vip = Unit(vr.Unit);
                    // El herido (U25): joined as they are first carried, no talk (Hablar is refused them); Lore's line, with
                    // no «a las órdenes de»: they never act.
                    if (V.Mission.Wounded == true && vip != null)
                    {
                        Float(Chest(vip.Id), Lore.TalkText.Float, "heal", over: vip.Id);
                        Log(Lore.WoundedText.Joined(vip.Name), "#6dff9a");
                        control.Sfx.Rescue();
                        await Wait(0.6f);
                        return;
                    }
                    // A run's survivor talked to (Hablar, N2): the soldier's question over them, the answer over the survivor,
                    // then «SE UNE»; theirs to command from now, the player said in the log only with two (Lore).
                    if (V.Run != null && Unit(vr.By) is Unit asker)
                    {
                        Look(Feet(vip.Id));
                        // One after the other, not both up at once: from the game's camera their heads are close. Each beside its
                        // speaker's flag, away from the other's (Producto, 18/11: over the head they lay on the names).
                        Hud?.Say(asker.Id, vip.Id, Head(asker.Id) + Vector3.up * 0.35f, Lore.TalkText.Ask, PlayerColor(asker.Owner ?? vr.Owner ?? control.MySlot), AskPin);
                        await Wait(AskPin + 0.15f);
                        Hud?.Say(vip.Id, asker.Id, Head(vip.Id) + Vector3.up * 0.35f, Lore.TalkText.Yes, SurvivorPin, YesPin);
                        await Wait(1.3f);
                        Float(Chest(vip.Id), Lore.TalkText.Float, "heal", over: vip.Id);
                        Log(Lore.TalkText.Joined(vip.Name, control.Players.Count > 1 ? PlayerName(vr.Owner) : null), "#6dff9a");
                        control.Sfx.Rescue();
                        await Wait(0.6f);
                        return;
                    }
                    Look(Feet(vip.Id));
                    Float(Chest(vip.Id), UnitWords.Agree(vip, "RESCATADO"), "heal");
                    Log($"{vip.Name} se une a la escuadra", "#6dff9a");
                    control.Sfx.Rescue();
                    await Wait(0.6f);
                    return;
                }
                case ReinforcementsIncomingEvent ri:
                {
                    if (ri.R.Horde == true)
                    {
                        var when = ri.R.Turn <= v.Turn ? "al final de este turno enemigo" : "al final del próximo turno enemigo";
                        var alarm = alarmRaised;
                        alarmRaised = false;
                        if (alarm) Hud?.Banner("LA ALARMA SE OYE LEJOS", "alien", $"Llegan muertos por un borde {when}");
                        else Hud?.Banner("MÁS ZOMBIS EN CAMINO", "alien", $"Llegan por un borde {when}");
                        var many = ri.R.Units.Count == 1 ? "Viene un zombi" : $"Vienen {ri.R.Units.Count} zombis";
                        Log(alarm ? $"La alarma se oye lejos. {many} por un borde: llegan {when}." : $"{many} más por un borde: llegan {when}. Cuanto más ruido, antes vienen.", "#ff6b5a");
                        await Wait(alarm ? 1f : 0.6f);
                        return;
                    }
                    if (ri.R.Pos == null) return;
                    Look(Board.TileToWorld(v, ri.R.Pos));
                    Hud?.Banner("VIENEN MÁS", "alien");
                    Log("Una bengala roja marca el sitio: llegan más al final del próximo turno enemigo", "#ff6b5a");
                    control.Sfx.Flare(Board.TileToWorld(v, ri.R.Pos));
                    await Wait(Cam() ? 0.9f : 0.3f);
                    return;
                }
                case SpawnedEvent sp:
                    await PlaySpawned(sp, v, Cam, Look);
                    return;
                case NoiseEvent noise:
                    PlayNoise(noise);
                    return;
                case FloorBrokenEvent fb:
                {
                    if (!IsVisible(fb.Pos.X, fb.Pos.Y)) return;
                    var place = Board.TileToWorld(v, fb.Pos, 0.15f);
                    Look(place);
                    fx?.Debris(place, Fx.Hex(0x8f6c45), 14);
                    if (Cam()) rig.Shake(0.2f * Board.Tile, 0.3f);
                    Log(Lore.RubbleText.Floor, "#ffb070");
                    var item = v.Mission.Item;
                    if (item != null && item.Carrier == null && item.Pos != null && item.Pos.X == fb.Pos.X && item.Pos.Y == fb.Pos.Y && item.Pos.Z == fb.Pos.Z)
                    {
                        Log(Lore.RubbleText.Item, "#ffd23a");
                        itemFell = true;
                    }
                    await Wait(Cam() ? 0.45f : 0.2f);
                    return;
                }
                case FellEvent fell:
                {
                    var u = Unit(fell.Unit);
                    if (!ShownToSquad(u) && !IsVisible(fell.To.X, fell.To.Y)) return;
                    Log(Lore.FallLine(u.Name, Math.Max(1, fell.From.Z - Grid.HeightAt(v, fell.To))), u.Team == Teams.Alien ? "#54d1ff" : "#ff6b5a");
                    Look(Vector3.Lerp(Feet(u.Id), Board.TileToWorld(v, fell.To), 0.5f));
                    Float(Chest(u.Id), Lore.RubbleText.FallFloat, "alert");
                    if (units != null) await units.Fall(u.Id, fell.To, stop);
                    control.Sfx.Land(Board.TileToWorld(v, fell.To));
                    await Wait(Cam() ? 0.35f : 0.15f);
                    return;
                }
                // The survivor with no seat (note 2, 28/11): the question, their answer, and their trade open with whoever
                // asked (the inventory's «Cambiar con»); what is given, as a find; they go.
                // A thing put on a gun or taken off it in the fight (0.14.22, note 6): a word over the soldier and a line.
                case ModMovedEvent moved:
                {
                    var who = Unit(moved.Unit);
                    if (who == null) return;
                    Float(Chest(who.Id), (moved.On ? "+ " : "− ") + Lore.GearName(GearKinds.Mod, moved.Mod, 1).ToUpperInvariant(), "info", over: who.Id);
                    // (Lore's line: «Ana le pone el silenciador a la pistola.»; the gun, the one in that place of its kit.)
                    var gun = who.Kit != null ? Gears.InSlot(who.Kit, moved.Slot)?.Type : null;
                    // (The whole name, as the log's other lines; no gun known, «…al arma»: Lore, 29/11.)
                    Log(Lore.ModMovedLine(who.Name, moved.Mod, gun ?? (moved.Slot == KitSlots.Pistol ? FoundWeaponIds.Pistol : ""), moved.On));
                    await Wait(0.2f);
                    return;
                }
                case SurvivorOffersEvent offers:
                {
                    var vip = Unit(offers.Unit);
                    var asker = Unit(offers.By);
                    if (vip == null) return;
                    Look(Feet(vip.Id));
                    if (asker != null)
                    {
                        Hud?.Say(asker.Id, vip.Id, Head(asker.Id) + Vector3.up * 0.35f, Lore.TalkText.Ask, PlayerColor(asker.Owner ?? control.MySlot), AskPin);
                        await Wait(AskPin + 0.15f);
                        Hud?.Say(vip.Id, asker.Id, Head(vip.Id) + Vector3.up * 0.35f, HudText.Pack.TradeAnswer, SurvivorPin, YesPin);
                        await Wait(1.3f);
                    }
                    Float(Chest(vip.Id), HudText.Pack.TradeFloat, "info", over: vip.Id);
                    Log(HudText.Pack.TradeOpen(vip.Name.Split(' ')[0]), "#ffd23a");
                    await Wait(0.4f);
                    return;
                }
                case TradedEvent traded:
                {
                    var giver = Unit(traded.Unit);
                    var vip = Unit(traded.To);
                    if (giver == null) return;
                    // (Still in its pack if the event is played before it is applied; else just «una cosa».)
                    var given = giver.Pack?.Items.FirstOrDefault(p => p.Gear.Id == traded.Gear)?.Gear;
                    Float(Chest(giver.Id), $"+{traded.Supplies} §", "heal", over: giver.Id);
                    control.Sfx.Found(Chest(giver.Id));
                    Log(HudText.Pack.Traded(giver.Name.Split(' ')[0], given != null ? Lore.GearName(given.Kind, given.Type, given.Count).ToLowerInvariant() : "una cosa", vip?.Name.Split(' ')[0] ?? "", traded.Supplies), "#6dff9a");
                    await Wait(0.3f);
                    return;
                }
                case SurvivorLeftEvent left:
                {
                    var vip = Unit(left.Unit);
                    if (vip != null) Log(HudText.Pack.TradeLeft(vip.Name.Split(' ')[0]));
                    await Wait(0.3f);
                    return;
                }
                case SearchedEvent searched:
                {
                    var u = Unit(searched.Unit);
                    var place = Board.TileToWorld(v, searched.Tile, 0.9f);
                    var decor = Looting.SearchSpot(v, searched.Tile);
                    Look(Vector3.Lerp(Feet(u.Id), place, 0.5f));
                    control.Sfx.Search(place);
                    if (units != null) await units.Rummage(u.Id, place, stop);
                    else await Wait(0.6f);
                    // A run's (H3): the things themselves, what went into the pack and what stayed at its feet.
                    if (searched.Packed != null || searched.Floor != null)
                    {
                        FoundGear(place + Vector3.up, u.Name, searched.Packed, searched.Floor);
                        await Wait(0.5f);
                        return;
                    }
                    Float(place + Vector3.up, Lore.FindLabel(searched.Loot), searched.Loot?.Weapon != null ? "callout" : searched.Loot != null ? "heal" : "info",
                        searched.Loot?.Weapon != null ? Ui.WeaponIcon(Content.FoundWeapons[searched.Loot.Weapon].Weapon) : null);
                    if (searched.Loot != null) control.Sfx.Found(place);
                    if (decor != null) Log(Lore.SearchLine(u.Name, decor, searched.Loot, searched.Tile.X * 7 + searched.Tile.Y * 13 + v.Turn), searched.Loot?.Weapon != null ? "#ffd23a" : searched.Loot != null ? "#6dff9a" : null);
                    await Wait(0.5f);
                    return;
                }
                // La llave (U22, G23.1): the key turned in the armoury's door, the camera on it; what it says, with the
                // objective's card (Leave); the door opens next (TileChangedEvent) as any.
                case UnlockedEvent unlocked:
                {
                    var u = Unit(unlocked.Unit);
                    var door = Board.TileToWorld(v, unlocked.Tile, 1.2f * Board.Tile);
                    if (u != null) Look(Vector3.Lerp(Feet(u.Id), door, 0.5f));
                    await Wait(0.5f);
                    return;
                }
                // El Toro (H6; Arte's animations, Red's sounds: .dev-snapshots/arte/unity/runs/brute/LEEME.md, red/runs/H6-SONIDOS.md).
                case RoaredEvent r:
                {
                    var u = Unit(r.Unit);
                    // Lore's banner and line (H6). The whole map hears it: out of sight, the banner at once.
                    Log(Lore.BossText.RoarLog(u.Name), "#e8d8c0");
                    if (!ShownToSquad(u))
                    {
                        Hud?.Banner(Lore.BossText.RoarBanner(u.Name), "alien", Lore.BossText.RoarSub);
                        return;
                    }
                    units?.ForceVisible(u.Id);
                    // Close on him, in front, as a blow that kills (Gameplay, Arte, 16/11: from afar and under the banner it was
                    // hardly seen); the banner once he has roared, read there. The next action takes the shot back.
                    if (Cam() && RoarShot(u) is (Vector3, Vector3) shot)
                    {
                        StartKillCam(u.Id, shot);
                        await ShotIn(Cam);
                    }
                    else Look(Feet(u.Id));
                    control.Sfx.Roar(Chest(u.Id));
                    // (Its dust is Roar's: no fx.Scream.)
                    if (units != null) await units.Roar(u.Id, stop);
                    else await Wait(1.2f);
                    Hud?.Banner(Lore.BossText.RoarBanner(u.Name), "alien", Lore.BossText.RoarSub);
                    await Wait(1.5f);
                    return;
                }
                case ChargedEvent ch:
                {
                    var u = Unit(ch.Unit);
                    var t = ch.Target != null ? Unit(ch.Target) : null;
                    // Who charged, for the knockedDown that follows (the fall away from it).
                    lastCharger = u.Id;
                    if (!ShownToSquad(u) && (t == null || !ShownToSquad(t))) return;
                    Log(t != null ? Lore.BossText.ChargeLog(u.Name, t.Name) : Lore.BossText.ChargeCutLog(u.Name), t != null ? "#ff6a5a" : null);
                    // Seen whole from near, as a blow that kills (Gameplay, Arte, 16/11): from the side of his line, his run and
                    // whom it reaches in the frame, there before he sets off; with no room for it, nearer from above.
                    var end = t != null ? Feet(t.Id) : ch.Path.Count > 0 ? Board.TileToWorld(v, ch.Path[ch.Path.Count - 1]) : Feet(u.Id);
                    if (Cam())
                    {
                        units?.ForceVisible(u.Id);
                        if (ChargeShot(u, end, t?.Id) is (Vector3, Vector3) side)
                        {
                            StartKillCam(t?.Id ?? u.Id, side);
                            await ShotIn(Cam);
                        }
                        else
                        {
                            rig.Focus(Vector3.Lerp(Feet(u.Id), end, 0.5f));
                            rig.CinematicZoom(Mathf.Clamp(Vector3.Distance(Feet(u.Id), end) * 1.1f + 9 * Board.Tile, 13 * Board.Tile, 24 * Board.Tile));
                            await WaitUnscaled(1f, Cam, () => rig.Arrived);
                        }
                    }
                    if (units == null)
                    {
                        await Wait(1.5f);
                        return;
                    }
                    units.ForceVisible(u.Id);
                    await units.Charge(u.Id, ch.Path, t?.Id, () =>
                    {
                        if (t == null) return;
                        control.Sfx.ChargeHit(Chest(t.Id));
                        if (Cam()) control.Rig.Shake(0.2f * Board.Tile, 0.35f);
                    }, stop);
                    return;
                }
                case KnockedDownEvent kd:
                {
                    var u = Unit(kd.Unit);
                    if (!ShownToSquad(u)) return;
                    if (units != null) await units.KnockDown(u.Id, lastCharger != null ? Feet(lastCharger) : Feet(u.Id), stop);
                    else await Wait(1.0f);
                    // On the ground: its thud and its groan.
                    control.Sfx.KnockedDown(u, Feet(u.Id));
                    return;
                }
                case GotUpEvent up:
                {
                    var u = Unit(up.Unit);
                    if (!ShownToSquad(u)) return;
                    Log(Lore.BossText.GotUpLog(u.Name));
                    control.Sfx.GotUp(Feet(u.Id));
                    if (units != null) await units.GetUp(u.Id, stop);
                    else await Wait(0.9f);
                    return;
                }
                case BoardsRemovedEvent boards:
                {
                    // The crowbar on a boarded window or door (Arturo, 02/11 A11): Arte's blow topples the boards, and the map is
                    // drawn again (Settle). Which one it was is read before the event is applied, when the planks are still
                    // there (after it, a doorway's tile is a shut door).
                    var u = Unit(boards.Unit);
                    var place = Board.TileToWorld(v, boards.Tile, 0.9f);
                    var door = Abilities.Boards(v, boards.Tile) == DecorKinds.DoorBoards || Grid.KindAt(v, boards.Tile) == TileKinds.Door;
                    Look(Vector3.Lerp(Feet(u.Id), place, 0.5f));
                    control.Sfx.Search(place);
                    if (units != null) await units.Pry(u.Id, place, boards.Tile, stop);
                    else await Wait(0.6f);
                    Log($"{u.Name} quita las tablas de la {(door ? "puerta" : "ventana")}.", "#e8d8c0");
                    await Wait(0.3f);
                    return;
                }
                case PodActivatedEvent pod:
                    await PlayContact(pod, v);
                    return;
                case ConcealmentBrokenEvent cb:
                {
                    control.Sfx.Reveal();
                    var why = ExposureText(cb);
                    // (No card in the middle of the screen since the 0.14.20: Arturo, cuadro 212, «Sí, fuera también»; the log's line says it.)
                    Log($"Ocultación rota: {why}", "#ffc93a");
                    var spotter = Unit(cb.By);
                    if (spotter != null && spotter.Alive && spotter.Team == Teams.Alien && (cb.Reason == "spotted" || cb.Reason == "patrol"))
                    {
                        var seen = Unit(cb.Unit);
                        if (units != null)
                        {
                            units.ForceVisible(spotter.Id);
                            units.Face(spotter.Id, seen != null ? Feet(seen.Id) : ClosestSoldier(spotter.Pos));
                        }
                        // Who saw whom, together (Arturo, 15/11: in the open it went by unnoticed): both in the shot, the line
                        // of sight between them a moment, a word over each; and every card of the squad blinking, as all of it
                        // is found, not that one alone.
                        Float(Chest(spotter.Id), "OS HA VISTO", "callout");
                        Hud?.PointOut(false, false, v.Units.Where(x => x.Alive && x.Team == Teams.Xcom && !x.Evacuated).Select(x => x.Id).ToList());
                        if (seen != null)
                        {
                            Float(Chest(seen.Id), HudText.Spotted.Seen, "callout");
                            control.AimMarks?.ShowAim(v, spotter.Pos, seen.Pos);
                            if (Cam()) await FrameAll(new List<Vector3> { Feet(spotter.Id), Feet(seen.Id) }, true);
                        }
                        else Look(Feet(spotter.Id));
                        await Wait(Cam() ? 1.4f : 0.6f);
                        control.AimMarks?.ShowAim(null, null, null);
                        return;
                    }
                    await Wait(0.8f);
                    return;
                }
                case TurnBeganEvent turn:
                {
                    if (turn.Team == Teams.Xcom) rig?.RestoreZoom();
                    if (turn.Team == Teams.Xcom && units != null)
                    {
                        await units.StandUpFed(stop);
                        foreach (var o in v.Units)
                            if (o.Team != Teams.Xcom && !ShownToSquad(o)) units.Shade(o.Id, false);
                    }
                    if (turn.Team == Teams.Alien && !EnemyTurnShows()) return;
                    TurnStamp(turn.Team, turn.Command, v.Concealed, turn.Turn);
                    // The squad's turn: the camera to the soldier who plays first (#47).
                    if (turn.Team == Teams.Xcom) control.TurnCamera(v, turn.Command ?? control.MySlot, true);
                    var left = v.Mission.TurnsLeft != null && turn.Turn > 1 ? v.Mission.TurnsLeft - 1 : v.Mission.TurnsLeft;
                    if (turn.Team == Teams.Xcom && v.Mission.Siege == null && !v.Mission.ObjectiveDone && (left == 5 || left == 3 || left == 1))
                    {
                        // Three left: that the mission is lost then (Ana, 28/10; Lore's words), and over the first soldier, big.
                        var line = left == 1 ? Lore.TimeText.LastTurn : left == 3 ? Lore.TurnsToLoseWarning(3) : Lore.TurnsLeftWarning(left.Value);
                        Log(line, "#ff6b5a");
                        Hud?.Toast(line);
                        if (left == 3 && control.PickedId != null) Hud?.Pin(Chest(control.PickedId), Lore.TurnsLeftFloat(3), "#ff6b5a", 4);
                    }
                    await Wait(1f);
                    return;
                }
                case CommandPassedEvent cp:
                {
                    control.Sfx.Command();
                    if (control.Players.Any(p => p.Slot != control.MySlot && p.Connected))
                    {
                        // (The partner's: no «Mientras, puedes planear los movimientos» under it any more. Arturo's J08, 5/12.)
                        if (cp.To == control.MySlot) Hud?.Banner("TU TURNO", "turn", "Tienes el mando: das tú las órdenes", true);
                        else Hud?.Banner($"TURNO DE {PlayerName(cp.To).ToUpperInvariant()}", "xcom", control.State.Ready[control.MySlot] ? $"Has terminado: juega {PlayerName(cp.To)}" : null);
                    }
                    // To the soldier who plays now: the one in play of whoever takes the command, or their first with actions (#47).
                    control.TurnCamera(v, cp.To);
                    Log(cp.To == control.MySlot ? "Tienes el mando" : $"{PlayerName(cp.To)} tiene el mando", PlayerColor(cp.To));
                    return;
                }
                case MissionEndedEvent end:
                    control.Sfx.Outcome(end.Outcome == "victory");
                    await Wait(0.8f);
                    ShowOutcome(end.Outcome, end.Reason);
                    return;
            }
        }

        /// <summary>
        /// Whether this attack fells its target: its `died` comes in the same batch, behind the shot, before anyone does
        /// anything else (game.ts fells).
        /// </summary>
        /// <summary>
        /// Whether `id` lies downed next (La Camilla, 0.14.11), before anyone does anything else, or is being downed now (its
        /// event playing, not yet on the view): as Dies, for the HUD (CombatController.Downing).
        /// </summary>
        bool Downs(string id)
        {
            if (current is DownedEvent now && now.Unit == id) return true;
            foreach (var (next, _, _) in queue)
            {
                if (next is DownedEvent d && d.Unit == id) return true;
                if (NewAction(next)) return false;
            }
            return false;
        }

        /// <summary>Whether `id` dies next, before anyone does anything else (as Fells, for its `damaged`: A-04).</summary>
        bool Dies(string id)
        {
            foreach (var (next, _, _) in queue)
            {
                if (next is DiedEvent d && d.Unit == id) return true;
                if (NewAction(next)) return false;
            }
            return false;
        }

        bool Fells(ShotEvent e)
        {
            foreach (var (next, _, _) in queue)
            {
                if (next is DiedEvent d && d.Unit == e.Target) return true;
                if (next is MovedEvent || next is ShotEvent || next is ExplosiveEvent || next is AbilityUsedEvent || next is TurnBeganEvent) return false;
            }
            return false;
        }

        /// <summary>
        /// An attack (game.ts playAttack): a blow is a lunge and a slash (a bite for the claw); a shot steps out of cover if
        /// it is fired from beside it, raises the gun and fires its rounds (a shotgun's pellets, a heavy gun slower), each a
        /// flash, a bullet and its sparks, then lowers the gun and steps back. A reaction says so; a miss says the odds it
        /// had, never the roll (playtest 20/10 #4).
        /// </summary>
        async Awaitable PlayAttack(ShotEvent e, Func<bool> cam, Action<Vector3> look)
        {
            var v = V;
            var shooter = Unit(e.Unit);
            var target = Unit(e.Target);
            lastShot = (target.Id, e.Result);
            lastAttacker = shooter.Id;
            if (!ShownToSquad(shooter) && !ShownToSquad(target)) return;
            var units = Units;
            // (Whoever attacks is drawn while it does: one that had run behind cover, out of the squad's sight on its tile,
            // fired unseen from there, its bolt out of nothing. Arte, 22/11; not inside a building not found, ForceVisible's.
            // That case is the engine's now (Gameplay, 23/11: TeamVisibility counts the tile of an enemy seen by CanSee). Kept
            // for one firing out of the fog at a soldier in sight, which Producto wants seen as it fires (22/11): drawn till
            // the next Sync, which hides it again; its marks go by Drawn, so none are left after.)
            units?.ForceVisible(shooter.Id);
            var fx = Effects;
            var weapon = Content.AttackWeapon(shooter, e.Ability);
            var chest = Chest(target.Id);
            var hit = e.Result != "miss";
            var colour = shooter.Team == Teams.Xcom ? Fx.Hex(0x9fe8ff) : Fx.Hex(0xff6b5a);
            var stepOut = e.From.X != shooter.Pos.X || e.From.Y != shooter.Pos.Y || e.From.Z != shooter.Pos.Z;
            var from = stepOut ? Board.TileToWorld(v, e.From, Chest(shooter.Id).y - Board.TileToWorld(v, e.From).y) : Chest(shooter.Id);
            // The attack that kills, over the shoulder (Arturo, 20/10 #11); one of ours killed, close on them (#21); and a
            // dead's blow on one of ours, over the dead's shoulder too (Ana, Arturo 29/10; not as they come near: a horde would
            // bring it at every step). Back at the next action.
            var fells = Fells(e);
            // One of the dead biting at a soldier running past it (Rules.RunPastBiters): from the camera as it is, one after
            // another, and the run goes on (Gameplay, 15/11: three shots over the shoulder in a row cut the run).
            var passing = e.Reaction && e.Ability == AbilityIds.Claw;
            var bite = !fells && !passing && weapon.Melee && shooter.Team != Teams.Xcom && target.Team == Teams.Xcom && ShownToSquad(shooter);
            // The living and the dead between them (N3, 22/11: the Cuervos shoot at the dead, the dead go for the Cuervos):
            // framed as any, never over the shoulder, which stays for the squad's own fights (a camp at the dead took ~2 s
            // more a kill).
            var ours = shooter.Team == Teams.Xcom || target.Team == Teams.Xcom;
            // A blow with either of them on a flight's step (cuadro 189; Producto, 28/11): struck upwards, the camera no lower
            // than the attacker's head (the line of the blow carried back left it under them, looking at the ceiling); and
            // where its way there would go through a wall, it cuts. Any other shot, as it was.
            var onStep = weapon.Melee && (Flights.MidFlight(v, shooter.Pos) || Flights.MidFlight(v, target.Pos));
            float? least = onStep && chest.y > from.y ? units?.Head(shooter.Id).y ?? from.y + 0.22f * Board.Tile : (float?)null;
            var close = !cam() ? null
                : fells ? (target.Team == Teams.Xcom ? DeathShot(target, shooter) : ours && ShownToSquad(shooter) ? ShotCam.OverShoulder(v, from, chest, 0, least, shooter.Id, target.Id) : null)
                : bite ? ShotCam.OverShoulder(v, from, chest, 0, least, shooter.Id, target.Id) : null;
            var cut = close != null && onStep && control.Rig != null && !control.Rig.Away
                && ShotCam.CrossesWall(v, control.Rig.Camera.transform.position, close.Value.pos, Math.Max(shooter.Pos.Z, target.Pos.Z));
            if (close != null && CameraRig.Logging) Debug.Log($"[camara] plano de {shooter.Id} a {target.Id}: en un peldaño {onStep}, no más bajo que {(least != null ? least.Value.ToString("0.00") : "—")}, corta {cut}");
            if (close != null) StartKillCam(target.Id, close.Value, bite, cut);
            // (Cut to: a beat to find them before the blow, as the way there gave.)
            if (cut) await WaitUnscaled(0.35f, cam);
            else if (cam())
            {
                look(Vector3.Lerp(Feet(shooter.Id), Feet(target.Id), 0.5f));
                if (!passing) control.Rig.CinematicZoom(Mathf.Clamp(Vector3.Distance(Feet(shooter.Id), Feet(target.Id)) * 1.1f + 9 * Board.Tile, 13 * Board.Tile, 24 * Board.Tile));
            }
            if (close != null) await ShotIn(cam);
            if (e.Reaction)
            {
                // One of the dead biting at a soldier running past it (Rules.RunPastBiters, Arturo's notes of 15/11).
                Float(Chest(shooter.Id), passing ? "MORDISCO AL PASAR" : weapon.Melee ? "TAJO DE REACCIÓN" : "FUEGO DE REACCIÓN", "warn");
                control.Sfx.Alert();
            }
            if (units == null || fx == null)
            {
                await Wait(weapon.Melee ? 0.45f : 0.6f);
                if (!hit) ShowMiss(e, shooter, target);
                await Wait(0.35f);
                return;
            }

            if (weapon.Melee)
            {
                await Wait(cam() ? 0.2f : 0.05f);
                if (CameraRig.Logging) Debug.Log($"[camara] accion close={(control.Rig != null ? control.Rig.Closeness : 0):0.00}");
                // The silent takedown (Arturo, 16/11): Red's one dull blow at Arte's, with no swing's whoosh before it nor a cut's.
                var silent = e.Ability == AbilityIds.Takedown;
                if (silent)
                {
                    // Arte's blow from behind (UnitViews.Takedown), waited for as a Lunge till it lands: then Red's dull blow,
                    // no arc and no flash of a hit (the dead one already falling).
                    await units.Takedown(shooter.Id, target.Id, () => control.Sfx.Takedown(chest), stop);
                    await Wait(0.05f);
                    return;
                }
                // El Toro's pound (H6): both fists down, Arte's Smash; Red's blow as it lands.
                if (e.Ability == AbilityIds.Pound)
                {
                    control.Sfx.Melee("swing", Chest(shooter.Id), weapon.Id);
                    await units.Smash(shooter.Id, target.Id, () =>
                    {
                        if (!hit) return;
                        control.Sfx.Pound(chest);
                        if (cam()) control.Rig.Shake(0.12f * Board.Tile, 0.25f);
                    }, stop);
                    if (!hit) ShowMiss(e, shooter, target);
                    await Wait(hit ? 0.05f : 0.25f);
                    return;
                }
                control.Sfx.Melee("swing", Chest(shooter.Id), Content.AttackWeapon(shooter, e.Ability).Id);
                var stun = e.Ability == AbilityIds.StunLance;
                await units.Lunge(shooter.Id, target.Id, Fells(e) && units.CanFeed(shooter.Id, target.Id), () =>
                {
                    if (!hit) return;
                    // (Sparks only from the stun lance, which is electric: a blade's or a claw's are its arc alone; L-02.)
                    fx.Slash(chest, stun ? Fx.Hex(0x6ad8ff) : Fx.Hex(0xe8f6ff), stun);
                    control.Sfx.Melee(stun ? "stun" : e.Ability == AbilityIds.Claw ? "claw" : "sword", chest, Content.AttackWeapon(shooter, e.Ability).Id);
                    control.Sfx.Impact(Bastion.Client.Audio.CombatSound.Body(target), chest, e.Result == "crit");
                    if (e.Ability == AbilityIds.Claw) fx.Bite(chest, Feet(shooter.Id));
                    // (Arte, 6/12: the Tajo's second blow, «Dos manos», told apart: the other hand's.)
                }, stop, e.Ability == AbilityIds.Offhand);
                if (!hit) ShowMiss(e, shooter, target);
                // A blow that lands: the reaction straight after the arc (A-08); a miss, «FALLO» read as before.
                await Wait(hit ? 0.05f : 0.25f);
                return;
            }

            // Fired from a tile beside its own (from cover): it steps out to it (leaning towards it if something is there), and back after.
            if (stepOut)
            {
                var beside = Board.TileToWorld(v, e.From);
                var feet = Feet(shooter.Id);
                var lean = beside - feet;
                lean.y = 0;
                await units.Slide(shooter.Id, units.ClearFor(e.From, shooter.Id) ? beside : feet + lean.normalized * LeanOut, 0.22f, stop);
            }
            // At the chest, where it aimed as the target was picked (CombatController's AimAt): at the feet, the gun dropped
            // to fire, and point-blank the shooter squatted low (the review of 10/11, A-15).
            var aim = await units.RaiseWeapon(shooter.Id, Chest(target.Id), Content.FiresSidearm(shooter, e.Ability), stop);
            await Wait(cam() ? 0.25f : 0.08f);
            var heavy = weapon.ApCost > 1;
            var pellets = weapon.Range == RangeTableIds.Short ? 6 : 0;
            var rounds = Math.Max(1, weapon.Burst);
            for (var i = 0; i < rounds; i++)
            {
                var muzzle = units.Muzzle(shooter.Id);
                if (i == 0 && CameraRig.Logging) Debug.Log($"[camara] accion close={(control.Rig != null ? control.Rig.Closeness : 0):0.00}");
                units.Recoil(shooter.Id);
                // (An arrow or a bolt: no flash; Arte's Fx.Arrow below. Arte, 22/11.)
                if (!weapon.Arrows) fx.MuzzleFlash(muzzle, colour);
                control.Sfx.Shot(shooter, weapon.Id, muzzle);
                if (heavy && cam()) control.Rig.Shake(0.08f * Board.Tile, 0.15f);
                var shots = pellets > 0 ? pellets : 1;
                for (var p = 0; p < shots; p++)
                {
                    var dest = hit ? chest + Jitter(pellets > 0 ? 0.6f : 0.25f) : MissPointIn(muzzle, chest, target, i + p, pellets > 0 ? 1.6f : 1);
                    var bullet = weapon.Arrows ? Effects.Arrow(muzzle, dest, weapon.Id == WeaponIds.Crossbow, Fx.ArrowSpeed, stop)
                        : BulletThen(muzzle, dest, colour, heavy ? 45 : 60, heavy, hit ? Fx.Hex(0xff7a5a) : Fx.Hex(0xffd28a), pellets > 0 ? 3 : hit ? 8 : 5);
                    // Where the last round lands, heard (its first pellet): flesh, metal or a miss.
                    if (i == rounds - 1 && p == 0) bullet = Then(bullet, () => { if (!stop.IsCancellationRequested) control.Sfx.Impact(hit ? Bastion.Client.Audio.CombatSound.Body(target) : "miss", dest, e.Result == "crit"); });
                    // (An arrow is seen all its way: the hit and its harm wait for it to land, as a grenade's. Producto, 22/11.)
                    if (weapon.Arrows) await bullet;
                    else Loose(bullet);
                }
                if (!weapon.Arrows) await Wait(weapon.Burst > 3 ? 0.08f : 0.11f);
            }
            // (An arrow has been seen to land: what it did, told at once.)
            if (!weapon.Arrows) await Wait(heavy ? 0.25f : 0.15f);
            if (!hit)
            {
                ShowMiss(e, shooter, target);
                await Wait(0.35f);
            }
            var home = Board.TileToWorld(v, shooter.Pos);
            Loose(Later(1.1f, () =>
            {
                Loose(units.LowerWeapon(shooter.Id, aim, stop));
                if (stepOut) Loose(units.Slide(shooter.Id, home, 0.25f, stop));
            }));
        }

        void ShowMiss(ShotEvent e, Unit shooter, Unit target)
        {
            Float(Chest(target.Id), "FALLO", "miss");
            // An enemy with its article (Lore): «Marcus Reid falla contra un Zombi», «Un Zombi falla contra Marcus Reid».
            var who = shooter.Team == Teams.Alien ? Capitalize(AnEnemy(shooter)) : shooter.Name;
            var whom = target.Team == Teams.Alien ? AnEnemy(target) : target.Name;
            Log($"{who} falla contra {whom}: tenía un {AbilityTexts.Number(e.Chance)} % de acertar.");
            var owner = shooter.Team == Teams.Xcom && shooter.ControlledBy == null ? shooter.Owner : null;
            if (owner == null) return;
            var streak = V.MissStreak != null && owner.Value < V.MissStreak.Length ? V.MissStreak[owner.Value] : 0;
            var bonus = Aim.BadLuckAim * Math.Min(Aim.BadLuckMisses, streak + 1);
            var whose = owner == control.MySlot ? "tu próximo disparo" : $"el próximo disparo de {PlayerName(owner)}";
            Log($"Mala racha: {whose} tendrá +{bonus} de puntería", PlayerColor(owner.Value));
        }

        /// <summary>
        /// A throw, a launch, missiles, the Hinchado bursting (game.ts playExplosive): the throw's motion and its arc, then
        /// the blast, the smoke or the flash, and the walls it broke said.
        /// </summary>
        /// <summary>What the last throw or launch was, for what gave the squad away (a molotov doesn't explode).</summary>
        string lastThrown;

        async Awaitable PlayExplosive(ExplosiveEvent e, Func<bool> cam, Action<Vector3> look)
        {
            lastShot = null;
            lastThrown = e.Ability;
            var u = Unit(e.Unit);
            lastAttacker = u.Id;
            var def = Content.Abilities[e.Ability];
            var to = Board.TileToWorld(V, e.Target, 0.2f);
            if (u.Team == Teams.Alien && !ShownToSquad(u) && !IsVisible(e.Target.X, e.Target.Y)) return;
            var units = Units;
            var fx = Effects;
            units?.BlastAt(to);
            if (e.Ability == AbilityIds.Burst)
            {
                if (!IsVisible(e.Target.X, e.Target.Y)) return;
                look(to);
                Float(Board.TileToWorld(V, e.Target, 0.6f), "¡REVIENTA!", "callout");
                Log($"¡{Capitalize(AnEnemy(u))} revienta!", "#ff6b5a");
                control.Sfx.Burst(to);
                if (cam()) control.Rig.Shake(0.35f * Board.Tile, 0.5f);
                if (fx != null)
                {
                    Loose(fx.Explosion(to, (float)(def.Radius ?? 1.5), stop));
                    fx.Burst(to, (float)(def.Radius ?? 1.5));
                }
                await Wait(0.55f);
                return;
            }
            Log($"{u.Name}: {def.Name.ToLowerInvariant()}");
            // Whoever throws is drawn while it does, as one that shoots (PlayAttack): from the fog at a tile in sight too, its
            // throw out of nothing else (22/11). The next Sync hides it again if it stays out of sight.
            units?.ForceVisible(u.Id);
            if (cam())
            {
                look(Vector3.Lerp(Feet(u.Id), to, 0.5f));
                control.Rig.CinematicZoom(18 * Board.Tile);
            }
            if (units == null || fx == null)
            {
                await Wait(1.3f);
            }
            else
            {
                units.Face(u.Id, to);
                await Wait(0.25f);
                if (e.Ability == AbilityIds.Missiles)
                {
                    var from = Chest(u.Id) + Vector3.up * 0.5f;
                    var spots = new List<Vector3> { to };
                    for (var i = 0; i < 3; i++) spots.Add(to + new Vector3((float)(dice.NextDouble() - 0.5) * 2, 0, (float)(dice.NextDouble() - 0.5) * 2) * Board.Tile);
                    control.Sfx.Missile(from);
                    await fx.Missiles(from, spots, stop);
                }
                else if (e.Ability == AbilityIds.Launch)
                {
                    var aim = await units.RaiseWeapon(u.Id, to, false, stop);
                    var from = units.Muzzle(u.Id);
                    units.Recoil(u.Id);
                    fx.MuzzleFlash(from, Fx.Hex(0xffc080));
                    control.Sfx.Launch(from);
                    await fx.GrenadeArc(from, to, stop);
                    control.Sfx.Land(to);
                    Loose(units.LowerWeapon(u.Id, aim, stop));
                }
                else
                {
                    // The arc leaves the free hand as the throw lets it go, and is seen to land.
                    var landed = false;
                    control.Sfx.Throw(Chest(u.Id));
                    // A molotov is Arte's bottle, its rag lit, in the hand and along the arc (not the grenade's ball).
                    var molotov = e.Ability == AbilityIds.Molotov;
                    // (Arte, 9/11: the grenade in the hand and in the air, POLYGON Military's frag, smoke or flash.)
                    var held = molotov ? "molotov" : e.Ability == AbilityIds.Smoke ? "smoke" : e.Ability == AbilityIds.Flashbang ? "flash" : "grenade";
                    await units.ThrowMotion(u.Id, () => Loose(Then(molotov ? fx.MolotovArc(units.ThrowHand(u.Id), to, stop) : fx.GrenadeArc(units.ThrowHand(u.Id), to, stop, held), () => landed = true)), stop, held);
                    while (!landed && !stop.IsCancellationRequested) await Awaitable.NextFrameAsync(stop);
                    control.Sfx.Land(to);
                }
                if (e.Ability == AbilityIds.Smoke)
                {
                    control.Sfx.Explosion(to, "smoke");
                    // Thicker than the rest of the smoke, now see-through (Arturo's choice, Arte's F-01 and Puffs): it is there to hide.
                    fx.Puffs(to, Fx.Hex(0xd8d6d0), 12, 0.6f, 1.2f, 0.4f, 0.8f, 3, 1.6f, opacity: 0.85f);
                    await Wait(0.3f);
                    return;
                }
                // A molotov breaks where it lands (Arturo, 01/11 #10): an orange flash and sparks, the glass and the petrol
                // catching (Arte's sound), no blast; the fire itself comes with its FireLitEvent (Arte's FireView).
                if (e.Ability == AbilityIds.Molotov)
                {
                    control.Sfx.Molotov(to);
                    fx.MuzzleFlash(to + Vector3.up * 0.3f, Fx.Hex(0xff8a3c));
                    fx.Sparks(to + Vector3.up * 0.2f, Fx.Hex(0xffb24a), 28);
                    fx.Puffs(to, Fx.Hex(0x3a332e), 6, 0.4f, 0.8f, 0.3f, 0.6f, 2, 1.2f);
                    await Wait(0.3f);
                    return;
                }
                if (e.Ability == AbilityIds.Flashbang)
                {
                    control.Sfx.Explosion(to, "flash");
                    fx.MuzzleFlash(to + Vector3.up * 0.9f, Color.white);
                    fx.Sparks(to + Vector3.up * 0.9f, Color.white, 24);
                    if (cam()) control.Rig.Shake(0.15f * Board.Tile, 0.3f);
                    await Wait(0.4f);
                    return;
                }
                var radius = Abilities.BlastRadius(u, e.Ability);
                control.Sfx.Explosion(to);
                if (cam()) control.Rig.Shake(0.45f * Board.Tile, 0.6f);
                Loose(fx.Explosion(to, (float)(radius > 0 ? radius : 2.5), stop));
            }
            var walls = Abilities.BreachedWalls(V, e.Ability, e.Target, u).Count;
            if (walls > 0 && IsVisible(e.Target.X, e.Target.Y)) Log(Lore.BreachLine(walls), "#ffb070");
            await Wait(0.4f);
        }

        /// <summary>Arrivals (game.ts spawned): a horde's or a wave's stamp and line, and those that come into sight.</summary>
        async Awaitable PlaySpawned(SpawnedEvent e, GameState v, Func<bool> cam, Action<Vector3> look)
        {
            var seen = e.Units.Where(u => IsVisible(u.Pos.X, u.Pos.Y)).ToList();
            var wave = v.Mission.Reinforcements.FirstOrDefault(r => r.Id == e.Reinforcement);
            if (wave?.Horde == true)
            {
                var where = EdgeName(v, wave.Pos ?? e.Units.FirstOrDefault()?.Pos ?? new Pos());
                var siege = v.Mission.Siege != null;
                var turns = v.Mission.Reinforcements.Select(r => r.Turn).Distinct().OrderBy(t => t).ToList();
                var first = !siege || v.Mission.Reinforcements.FirstOrDefault(r => r.Turn == wave.Turn)?.Id == wave.Id;
                var line = siege ? Lore.WaveEntersLine(turns.IndexOf(wave.Turn) + 1, turns.Count) : $"La horda llega por {where}:";
                if (siege)
                {
                    if (first) Log(line, "#ff6b5a");
                }
                else Log($"{line} {string.Join(", ", e.Units.Select(u => u.Name))}", "#ff6b5a");
                var n = siege ? v.Mission.Reinforcements.Where(r => r.Turn == wave.Turn).Sum(r => r.Units.Count) : e.Units.Count;
                if (first) Hud?.Banner(siege ? "¡OLEADA!" : "¡LA HORDA!", "alien", $"{(n == 1 ? "Ha llegado un muerto" : $"Han llegado {n} muertos")}{(siege ? "" : $" por {where}")}{(seen.Count > 0 ? "" : ", fuera de vuestra vista")}");
            }
            else
            {
                Log($"Llegan más: {string.Join(", ", e.Units.Select(u => u.Name))}", "#ff6b5a");
                Hud?.Banner("¡LLEGAN MÁS!", "alien", $"{(e.Units.Count == 1 ? "Ha llegado un enemigo" : $"Han llegado {e.Units.Count} enemigos")}{(seen.Count > 0 ? "" : " fuera de vuestra vista")}");
            }
            if (seen.Count == 0) return;
            if (!grouped) look(Board.TileToWorld(v, seen[0].Pos));
            // arrivals.ts's sound: the dead's moan, or the living's engine (or boots) at the first of them.
            var dead = seen.Count(u => Gaits.MovesDead(u.Template));
            if (dead > 0) control.Sfx.Moan(Board.TileToWorld(v, seen[0].Pos), dead);
            if (seen.FirstOrDefault(u => !Gaits.MovesDead(u.Template)) is Unit living) control.Sfx.Vehicle(Board.TileToWorld(v, living.Pos));
            // They come in on foot from the edge, or get up out of the dust: no capsules (Arrivals, arrivals.ts).
            await Arrivals.Play(Units, v, seen, Wait, stop);
            // Their mark, a «!»: they come for the squad (B2: no longer «¡APARECE UN …!» over each).
            foreach (var u in seen)
            {
                announced.Add(u.Id);
                Hud?.Spot(u.Id, true);
            }
            await Wait(cam() ? 0.8f : 0.3f);
        }

        /// <summary>
        /// A pod woken (game.ts podActivated): its «!», or the living and the dead fighting. Only those it has: of a group
        /// split by who saw (Ana's #4 of 1/11), the new one; the rest stay as they were. The «!» of those in sight on their
        /// flags, over the rest rising (Arturo's B2 of 2/11). No «contact» of XCOM's any more (Ana, 7/11 #11; Arturo in the
        /// box): no «¡CONTACTO!» stamp nor its music, no line in the log, and the camera doesn't go to them.
        /// </summary>
        async Awaitable PlayContact(PodActivatedEvent e, GameState v)
        {
            var pod = v.Pods.FirstOrDefault(p => p.Id == e.Pod);
            var all = pod?.UnitIds.Select(Unit).Where(m => m != null && m.Alive).ToList() ?? new List<Unit>();
            // Woken by the other enemies (18/10 #47): attacked, and not by the squad.
            var feud = e.Cause == "attacked" && e.Unit == null;
            var members = feud ? all.Where(ShownToSquad).ToList() : all;
            if (members.Count == 0) return;
            var units = Units;
            if (feud)
            {
                foreach (var m in members)
                {
                    Float(Chest(m.Id), "!", "alert");
                    if (units != null) Loose(units.Alert(m.Id, stop));
                }
                Log($"Vivos y muertos se pelean: {string.Join(", ", members.Select(m => m.Name))}", "#e8d8c0");
                await Wait(0.5f);
                return;
            }
            var seen = members.Where(ShownToSquad).ToList();
            var rest = splitFrom.TryGetValue(e.Pod, out var from) ? v.Pods.FirstOrDefault(p => p.Id == from) : null;
            var asleep = rest != null && !rest.Active ? rest.UnitIds.Select(Unit).Where(m => m != null && m.Alive).ToList() : new List<Unit>();
            if (Rhythm) Debug.Log($"[ritmo] contacto: {members.Count} del grupo, {seen.Count} a la vista{(rest != null ? $"; aparte de {from} ({e.Pod}), siguen sin enterarse {asleep.Count}, {asleep.Count(ShownToSquad)} a la vista" : "")}");
            foreach (var m in members)
            {
                if (units != null)
                {
                    units.ForceVisible(m.Id);
                    units.Face(m.Id, ClosestSoldier(m.Pos));
                    Loose(units.Alert(m.Id, stop));
                }
                // On its flag, those in sight; over the rest, which have none, rising, if its figure is drawn (not inside a
                // building nobody has found yet: Arte's Drawn, Ana's 7/11 #14).
                if (ShownToSquad(m))
                {
                    announced.Add(m.Id);
                    Hud?.Spot(m.Id, true);
                }
                else if (units == null || units.Drawn(m.Id)) Float(Chest(m.Id), "!", "alert");
            }
            // The music goes tense, without the contact's sting (Sfx.Contact).
            control.Sfx.Mood("tense");
            // Nobody of the group in sight and one of ours in the middle of its walk: no wait (note 12, Ana, 28/11, «paradas
            // al andar sin motivo»; measured, the walker stood still 0.4 s with nothing on screen to say why). The music
            // has said it; with any of them in sight, the «!» is read as before.
            if (seen.Count == 0 && WalkGoesOn()) return;
            await Wait(seen.Count > 0 ? 0.6f : 0.3f);
        }

        /// <summary>Whether what comes next, past other groups waking, is one of the squad walking on (a walk in pieces: MovedEvent).</summary>
        bool WalkGoesOn()
        {
            foreach (var (next, _, _) in queue)
            {
                if (next is PodActivatedEvent || next is PodSplitEvent) continue;
                return next is MovedEvent m && Unit(m.Unit)?.Team == Teams.Xcom;
            }
            return false;
        }

        /// <summary>
        /// A noise (game.ts playNoise): a ring of its radius spreading from where it sounded, for the squad's own and for
        /// what the squad sees make one (the scream). Enemies out of sight that heard the squad and only now come to look
        /// get «Os han oído», a stamp and a line, never the camera.
        /// </summary>
        void PlayNoise(NoiseEvent e)
        {
            var by = Unit(e.By);
            var ours = by?.Team == Teams.Xcom;
            var scream = by != null && lastUsed?.unit == by.Id && lastUsed?.ability == AbilityIds.Mindspin;
            if (ours || IsVisible(e.Tile.X, e.Tile.Y)) control.AimMarks?.Noise(V, e.Tile, (float)e.Radius, MoveOverlay.Hex(ours ? 0xffc93a : scream ? 0xc58cff : 0xff6b5a));
            // Those in sight that heard it, marked a moment over their heads in the ring's colour (Gameplay, 16/11: Arte turns
            // them, but from the game's camera that is small); the camera stays where it is.
            var units = Units;
            // (A Saqueadores' guard's over where its flag hangs standing, U28: clear of the state it has on a line of its own.
            // One seated gets up to go and look, and its flag rises with it: the mark stays where it was put.)
            foreach (var a in e.Heard.Select(Unit).Where(a => a != null && a.Alive && control.Visible(a) && (units == null || units.Drawn(a.Id))))
                Hud?.Heard(a.Guard != null ? Feet(a.Id) + Vector3.up * GuardHeardAt : Head(a.Id), ours ? "#ffc93a" : scream ? "#c58cff" : "#ff6b5a");
            var fresh = e.Heard.Select(Unit).Where(a => a != null && a.Alive && a.Heard == null && !control.Visible(a)).ToList();
            if (fresh.Count == 0 || by == null) return;
            if (!ours)
            {
                if (scream && control.Visible(by)) Log($"El grito se oye a {AbilityTexts.Number(e.Radius)} casillas: {HeardCount(fresh)} {(fresh.Count == 1 ? "acude" : "acuden")}", "#e8d8c0");
                return;
            }
            var away = Grid.Distance(by.Pos, e.Tile) > 1.5;
            var one = fresh.Count == 1;
            var text = $"{HeardCount(fresh)} {(away ? (one ? "va hacia donde sonó" : "van hacia donde sonó") : one ? "viene hacia aquí" : "vienen hacia aquí")}";
            if (!alarmRaised) Hud?.Banner("OS HAN OÍDO", "warn", Capitalize(text));
            Log($"Os han oído: {text}", "#ffc93a");
        }

        /// <summary>How high (m) over a Saqueadores' guard's feet its heard mark goes (U28): a standing figure's flag (1.75 and 0.35), and a little more.</summary>
        const float GuardHeardAt = 2.3f;

        /// <summary>Whether anything of the enemy turn now queued will be seen: something done in sight, or to one of ours.</summary>
        bool EnemyTurnShows()
        {
            foreach (var (e, _, _) in queue)
            {
                if (e is TurnBeganEvent) return false;
                if (e is ReinforcementsIncomingEvent || e is MissionEndedEvent || e is ConcealmentBrokenEvent) return true;
                if (e is ShotEvent s && Unit(s.Target) is Unit t && ShownToSquad(t)) return true;
                var u = Unit(UnitOf(e));
                if (u != null && (u.Team == Teams.Xcom || ShownToSquad(u) || (e is MovedEvent m && m.Path.Any(p => IsVisible(p.X, p.Y))))) return true;
            }
            return false;
        }

        static string UnitOf(GameEvent e)
        {
            var p = e.GetType().GetProperty("Unit");
            return p != null && p.PropertyType == typeof(string) ? (string)p.GetValue(e) : null;
        }

        /// <summary>Why the squad was found, in plain words: who saw whom and from how far, or what gave it away.</summary>
        string ExposureText(ConcealmentBrokenEvent e)
        {
            var soldier = Unit(e.Unit);
            var alien = Unit(e.By);
            var who = soldier?.Name ?? "un soldado";
            var range = e.Range != null ? $" ({AbilityTexts.Number(e.Range.Value)} casillas)" : "";
            switch (e.Reason)
            {
                case "spotted":
                    var unseen = alien != null && !control.Visible(alien) ? " que no veíais" : "";
                    return $"{Capitalize(AnEnemy(alien))}{unseen} ha visto a {who}: entró en su radio de detección{range}. {HudText.Spotted.All}";
                case "patrol":
                    return $"{Capitalize(AnEnemy(alien))} de patrulla se ha acercado hasta tener a {who} en su radio de detección{range}. {HudText.Spotted.All}";
                case "attack":
                    return $"{Capitalize(who)} ha atacado{(alien != null ? $" a {AnEnemy(alien)}" : "")}: el combate os delata.";
                case "explosive":
                    return lastThrown == AbilityIds.Molotov ? $"El cóctel molotov de {who} se ha oído en toda la zona." : $"La explosión de {who} se ha oído en toda la zona.";
                case "alarm":
                    return $"{(soldier != null ? $"{who} no ha podido arreglarlo" : "El arreglo ha fallado")}: ha saltado la alarma.";
                case "reinforcements":
                    return "Los que llegan vienen alertados: saben dónde estáis.";
                default:
                    return "El enemigo sabe dónde estáis.";
            }
        }

        /// <summary>
        /// What a run's search found (H3: the event's Packed and Floor), over it and in the log: the things by Lore's names
        /// («Granada · 12 §»), and what didn't fit in the pack, left at its feet; «Nada» when nothing.
        /// </summary>
        /// <summary>For the labs (U19): what a search found, made by hand, over `at` and in the log, as a run's search says it.</summary>
        public void LabFound(Vector3 at, string who, List<Bastion.Engine.Gear> floor) => FoundGear(at, who, null, floor);

        void FoundGear(Vector3 at, string who, List<Placed> packed, List<Bastion.Engine.Gear> floor)
        {
            // The supplies in one figure each, however many piles they went into (the pass of 17/11: «65 §, 35 § y 17 §»); and
            // the same things together, two pistols as one entry of two (U19, Red's R8: «una pistola y una pistola»).
            static List<Bastion.Engine.Gear> Merged(IEnumerable<Bastion.Engine.Gear> gear)
            {
                var list = gear.ToList();
                var supplies = list.Where(g => g.Kind == GearKinds.Supplies).Sum(g => g.Count);
                var rest = list.Where(g => g.Kind != GearKinds.Supplies)
                    .GroupBy(g => (g.Kind, g.Type))
                    .Select(same => new Bastion.Engine.Gear { Kind = same.Key.Kind, Type = same.Key.Type, Count = same.Sum(g => Math.Max(1, g.Count)) })
                    .ToList();
                if (supplies > 0) rest.Insert(0, new Bastion.Engine.Gear { Kind = GearKinds.Supplies, Count = supplies });
                return rest;
            }
            var inPack = Merged((packed ?? new List<Placed>()).Select(p => p.Gear));
            var onFloor = Merged(floor ?? new List<Bastion.Engine.Gear>());
            // Over it the names as on the tiles («Fusil de cerrojo · 117 §»); in the log, inside a sentence, as found: with
            // their indefinite article (Lore.GearA, 17/11: «un fusil de cerrojo»; it said «Fusil de cerrojo» mid-sentence).
            string Name(Bastion.Engine.Gear g) => g.Kind == GearKinds.Supplies ? Lore.GearThe(g.Kind, g.Type, g.Count) : Lore.GearName(g.Kind, g.Type, g.Count);
            var into = inPack.Select(g => Lore.GearA(g.Kind, g.Type, g.Count)).ToList();
            var left = onFloor.Select(g => Lore.GearA(g.Kind, g.Type, g.Count)).ToList();
            var all = inPack.Concat(onFloor).Select(Name).ToList();
            // A weapon, La llave's key (U22) or Mordido's antiviral (U23) stands out: as a weapon found, over it and in the log.
            var weapon = (packed ?? new List<Placed>()).Select(p => p.Gear).Concat(floor ?? new List<Bastion.Engine.Gear>()).Any(g => g.Kind == GearKinds.Weapon || g.Kind == GearKinds.Key || g.Kind == GearKinds.Antiviral);
            Float(at, all.Count == 0 ? HudText.Found.Nothing : string.Join(" · ", all.Take(3)) + (all.Count > 3 ? " …" : ""), weapon ? "callout" : all.Count > 0 ? "heal" : "info");
            if (all.Count > 0) control.Sfx.Found(at);
            Log(HudText.Found.Line(who, into, left, onFloor.Count > 1 || onFloor.Any(g => g.Count > 1)), weapon ? "#ffd23a" : all.Count > 0 ? "#6dff9a" : null);
        }

        /// <summary>Which edge of the map a tile is nearest to, as the radio says it (the map's top row is the north).</summary>
        static string EdgeName(GameState s, Vec2 p)
        {
            var gaps = new List<(int gap, string name)> { (p.Y, "el norte"), (s.Height - 1 - p.Y, "el sur"), (p.X, "el oeste"), (s.Width - 1 - p.X, "el este") };
            return gaps.OrderBy(g => g.gap).First().name;
        }

        string RecoveryItem() => V.CampaignMission?.Item ?? Lore.DefaultItem;

        static Lore.EvacSituation Situation(GameState s) => CombatController.Situation(s);

        /// <summary>Separados' group all fallen (U27: nobody of it alive nor in La Lata), all of it; null if none is.</summary>
        static List<Unit> FallenGroup(GameState s)
        {
            for (var g = 0; g < (s.Mission.Split?.Count ?? 0); g++)
                if (CombatController.SplitAll(s, g) is List<Unit> all && all.Count > 0 && !all.Any(u => u.Alive || u.Evacuated)) return all;
            return null;
        }

        /// <summary>Separados' group none of whom went in La Lata (U27), all of it; null if each had someone.</summary>
        static List<Unit> LeftGroup(GameState s)
        {
            for (var g = 0; g < (s.Mission.Split?.Count ?? 0); g++)
                if (CombatController.SplitAll(s, g) is List<Unit> all && all.Count > 0 && !all.Any(u => u.Evacuated)) return all;
            return null;
        }

        // ------------------------------------------------------- the partner's moments

        /// <summary>
        /// What the partner just did that this player should see (game.ts notePartner): a contact, the squad found, one of
        /// ours fallen, the item picked up, the equipment fixed; a notice with «Ver», and F goes there while it is up.
        /// </summary>
        void NotePartner(GameEvent e, int by)
        {
            var v = V;
            var who = PlayerName(by);
            Pos pos = null;
            string text;
            switch (e)
            {
                // A contact: nothing (Ana, 7/11 #11: no line in the log any more).
                case PodActivatedEvent:
                    return;
                // (The squad found by the partner: no notice over the bar any more; Arturo's note 18, 28/11. The log and
                // «OCULTACIÓN ROTA» say it.)
                case ConcealmentBrokenEvent _:
                    return;
                case DownedEvent downed:
                {
                    var u = Unit(downed.Unit);
                    if (u == null) return;
                    text = Lore.StretcherText.Fallen(u.Name, UnitWords.Female(u) ? Sexes.F : Sexes.M);
                    pos = u.Pos;
                    break;
                }
                case DiedEvent died:
                {
                    var u = Unit(died.Unit);
                    if (u?.Team == Teams.Xcom) text = $"{u.Name} ha caído";
                    else if (u?.Objective == true) text = Lore.AlarmDoneLine(who, v.Mission.Alarm).TrimEnd('.');
                    else return;
                    pos = u.Pos;
                    break;
                }
                case ItemPickedEvent picked:
                    pos = Unit(picked.Unit)?.Pos;
                    text = Lore.ItemPartnerLine(who, RecoveryItem());
                    break;
                case HackedEvent hack:
                    if (!hack.Success) return;
                    pos = Unit(hack.Unit)?.Pos;
                    text = $"{who}: equipo en marcha";
                    break;
                default:
                    return;
            }
            if (pos == null) return;
            moment = Board.TileToWorld(v, pos);
            control.SetMoment(moment, who);
            Hud?.Notice(text, PlayerColor(by), () => SeeMoment());
        }

        /// <summary>«Ver» on a partner's moment: the camera there.</summary>
        public bool SeeMoment()
        {
            if (moment == null || control.Rig == null) return false;
            control.Rig.TakeControl();
            control.Rig.Focus(moment.Value);
            moment = null;
            control.SetMoment(null, null);
            return true;
        }

        // ------------------------------------------------------- the turn

        /// <summary>
        /// The turn's stamp and its sound, as a turn begins (TurnBeganEvent): «TURNO ENEMIGO», «TURNO DE ANA» (the partner holding
        /// the command) or «TU TURNO», held till this player does something (the clock waits meanwhile). Also the first turn's,
        /// as the stage's sheet goes (cuadro 139, Arturo: the arrival card and its «Entendido» out; Producto: the same stamp as
        /// any other turn's).
        /// </summary>
        public void TurnStamp(string team, int? command, bool concealed, int turn = 0)
        {
            control.Sfx.Turn(team == Teams.Alien, !concealed);
            var partner = team == Teams.Xcom && control.Players.Any(p => p.Slot != control.MySlot && p.Connected) && command != null && command != control.MySlot;
            Hud?.Banner(team == Teams.Alien ? "TURNO ENEMIGO" : partner ? $"TURNO DE {PlayerName(command).ToUpperInvariant()}" : "TU TURNO", "turn", team == Teams.Xcom ? LataLine(turn) : null, team == Teams.Xcom && !partner);
        }

        /// <summary>
        /// N19 (cuadro 236): what La Lata does, under the squad's stamp of `turn` (nothing to close: the stamp goes as ever):
        /// everyone in it before it may go, that it goes by itself as its turn begins; else its noise coming in, on the stage's
        /// first turn (an Asedio's, on the turn it comes). The log says the noise too (Intro), to be read again.
        /// </summary>
        string LataLine(int turn)
        {
            var v = V;
            if (v?.Run == null || turn <= 0) return null;
            if (Rules.AllAboard(v) && Rules.LataLeavesOn(v) is int waits && turn < waits) return HudText.LataWait.Why(waits, true);
            return turn == (v.Mission.HoldUntil ?? 1) && v.Mission.ArrivalNoise is double heard && heard > 0 ? Lore.ExpeditionText.ArrivalNoise : null;
        }

        // ------------------------------------------------------- the end

        /// <summary>Whether the end's card is up (ShowOutcome): a whole state that comes after it doesn't put it up again (CombatSession.Load).</summary>
        public bool OutcomeShown { get; private set; }

        /// <summary>
        /// The mission's end (game.ts showOutcome): won or lost, and one line with why, the haul, those killed, the losses
        /// and who stayed outside.
        /// </summary>
        public void ShowOutcome(string outcome, string reason)
        {
            if (Hud == null) return;
            OutcomeShown = outcome != null;
            if (outcome == null)
            {
                Hud.SetOutcome(null);
                return;
            }
            Hud.CloseIntro(true);
            var s = control.State;
            var lost = s.Units.Count(u => u.Team == Teams.Xcom && !u.Alive && !u.Evacuated && u.Lost != true);
            var left = s.Units.Count(u => u.Lost == true);
            var evacuated = s.Units.Count(u => u.Evacuated);
            var killed = s.Units.Count(u => u.Team == Teams.Alien && !u.Alive);
            var vip = s.Mission.Kind == MissionKinds.Rescue && s.Mission.ObjectiveUnit != null ? s.Units.FirstOrDefault(u => u.Id == s.Mission.ObjectiveUnit)?.Name : null;
            var haul = Looting.BroughtBack(s);
            // Whether a run's survivor got out will stay (a bed for them: the engine's rule, Runs.SurvivorStays; the 0.14.3's
            // independent review, 6): «se une» only then, and only then what they carry counted as brought home.
            var campaign = control.Campaign?.Invoke();
            var stays = s.Run == null || campaign == null || Runs.SurvivorStays(campaign, s);
            var loot = Lore.LootSummary(haul.Supplies, haul.Items, haul.Medicines, haul.Food, haul.Parts, haul.Weapons, haul.Mods);
            string success;
            switch (s.Mission.Kind)
            {
                case MissionKinds.Recovery: success = $"{Capitalize(RecoveryItem())} a salvo"; break;
                case MissionKinds.Sabotage: success = "Ya no suena"; break;
                case MissionKinds.Hack: success = "Equipo en marcha"; break;
                // An expedition's Rescate is a Saqueo too (N2, 17/11): what was found; and first, if the survivor got out in La
                // Lata, that they join (Lore's line). Left without a seat, or dead, the log has said so.
                case MissionKinds.Rescue when s.Run != null: success = RunJoined(s, stays); break;
                case MissionKinds.Rescue: success = vip != null ? $"{vip}, a salvo" : "La persona retenida, a salvo"; break;
                // (On an expedition, every stage that is a Saqueo underneath: normal, Asedio, Travesía, Guarida, the boss's.)
                case MissionKinds.Scavenge: success = s.Run != null ? RunJoined(s, stays) : loot != null ? Lore.Scavenge.Success : Lore.Scavenge.EmptyHanded; break;
                default: success = "No queda ninguno en pie"; break;
            }
            string why;
            var siege = s.Mission.Siege != null;
            switch (reason)
            {
                case "objective":
                    why = siege ? (s.Units.Any(u => u.Alive && u.Team == Teams.Alien) ? Lore.SiegeText.Held : Lore.SiegeText.Cleared) : departedOnTime ? Lore.TimeText.WonOnTime : success;
                    break;
                case "wiped":
                    why = siege ? Lore.SiegeText.Wiped : evacuated > 0 ? "La escuadra se retiró sin cumplir el objetivo" : "Escuadra eliminada";
                    break;
                case "timer":
                    why = s.Mission.EvacZone.Count == 0 ? Lore.TimeText.TimeUp : s.Units.Any(u => u.Team == Teams.Xcom && u.Evacuated) ? Lore.TimeText.LostOnTime : Lore.TimeText.LeftEmpty;
                    break;
                case "abandoned":
                    why = s.Mission.EvacDone == true
                        ? (s.Mission.Kind == MissionKinds.Elimination ? Lore.EvacText.Retreat
                            // Separados (U27): out without anyone of a group, by all their names.
                            : LeftGroup(s) is List<Unit> behind ? Lore.SplitText.WithoutGroup(behind.Select(u => u.Name).ToList())
                            : Lore.EvacText.WithoutObjective)
                        : s.Run != null ? HudText.Mission.StageAbandoned : "Misión abandonada";
                    break;
                case "objectiveLost":
                    why = vip != null ? $"{vip} ha muerto" : "La persona retenida ha muerto";
                    break;
                default:
                    why = "";
                    break;
            }
            string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
            var found = s.CampaignMission == null && outcome == "victory" && loot != null ? loot.TrimEnd('.') : "";
            var head = found != "" && reason == "objective" && s.Mission.Kind == MissionKinds.Scavenge ? $"{why}: {found.Replace("El botín: ", "")}" : string.Join(" · ", new[] { why, found }.Where(x => x != ""));
            var line = s.CampaignMission != null
                ? why
                : string.Join(" · ", new[] { head, Count(killed, "abatido", "abatidos"), lost > 0 ? Count(lost, "baja", "bajas") : "sin bajas", left > 0 ? (left == 1 ? "1 se quedó fuera" : $"{left} se quedaron fuera") : "" }.Where(x => x != ""));
            if (s.Run != null)
            {
                Hud.SetOutcome(RunOutcome(s, outcome == "victory", line));
                return;
            }
            Hud.SetOutcome(new OutcomeView { Victory = outcome == "victory", Line = line, Campaign = s.CampaignMission != null, Siege = siege });
        }

        /// <summary>
        /// An expedition's stage at its end (Lore, L5, 17/11; R4: it said «MISIÓN CUMPLIDA» and «VOLVER A LA BASE» to go on to
        /// the map), as its report will say it (StrategyText.Runs.Ended): who comes home (won, the living; lost, those out in
        /// La Lata) gives the title; nobody, the squad lost and the expedition over, as the boss's stage ends it, won or not.
        /// The button goes on with the expedition or back to the base.
        /// </summary>
        static OutcomeView RunOutcome(GameState s, bool won, string line)
        {
            // The survivor who got out in La Lata counts too (Gameplay, 18/11: out alone, the expedition goes on with them).
            // (Who fell, as the engine counts it: Runs.FellInFight; one carried as it ends hasn't, the 0.14.11's review, B3.)
            var home = s.Units.Count(u => u.Team == Teams.Xcom && ((u.CampaignId != null && (won ? !Runs.FellInFight(u) : u.Evacuated)) || Recruit(s, u)));
            var boss = s.Run.NodeKind == NodeKinds.Boss;
            var bossName = s.Mission.Boss != null ? s.Units.FirstOrDefault(u => u.Id == s.Mission.Boss)?.Name : null;
            var v = new OutcomeView { Victory = won, Line = line, Campaign = true };
            if (home == 0)
            {
                v.Title = HudText.Mission.SquadLost;
                v.Line = HudText.Mission.SquadLostLine;
            }
            else if (won) v.Title = boss ? HudText.Mission.ChapterWon : HudText.Mission.StageWon;
            else v.Title = boss && bossName != null ? HudText.Mission.BossStands(bossName) : HudText.Mission.StageShort;
            var ends = home == 0 || boss;
            v.Back = ends ? HudText.Mission.RunToBase : HudText.Mission.RunGoOn;
            v.Going = ends ? HudText.Mission.RunReturning : HudText.Mission.RunGoingOn;
            return v;
        }

        /// <summary>A run's survivor in this fight (N2): one loose on any map (MissionState.Survivor), or the Rescate's.</summary>
        static string SurvivorOf(GameState s) => s.Mission.Survivor ?? (s.Mission.Kind == MissionKinds.Rescue ? s.Mission.ObjectiveUnit : null);

        /// <summary>
        /// A run's survivor brought out in La Lata (N2): Lore's line that they join, before what was found, as the card's
        /// lines go (a headline, no stop, parts by « · »: Lore, 17/11); else nothing.
        /// </summary>
        static string RunJoined(GameState s, bool stays)
        {
            var id = SurvivorOf(s);
            var joined = id != null ? s.Units.FirstOrDefault(u => u.Id == id && u.Evacuated) : null;
            if (joined == null) return "";
            // No bed for them: they don't stay, as the log and the report say (what they carried, in the report: NoBed).
            return (stays ? Lore.TalkText.Joined(joined.Name) : RunTexts.SurvivorNoRoom(joined.Name)).TrimEnd('.');
        }

        /// <summary>A survivor who joined on the map (a Rescate's or one loose) and went in La Lata: a recruit coming home.</summary>
        static bool Recruit(GameState s, Unit u) => u.CampaignId == null && u.Automaton == null && !u.Captive && u.Evacuated && (u.Id == s.Mission.ObjectiveUnit || u.Id == s.Mission.Survivor);

    }
}

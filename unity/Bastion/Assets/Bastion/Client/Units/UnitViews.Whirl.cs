using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Bastion.Client.Map;
using Bastion.Engine;
using UnityEngine;

namespace Bastion.Client.Units
{
    /// <summary>
    /// Hacerse sitio, the blow at everyone alongside (AbilityIds.ElbowRoom), as one movement (Arturo, 28/11, cuadro 205:
    /// «una unica animación como de giro/torbellino… Que no sea tajos uno a uno si no un solo motion y daño a al vez»): the
    /// blade drawn back, a whole turn on its feet with the arm out as the machete's swing has it at its blow, and back as
    /// it stood. Ours over Mixamo's swing: no clip of a turn among those we have. The blow lands once, half-way round, on
    /// all of them.
    /// </summary>
    public sealed partial class UnitViews
    {
        /// <summary>
        /// The turn: seconds drawing back before it, turning, and how far round the blow lands (its share); the swing's clip
        /// from WhirlFrom to its blow as it draws back, and this much further on over the turn (seconds of the clip); how far
        /// the feet sink as it turns (m).
        /// </summary>
        const float WhirlWind = 0.18f, WhirlTurn = 0.52f, WhirlLands = 0.5f, WhirlFrom = 0.55f, WhirlOn = 0.12f, WhirlSink = 0.07f;

        /// <summary>
        /// Unit `id` turns once round with its blade out, at everyone in `targets` (who fall away from it if it kills them);
        /// `onHit` once, as the blow lands on all of them. Over when it stands as it stood. One without a blade or a figure,
        /// a wait as long, the blow all the same.
        /// </summary>
        public async Awaitable Whirl(string id, IReadOnlyList<string> targets, Action onHit = null, CancellationToken ct = default)
        {
            bool landed = false;
            void Land()
            {
                if (landed) return;
                landed = true;
                try
                {
                    onHit?.Invoke();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            if (!views.TryGetValue(id, out var v) || v.root == null || v.deadKind || v.anim == null || v.carried.Count == 0)
            {
                try
                {
                    await Awaitable.WaitForSecondsAsync(WhirlWind + WhirlTurn * WhirlLands, ct);
                }
                catch (OperationCanceledException) { }
                Land();
                return;
            }
            foreach (string t in targets ?? Array.Empty<string>())
                if (views.TryGetValue(t, out var struck)) StruckBy(struck, v.root.position, true);
            v.striking = true;
            var home = v.root.position;
            var stood = v.root.rotation;
            try
            {
                bool guarded = Guarding(v);
                Draw(v, BeltCarry);
                if (guarded) Guard(v, 0.1f);
                else AtRest(v, 0.1f);
                v.yawTo = null;
                var stroke = MacheteStroke;
                var clip = FigureCatalog.Load()?.Clip(stroke.clip);
                float total = WhirlWind + WhirlTurn, over = total + StrokeOut;
                for (float t = 0; t < over; t += Time.deltaTime)
                {
                    float turned = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - WhirlWind) / WhirlTurn));
                    if (clip != null)
                    {
                        // (Drawn back and into the swing's blow as it winds up, a little on through it as it turns, let go after.)
                        float at = t < WhirlWind ? Mathf.Lerp(WhirlFrom, stroke.release, t / WhirlWind) : stroke.release + WhirlOn * turned;
                        float share = Mathf.Clamp01(Mathf.Min(t / 0.08f, (over - t) / StrokeOut));
                        v.anim.Scrub(t < over ? clip : null, Mathf.Clamp(at, 0, clip.length), share, true);
                    }
                    // (The way the swing goes: its blade from the right to the left.)
                    v.root.rotation = Quaternion.AngleAxis(-360 * turned, Vector3.up) * stood;
                    v.root.position = home + Vector3.down * WhirlSink * Mathf.Sin(turned * Mathf.PI);
                    if (!landed && turned >= WhirlLands) Land();
                    await Awaitable.NextFrameAsync(ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                v.striking = false;
                if (!ct.IsCancellationRequested) Land();
            }
            v.anim?.Scrub(null, 0, 0, true);
            if (v.root == null) return;
            v.root.SetPositionAndRotation(home, stood);
            Draw(v, v.watch && v.guard ? BeltCarry : MainCarry);
            Settle(v, 0.2f);
        }

        /// <summary>BASTION_LAB_GIRO=id@seconds (a lab's, in the editor): that unit's Whirl at whoever is not of its side on the eight tiles round it, that long into the game.</summary>
        static readonly string LabWhirl = Application.isEditor ? Environment.GetEnvironmentVariable("BASTION_LAB_GIRO") : null;
        bool labWhirled;

        void LabWhirlNow()
        {
            if (LabWhirl == null || labWhirled || state == null) return;
            var parts = LabWhirl.Split('@');
            if (parts.Length != 2 || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float when) || Time.time < when) return;
            labWhirled = true;
            var me = state.Units.FirstOrDefault(u => u.Id == parts[0]);
            if (me == null) return;
            var round = state.Units.Where(u => u.Alive && u.Team != me.Team && u.Pos.Z == me.Pos.Z && Math.Max(Math.Abs(u.Pos.X - me.Pos.X), Math.Abs(u.Pos.Y - me.Pos.Y)) == 1).Select(u => u.Id).ToList();
            Debug.Log($"[giro] {me.Id} at {string.Join(" ", round)} ({Time.time.ToString("0.00", CultureInfo.InvariantCulture)} s)");
            _ = Whirl(me.Id, round, () =>
            {
                Debug.Log($"[giro] lands ({Time.time.ToString("0.00", CultureInfo.InvariantCulture)} s)");
                foreach (string t in round) _ = HitReact(t, 1);
            });
        }
    }
}

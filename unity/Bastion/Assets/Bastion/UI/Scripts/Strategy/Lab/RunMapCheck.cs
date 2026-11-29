using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using UnityEngine;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// The expedition map's drawing over many of the engine's maps (Producto, 29/11: «que dos caminos no se crucen:
    /// compruébalo con muchas semillas»): RunMap.Generate for each chapter and seed, laid out and drawn by RunMapScreen.Plan
    /// as the screen does, and the ways that cross another counted. In the log, «[mapa]».
    /// </summary>
    public static class RunMapCheck
    {
        /// <param name="seeds">Seeds 1 to this, for each of the chapters 1 to 3.</param>
        public static void Crossings(int seeds = 400)
        {
            var maps = 0;
            var ways = 0;
            var bad = new List<string>();
            var calmed = 0;
            var over = 0;
            var overBefore = 0;
            for (var chapter = 1; chapter <= 3; chapter++)
                for (var seed = 1; seed <= seeds; seed++)
                {
                    var nodes = RunMap.Generate(chapter, seed);
                    var run = $"c{chapter}s{seed}";
                    var rows = nodes.Max(n => n.Row);
                    var cols = nodes.GroupBy(n => n.Row).ToDictionary(g => g.Key, g => g.Count());
                    var links = new List<(string, string)>();
                    foreach (var n in nodes.Where(n => n.Row == 1)) links.Add(("start", n.Id));
                    foreach (var n in nodes)
                        foreach (var next in n.Next) links.Add((n.Id, next));
                    var at = RunMapScreen.Plan.Places(run, nodes.Select(n => (n.Id, n.Row, n.Col, cols[n.Row])), rows, 1929, links);
                    var rowOf = nodes.ToDictionary(n => n.Id, n => n.Row);
                    // As first drawn, before any way is calmed: how often the repair is needed at all.
                    var first = links.Select(l => RunMapScreen.Plan.Road(run, at[l.Item1], at[l.Item2], l.Item1 + ">" + l.Item2, 400, 1)).ToList();
                    var roads = RunMapScreen.Plan.Roads(run, at, rowOf, links);
                    var crossed = RunMapScreen.Plan.Crossed(at, links, roads);
                    maps++;
                    ways += links.Count;
                    if (RunMapScreen.Plan.Crossed(at, links, first).Count > 0) calmed++;
                    if (crossed.Count > 0) bad.Add($"{run} ({crossed.Count})");
                    over += RunMapScreen.Plan.Over(at, links, roads);
                    overBefore += RunMapScreen.Plan.Over(at, links, first);
                }
            Debug.Log($"[mapa] {maps} mapas (capítulos 1 a 3, semillas 1 a {seeds}), {ways} caminos: {bad.Count} mapas con caminos que se cruzan{(bad.Count > 0 ? ": " + string.Join(", ", bad.Take(20)) : "")}; {calmed} mapas se cruzarían con el vagar sin límite. Caminos que pasan por encima de una parada que no es suya: {over} (sin apartarlos, {overBefore}).");
        }
    }
}

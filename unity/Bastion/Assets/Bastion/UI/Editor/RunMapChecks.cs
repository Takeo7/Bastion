namespace Bastion.UI.EditorTools
{
    /// <summary>
    /// For `unity/tools/unity.sh -executeMethod Bastion.UI.EditorTools.RunMapChecks.Crossings`: the expedition map's ways over
    /// 1200 of the engine's maps, none crossing another (Strategy/Lab/RunMapCheck; its line in the log, «[mapa]»).
    /// </summary>
    public static class RunMapChecks
    {
        public static void Crossings() => Bastion.UI.Strategy.RunMapCheck.Crossings(400);
    }
}

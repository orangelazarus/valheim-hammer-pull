using HarmonyLib;

namespace HammerPull
{
    /// <summary>Pull materials with the hotkey while the hammer menu is open.</summary>
    [HarmonyPatch(typeof(Hud))]
    internal static class HudPatches
    {
        private static Piece HoveredOrSelected(Hud hud) =>
            Traverse.Create(hud).Field("m_hoveredPiece").GetValue<Piece>() ?? Player.m_localPlayer?.GetSelectedPiece();

        [HarmonyPostfix]
        [HarmonyPatch("Update")]
        private static void Update_Postfix(Hud __instance)
        {
            if (Player.m_localPlayer != null && Hud.IsPieceSelectionVisible() && HammerPullPlugin.PullKey.Value.IsDown())
                PullService.Pull(HoveredOrSelected(__instance));
        }
    }
}

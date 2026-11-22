using System.Collections.Generic;
using System.Numerics;
using ExileCore;
using Color = SharpDX.Color;

namespace AutoAugury;

/// <summary>
/// Writes "READY" in the world over each ready Cauldron (CauldronStage.Ready: its encounter cleared, so it can be
/// opened), so the one to open is found at a glance. Drawn as AutoExpedition (PoE2) writes "&lt;key&gt; to solve" on
/// the detonator: measured, centred on the point the base projects to, in AutoExpedition's step green on a black text
/// background (Graphics.DrawTextWithBackground). The point is the Cauldron's last grid position with the terrain's
/// height under it (IngameState.Data.ToWorldWithTerrainHeight). Not drawn while the Fates panel is open, where the
/// player is at the Cauldron, nor for a point off the screen.
///
/// SquirrelRat's fork drew a ring on the ground, a beam above and a frame round the Cauldron; removed on 2026-11-22,
/// the user finding the ring and beam did not work well.
/// </summary>
internal static class CauldronWorldMarker
{
    private const string ReadyText = "READY";

    /// <summary>AutoExpedition's step colour (ThePlan.StepColour's default), its detonator text's colour.</summary>
    private static readonly Color ReadyColour = Colours.FromArgb(255, 90, 255, 120);

    /// <param name="fatesPanelOpen">Whether the last read found the Fates panel open (FatesPanelState.Visible).</param>
    public static void Draw(Graphics graphics, GameController gc, IReadOnlyList<TrackedCauldron> cauldrons,
        bool fatesPanelOpen)
    {
        if (cauldrons.Count == 0 || fatesPanelOpen)
            return;

        var data = Safe.Read(gc, static g => g.IngameState?.Data, null);
        var camera = Safe.Read(gc, static g => g.IngameState?.Camera, null);

        if (data == null || camera == null)
            return;

        var screenWidth = Safe.Read(camera, static c => c.Width, 0);
        var screenHeight = Safe.Read(camera, static c => c.Height, 0);

        foreach (var cauldron in cauldrons)
        {
            if (cauldron.Stage != CauldronStage.Ready || cauldron.GridPos is not { } grid)
                continue;

            var world = Safe.Read(data, d => d.ToWorldWithTerrainHeight(grid), default(Vector3));
            var at = world == default ? Vector2.Zero : Safe.Read(camera, c => c.WorldToScreen(world), Vector2.Zero);

            // A point behind the camera projects outside the screen, and text drawn there would hang in the middle.
            if (at == Vector2.Zero || at.X < 0f || at.X > screenWidth || at.Y < 0f || at.Y > screenHeight)
                continue;

            var size = graphics.MeasureText(ReadyText);

            graphics.DrawTextWithBackground(ReadyText, new Vector2(at.X - size.X / 2f, at.Y), ReadyColour,
                Color.Black);
        }
    }
}

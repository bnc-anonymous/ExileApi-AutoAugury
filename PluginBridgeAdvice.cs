using System.Collections.Generic;
using System.Linq;
using RectangleF = SharpDX.RectangleF;

namespace AutoAugury;

/// <summary>
/// AutoAugury's advice for other plugins, through ExileCore's PluginBridge, so that a plugin acting on it (ClickIt
/// asked, 2026-11-22: issue #1) need not reflect on AutoAugury's fields or walk the panel's elements. Registered by
/// AutoAugury.Initialise; another plugin is compiled without AutoAugury's types, so the methods take and return only
/// .NET and SharpDX types:
///
/// - "AutoAugury.InterfaceVersion": Func&lt;int&gt;, InterfaceVersion. Raised only when a method here changes shape
///   or meaning; a plugin can check it before reading the advice.
/// - "AutoAugury.Advice": Func&lt;(bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm)&gt;,
///   what to click now, from the last read of the Fates panel (every 100 ms). Fetched with
///   GameController.PluginBridge.GetMethod&lt;Func&lt;(bool, bool, string, RectangleF, RectangleF)&gt;&gt;.
///   Ready: the plugin is on and the panel open with advice, while choosing (an offered card read and scored) or at
///   the boss; false otherwise, the rest then empty. Invoking: false while choosing a Cauldron's Fate, true at the
///   boss. Fate: the name of the card to click, as the overlay knows it (the catalogue's English name when read from
///   the typed window); "" when none. Card: that card's rectangle in client pixels (Element.GetClientRectCache), empty
///   when none. Confirm: the confirm button's rectangle, empty when not visible.
///
/// While choosing, the card is the one the overlay frames (FateScoring.BestOf: Must take rule, then value), the first
/// in the panel's order on an exact tie. At the boss, the card is the one the overlay frames to place next
/// (InvocationGuide.Next); the card is empty once every advised card is placed, or when no Fate is worth a slot by
/// the player's weights (nothing advised): then only the confirm button is left. AutoAugury itself still sends no
/// input.
/// </summary>
internal static class PluginBridgeAdvice
{
    /// <summary>The version of the methods below; 1 since 2026-11-22.</summary>
    public const int InterfaceVersion = 1;

    /// <summary>PluginBridge's name for the version method.</summary>
    public const string InterfaceVersionMethod = "AutoAugury.InterfaceVersion";

    /// <summary>PluginBridge's name for the advice method.</summary>
    public const string AdviceMethod = "AutoAugury.Advice";

    /// <summary>The advice when there is none: not ready, everything empty.</summary>
    private static readonly (bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm) NoAdvice =
        (false, false, "", default, default);

    /// <summary>
    /// The advice from what the plugin last published: its Enable setting, the panel's state, the offered cards'
    /// scores, and the boss's guide.
    /// </summary>
    internal static (bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm) Of(bool enabled,
        FatesPanelState state, IReadOnlyList<FateScore> scores, InvocationGuide guide)
    {
        if (!enabled || state == null || !state.Visible)
            return NoAdvice;

        if (state.ChoosingFate)
        {
            var best = FateScoring.BestOf(scores ?? []).FirstOrDefault();

            return best == null
                ? NoAdvice
                : (true, false, best.Card.Name ?? "", best.Card.Rect, state.ConfirmButton);
        }

        if (!state.InvokingFates)
            return NoAdvice;

        var next = guide?.Next?.Card;

        return (true, true, next?.Name ?? "", next?.Rect ?? default, state.ConfirmButton);
    }
}

using System.Collections.Generic;
using System.Linq;
using RectangleF = SharpDX.RectangleF;

namespace AutoAugury;

/// <summary>
/// AutoAugury's advice for other plugins, through ExileCore's PluginBridge, so that a plugin acting on it (ClickIt
/// asked, 2026-11-22: issue #1) need not reflect on AutoAugury's fields or walk the panel's elements. Registered by
/// AutoAugury.Initialise; another plugin is compiled without AutoAugury's types, so the methods take and return only
/// .NET and SharpDX types. All of it is from the last read of the Fates panel (every 100 ms):
///
/// - "AutoAugury.InterfaceVersion": Func&lt;int&gt;, InterfaceVersion. Raised when a method here changes shape or
///   meaning; a plugin can check it before reading the advice.
/// - "AutoAugury.Order": Func&lt;IReadOnlyList&lt;(string Fate, RectangleF Card, bool Done)&gt;&gt;, the cards to
///   click, in order. While choosing: the best offered card alone, done once selected. At the boss: every advised card
///   in placing order, done once in a slot; the ones in slots first, then the rest in the order the overlay frames them
///   (OrderOf). Empty when there is no advice, and at the boss when no Fate is worth a slot: so an empty list says
///   there is nothing to place, where a list all done says to confirm. A done card is not to be clicked again: what
///   clicking a placed or selected card does is not measured. The collection's cards keep their places when one is
///   placed (greyed in place, dump of 2026-11-22 20:27:46), so the positions hold while the list is clicked through.
/// - "AutoAugury.Advice": Func&lt;(bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm)&gt;,
///   the next click alone. Ready: the plugin is on and the panel open with advice (an offered card read and scored
///   while choosing, or at the boss); false otherwise, the rest then empty. Invoking: false while choosing a Cauldron's
///   Fate, true at the boss. Fate and Card: the first card of Order not done, which is the card the overlay frames; ""
///   and empty when every card is done or there is none, and then only Confirm, the confirm button, is left.
///
/// Rectangles are in client pixels (Element.GetClientRectCache); empty when not visible. Fetched with
/// GameController.PluginBridge.GetMethod&lt;Func&lt;...&gt;&gt;(name), the tuple written unnamed in the type; null
/// until AutoAugury has started. "Selected" (done while choosing) is the typed window's IsSelected (FateCard.Selected,
/// measured 2026-11-22). While choosing, a Ctrl+click on a card picks it at once, without the confirm button (the
/// user, 2026-11-22; not measured by the plugin), so the order's one card can be taken in one click. AutoAugury itself
/// still sends no input.
/// </summary>
internal static class PluginBridgeAdvice
{
    /// <summary>
    /// The version of the methods below: 1 from 2026-11-22 (Advice alone), 2 the same day (Order added; Advice's card
    /// empty once done).
    /// </summary>
    public const int InterfaceVersion = 2;

    /// <summary>PluginBridge's name for the version method.</summary>
    public const string InterfaceVersionMethod = "AutoAugury.InterfaceVersion";

    /// <summary>PluginBridge's name for the next-click method.</summary>
    public const string AdviceMethod = "AutoAugury.Advice";

    /// <summary>PluginBridge's name for the order method.</summary>
    public const string OrderMethod = "AutoAugury.Order";

    /// <summary>The advice when there is none: not ready, everything empty.</summary>
    private static readonly (bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm) NoAdvice =
        (false, false, "", default, default);

    /// <summary>
    /// The cards to click, in order, each with whether it is done, from what the plugin last published: its Enable
    /// setting, the panel's state, the offered cards' scores, and the boss's guide. While choosing,
    /// FateScoring.BestOf's first card (the overlay's framed one), done when selected. At the boss, the advice's picks:
    /// those placed first, as the advice holds them, then the rest by what each adds, most first, while their order is
    /// free (no two are copies of one Fate), else in the advice's order: so the first not done is InvocationGuide.Next.
    /// </summary>
    internal static List<(string Fate, RectangleF Card, bool Done)> OrderOf(bool enabled, FatesPanelState state,
        IReadOnlyList<FateScore> scores, InvocationGuide guide)
    {
        if (!enabled || state == null || !state.Visible)
            return [];

        if (state.ChoosingFate)
        {
            var best = FateScoring.BestOf(scores ?? []).FirstOrDefault();

            return best == null ? [] : [(best.Card.Name ?? "", best.Card.Rect, best.Card.Selected)];
        }

        if (!state.InvokingFates || guide == null)
            return [];

        // Stable, so on a tie the advice's order decides, as InvocationGuide.Next's MaxBy takes the first.
        var remaining = guide.AnyOrderLeft
            ? guide.Remaining.OrderByDescending(guide.GainOf).ToList()
            : guide.Remaining.ToList();

        return guide.Advice.Picks.Where(guide.IsPlaced).Select(static p => (p.Card.Name ?? "", p.Card.Rect, true))
            .Concat(remaining.Select(static p => (p.Card.Name ?? "", p.Card.Rect, false)))
            .ToList();
    }

    /// <summary>The next click: the first card of OrderOf not done, and the confirm button.</summary>
    internal static (bool Ready, bool Invoking, string Fate, RectangleF Card, RectangleF Confirm) Of(bool enabled,
        FatesPanelState state, IReadOnlyList<FateScore> scores, InvocationGuide guide)
    {
        if (!enabled || state == null || !state.Visible || !state.ChoosingFate && !state.InvokingFates)
            return NoAdvice;

        var order = OrderOf(enabled, state, scores, guide);

        if (state.ChoosingFate && order.Count == 0)
            return NoAdvice;

        var next = order.FirstOrDefault(static o => !o.Done);

        return (true, state.InvokingFates, next.Fate ?? "", next.Card, state.ConfirmButton);
    }
}

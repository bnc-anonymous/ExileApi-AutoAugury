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
/// - "AutoAugury.Order": Func&lt;IReadOnlyList&lt;(string Fate, RectangleF CardRect, bool Selected)&gt;&gt;, the
///   cards to click, in order, each with its rectangle on screen and whether the game has it selected. While choosing:
///   the best offered card alone, selected once clicked (not yet confirmed). At the boss: every advised card in placing
///   order, selected once it is in a slot (the game's word: "Select up to three Fates to Invoke them"); the selected
///   ones first, then the rest in the order the overlay frames them (OrderOf). Empty when there is no advice, and at
///   the boss when no Fate is worth a slot: so an empty list says there is nothing to place, where a list all selected
///   says to confirm. The collection's cards keep their places when one is placed (greyed in place, dump of 2026-11-22
///   20:27:46), so the rectangles hold while the list is clicked through.
/// - "AutoAugury.Advice": Func&lt;(bool Ready, bool Invoking, string Fate, RectangleF CardRect, RectangleF
///   ConfirmRect)&gt;, the next click alone. Ready: the plugin is on and the panel open with advice (an offered card
///   read and scored while choosing, or at the boss); false otherwise, the rest then empty. Invoking: false while
///   choosing a Cauldron's Fate, true at the boss. Fate and CardRect: the first card of Order not selected, which is
///   the card the overlay frames; "" and empty when every card is selected or there is none, and then only
///   ConfirmRect, the confirm button, is left.
///
/// Rectangles are in client pixels (Element.GetClientRectCache); empty when not visible. Fetched with
/// GameController.PluginBridge.GetMethod&lt;Func&lt;...&gt;&gt;(name), the tuple written unnamed in the type (its
/// names are not part of it); null until AutoAugury has started. Selected is the typed window's IsSelected
/// (FateCard.Selected; while choosing, measured 2026-11-22) or, at the boss, the collection card read greyed
/// (FateCard.Placed). While choosing, by the user (2026-11-22, not measured by the plugin): a Ctrl+click on a card not
/// selected picks it at once and closes the panel, without the confirm button, and a Ctrl+click on a selected card
/// undoes the selection; so a card is never to be Ctrl+clicked while Selected, nor again before the panel has closed.
/// AutoAugury itself still sends no input.
/// </summary>
internal static class PluginBridgeAdvice
{
    /// <summary>
    /// The version of the methods below: 1 from 2026-11-22 (Advice alone), 2 the same day (Order added; Advice's card
    /// empty once selected).
    /// </summary>
    public const int InterfaceVersion = 2;

    /// <summary>PluginBridge's name for the version method.</summary>
    public const string InterfaceVersionMethod = "AutoAugury.InterfaceVersion";

    /// <summary>PluginBridge's name for the next-click method.</summary>
    public const string AdviceMethod = "AutoAugury.Advice";

    /// <summary>PluginBridge's name for the order method.</summary>
    public const string OrderMethod = "AutoAugury.Order";

    /// <summary>The advice when there is none: not ready, everything empty.</summary>
    private static readonly (bool Ready, bool Invoking, string Fate, RectangleF CardRect, RectangleF ConfirmRect)
        NoAdvice = (false, false, "", default, default);

    /// <summary>
    /// The cards to click, in order, each with whether it is selected, from what the plugin last published: its Enable
    /// setting, the panel's state, the offered cards' scores, and the boss's guide. While choosing,
    /// FateScoring.BestOf's first card (the overlay's framed one). At the boss, the advice's picks: those placed first,
    /// as the advice holds them, then the rest by what each adds, most first, while their order is free (no two are
    /// copies of one Fate), else in the advice's order: so the first not selected is InvocationGuide.Next.
    /// </summary>
    internal static List<(string Fate, RectangleF CardRect, bool Selected)> OrderOf(bool enabled,
        FatesPanelState state, IReadOnlyList<FateScore> scores, InvocationGuide guide)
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

    /// <summary>The next click: the first card of OrderOf not selected, and the confirm button.</summary>
    internal static (bool Ready, bool Invoking, string Fate, RectangleF CardRect, RectangleF ConfirmRect) Of(
        bool enabled, FatesPanelState state, IReadOnlyList<FateScore> scores, InvocationGuide guide)
    {
        if (!enabled || state == null || !state.Visible || !state.ChoosingFate && !state.InvokingFates)
            return NoAdvice;

        var order = OrderOf(enabled, state, scores, guide);

        if (state.ChoosingFate && order.Count == 0)
            return NoAdvice;

        var next = order.FirstOrDefault(static o => !o.Selected);

        return (true, state.InvokingFates, next.Fate ?? "", next.CardRect, state.ConfirmButton);
    }
}

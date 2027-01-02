using System.Collections.Concurrent;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;

namespace GZR_KZB.Core;

// Presentation only. Never key by prompt or card ID: two previews of the same
// card, even in the same grid, may have different eligibility.
internal static class GridExclusions
{
    private static readonly ConcurrentDictionary<CardModel, bool> Entries = new(ReferenceEqualityComparer.Instance);

    internal static void Register(CardModel preview, bool enabled) => Entries[preview] = enabled;
    internal static void Release(CardModel preview) => Entries.TryRemove(preview, out _);
    internal static bool IsDisabled(CardModel preview) => Entries.TryGetValue(preview, out var enabled) && !enabled;

    internal static void Attach(NSimpleCardSelectScreen screen)
    {
        if (Entries.IsEmpty || screen.GetNodeOrNull<NCardGrid>("%CardGrid") is not { } grid ||
            grid.GetNodeOrNull<Control>("%ScrollContainer") is not { } container) return;
        container.ChildEnteredTree += Bind;
        foreach (var child in container.GetChildren()) Bind(child);
    }

    // The grid recycles holders. ModelChanged passes the old model, so read
    // the live one and restore only holders this helper actually dimmed.
    private static void Bind(Node child)
    {
        if (child is not NGridCardHolder holder || holder.CardNode is not { } face) return;
        bool dimmed = false;
        Color original = holder.Modulate;
        void SetDimmed(bool value)
        {
            if (dimmed == value) return;
            var color = holder.Modulate;
            if (value) original = color;
            float shade = value ? 0.4f : 1f;
            holder.Modulate = new Color(original.R * shade, original.G * shade, original.B * shade, color.A);
            holder.SetClickable(!value);
            dimmed = value;
        }
        void Refresh(CardModel? previous)
        {
            // Scrolling replaces the face before the holder updates its base card.
            // An upgrade preview, on the other hand, is a clone of that base card.
            if (face.Model is { } card && Entries.TryGetValue(card, out var enabled)) SetDimmed(!enabled);
            else SetDimmed(holder.CardModel is { } basis && IsDisabled(basis));
        }
        void Unbind()
        {
            face.ModelChanged -= Refresh;
            holder.TreeExiting -= Unbind;
            SetDimmed(false);
        }
        face.ModelChanged += Refresh;
        holder.TreeExiting += Unbind;
        Refresh(null);
    }
}

#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// A controlled reproduction, not an estimate of natural Fire drop rates. Reset only the
// reward RNG for each group: a successful resonance itself consumes a random draw.
internal static class CrucibleCheck
{
    private static Player Trial(params RelicModel[] relics)
    {
        var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: "SILVER-FIRE");
        run.ActFloor = 1;
        p.Deck.AddInternal(run.CreateCard<HuoGu>(p), silent: true);
        foreach (var relic in relics) p.AddRelicInternal(relic, silent: true);
        return p;
    }

    // One eligible Fire alternative, three off-path Commons. As in CardReward.Populate,
    // IsCardReward must be present; NoUpgradeRoll disables random upgrades, not relics.
    private static CardCreationOptions Options(Player p, int seed) => CardCreationOptions.ForRoom(p, RoomType.Monster)
        .WithFilter(c => c is Gu.HuoYuanGu or CuiHuoGu or WenLuGu or PinChang)
        .WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.NoUpgradeRoll)
        .WithRngOverride(new Rng((ulong)seed));

    private static CardCreationResult[] Draw(Player p, int seed) =>
        CardFactory.CreateForReward(p, 3, Options(p, seed)).ToArray();

    private static bool Fire(CardModel card) => GuZhenRenTagRules.HasEffectiveTag(card, GuZhenRenTags.YanDao);

    internal static void Run()
    {
        // The two parents need not enumerate their pools in the same order. Pick fixtures
        // from raw draws only, never according to the result of the feature under test.
        var probe = Trial();
        int miss = 0, hit = 0;
        for (int seed = 1; seed <= 64 && (miss == 0 || hit == 0); seed++)
        {
            var raw = CardFactory.CreateForReward(probe, 3, Options(probe, seed).WithFlags(CardCreationFlags.NoModifyHooks));
            if (raw.Any(r => Fire(r.originalCard))) hit = seed;
            else miss = seed;
        }
        if (miss == 0 || hit == 0) throw new InvalidOperationException("Crucible: missing Fire draw fixtures");

        var errors = new List<string>();
        void Record(string name, int seed, CardCreationResult[] cards, bool ok)
        {
            var trace = string.Join(", ", cards.Select(r => $"{r.originalCard.Id.Entry}->{r.Card.Id.Entry}+{r.Card.CurrentUpgradeLevel}" +
                $" modified={r.HasBeenModified} by={string.Join('+', r.ModifyingRelics.Select(m => m.Id.Entry))}"));
            GD.Print($"[Crucible] {ParentMod.Id} {name} rng={seed} rawFire={cards.Count(r => Fire(r.originalCard))} " +
                $"finalFire={cards.Count(r => Fire(r.Card))} ok={ok}: {trace}");
            if (!ok) errors.Add(name);
        }

        var plain = Trial();
        var crucible = (SilverCrucible)ModelDb.Relic<SilverCrucible>().ToMutable();
        var forged = Trial(crucible);
        for (int group = 1; group <= 4; group++)
        {
            var control = Draw(plain, miss);
            var actual = Draw(forged, miss);
            bool active = group <= 3;
            Record($"plain#{group}", miss, control, control.Length == 3 && control.All(r => !Fire(r.originalCard) && !r.Card.IsUpgraded)
                && control.Count(r => Fire(r.Card)) == 1 && control.Count(r => r.HasBeenModified) == 1);
            Record($"silver#{group} used={crucible.TimesUsed}", miss, actual,
                crucible.TimesUsed == Math.Min(group, 3) && actual.Length == 3 && actual.Count(r => Fire(r.Card)) == 1 &&
                actual.Select(r => r.originalCard.Id).SequenceEqual(control.Select(r => r.originalCard.Id)) &&
                actual.Select(r => r.Card.Id).SequenceEqual(control.Select(r => r.Card.Id)) &&
                actual.All(r => r.Card.CurrentUpgradeLevel == (active ? 1 : 0) && (active
                    ? r.HasBeenModified && r.ModifyingRelics.SequenceEqual([crucible]) : !r.ModifyingRelics.Any())));
        }

        var natural = Draw(Trial(ModelDb.Relic<SilverCrucible>().ToMutable()), hit);
        Record("natural", hit, natural, natural.Length == 3 && natural.Count(r => Fire(r.originalCard)) == 1 &&
            natural.All(r => r.originalCard.Id == r.Card.Id && r.Card.CurrentUpgradeLevel == 1));

        // A blanket exemption for every upgraded or relic-modified reward would fail here.
        var eggs = Draw(Trial(ModelDb.Relic<MoltenEgg>().ToMutable(), ModelDb.Relic<ToxicEgg>().ToMutable()), miss);
        Record("eggs", miss, eggs, eggs.Length == 3 && eggs.All(r => !Fire(r.originalCard) && r.originalCard.Id == r.Card.Id &&
            r.Card.CurrentUpgradeLevel == 1 && r.ModifyingRelics.ToArray() is [MoltenEgg or ToxicEgg]));

        // Synthetic histories: ModifyCard(card) preserves any previous relic provenance.
        // Even a lone Silver marker must not authorize replacing a different card.
        var silver = ModelDb.Relic<SilverCrucible>().ToMutable();
        var molten = ModelDb.Relic<MoltenEgg>().ToMutable();
        var guarded = Trial(silver, molten);
        foreach (var history in new[] { "anonymous", "mixed", "changed-id" })
        {
            var locked = CardFactory.CreateForReward(guarded, 3, Options(guarded, miss).WithFlags(CardCreationFlags.NoModifyHooks)).ToArray();
            var copies = locked.Select(r => guarded.RunState.CloneCard(r.originalCard)).ToArray();
            foreach (var copy in copies)
            {
                copy.UpgradeInternal(silent: true);
                copy.FinalizeUpgradeInternal();
            }
            for (int i = 0; i < locked.Length; i++)
            {
                var slot = locked[i];
                if (history == "mixed") slot.ModifyCard(copies[i], molten);
                if (history == "anonymous") slot.ModifyCard(copies[i]);
                else slot.ModifyCard(copies[i], silver);
                if (history == "changed-id") slot.ModifyCard(copies[(i + 1) % copies.Length]);
            }
            var before = locked.Select(r => r.Card).ToArray();
            IEnumerable<CardCreationResult> roll = locked;
            MainDaoResonanceSystem.CreateForRewardPostfix(guarded, locked.Length, Options(guarded, miss), ref roll);
            Record(history, miss, roll.ToArray(), locked.Length == 3 && before.All(c => !Fire(c)) && roll.Select(r => r.Card).SequenceEqual(before));
        }

        if (errors.Count != 0) throw new InvalidOperationException("Crucible: " + string.Join(", ", errors));
    }
}
#endif

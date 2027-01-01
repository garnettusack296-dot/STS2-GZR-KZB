using GZR_KZB.Cards;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;

namespace GZR_KZB.Core;

internal static class Ascension
{
    internal static void Initialize()
    {
        var harmony = new Harmony(Entry.ModId + ".Ascension");
        try
        {
            // The normal aperture is replaced. Sovereign Immortal Fetus Gu instead
            // changes its own rank inside a separate override on both parents.
            var aperture = typeof(Parent.Relics.AbstractKongQiaoRelic);
            foreach (var type in new[] { aperture, typeof(Parent.Relics.XianTaiGu) })
            {
                var victory = AccessTools.DeclaredMethod(type, nameof(RelicModel.AfterCombatVictory), [typeof(CombatRoom)]);
                if (victory?.ReturnType != typeof(Task)) throw new MissingMethodException(type.Name, "AfterCombatVictory");
                harmony.Patch(victory, prefix: new HarmonyMethod(typeof(Ascension), nameof(BeforeVictory)),
                    postfix: new HarmonyMethod(typeof(Ascension), nameof(AfterVictory)));
            }
            var start = AccessTools.DeclaredMethod(aperture, nameof(RelicModel.BeforeCombatStart), Type.EmptyTypes);
            if (start?.ReturnType != typeof(Task)) throw new MissingMethodException(aperture.Name, "BeforeCombatStart");
            harmony.Patch(start, postfix: new HarmonyMethod(typeof(Ascension), nameof(AfterOpening)));
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Entry.Logger.Warn($"[Ascension] Aperture hooks unavailable: {ex.Message}");
        }
    }

    private static bool NeedsSeal(Parent.Relics.AbstractKongQiaoRelic aperture) => !aperture.IsMelted &&
        aperture.Owner is { } player && Pilgrimage.Solo(player) && player.GetRelic<Parent.Relics.AbstractKongQiaoRelic>() == aperture &&
        !player.Relics.OfType<AscensionSeal>().Any();

    private static void BeforeVictory(Parent.Relics.AbstractKongQiaoRelic __instance, out Player? __state) =>
        __state = __instance.Rank < 6 && NeedsSeal(__instance) ? __instance.Owner : null;

    private static void AfterVictory(Player? __state, ref Task __result)
    {
        if (__state != null) __result = AfterParent(__result, __state, newlyAscended: true);
    }

    private static void AfterOpening(Parent.Relics.AbstractKongQiaoRelic __instance, ref Task __result)
    {
        // Old saves get the passive, never a retroactive choice. A high-rank
        // Vital Gu by itself is not an immortal aperture.
        if (__instance.Rank >= 6 && NeedsSeal(__instance))
            __result = AfterParent(__result, __instance.Owner, newlyAscended: false);
    }

    private static async Task AfterParent(Task parent, Player player, bool newlyAscended)
    {
        await parent; // Leave the original tribulation, Vital Gu, HP and Essence logic intact.
        if (player.GetRelic<Parent.Relics.AbstractKongQiaoRelic>() is not { Rank: >= 6 } current ||
            !NeedsSeal(current) || !player.Creature.IsAlive) return;
        var seal = (AscensionSeal)ModelDb.Relic<AscensionSeal>().ToMutable();
        seal.InquiryPending = newlyAscended;
        seal.QiLandPending = newlyAscended && QiInheritance.HasVital(player);
        await RelicCmd.Obtain(seal, player);
    }

    internal static CardTag? Secondary(Player player)
    {
        if (player.GetRelic<AscensionSeal>() is not { IsMelted: false, SecondaryPath.Length: > 0 } seal ||
            !Pilgrimage.Solo(player) || Pilgrimage.Rank(player) < 6) return null;
        foreach (var path in Pilgrimage.Paths())
            if (path.Id == seal.SecondaryPath) return path.Tag;
        return null;
    }

    private static CardModel[] Study(Player player, CardModel[] pool, HashSet<CardTag> primary)
    {
        // MainDao deliberately omits Killing: Sha Gu is its only card. In that
        // case the whole ordinary pool is eligible, still excluding owned IDs.
        var killing = primary.Count == 0 && player.Deck.Cards.Any(c => c is ShaGu);
        var owned = player.Deck.Cards.Select(c => c.Id).ToHashSet();
        var options = pool.Where(c => !owned.Contains(c.Id) &&
            (killing || primary.Any(tag => GuZhenRenTagRules.HasEffectiveTag(c, tag)))).ToList();
        // Closing the picker must not reroll a fixed deck or consume reward RNG.
        options.StableShuffle(new Rng(player.RunState.Rng.Seed, "GZR_KZB.Inquiry.Study"));
        return options.OrderBy(c => c.Rarity switch { CardRarity.Rare => 0, CardRarity.Uncommon => 1, _ => 2 })
            .Take(3).ToArray();
    }

    internal static async Task Inquire(PlayerChoiceContext context, AscensionSeal seal)
    {
        var player = seal.Owner;
        Task<CardModel?> Pick(IEnumerable<CardModel> cards, string key) =>
            Pilgrimage.Pick(context, player, cards, "GZR_KZB_INQUIRY_" + key);

        var primary = Pilgrimage.Primary(player);
        var pool = Pilgrimage.Pool(player).ToArray();
        var study = Study(player, pool, primary);
        var paths = Pilgrimage.Paths().Where(p => !primary.Contains(p.Tag))
            .Select(p => (p.Id, p.Tag, Cards: pool.Where(c => GuZhenRenTagRules.HasEffectiveTag(c, p.Tag)).ToArray()))
            .Where(p => p.Cards.Length != 0).ToArray();
        var missing = Pilgrimage.Missing(player).ToArray();
        var recipes = missing.Select(x => x.Move).DistinctBy(c => c.Id).ToArray();
        var choices = new List<CardModel>();
        if (study.Length != 0) choices.Add(ModelDb.Card<InquiryStudy>());
        if (paths.Length != 0) choices.Add(ModelDb.Card<InquiryBranch>());
        if (recipes.Length != 0) choices.Add(ModelDb.Card<InquiryFormula>());
        if (choices.Count == 0) return;

        CardModel? reward;
        var secondary = "";
        switch (await Pick(choices, "CHOOSE"))
        {
            case InquiryStudy:
                reward = await Pick(study, "STUDY");
                break;
            case InquiryBranch:
                // Vital Gu represent paths only; neither the original Vital Gu
                // nor the global main-path setting changes with this choice.
                var previews = paths.Select(p => Pilgrimage.PathCard(p.Tag)).ToArray();
                var branch = await Pick(previews, "PATH");
                if (branch == null) return;
                var path = paths[Array.IndexOf(previews, branch)];
                secondary = path.Id;
                // A path choice grants access and one draft, not its entire
                // rare catalogue. Keep direct material selection for Formula.
                var draft = path.Cards.ToList();
                draft.StableShuffle(new Rng(player.RunState.Rng.Seed, "GZR_KZB.Inquiry.Branch." + path.Id));
                reward = await Pick(draft.OrderBy(c => player.Deck.Cards.Any(d => d.Id == c.Id)).Take(3), "BRANCH");
                break;
            case InquiryFormula:
                var move = await Pick(recipes, "FORMULA");
                if (move == null) return;
                var materials = missing.Where(x => x.Move.Id == move.Id).Select(x => x.Material)
                    .DistinctBy(c => (c.Id, c.CurrentUpgradeLevel)).ToArray();
                if (materials.Length == 0) return;
                reward = await Pick(materials, "MATERIAL");
                if (reward == null || !Pilgrimage.Missing(player).Any(x => x.Move.Id == move.Id &&
                    x.Material.Id == reward.Id && x.Material.CurrentUpgradeLevel == reward.CurrentUpgradeLevel)) return;
                break;
            default: return;
        }
        if (reward == null || !seal.CanInquire || !await Pilgrimage.Grant(player, reward)) return;
        seal.CompleteInquiry(secondary);
    }
}

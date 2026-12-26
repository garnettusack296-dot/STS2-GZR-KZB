using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Cards;

// Only these techniques are regular rewards. Recipe products never pad the offer pool.
public abstract class RefiningCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : ExtensionGuCardBase(cost, type, rarity, target)
{
    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.LianDao];
}

public abstract class RefinedGu(int cost, CardType type, TargetType target, bool upgrades = true)
    : ExtensionGuCardBase(cost, type, CardRarity.Event, target, upgrades)
{
    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
}

// The first tag stays the original path. An unmodified deck can take this step
// without a Refinement Vital Gu or a separate recipe relic.
public abstract class BranchGu(string path, int cost, CardType type, TargetType target)
    : RefinedGu(cost, type, target)
{
    internal string SourcePath => path;
    public sealed override IEnumerable<CardTag> Tags => ModSettingsPage.ResolvePath(path) is { } tag
        ? [tag, ExpansionDaoTags.LianDao] : [ExpansionDaoTags.LianDao];

    protected abstract Task Resolve(PlayerChoiceContext context, CardPlay play);

    protected sealed override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Resolve(context, play);
        if (Owner.Creature.IsAlive && CombatState?.HittableEnemies.Any() == true)
            await Refine.Add(context, this, 1);
    }
}

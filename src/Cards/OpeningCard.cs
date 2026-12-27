using GZR_KZB.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Cards;

internal enum OpeningFamily { Martial, Mystic, Paths }
internal enum OpeningRole { Attack, Defense, Support, Trick }

// Each printed identity is a real model for serialization, upgrades, the deck screen and
// combat copies. Roles preserve the original 4 Strike / 4 Defend split, not just the colors.
public abstract partial class OpeningCard : ExtensionGuCardBase
{
    private readonly OpeningFamily _family;
    private readonly OpeningRole _role;
    private readonly int _printed;
    private readonly int _upgrade;

    private protected OpeningCard(OpeningFamily family, OpeningRole role, int printed, int upgrade)
        : base(role is OpeningRole.Support or OpeningRole.Trick ? 0 : 1,
            role == OpeningRole.Attack ? CardType.Attack : CardType.Skill, CardRarity.Basic,
            role is OpeningRole.Attack or OpeningRole.Trick ? TargetType.AnyEnemy : TargetType.Self)
    {
        _family = family;
        _role = role;
        _printed = printed;
        _upgrade = upgrade;
    }

    public sealed override bool CanBeGeneratedInCombat => false;
    public sealed override bool CanBeGeneratedByModifiers => false;
    public sealed override bool IsAllowedInBlitz => false;
    private bool IsOpener => _role is OpeningRole.Support or OpeningRole.Trick;
    private bool UsesBlock => _role == OpeningRole.Defense || IsOpener && _upgrade > 0 && this is not StartBrew;
    public sealed override bool GainsBlock => UsesBlock && (_printed > 0 || IsUpgraded) ||
        this is StartStoke or StartCutoff or StartCarve or StartPurse;

    public sealed override IEnumerable<CardKeyword> CanonicalKeywords
    {
        get
        {
            if (IsOpener) yield return CardKeyword.Exhaust;
            if (this is OpeningRoll) yield return GuZhenRenKeywords.GaiLv;
        }
    }

    protected sealed override IEnumerable<DynamicVar> CanonicalVars
    {
        get
        {
            if (_role == OpeningRole.Attack) yield return new DamageVar(_printed, ValueProp.Move);
            if (UsesBlock) yield return new BlockVar(_printed, ValueProp.Move);
            if (this is StartBrew) yield return new DynamicVar("Vigor", _printed);
            if (this is StartPurse) yield return new DynamicVar("Steal", 2);
            if (this is OpeningRoll) yield return new LuckChance(25m);
        }
    }

    protected sealed override void OnUpgrade()
    {
        if (_role == OpeningRole.Attack) DynamicVars.Damage.UpgradeValueBy(_upgrade);
        else if (UsesBlock) DynamicVars.Block.UpgradeValueBy(_upgrade);
        else if (this is StartBrew) DynamicVars["Vigor"].UpgradeValueBy(_upgrade);
        else AddKeyword(CardKeyword.Retain);
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            if (this is StartRend or StartKnock or StartShield or StartGather) yield return CanonTips.Tip("SOUL");
            if (this is StartHammer or StartHearth) yield return CanonTips.Tip("HEAT");
            if (this is StartDust or StartExploit or StartHide) yield return CanonTips.Tip("SNATCH");
            if (this is StartCarve or StartBrew) yield return HoverTipFactory.FromPower<VigorPower>();
            if (this is StartSprout) yield return HoverTipFactory.FromPower<Powers.HuiChunPower>();
#if !MY_GUZHENREN
            if (this is StartHunt) yield return CanonTips.Tip("BIND");
            if (this is StartHunt or StartPack or StartWhistle) yield return CanonTips.Tip("PACK");
#endif
            var tips = base.AdditionalHoverTips;
            foreach (var tip in Rank > 0 ? CanonTips.AdaptedRank(tips, Rank, false) : tips) yield return tip;
        }
    }

    protected sealed override Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (!Owner.Creature.IsAlive || TargetType == TargetType.AnyEnemy &&
            (play.Target is not { IsAlive: true, CombatState: not null } target || target.CombatState != CombatState))
            return Task.CompletedTask;
        return _family switch
        {
            OpeningFamily.Martial => PlayMartial(context, play),
            OpeningFamily.Mystic => PlayMystic(context, play),
            OpeningFamily.Paths => PlayPaths(context, play),
            _ => throw new InvalidOperationException($"Unknown opening family for {Id}")
        };
    }

    private Task Strike(PlayerChoiceContext ctx, CardPlay play, int bonus = 0, int hits = 1) =>
        DamageCmd.Attack(DynamicVars.Damage.BaseValue + bonus).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(hits).WithHitFx("vfx/vfx_attack_slash").Execute(ctx);

    private Task Guard(CardPlay play, int bonus = 0) => DynamicVars.Block.BaseValue + bonus > 0
        ? CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue + bonus, DynamicVars.Block.Props, play)
        : Task.CompletedTask;

    private Task FixedBlock(CardPlay play, int amount) =>
        CreatureCmd.GainBlock(Owner.Creature, amount, ValueProp.Unpowered, play);
    private Task DrawOne(PlayerChoiceContext ctx) => CardPileCmd.Draw(ctx, 1, Owner);
    private bool HasStatus<T>() where T : PowerModel => Owner.Creature.GetPower<T>() is { Amount: > 0 };
    private Task GiveSelf<T>(PlayerChoiceContext ctx, int amount) where T : PowerModel =>
        PowerCmd.Apply<T>(ctx, Owner.Creature, amount, Owner.Creature, this);
    private Task Inflict<T>(PlayerChoiceContext ctx, CardPlay play, int amount) where T : PowerModel =>
        play.Target is { IsAlive: true } target ? PowerCmd.Apply<T>(ctx, target, amount, Owner.Creature, this) : Task.CompletedTask;

    // Some Kai releases predate Enslavement. The compatibility assembly must still load there.
    protected static IEnumerable<CardTag> EnslavementTags(CardTag? basic = null)
    {
        if (basic.HasValue) yield return basic.Value;
        if (ModSettingsPage.ResolvePath("enslavement") is { } tag) yield return tag;
    }
}

public abstract class OpeningRoll : OpeningCard, IProbabilityCard
{
    private protected OpeningRoll(OpeningFamily family, OpeningRole role, int printed, int upgrade)
        : base(family, role, printed, upgrade) { }

    public void IncreaseBaseChance(decimal percentagePoints)
    {
        var chance = DynamicVars["Chance"];
        chance.BaseValue = Math.Clamp(chance.BaseValue + percentagePoints, 0m, 100m);
    }
}

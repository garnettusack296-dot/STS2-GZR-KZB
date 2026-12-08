using GuZhenRen.CardPools;
using GuZhenRen.Powers;
using GuZhenRen.Tags;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Cards;

/// <summary>
/// 变异蛊（八转 · 变化道 · 稀有技能 · 1费）
/// 给予目标 2(3) 种随机负面状态（从虚弱、易伤、中毒、焚烧、剑痕中随机抽取，各 2(3) 层），
/// 并获得 2 层变化道道痕。
/// （狂蛮三大真传核心之一，囫囵蓝豹变合炼核心）
/// </summary>
[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class BianYiGu : ExtensionGuCardBase
{
    public override int Rank => 8;

    public override IEnumerable<CardTag> Tags => [GuZhenRenTags.BianHuaDao];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("DebuffTypes", 2m),
        new DynamicVar("DebuffStacks", 2m),
        PowerVarWithTip<BianHuaDaoDaoHenPower>(2m)
    ];

    public BianYiGu()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy, upgrades: true)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var count = (int)DynamicVars["DebuffTypes"].BaseValue;
        var stacks = DynamicVars["DebuffStacks"].BaseValue;
        var target = cardPlay.Target;

        var debuffPool = new List<Func<Task>>
        {
            () => PowerCmd.Apply<WeakPower>(choiceContext, target, stacks, Owner.Creature, this),
            () => PowerCmd.Apply<VulnerablePower>(choiceContext, target, stacks, Owner.Creature, this),
            () => PowerCmd.Apply<PoisonPower>(choiceContext, target, stacks, Owner.Creature, this),
            () => PowerCmd.Apply<FenShaoPower>(choiceContext, target, stacks, Owner.Creature, this),
            () => PowerCmd.Apply<JianHenPower>(choiceContext, target, stacks, Owner.Creature, this)
        };

        var rng = Owner.PlayerRng.NonCombatGeneration;
        var picks = Math.Min(count, debuffPool.Count);
        for (var i = 0; i < picks; i++)
        {
            var idx = rng.NextInt(debuffPool.Count);
            var applyDebuff = debuffPool[idx];
            debuffPool.RemoveAt(idx);
            await applyDebuff();
        }

        await PowerCmd.Apply<BianHuaDaoDaoHenPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BianHuaDaoDaoHenPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["DebuffTypes"].UpgradeValueBy(1m);
        DynamicVars["DebuffStacks"].UpgradeValueBy(1m);
    }
}

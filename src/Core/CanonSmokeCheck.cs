#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using BianYiGu = GZR_KZB.Cards.BianYiGu;
using Strike = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;

namespace GZR_KZB.Core;

// Disposable test combat, using paid plays and the real hooks of the selected parent.
internal sealed class CanonSmokeCheck(Player player, CombatState combat)
{
    private readonly ThrowingPlayerChoiceContext _context = new();
    private Creature Me => player.Creature;
    private Creature Enemy => combat.Enemies.Single();
    private CardPile Hand => PileType.Hand.GetPile(player);
    private int Energy => player.PlayerCombatState!.Energy;
    private int Stacks<T>() where T : PowerModel => Me.GetPower<T>()?.Amount ?? 0;

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private async Task<T> Put<T>(PileType pile = PileType.Hand) where T : CardModel
    {
        var card = combat.CreateCard<T>(player);
        await CardPileCmd.Add(card, pile, skipVisuals: true);
        Check(card.Pile?.Type == pile, "Missing test card " + card.Id);
        return card;
    }

    private async Task<T> Play<T>(T? card = null) where T : CardModel
    {
        card ??= await Put<T>();
        if (card.Pile != Hand) await CardPileCmd.Add(card, Hand, skipVisuals: true);
        var target = card.TargetType == TargetType.AnyEnemy ? Enemy : null;
        Check(card.Pile == Hand && card.CanPlayTargeting(target), $"Cannot play {card.Id} at {Energy} energy");
        var (energy, stars) = await card.SpendResources();
        var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        await card.OnPlayWrapper(_context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(3));
        Check(card.Pile?.Type != PileType.Play, "Stalled " + card.Id);
        return card;
    }

    private async Task Reset(int draw = 0)
    {
        var state = player.PlayerCombatState!;
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
        foreach (var creature in new[] { Me, Enemy })
        {
            foreach (var power in creature.Powers.ToArray())
                if (creature.Powers.Contains(power)) await PowerCmd.Remove(power);
            if (creature.Block > 0) await CreatureCmd.LoseBlock(_context, creature, creature.Block, null);
            if (creature.CurrentHp < creature.MaxHp) await CreatureCmd.SetCurrentHp(creature, creature.MaxHp);
        }
        state.ResetEnergy();
        for (int i = 0; i < draw; i++) await Put<Strike>(PileType.Draw);
    }

    internal async Task Run()
    {
        await Reactions();
        await Time();
        await Resources();
        await LuckAndRules();
    }

    private async Task Reactions()
    {
        // Kai also ships a BianYiGu. The named core is still the expansion's
        // upgraded copy, not any upgraded card with the same translated title.
        var core = ModelDb.Relic<Recipes.RecipeHuLunLanBaoBian>().Ingredients[0];
        var parentMutation = ParentMod.FindType("Cards.BianYiGu");
        foreach (var model in ModelDb.AllCards.Where(c => c is BianYiGu || c.GetType() == parentMutation))
        {
            var plus = model.ToMutable();
            plus.UpgradeInternal(silent: true);
            plus.FinalizeUpgradeInternal();
            Check(!core.Matches(model) && core.Matches(plus) == (model is BianYiGu), "Wrong mutation recipe core: " + model.Id);
        }
        await Reset();
        await Play<JiaoLeiTuDouGu>();
        await Play<BianYiGu>();
        var hp = Enemy.CurrentHp;
        Check(Stacks<ThunderMinePower>() == 11 && Enemy.GetPower<MutationBitePower>()?.Amount == 18,
            "Two different triggers expected");
        await CreatureCmd.Damage(_context, Me, 1, ValueProp.Unpowered, Enemy);
        Check(Enemy.CurrentHp == hp, "Indirect damage detonated the mine");
        await DamageCmd.Attack(2).FromMonster(Enemy.Monster!).WithHitCount(3).Execute(_context);
        Check(Me.CurrentHp == Me.MaxHp && hp - Enemy.CurrentHp == 29 && !Me.HasPower<ThunderMinePower>() &&
            !Enemy.HasPower<MutationBitePower>(), $"One mine + one bite expected, actual {hp - Enemy.CurrentHp}");
        await DamageCmd.Attack(1).FromMonster(Enemy.Monster!).Execute(_context);
        Check(hp - Enemy.CurrentHp == 29, "A reaction fired twice");
        await Reset();
        await PowerCmd.Apply<ArtifactPower>(_context, Enemy, 1, Enemy, null);
        await Play<BianYiGu>();
        Check(!Enemy.HasPower<MutationBitePower>() && Stacks<BianHuaDaoDaoHenPower>() == 2, "Artifact or transformation marks");
        await Reset();
        await Play<BuGuaGuiBei>();
        Check(Me.Block == 21 && Stacks<BianHuaDaoDaoHenPower>() == 2, "Unpaired shell must not convert");
        GD.Print("[CombatCheck] canon: indirect, blocked multi-hit, single detonation, mutation, Artifact and shell passed");
    }

    private async Task Time()
    {
        await Reset();
        var year = await Play<NianGu>();
        int Shadows() => Hand.Cards.OfType<SuiYingToken>().Count();
        Check(Shadows() == 2 && year.DynamicVars["Count"].IntValue == 1, "Initial yield");
        await Play(year);
        Check(Shadows() == 3 && year.DynamicVars["Count"].IntValue == 1, "Depletion floor");
        await Play<NianGuXuToken>();
        Check(Shadows() == 4 && year.DynamicVars["Count"].IntValue == 2, "Phantom did not replenish discarded Year Gu");
        await Play(year);
        Check(Shadows() == 6 && ModelDb.Card<NianGu>().DynamicVars["Count"].IntValue == 2, "Year yield leaked to canonical card");

        foreach (var paired in new[] { false, true })
        {
            await Reset(2);
            await CreatureCmd.SetCurrentHp(Me, Me.MaxHp - 4);
            var anchor = await Put<ZhouMaoXianGu>();
            var initial = anchor.GetDescriptionForPile(PileType.Hand);
            await Play(anchor);
            Check(anchor.Pile?.Type == PileType.Discard && Me.Block == 6 && Hand.IsEmpty,
                "First Anchor must only record HP, block and discard");
            await CreatureCmd.SetCurrentHp(Me, Me.MaxHp - 15);
            if (paired) await Put<Gu.RenRuGu>();
            await CardPileCmd.Add(anchor, Hand, skipVisuals: true);
            var marked = anchor.GetDescriptionForPile(PileType.Hand);
            Check(!initial.Contains('{') && !marked.Contains('{') && initial != marked && marked.Contains((Me.MaxHp - 4).ToString()),
                $"Anchor text before/after: {initial} / {marked}");
            await Play(anchor);
            Check(Me.CurrentHp == Me.MaxHp - (paired ? 4 : 15) && anchor.Pile?.Type == PileType.Exhaust &&
                Me.Block == 20 && Hand.Cards.OfType<Strike>().Count() == 2, "Second Anchor: HP, block, draw or exhaust");
        }

        foreach (var replays in new[] { 1, 2 })
        {
            await Reset(2 * replays);
            var anchor = await Put<ZhouMaoXianGu>();
            if (replays == 2)
            {
                anchor.UpgradeInternal(silent: true);
                anchor.FinalizeUpgradeInternal();
            }
            anchor.BaseReplayCount = replays;
            await Play(anchor);
            var exhausts = CombatManager.Instance.History.Entries.OfType<CardExhaustedEntry>().Count(e => e.Card == anchor);
            GD.Print($"[Anchor] replays={replays} block={Me.Block} draw={Hand.Cards.Count} pile={anchor.Pile?.Type} exhausts={exhausts}");
            Check(Me.Block == 6 + replays * (anchor.IsUpgraded ? 20 : 14) && Hand.Cards.Count == 2 * replays &&
                anchor.Pile?.Type == PileType.Exhaust && exhausts == 1, $"Anchor replay x{replays} ended in {anchor.Pile?.Type}, exhausts={exhausts}");
        }

        await Reset(2);
        var source = await Put<ZhouMaoXianGu>();
        var copy = ExhaustingCopy.Create(source);
        await Play(copy);
        Check(copy.Pile?.Type == PileType.Exhaust && Me.Block == 6, "Explicit Exhaust on a fresh Anchor copy");
        await Play(source);
        Check(source.Pile?.Type == PileType.Discard && Me.Block == 12, "Copy shared its mark with the original");

        await Reset(3);
        var backlash = await PowerCmd.Apply<HouHuanSelfDelayPower>(_context, Me, 2, Me, null);
        await Put<NianGuXuToken>();
        await Play<YueGu>();
        Check(backlash!.Amount == 4, "Paired Month did not slow Backlash");
        await Play<JiangRuGu>();
        var watch = await Play<SanGengGu>();
        Check(Me.CurrentHp == Me.MaxHp - 3 && Me.Block == 18 && Stacks<EnergyNextTurnPower>() == 1 &&
            backlash.Amount == 2 && Enemy.GetPower<YueShiDelayPower>()?.Amount == 2 && watch.Pile?.Type == PileType.Exhaust,
            "Third Watch must advance personal timers only, cost HP and exhaust");

        await Reset(6);
        await Play<JiangRuGu>();
        await Play<XiaGu>();
        Check(Me.Block == 28 && Enemy.CurrentHp == Enemy.MaxHp, "Summer must boost River Flow before advancing it");
        await Play<QiuGu>();
        Check(Enemy.CurrentHp == Enemy.MaxHp && Hand.Cards.Count == 3, "Autumn baseline draw without direct damage");
        await Reset(6);
        await Play<ShunBuZhuan>();
        Check(Enemy.GetPower<StrengthPower>()?.Amount == -6, "Freeze strength penalty");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check((Enemy.GetPower<StrengthPower>()?.Amount ?? 0) == 0, "Freeze permanently lowered Strength");
        GD.Print("[CombatCheck] canon: Year 2/1/2, Anchor both ways, Month, personal time, seasons and temporary freeze passed");
    }

    private async Task Resources()
    {
        await Reset(5);
        await Play<ShiQiaoGu>();
        Check(Energy == 4, "Stone failed to release energy first");
        await PlayerCmd.GainEnergy(2, player);
        Check(Energy == 4, "Stone failed to seal energy gains");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(Energy == 3 && !Me.HasPower<NoEnergyGainPower>(), "Stone lock persisted");
        await Reset(4);
        await Play<JiuNangHuaGu>();
        Check(Stacks<VigorPower>() == 8 && Enemy.CurrentHp == Enemy.MaxHp && Hand.Cards.Count == 1, "Flower should only supply");
        await Play<SiWeiJiuChong>();
        await Play<JiuYanJiuChong>();
        Check(Stacks<EnergyNextTurnPower>() == 1 && Stacks<AftertastePower>() == 1 &&
            Stacks<StrengthPower>() == 0 && Stacks<VigorPower>() == 8 && Hand.Cards.Count == 3,
            "Four Flavors banks Energy; Nine Eyes installs Aftertaste without consuming existing Vigor");
        await Reset();
        await Put<MuBenGu>();
        await Play<DiLiGu>();
        Check(Stacks<HuiChunPower>() == 1 && Stacks<JiTuPower>() == 5, "Earth failed to support Wood");
        await Reset();
        await Play<TongPiGu>();
        Check(Stacks<DexterityPower>() == 1 && PileType.Exhaust.GetPile(player).Cards.OfType<TongPiGu>().Any(), "Copper skin");
        await PowerCmd.Apply<StrengthPower>(_context, Me, 1, Me, null);
        await Play<JinLongGu>();
        Check(Enemy.MaxHp - Enemy.CurrentHp == 22, "Golden Dragon must hit once");
        await Reset();
        await CreatureCmd.GainBlock(Enemy, 5, ValueProp.Unpowered, null);
        var support = await Put<DuBoGu>(PileType.Draw);
        await Play<DaDaoXianGu>();
        Check(Enemy.Block == 0 && Me.Block == 5 && Enemy.CurrentHp == Enemy.MaxHp && support.Pile == Hand, "Theft overdraw or wrong tutor");
        GD.Print("[CombatCheck] canon: sealed energy, replenishment, fertile soil, armor, single charge and real theft passed");
    }

    private async Task LuckAndRules()
    {
        await Reset();
        var first = await Put<Strike>(PileType.Draw);
        var second = await Put<Strike>(PileType.Draw);
        var inspect = await Put<ChaYunGu>();
        inspect.DynamicVars["Chance"].BaseValue = 0;
        var selector = new TestCardSelector();
        selector.PrepareToSelect(new[] { 1 });
        using (CardSelectorStack.SetTestSelector(selector)) await Play(inspect);
        Check(first.Pile?.Type == PileType.Draw && second.Pile == Hand, "Inspect Luck choice");
        await PowerCmd.Apply<VulnerablePower>(_context, Enemy, 2, Me, null);
        await Play<ZhaoZaiGu>();
        Check(Stacks<VulnerablePower>() == 1 && Enemy.GetPower<VulnerablePower>()?.Amount == 1, "Disaster transfer");
        await Reset(3);
        await Play<LianYunGu>();
        var lucky = await Put<ChaYunGu>();
        lucky.DynamicVars["Chance"].BaseValue = 100;
        await Play(lucky);
        Check(Hand.Cards.Count == 2 && Me.Block == 2 && Enemy.Block == 2, "Linked good fortune");
        var hp = Enemy.CurrentHp;
        await DamageCmd.Attack(20).FromMonster(Enemy.Monster!).Execute(_context);
        Check(hp - Enemy.CurrentHp == 4, "Linked damage should cap at six before two Block");
        await Play<DuanYunGu>();
        Check(!Me.HasPower<LinkedLuckPower>(), "Link remained after Sever Luck");
        await Reset(1);
        var a = await Put<TieShouGu>(PileType.Draw);
        var b = await Put<JinZhenGu>(PileType.Draw);
        var square = await Put<JuGu>();
        await Play<GuiGu>();
        Check(a.Pile == Hand && Hand.Cards.Count == 3, "Compass did not capture and draw");
        await Play(square);
        Check(b.Pile == Hand, "Square did not pair with discarded Compass");
        await Reset();
        var material = await Put<TieShouGu>(PileType.Discard);
        await Play<BaiChongJian>();
        Check(material.Pile?.Type == PileType.Draw && Stacks<EnergyNextTurnPower>() == 0, "Cocoon invented energy");
        var untouched = await Put<Strike>();
        var chosen = await Put<JinZhenGu>();
        selector.PrepareToSelect(new[] { 1 });
        using (CardSelectorStack.SetTestSelector(selector)) await Play<HuangJinSheLiGu>();
        Check(!untouched.IsUpgraded && chosen.IsUpgraded && Stacks<StrengthPower>() == 2, "Gold relic upgrade");
        GD.Print("[CombatCheck] canon: both inspect outcomes, calamity, shared fortune, severing, capture, cocoon and relic passed");
    }
}
#endif

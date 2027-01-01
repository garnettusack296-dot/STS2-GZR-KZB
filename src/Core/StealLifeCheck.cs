#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class StealLifeCheck
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Steal Life: " + message);
    }

    private static async Task Use(Player player, CardModel card)
    {
        var state = player.PlayerCombatState!;
        if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        if (state.Energy < 3) await PlayerCmd.GainEnergy(3, player);
        Check(card.Pile == state.Hand && card.CanPlayTargeting(null), "unplayable " + card.Id);
        var (energy, stars) = await card.SpendResources();
        Check(energy == 3, "expected 3 energy");
        var payment = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        await card.OnPlayWrapper(new ThrowingPlayerChoiceContext(), null, false, payment, true).WaitAsync(TimeSpan.FromSeconds(5));
    }

    internal static async Task Run(Player player, RunState run)
    {
        Check(TheftSpoils.Ready && CrimsonReturn.Reach(0) == 0 && CrimsonReturn.Reach(.4f) == 1 &&
            CrimsonReturn.Reach(.8f) < .8f && Math.Abs(CrimsonReturn.Reach(1)) < .001f, "hooks or returning wave");
        var original = run.CreateCard<TouShengXianGu>(player);
        await CardPileCmd.Add(original, PileType.Deck, skipVisuals: true);
        Check(original.Pile == player.Deck && original.Rank == 8, "missing original");
        TouShengXianGu Active() => player.PlayerCombatState!.AllCards.OfType<TouShengXianGu>().Single(c => c.DeckVersion == original);
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var a = combat.Enemies.Single();
        var b = await CreatureCmd.Add<BigDummy>(combat);
        await CreatureCmd.SetCurrentHp(b, 80);
        await CreatureCmd.GainBlock(a, 32, ValueProp.Unpowered, null);
        var ceiling = a.MaxHp;
        var mine = player.Creature.MaxHp;
        var first = Active();
        await Use(player, first);
        Check(a.MaxHp == ceiling - 25 && a.CurrentHp == a.MaxHp && a.Block == 32 && b.MaxHp == ceiling - 25 &&
            b.CurrentHp == 55 && player.Creature.MaxHp == mine + 25, "drain, partial HP or multi-target scaling");
        Check(first.Remaining == 2 && original.Remaining == 2 && CardModel.FromSerializable(original.ToSerializable())
            is TouShengXianGu { Remaining: 2 }, "saved life count");
        CardCmd.Upgrade(original);
        var next = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var second = Active();
        Check(second.Remaining == 2 && second.Keywords.Contains(CardKeyword.Retain), "upgrade or new room reset");
        second.BaseReplayCount = 3;
        var enemy = next.Enemies.Single();
        int old = enemy.CurrentHp;
        await Use(player, second);
        Check(original.Pile == null && second.Pile == null && !player.Deck.Cards.Contains(original) &&
            player.Creature.MaxHp == mine + 75 && enemy.CurrentHp == old - 50,
            $"third use removal: original={original.Pile?.Type} second={second.Pile?.Type} hp={player.Creature.MaxHp - mine}");
        GD.Print("[CombatCheck] Steal Life: two targets, 25 once, save, replay and permanent third use passed");
        await Spoils(player, run);
    }

    private static async Task Spoils(Player player, RunState run)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
        var room = (CombatRoom)run.CurrentRoom!;
        var victim = combat.Enemies.Single();
        var source = combat.CreateCard<WuXiangShou>(player);
        await CardPileCmd.Add(source, PileType.Hand, skipVisuals: true);
        var rolls = new Queue<int>([4, 0, 5, 0, 1, 4, 2]);
        var deck = player.Deck.Cards.ToArray();
        var relics = player.Relics.ToArray();
        var potions = player.Potions.ToArray();
        TheftSpoils.TestRoll = max => rolls.Dequeue();
        try
        {
            await CreatureCmd.GainBlock(victim, 1, ValueProp.Unpowered, null);
            source.UpdateDynamicVarPreview(CardPreviewMode.Normal, victim, source.DynamicVars);
            await CreatureCmd.Damage(ctx, victim, 1, ValueProp.Unpowered, player.Creature);
            Check(rolls.Count == 7, "preview or non-card rolled");
            await CreatureCmd.GainBlock(victim, 4, ValueProp.Unpowered, null);
            await source.OnPlayWrapper(ctx, victim, false, default, true);
            Check(rolls.Count == 4 && victim.Block == 0, "blocked hit, repeated hit, 5% boundary");
            await CreatureCmd.Damage(ctx, victim, 2, ValueProp.Unpowered, source, null);
            Check(!room.ExtraRewards.ContainsKey(player) && player.Deck.Cards.SequenceEqual(deck) &&
                  player.Relics.SequenceEqual(relics) && player.Potions.SequenceEqual(potions), "issued loot before victory");
            await CreatureCmd.Damage(ctx, victim, victim.CurrentHp, ValueProp.Unpowered, source, null);
            await CombatManager.Instance.CheckWinCondition();
        }
        finally { TheftSpoils.TestRoll = null; }
        Check(rolls.Count == 0 && room.ExtraRewards.TryGetValue(player, out var loot) &&
              loot is [PotionReward, CardReward, RelicReward],
              $"victory/kill: rolls left {rolls.Count}, awarded {room.ExtraRewards.GetValueOrDefault(player)?.Count}, alive={victim.IsAlive}");
        var offer = new RewardsSet(player).WithRewardsFromRoom(room);
        Check(offer.Rewards.TakeLast(3).SequenceEqual(room.ExtraRewards[player]), "not appended to room rewards");
        foreach (var reward in room.ExtraRewards[player])
        {
            var copy = Reward.FromSerializable(reward.ToSerializable(), player);
            Check(copy.Player == player && copy.GetType() == reward.GetType(), "invalid saved reward");
            copy.Populate();
            Check(copy.IsPopulated && (copy is not CardReward cards || cards.Cards.Any()), "empty reward");
        }
        GD.Print("[CombatCheck] Theft: 4/100 success, 5/100 miss, block, lethal, victory-only potion/card/relic and save passed");
    }

    internal static async Task Duke(Player player, RunState run)
    {
        var combat = await CombatSmokeCheck.EnterEncounter<Parent.Encounters.LongGongEncounter>(run);
        var duke = combat.Enemies.Single(e => e.Monster is Parent.Monsters.LongGong);
        var spell = combat.CreateCard<TouShengXianGu>(player);
        await Use(player, spell);
        await CombatManager.Instance.CheckWinCondition();
        Check(duke.IsDead && !CombatManager.Instance.IsInProgress, "first-phase Duke revived or wall remained");
        GD.Print("[CombatCheck] Steal Life encounter exception passed");
    }
}
#endif

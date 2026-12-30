#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static class BorrowedTurnCheck
{
    internal static async Task Run(Player player, CombatState combat, RunState run)
    {
        var manager = CombatManager.Instance;
        var state = player.PlayerCombatState!;
        var owner = player.Creature;
        var deck = player.Deck.Cards.ToArray();
        var round = combat.RoundNumber;
        var turn = state.TurnNumber;
        var timeout = TimeSpan.FromSeconds(5);
        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException($"Borrowed turn: {message}; round={combat.RoundNumber}, " +
                $"turn={state.TurnNumber}, side={combat.CurrentSide}, energy={state.Energy}");
        }

        Check(run.Players.Single() == player && state.Energy == 3, "expected fresh solo encounter");
        // The offline singleplayer service treats any ready player as the entire party.
        // Exercise ownership and non-participant hooks separately, not a fake network barrier.
        var other = Player.CreateForNewRun<FangYuanCharacter>(player.UnlockState, player.NetId + 1);
        var ctx = new ThrowingPlayerChoiceContext();
        var instant = await PowerCmd.Apply<GuangYinBenMingPower>(ctx, owner, 1, owner, null);
        var shield = await PowerCmd.Apply<JiangLiuDelayPower>(ctx, owner, 4, owner, null);
        var mark = await PowerCmd.Apply<KeHenDelayPower>(ctx, combat.Enemies.First(), 4, owner, null);
        await instant!.AfterSideTurnStart(CombatSide.Player, [other.Creature], combat);
        await shield!.AfterSideTurnStart(CombatSide.Player, [other.Creature], combat);
        await mark!.AfterSideTurnStart(CombatSide.Player, [other.Creature], combat);
        Check(!state.Hand.Cards.OfType<ShunXiToken>().Any() && shield.Amount == 4 && mark.Amount == 4,
            "another player's turn advanced our hand or timers");

        async Task PlayForTurn(TouDeGuangYin card, int cost)
        {
            // EndTurn waits for player-driven actions to drain. A direct OnPlayWrapper
            // can race the turn switch and skip YiHou's AfterCardPlayed callback.
            var started = new TaskCompletionSource<CombatSide>(TaskCreationOptions.RunContinuationsAsynchronously);
            var before = state.TurnNumber;
            var energy = state.Energy;
            var ended = 0;
            var correctOwner = false;
            void OnEnd(Player who, bool canBackOut)
            {
                ended++;
                correctOwner = who == player && !canBackOut && state.Energy == energy - cost &&
                    owner.GetPower<ExtraTurnPower>() is { Amount: 1 } power &&
                    power.ShouldTakeExtraTurn(player) && !power.ShouldTakeExtraTurn(other);
            }
            void OnStart(CombatState next)
            {
                if (next == combat) started.TrySetResult(next.CurrentSide);
            }
            manager.PlayerEndedTurn += OnEnd;
            manager.TurnStarted += OnStart;
            try
            {
                Check(card.Pile == state.Hand && card.EnergyCost.GetResolved() == cost && card.TryManualPlay(null),
                    $"cannot play for {cost}");
                Check(await started.Task.WaitAsync(timeout) == CombatSide.Player && ended == 1 && correctOwner,
                    "wrong cost, end signal, owner, or enemy acted before the extra turn");
            }
            finally
            {
                manager.PlayerEndedTurn -= OnEnd;
                manager.TurnStarted -= OnStart;
            }
            Check(combat.RoundNumber == round && state.TurnNumber == before + 1 && state.Energy == 3 &&
                manager.PlayersTakingExtraTurn.SequenceEqual([player]) && !manager.IsPlayerReadyToEndTurn(player) &&
                !owner.HasPower<ExtraTurnPower>() && card.Pile == state.ExhaustPile && state.PlayPile.IsEmpty,
                "expected one playable extra turn and exhausted card");
            Check(state.Hand.Cards.OfType<ShunXiToken>().Count() == 1 && shield.Amount == 4 - (state.TurnNumber - turn) &&
                mark.Amount == shield.Amount, "extra turn did not deal and advance both timers exactly once");
        }

        var later = combat.CreateCard<YiHouXianGu>(player);
        later.UpgradeInternal(silent: true);
        later.FinalizeUpgradeInternal();
        var original = combat.CreateCard<TouDeGuangYin>(player);
        Check(original.Type == CardType.Skill && original.TargetType == TargetType.Self && !original.IsUpgradable &&
            original.Tags.Contains(GuZhenRenTags.ZhouDao) && original.Keywords.Contains(CardKeyword.Ethereal) &&
            original.Keywords.Contains(CardKeyword.Exhaust), "printed card properties");
        await CardPileCmd.Add(later, PileType.Hand, skipVisuals: true);
        await CardPileCmd.Add(original, PileType.Hand, skipVisuals: true);
        Check(later.TryManualPlay(null), "cannot play upgraded Later");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions().WaitAsync(timeout);
        Check(owner.HasPower<YiHouRepeatPower>() && state.Energy == 3, "Later+ not armed for free");
        await PlayForTurn(original, 3);
        var copy = state.Hand.Cards.OfType<TouDeGuangYin>().Single();
        Check(copy.CloneOf == original && !owner.HasPower<YiHouRepeatPower>(), "missing Later copy or lingering repeat");
        await PlayForTurn(copy, 0);

        var unused = combat.CreateCard<TouDeGuangYin>(player);
        await CardPileCmd.Add(unused, PileType.Hand, skipVisuals: true);
        Check(unused.Pile == state.Hand, "unused card was not in hand");
        await CombatSmokeCheck.NextPlayerTurn(player, combat);
        Check(unused.Pile == state.ExhaustPile && combat.RoundNumber == round + 1 && state.TurnNumber == turn + 3 &&
            manager.PlayersTakingExtraTurn.Count == 0 && player.Deck.Cards.SequenceEqual(deck),
            "Ethereal, ordinary round recovery, or deck isolation");
        GD.Print("[CombatCheck] Borrowed turn: 3 + Later+ copy for 0, two personal turns, timers, Ethereal, normal round; non-participant hooks only, not networked");
    }
}
#endif

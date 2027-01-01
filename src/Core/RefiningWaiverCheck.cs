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
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Core;

internal static class RefiningWaiverCheck
{
    internal static async Task Run(Player player, RunState run, string path = "refine")
    {
        var aperture = path switch
        {
            "qi" => ModelDb.Relic<Parent.Relics.KongQiao5>().ToMutable(),
            "metal" or "roots" => ModelDb.Relic<Parent.Relics.KongQiao4>().ToMutable(),
            _ => ModelDb.Relic<Parent.Relics.KongQiao2>().ToMutable()
        };
        player.AddRelicInternal(aperture, silent: true);
        try
        {
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var state = player.PlayerCombatState!;
            var context = new ThrowingPlayerChoiceContext();
            await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals: true);
            state.ResetEnergy();

            async Task Play(GuZhenRenCardTemplate card, int printed, int expected, int rank = 1)
            {
                if (card.Pile != state.Hand) await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
                var target = card.TargetType == TargetType.AnyEnemy ? combat.Enemies.Single() : null;
                if (card.Rank != rank || card.EnergyCost.Canonical != printed || card.Pile != state.Hand || !card.CanPlayTargeting(target))
                    throw new InvalidOperationException($"Waiver: invalid fixture {card.Id}, rank={card.Rank}, cost={card.EnergyCost.Canonical}");
                var before = state.Energy;
                var (energy, stars) = await card.SpendResources();
                if (energy != expected || state.Energy != before - expected)
                    throw new InvalidOperationException($"Refining waiver: {card.Id} paid {energy}, expected {expected}; energy {before} -> {state.Energy}");
                var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
                await card.OnPlayWrapper(context, target, false, paid, skipCardPileVisuals: true).WaitAsync(TimeSpan.FromSeconds(4));
            }

            // Add each Moonlight only after the previous play so neither an upgrade nor a cached preview can help.
            if (path == "metal")
            {
                await Play(combat.CreateCard<TongPiGu>(player), 0, 0, rank: 3);
                await Play(state.Hand.Cards.OfType<ArmorBladeToken>().Single(), 0, 0, rank: 0);
            }
            else if (path == "human")
            {
                await Play(combat.CreateCard<XiWangGu>(player), 0, 0);
                await Play(combat.CreateCard<StartRelic>(player), 0, 0);
                await Play(combat.CreateCard<QingTongSheLiGu>(player), 0, 0);
            }
            else if (path == "qi")
            {
                await Play(combat.CreateCard<XiaoJiaZiQiGu>(player), 0, 0);
                await Play(combat.CreateCard<YingQiGu>(player), 0, 0, rank: 3);
                var held = combat.CreateCard<StartStoneSkin>(player);
                await CardPileCmd.Add(held, PileType.Draw, skipVisuals: true);
                await QiSea.Swallow(context, player, [held]);
                await Play(combat.CreateCard<YangMeiTuQiGu>(player), 0, 0, rank: 4);
            }
            else if (path == "light")
            {
                await Play(combat.CreateCard<GuangYuanGu>(player), 0, 0);
                await Play(combat.CreateCard<HongDun>(player), 0, 0, rank: 0);
                // The rank-two aperture pays for Stone Skin before Rainbow Step.
                await Play(combat.CreateCard<StartStoneSkin>(player), 1, 0);
                if (!player.Creature.HasPower<Powers.RainbowStepPower>())
                    throw new InvalidOperationException("Already-free skill consumed Rainbow Step");
                await Play(combat.CreateCard<StartPrism>(player), 1, 0, rank: 0);
                await Play(combat.CreateCard<StartPrism>(player), 1, 1, rank: 0);
                GD.Print("[CombatCheck] Light: rank 2, Source + Step + Skin + two Prisms paid 0/0/0/0/1");
                return;
            }
            else if (path == "taste")
            {
                await Play(combat.CreateCard<QiXiangJiuChong>(player), 0, 0);
                await Play(state.Hand.Cards.OfType<PinChang>().Single(), 0, 0, rank: 0);
                await Play(combat.CreateCard<StartBrew>(player), 0, 0);
                await Play(combat.CreateCard<JiuChong>(player), 0, 0);
                await Play(combat.CreateCard<ChaGu>(player), 0, 0);
            }
            else if (path == "roots")
            {
                await Play(combat.CreateCard<TianYuanBaoHuangLian>(player), 0, 0);
                await Play(combat.CreateCard<DiZangHuaGu>(player), 0, 0, rank: 2);
                await Play(combat.CreateCard<DouShuaiHua>(player), 0, 0, rank: 3);
            }
            else if (path == "luck")
            {
                await Play(combat.CreateCard<HongYunGu>(player), 0, 0);
                await Play(combat.CreateCard<StartFortune>(player), 0, 0);
            }
            else if (path == "bone")
            {
                await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(player), PileType.Draw, skipVisuals: true);
                await CardPileCmd.Add(combat.CreateCard<StartStoneSkin>(player), PileType.Draw, skipVisuals: true);
                await Play(combat.CreateCard<GuZhuGu>(player), 0, 0);
                await Play(combat.CreateCard<StartBamboo>(player), 0, 0);
            }
            else if (path == "earth")
            {
                await Play(combat.CreateCard<DiLiGu>(player), 0, 0);
                await Play(combat.CreateCard<ShaKengGu>(player), 0, 0);
                await Play(combat.CreateCard<StartPit>(player), 0, 0);
            }
            else if (path == "refine")
            {
                await Play(combat.CreateCard<ShengLianGu>(player), 0, 0);
                await Play(combat.CreateCard<WenLuGu>(player), 0, 0);
            }
            else throw new ArgumentException("Unknown waiver test: " + path, nameof(path));
            await Play(combat.CreateCard<Gu.YueGuangGu>(player), 1, 0);
            await Play(combat.CreateCard<Gu.YueGuangGu>(player), 1, 1);
            GD.Print(path switch
            {
                "metal" => "[CombatCheck] Metal waiver: rank 4, Copper + Blade + two Moonlights paid 0/0/0/1",
                "roots" => "[CombatCheck] Wood waiver: rank 4, Lotus + two Flowers + two Moonlights paid 0/0/0/0/1",
                "taste" => "[CombatCheck] Food waiver: five free cards + two Moonlights paid 0/0/0/0/0/0/1",
                "human" => "[CombatCheck] Human waiver: Hope + Primer + Copper + two Moonlights paid 0/0/0/0/1",
                "qi" => "[CombatCheck] Qi waiver: rank 5, Vital + Hard Qi + Exhale + two Moonlights paid 0/0/0/0/1",
                "luck" => "[CombatCheck] Luck waiver: rank 2, Fortune + Guide + two Moonlights paid 0/0/0/1",
                "bone" => "[CombatCheck] Bone waiver: rank 2, both Bamboo cards + two Moonlights paid 0/0/0/1",
                "earth" => "[CombatCheck] Earth waiver: rank 2, Vital + Pit + Shallow Pit + two Moonlights paid 0/0/0/0/1",
                _ => "[CombatCheck] Refining waiver: rank 2, Vital + Warm Furnace + two Moonlights paid 0/0/0/1"
            });
        }
        finally { player.RemoveRelicInternal(aperture, silent: true); }
    }
}
#endif

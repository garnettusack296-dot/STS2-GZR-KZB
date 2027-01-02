#if COMBAT_CHECK
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

namespace GZR_KZB.Core;

internal static class PeerPreviewCheck
{
    internal static async Task Run()
    {
        var host = await Simulate(1, 0);
        var client = await Simulate(2, 4);
        if (host != client) throw new InvalidOperationException("Different peer state after local previews");
        GD.Print("[PeerPreview] 0 vs 4 previews: same first play, shield uses, HP, RNG and combat state");
    }

    private static async Task<string> Simulate(ulong viewer, int previews)
    {
        var a = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
        var b = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 2);
        var run = RunState.CreateForTest([a, b], [ModelDb.Act<Overgrowth>()], seed: "PREVIEW-PAIR");
        LocalContext.NetId = viewer;
        var manager = RunManager.Instance;
        manager.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        try
        {
            LocalContext.NetId = viewer;
            var combat = await CombatSmokeCheck.EnterEncounter<MockMonsterEncounter>(run);
            var enemy = combat.Enemies.Single();
            var ctx = new ThrowingPlayerChoiceContext();
            var body = b.Creature;
            var shield = await RelicCmd.Obtain<Parent.Relics.FeiGuDunGu>(b);
            var power = await PowerCmd.Apply<GuoDeQuPower>(ctx, enemy, 1, body, null);
            var card = combat.CreateCard<ShiBaiGu>(b);
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
            var ally = combat.CreateCard<ShiBaiGu>(a);
            int hp = body.CurrentHp;
            var before = OpeningDeckCheck.StreamState(run);
            void Check(bool ok, string stage)
            {
                if (!ok) throw new InvalidOperationException($"Peer preview {stage}, previews={previews}, shield={shield.Counter}, hp={body.CurrentHp}/{hp}");
            }
            Check(power != null && Hook.ModifyCardPlayCount(combat, ally, 1, null, out _) == 1, "ally");
            for (int i = 0; i < previews; i++)
            {
                Check(Hook.ModifyCardPlayCount(combat, card, 1, null, out _) == 0, "preview consumed Guo De Qu");
                Check(shield.ModifyHpLostAfterOstyLate(body, 7, ValueProp.Move, enemy, null, DamagePreviewTiming.None) == 0 &&
                    shield.Counter == 3, "shield prediction consumed a use");
            }
            await card.OnPlayWrapper(ctx, null, false, default, true);
            Check(body.CurrentHp == hp && OpeningDeckCheck.StreamState(run) == before &&
                Hook.ModifyCardPlayCount(combat, card, 1, null, out _) == 1, "nullification or RNG");
            await CreatureCmd.Damage(ctx, body, 1, ValueProp.Unblockable | ValueProp.Unpowered, body);
            hp--;
            Check(body.CurrentHp == hp && shield.Counter == 3, "unblockable");
            for (int remaining = 2; remaining >= 0; remaining--)
            {
                await CreatureCmd.Damage(ctx, body, 7, ValueProp.Move, enemy);
                Check(shield.Counter == remaining && hp == body.CurrentHp, "one charge per hit");
            }
            await CreatureCmd.Damage(ctx, body, 7, ValueProp.Move, enemy);
            Check(shield.Counter == 0 && body.CurrentHp == hp - 7, "fourth hit");
            return PartyWireCheck.Snapshot(run);
        }
        finally { manager.CleanUp(); }
    }
}
#endif

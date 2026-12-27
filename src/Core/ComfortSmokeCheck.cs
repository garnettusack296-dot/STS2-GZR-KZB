#if COMBAT_CHECK
using Godot;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using GZR_KZB.Shazhao;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Encounters.Mocks;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace GZR_KZB.Core;

// Independent seeded reward rolls and paid hands. This is not an estimate of win rate.
internal sealed class ComfortSmokeCheck(Player player, CombatState combat)
{
    private readonly ThrowingPlayerChoiceContext _context = new();
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Comfort: " + label);
    }

    private static void Offers()
    {
        const int seeds = 64;
        int noCleanse = 0, noHowl = 0, noSupply = 0, firstThree = 0, duplicates = 0, noTraining = 0, earlyTraining = 0;
        for (var seed = 0; seed < seeds; seed++)
        {
            var p = Player.CreateForNewRun<FangYuanCharacter>(UnlockState.all, 1);
            var run = RunState.CreateForTest([p], [ModelDb.Act<Overgrowth>()], seed: $"SOUL-{seed:D3}");
            p.Deck.AddInternal(run.CreateCard(ModelDb.Card<HunGu>(), p), silent: true);
            if (seed == 0) GD.Print("[Comfort] start=" + string.Join(',', p.Deck.Cards.GroupBy(c => c.GetType().Name).Select(g => $"{g.Key}x{g.Count()}")));
            var seen = new HashSet<ModelId>();
            var supplies = false;
            for (int i = 0; i < 6; i++)
            {
                var opts = CardCreationOptions.ForRoom(p, i == 4 ? RoomType.Elite : RoomType.Monster);
                var choices = CardFactory.CreateForReward(p, 3, opts).Select(r => r.Card).ToList();
                Check(choices.Count == 3 && choices.DistinctBy(c => c.Id).Count() == 3 &&
                    !choices.Any(c => c is AbstractBenMingGuCard or SoulOrder or SoulDestiny or YanDiHaoLing or AbstractShaZhaoCard), "bad offer");
                var path = choices.OfType<SoulCard>().ToArray();
                if (path.Length > 0 && path.All(c => p.Deck.Cards.Any(old => old.Id == c.Id))) duplicates++;
                seen.UnionWith(path.Select(c => c.Id));
                supplies |= path.Any(c => c is LangHunGu or DanShiGu or GuiJiaoGu or GuiHuoGu or SouHunGu or
                    LingChiGu or LianJingHuaShenGu or ZangHunChan or QianHunShouYiGu or SheHunGu or LongHunGu);
                if (i == 2 && seen.Contains(ModelDb.Card<JingHunGu>().Id)) firstThree++;
                if (i == 2 && (seen.Contains(ModelDb.Card<JingHunGu>().Id) || seen.Contains(ModelDb.Card<LingChiGu>().Id))) earlyTraining++;
                // Prefer a new path card, decline repeats. No shop, relic or reroll assistance.
                var pick = path.Where(c => !p.Deck.Cards.Any(old => old.Id == c.Id))
                    .OrderByDescending(c => c is JingHunGu or LingChiGu).FirstOrDefault();
                if (pick != null) p.Deck.AddInternal(pick, silent: true);
            }
            if (!seen.Contains(ModelDb.Card<JingHunGu>().Id)) noCleanse++;
            if (!seen.Contains(ModelDb.Card<JingHunGu>().Id) && !seen.Contains(ModelDb.Card<LingChiGu>().Id)) noTraining++;
            if (!seen.Contains(ModelDb.Card<HunXiaoGu>().Id)) noHowl++;
            if (!supplies) noSupply++;
        }
        GD.Print($"[Comfort] seeds={seeds} cleanseIn3={firstThree} noCleanseIn6={noCleanse} noHowlIn6={noHowl} noSupplyIn6={noSupply} repeatOnly={duplicates}/{seeds * 6}");
        GD.Print($"[Comfort] trainingIn3={earlyTraining}/{seeds} trainingIn6={seeds - noTraining}/{seeds}");
        Check(noTraining <= seeds / 8 && noSupply <= seeds / 8, "too few early refinement or Soul sources");
    }

    private async Task Play(CardModel card)
    {
        var state = player.PlayerCombatState!;
        var target = card.TargetType == TargetType.AnyEnemy ? combat.Enemies.Single() : null;
        Check(card.Pile == state.Hand && card.CanPlayTargeting(target), $"Unplayable {card.Id} at {state.Energy}");
        var (energy, stars) = await card.SpendResources();
        var paid = new ResourceInfo { EnergySpent = energy, EnergyValue = energy, StarsSpent = stars, StarValue = stars };
        if (card is SouHunGu)
        {
            var selector = new TestCardSelector();
            selector.PrepareToSelect(new[] { 0 });
            using (CardSelectorStack.SetTestSelector(selector))
                await card.OnPlayWrapper(_context, target, false, paid, skipCardPileVisuals:true).WaitAsync(TimeSpan.FromSeconds(3));
        }
        else await card.OnPlayWrapper(_context, target, false, paid, skipCardPileVisuals:true).WaitAsync(TimeSpan.FromSeconds(3));
        Check(!combat.HittableEnemies.Any() || card.Pile != state.PlayPile, "stalled " + card.Id);
    }

    private readonly record struct Turn(int Damage, int Block, int Cards, int Stranded);

    private async Task<Turn> Hand(string? name, params CardModel[] opening)
    {
        var state = player.PlayerCombatState!;
        var body = player.Creature;
        var enemy = combat.Enemies.Single();
        await CardPileCmd.RemoveFromCombat(state.AllCards.ToArray(), skipVisuals:true);
        foreach (var unit in new[] { body, enemy })
        {
            foreach (var power in unit.Powers.ToArray())
                if (unit.Powers.Contains(power)) await PowerCmd.Remove(power);
            if (unit.Block > 0) await CreatureCmd.LoseBlock(_context, unit, unit.Block, null);
        }
        state.ResetEnergy();
        if (enemy.CurrentHp < enemy.MaxHp) await CreatureCmd.SetCurrentHp(enemy, enemy.MaxHp);
        var hp = enemy.CurrentHp;
        var strike = ModelDb.Card<Gu.YueGuangGu>();
        foreach (var model in opening.Concat(Enumerable.Repeat(strike, 5)).Take(5))
            await CardPileCmd.Add(combat.CreateCard(model, player), PileType.Hand, skipVisuals:true);
        for (int i = 0; i < 10; i++) await CardPileCmd.Add(combat.CreateCard(strike, player), PileType.Draw, skipVisuals:true);
        var queue = new Queue<CardModel>(state.Hand.Cards);
        var start = state.Energy;
        int missing = 0;
        while (queue.TryDequeue(out var card))
        {
            if (card.EnergyCost.GetResolved() > state.Energy) continue;
            await Play(card);
            if (card is not HunGu) continue;
            var eye = state.Hand.Cards.OfType<MuJiGu>().First(c => !queue.Contains(c));
            if (eye.EnergyCost.GetResolved() > state.Energy) missing++; else await Play(eye);
        }
        var damage = hp - enemy.CurrentHp;
        var held = state.Hand.Cards.Count;
        var block = body.Block;
        var cost = start - state.Energy;
        var souls = SoulPower.Current(body);
#if !MY_GUZHENREN
        if (body.GetPower<WolfPackPower>() is { } pack)
            await pack.BeforeSideTurnEnd(_context, CombatSide.Player, [body]);
#endif
        if (name != null) GD.Print($"[Comfort] {name} energy={cost} direct={damage} turn={hp - enemy.CurrentHp} block={block} souls={souls} held={held} eyeStranded={missing}");
        return new Turn(hp - enemy.CurrentHp, block, held, missing);
    }

    // Enumerate the actual ten-card opening. Group only indistinguishable copies.
    // Play free Small Light, then the Vital Gu (and generated Eye), cover 5 incoming
    // damage if possible, then attack. Do not play cards drawn by secondary effects.
    private async Task Openings(CardModel vital)
    {
        var basics = player.Deck.Cards;
        Check(basics.Count == 9 && basics.OfType<Gu.YueGuangGu>().Count() == 4 && basics.OfType<Gu.YuPiGu>().Count() == 4 &&
            basics.OfType<Gu.XiaoGuangGu>().Count() == 1, "update starter composition");
        int[] choose = [1, 4, 6, 4, 1];
        int n = 0, damage = 0, usefulBlock = 0, zero = 0, withVital = 0, vitalDamage = 0;
        for (var light = 0; light <= 1; light++)
        for (var has = 0; has <= 1; has++)
        for (var strikes = 0; strikes <= 4; strikes++)
        {
            var guards = 5 - light - has - strikes;
            if (guards is < 0 or > 4) continue;
            int weight = choose[strikes] * choose[guards];
            List<CardModel> line = [];
            if (light > 0) line.Add(ModelDb.Card<Gu.XiaoGuangGu>());
            if (has > 0) line.Add(vital);
            var cover = guards > 0 && !(has > 0 && vital.GainsBlock) ? 1 : 0;
            line.AddRange(Enumerable.Repeat(ModelDb.Card<Gu.YuPiGu>(), cover));
            line.AddRange(Enumerable.Repeat(ModelDb.Card<Gu.YueGuangGu>(), strikes));
            line.AddRange(Enumerable.Repeat(ModelDb.Card<Gu.YuPiGu>(), guards - cover));
            var result = await Hand(null, line.ToArray());
            n += weight;
            damage += weight * result.Damage;
            usefulBlock += weight * Math.Min(5, result.Block);
            if (result.Damage == 0) zero += weight;
            if (has > 0) { withVital += weight; vitalDamage += weight * result.Damage; }
        }
        Check(n == 252 && withVital == 126, "starter weights");
        if (vital is HunGu)
        {
            var regular = combat.Encounter?.RoomType == RoomType.Monster;
            Check(damage >= (regular ? 17 : 15) * n && usefulBlock >= 4.8 * n && zero <= 1, "starter floor");
        }
        GD.Print($"[Comfort] {combat.Encounter?.RoomType} {vital.GetType().Name} hands={n} damage={damage} blockUsed={usefulBlock} zero={zero} withVitalDamage={vitalDamage}/{withVital}");
    }

    internal async Task Run(RunState run)
    {
        Offers();
        var soul = ModelDb.Card<HunGu>();
        var strike = ModelDb.Card<Gu.YueGuangGu>();
        var guard = ModelDb.Card<Gu.YuPiGu>();
        await Openings(soul);
#if !MY_GUZHENREN
        await Openings(ModelDb.Card<YuLangGu>());
#endif
        var basic = await Hand("basic", guard);
        var start = await Hand("soul", soul);
        var late = await Hand("lateSoul", guard, strike, soul);
        var guts = await Hand("gutsOnly", ModelDb.Card<DanShiGu>(), guard);
        var burst = await Hand("soulBurst", soul, ModelDb.Card<DanShiGu>(), ModelDb.Card<HunXiaoGu>());
        Check(start.Block == 5 && basic.Block == (ParentMod.Id == "GuZhenRen" ? 7 : 5), "Soul and Jade Skin guard values");
        Check(start.Damage > basic.Damage && late.Stranded == 0 && late.Damage >= basic.Damage,
            "last-energy plays must leave a usable Eye");
        Check(guts.Cards == basic.Cards && burst.Damage is >= 30 and <= 40, "dead Guts or excessive opening burst");
#if !MY_GUZHENREN
        var howl = ModelDb.Card<LangHaoGu>();
        var smoke = ModelDb.Card<LangYanGu>();
        var command = ModelDb.Card<YuLangGu>();
        await Hand("wolf", command, guard);
        var pack = await Hand("pack", command, smoke, howl);
        var reverse = await Hand("packReverse", howl, command, smoke);
        Check(pack.Damage > reverse.Damage && pack.Block == reverse.Block && pack.Damage <= 40, "order should matter");
        await Hand("threeHowls", howl, howl, howl);
        await Hand("packAndTwoHowls", command, howl, howl);
#endif
        combat = await CombatSmokeCheck.EnterEncounter<MockEliteEncounter>(run);
        await Openings(soul);
        await Hand("elite", soul);
        var chain = await Hand("eliteNoSupply", soul, ModelDb.Card<MuJiGu>(), ModelDb.Card<MuJiGu>());
        Check(chain.Damage == 7 + 7 + 12 && SoulPower.Current(player.Creature) == 5, "only the third Eye should receive pressure");
        await Hand("eliteWolfSoul", ModelDb.Card<LangHunGu>(), soul);
        combat = await CombatSmokeCheck.EnterEncounter<MockBossEncounter>(run);
        await Openings(soul);
        var boss = await Hand("boss", soul);
        var combo = await Hand("bossGuts", ModelDb.Card<DanShiGu>(), soul);
        Check(SoulPower.Pressure(player.Creature) && combo.Damage > boss.Damage, "rank-one boss breakpoint");
        await Hand("bossGutsLate", soul, ModelDb.Card<DanShiGu>(), ModelDb.Card<MuJiGu>());
    }

    // Real Overgrowth enemies and draw order. No deck editing during combat,
    // mid-fight healing or enemy HP edits. This is not a full act.
    internal async Task Capstone(RunState run, bool court)
    {
        // A deliberately assembled late deck versus the same 252 HP encounter.
        // No rare relics, no potion, no in-combat upgrades or extra energy.
        var vital = run.CreateCard<HunGu>(player);
        for (int i = 0; i < 8; i++) { vital.UpgradeInternal(silent: true); vital.FinalizeUpgradeInternal(); }
        player.Deck.AddInternal(vital, silent: true);
        CardModel[] common = [ModelDb.Card<GuiHuoGu>(), ModelDb.Card<GuiLianGu>(), ModelDb.Card<QianHunShouYiGu>(),
            ModelDb.Card<DanShiGu>(), ModelDb.Card<LingChiGu>(), ModelDb.Card<MuJiGu>()];
        CardModel[] moves = court ? [ModelDb.Card<YanDi>(), ModelDb.Card<HunShouZhanChang>()]
            : [ModelDb.Card<LuoPoYin>(), ModelDb.Card<HunYa>()];
        foreach (var model in common.Concat(moves)) player.Deck.AddInternal(run.CreateCard(model, player), silent:true);
        var ledger = await RelicCmd.Obtain<SoulLedger>(player);
        ledger.Sessions = 15;
        ledger.Inherited = true;
        ledger.Legacy = 3;
        ledger.SoulForm = court ? 1 : 2;
        await RelicCmd.Obtain<YouHunZhenChuan>(player);
        var selector = new TestCardSelector();
        for (int i = 0; i < 18; i++) selector.PrepareToSelect(new[] { 0 });
        using var selected = CardSelectorStack.SetTestSelector(selector);
        GD.Print($"[Road] prepared={(court ? "Yama+Hunt/Human" : "Seal+Pressure/Desolate")} deck={player.Deck.Cards.Count} rank={vital.Rank}");
        await Fight<CeremonialBeastBoss>(run, vital);
    }

    internal async Task Road(RunState run, CardModel vital, bool race)
    {
        player.Deck.AddInternal(run.CreateCard(vital, player), silent:true);
        await Fight<ShrinkerBeetleWeak>(run, vital);
        TakeReward(RoomType.Monster);
        await Fight<MawlerNormal>(run, vital);
        TakeReward(RoomType.Monster);
        await Fight<ByrdonisElite>(run, vital, race);
    }

    private void TakeReward(RoomType source)
    {
        var options = CardCreationOptions.ForRoom(player, source);
        var rewards = CardFactory.CreateForReward(player, 3, options).Select(x => x.Card);
        var pick = rewards.Where(c => c is SoulCard
#if !MY_GUZHENREN
            or LangHaoGu or LangYanGu or LangGuGu
#endif
            ).OrderByDescending(c => c is JingHunGu or LingChiGu).FirstOrDefault();
        if (pick != null) player.Deck.AddInternal(pick, silent:true);
        GD.Print($"[Road] take={pick?.Id.Entry ?? "skip"}");
    }

    private async Task Fight<T>(RunState run, CardModel vital, bool race = false) where T : EncounterModel
    {
        combat = await CombatSmokeCheck.EnterEncounter<T>(run);
        var body = player.Creature;
        var startHp = body.CurrentHp;
        var enemy = combat.Enemies.Single();
        var enemyHp = enemy.CurrentHp;
        var manager = CombatManager.Instance;
        int turns = 0, vitalTurn = 0, pressureTurn = 0;
        var used = new List<string>();
        bool Live() => body.IsAlive && enemy.IsAlive && manager.IsInProgress && !manager.IsEnding;
        while (Live() && turns < 14)
        {
            turns++;
            var state = player.PlayerCombatState!;
            for (var i = 0; i < 12 && Live(); i++)
            {
                int incoming = enemy.Monster!.NextMove.Intents.OfType<AttackIntent>().Sum(a => a.GetTotalDamage([body], enemy));
                // Against the elite that gains Strength, compare spending at most
                // one energy on defense to the original block-until-covered policy.
                bool defend = incoming > body.Block + 2 && (!race || body.Block == 0);
                int Score(CardModel c) => c switch
                {
                    Gu.XiaoGuangGu => 120, HunGu => 115, DanShiGu => 110,
                    YanDi or HunShouZhanChang => 104, LuoPoYin => 103, HunYa when defend => 102,
                    GuiHuoGu => 108, LianJingHuaShenGu when body.CurrentHp > 10 => 103,
                    ZangHunChan => 101, GuiLianGu when SoulPower.Pressure(body) => 97,
                    SouHunGu when defend => 95, QianHunShouYiGu when defend => 96,
                    LingChiGu => 93, SheHunGu => 98, HunShouLingGu => 92, LongHunGu => 88,
                    MuJiGu when c.EnergyCost.GetResolved() == 0 => 105,
#if !MY_GUZHENREN
                    YuLangGu => 115, LangYanGu => 98, LangHaoGu => 88,
                    LangGuGu when body.HasPower<WolfPackPower>() => 96,
#endif
                    LangHunGu when defend || !SoulPower.Pressure(body) => 99,
                    GuiJiaoGu when defend && SoulPower.Pressure(body) => 97,
                    MuJiGu when enemy.CurrentHp <= 7 => 100,
                    Gu.YueGuangGu when enemy.CurrentHp <= 6 && enemy.Block == 0 => 100,
                    JingHunGu when defend => 94, Gu.YuPiGu when defend => 90,
                    HunXiaoGu => 86, MuJiGu => 85, GuiJiaoGu => 84,
                    Gu.YueGuangGu => 80, _ => 10
                };
                var next = state.Hand.Cards.Where(c => c.CanPlayTargeting(c.TargetType == TargetType.AnyEnemy ? enemy : null))
                    .OrderByDescending(Score).FirstOrDefault();
                if (next == null) break;
                if (next.Id == vital.Id && vitalTurn == 0) vitalTurn = turns;
                if (next is AbstractShaZhaoCard) used.Add(next.GetType().Name);
                await Play(next);
                if (pressureTurn == 0 && SoulPower.Pressure(body)) pressureTurn = turns;
            }
            if (!Live()) break;
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var round = combat.RoundNumber;
            void Started(CombatState s) { if (s == combat && s.RoundNumber > round && s.CurrentSide == CombatSide.Player) done.TrySetResult(); }
            void Ended(CombatRoom _) => done.TrySetResult();
            manager.CombatEnded += Ended;
            manager.TurnStarted += Started;
            try
            {
                manager.SetReadyToEndTurn(player, false);
                if (Live()) await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally { manager.TurnStarted -= Started; manager.CombatEnded -= Ended; }
        }
        GD.Print($"[Road] {vital.GetType().Name} {typeof(T).Name} enemy={enemyHp}->{enemy.CurrentHp} hp={startHp}->{body.CurrentHp} turns={turns} vitalTurn={vitalTurn} pressureTurn={pressureTurn} race={race}");
        if (typeof(T) == typeof(CeremonialBeastBoss))
        {
            GD.Print($"[Road] moves={string.Join(',',used)}");
            Check(used.Count > 0 && vital is HunGu { Rank: 9 } && vitalTurn > 0,
                "capstone did not encounter its move or rank-nine Vital Gu");
        }
        var captured = false;
#if !MY_GUZHENREN
        captured = vital is YuLangGu && combat.EscapedCreatures.Contains(enemy) &&
            Retinue.Book(player)?.Roster.Any(r => r.Id == enemy.Monster!.Id) == true;
#endif
        Check((enemy.IsDead || captured) && body.IsAlive, $"{typeof(T).Name} did not clear");
    }
}
#endif

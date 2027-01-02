using System.Runtime.CompilerServices;
using GZR_KZB.Cards;
using GZR_KZB.Powers;
using GZR_KZB.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib;
using STS2RitsuLib.CardPiles;

namespace GZR_KZB.Core;

// The actual combat cards live in a RitsuLib combat pile, not copies, tokens,
// or a disguised exhaust pile. Keep only the accounting in the per-player ledger.
internal static class QiSea
{
    private const int EntriesPerMark = 5;

    private sealed class Ledger
    {
        internal int Turn = -1, Extra, Spent, Inhaled, Vents, Remainder, Healed;
        internal bool Capturing, Captured, Returned, UsedFirstVent, Burst, FirstVentSpent, Restored, XiSpent;
        internal CardModel? Absorbed;
        internal readonly HashSet<CardModel> Entered = new(ReferenceEqualityComparer.Instance);

        internal void OnTurn(int turn)
        {
            if (turn == Turn) return;
            Turn = turn;
            Extra = Spent = Inhaled = Vents = 0;
            Returned = FirstVentSpent = Restored = XiSpent = false;
            Absorbed = null;
            Entered.Clear();
        }
    }

    private static readonly ConditionalWeakTable<PlayerCombatState, Ledger> Accounts = new();
    private static ModCardPileDefinition _sea = null!;

    internal static void Initialize()
    {
        _sea = RitsuLibFramework.GetCardPileRegistry(Entry.ModId).RegisterOwned("qi_sea", new ModCardPileSpec
        {
            Scope = ModCardPileScope.CombatOnly, Style = ModCardPileUiStyle.Headless
        });
        // A player need not have any marks left when a turn starts, so the
        // recovery rule cannot be attached to the dispellable Dao Mark power.
        var harmony = new Harmony(Entry.ModId + ".QiSea");
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.BeforeHandDraw)),
            postfix: new HarmonyMethod(typeof(QiSea), nameof(BeforeDeal)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hook), nameof(Hook.AfterCardGeneratedForCombat)),
            postfix: new HarmonyMethod(typeof(QiSea), nameof(AfterGeneration)));
    }

    private static Ledger Book(Player player)
    {
        var state = player.PlayerCombatState!;
        var book = Accounts.GetOrCreateValue(state);
        book.OnTurn(state.TurnNumber);
        return book;
    }

    private static int Vital(Player player) => player.Deck.Cards.OfType<XiaoJiaZiQiGu>().FirstOrDefault()?.Rank ?? 0;
    private static bool Xi(Player player) => player.GetRelic<XiDi>() is { IsMelted: false };
    private static bool Hu(Player player) => player.GetRelic<HuDi>() is { IsMelted: false };
    private static bool Live(Player p) => p.PlayerCombatState != null && p.Creature is { IsAlive:true, CombatState:not null }
        && CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding;
    internal static bool Active(Player p) => Live(p) && p.Creature.CombatState!.CurrentSide == CombatSide.Player &&
        p.PlayerCombatState!.Phase == PlayerTurnPhase.Play;
    private static CardPile Sea(Player p) => _sea.PileType.GetPile(p);
    internal static IReadOnlyList<CardModel> Held(Player p) => p?.PlayerCombatState == null ? [] : Sea(p).Cards;
    internal static int Count(Player p) => Held(p).Count;
    internal static int Kinds(Player p) => Held(p).Select(Flavor).Distinct().Count();
    internal static bool HasInhaled(Player p) => p?.PlayerCombatState != null && Book(p).Inhaled > 0;
    internal static bool BurstUsed(Player p) => p?.PlayerCombatState != null && Book(p).Burst;
    internal static bool SpendBurst(Player p)
    {
        if (!Live(p) || BurstUsed(p)) return false;
        Book(p).Burst = true;
        return true;
    }

    internal static void Trap(Player p)
    {
        var book = Book(p);
        if (!book.Captured) book.Capturing = true;
    }
    internal static void Grant(Player p, int amount)
    {
        if (amount > 0 && Live(p)) Book(p).Extra += amount;
    }

    internal static int Depth(Player p)
    {
        if (p.GetRelic<TwoMillionQi>() is { IsMelted:false } && p.PlayerCombatState is { } s)
            return s.DrawPile.IsEmpty ? s.DiscardPile.Cards.Count : s.DrawPile.Cards.Count;
        return 2 + p.Creature.GetPowerAmount<QiDaoDaoHenPower>() + QiEntry.BonusDepth(p) + (p.GetRelic<HollowGourd>()?.Depth ?? 0);
    }

    internal static int Charges(Player p)
    {
        if (p?.PlayerCombatState == null) return 0;
        var b = Book(p);
        return Math.Max(0, (Vital(p) > 0 ? 1 : 0) + b.Extra - b.Spent);
    }

    internal static bool Visible(Player p) => p?.PlayerCombatState is { } state && Live(p) &&
        (Xi(p) || Hu(p) || Count(p) > 0 || p.Creature.HasPower<QiDaoDaoHenPower>() ||
         p.GetRelic<QiScale>() is { IsMelted:false } || p.GetRelic<QiGongGuo>() is { IsMelted:false } ||
         p.Creature.HasPower<TianQiPower>() || p.Creature.HasPower<DiQiPower>() || p.Creature.HasPower<RenQiPower>() ||
         (Accounts.TryGetValue(state, out var b) && b.Turn == state.TurnNumber && b.Extra > 0) ||
         p.Deck.Cards.Any(card => card.Tags.Contains(ExpansionDaoTags.QiDao)));

    internal static bool CanInhale(Player p) => Active(p) && Charges(p) > 0 && CanTake(p);
    private static bool CanTake(Player p) => p.PlayerCombatState is { } s && s.Hand.Cards.Count < CardPile.MaxCardsInHand &&
        (!s.DrawPile.IsEmpty || !s.DiscardPile.IsEmpty);
    internal static bool CanVent(Player p) => Active(p) && Count(p) > 0 && Book(p).Vents == 0;
    internal static bool CanSplit(Player p) => CanVent(p) && Hu(p) && Count(p) > 1;
    internal static bool CanKeep(Player p) => CanVent(p) && p.Creature.HasPower<WuLiangQiHaiPower>() && !Book(p).FirstVentSpent;
    internal static bool XiReady(Player p) => Active(p) && Xi(p) && !Book(p).XiSpent;
    internal static bool SpendXi(Player p)
    {
        if (!XiReady(p)) return false;
        Book(p).XiSpent = true;
        return true;
    }
    internal static bool CanAbsorb(Player p) => XiReady(p) &&
        p.PlayerCombatState is { } s && (!s.Hand.IsEmpty || !s.DiscardPile.IsEmpty);

    internal static string Flavor(CardModel card)
    {
        if (card.Type is CardType.Curse or CardType.Status) return "浊气";
        var tags = card.Tags;
        if (tags.Contains(GuZhenRenTags.JianDao) || tags.Contains(GuZhenRenTags.LiDao)) return "剑气";
        if (tags.Contains(GuZhenRenTags.JinDao) || tags.Contains(GuZhenRenTags.TuDao) || tags.Contains(GuZhenRenTags.GuDao)) return "罡气";
        if (tags.Contains(GuZhenRenTags.FengDao) || tags.Contains(GuZhenRenTags.ZhouDao)) return "风气";
        if (tags.Contains(GuZhenRenTags.MuDao) || tags.Contains(GuZhenRenTags.XueDao)) return "生气";
        return "元气";
    }

    internal static int VentDamage(Player p) => Damage(Held(p), Hu(p)) + (p.GetRelic<AgarwoodStopper>()?.Damage(Count(p), false) ?? 0);
    private static int Damage(IReadOnlyList<CardModel> cards, bool hu) =>
        3 * cards.Count + (hu && cards.Any(c => Flavor(c) == "剑气") ? 4 : 0);

    // FromSimpleGrid preserves input order and synchronizes by index. Recheck
    // identity and pile afterwards, particularly for duplicates and online play.
    internal static async Task<CardModel[]> Choose(PlayerChoiceContext context, Player p, IReadOnlyList<CardModel> pool,
        string prompt, int max = 1, bool optional = true)
    {
        if (pool.Count == 0) return [];
        var prefs = new CardSelectorPrefs(new LocString("card_selection", "GZR_KZB_QI_" + prompt), optional ? 0 : 1, max)
        {
            Cancelable = optional, RequireManualConfirmation = max > 1
        };
        var chosen = (await CardSelectCmd.FromSimpleGrid(context, pool, p, prefs)).ToArray();
        if (chosen.Length > max || chosen.Distinct().Count() != chosen.Length ||
            chosen.Any(c => c.Owner != p || !pool.Contains(c))) return [];
        return chosen;
    }

    internal static Task ManualInhale(PlayerChoiceContext context, Player p) =>
        CanInhale(p) ? Take(context, p, manual:true, preserve:false) : Task.CompletedTask;
    internal static Task Inhale(PlayerChoiceContext context, Player p, bool preserve = false) =>
        Take(context, p, manual:false, preserve);

    private static async Task Take(PlayerChoiceContext context, Player p, bool manual, bool preserve)
    {
        if (!Live(p) || !CanTake(p)) return;
        var s = p.PlayerCombatState!;
        bool shuffle = s.DrawPile.IsEmpty;
        if (shuffle) await CardPileCmd.ShuffleIfNecessary(context, p);
        if (!Live(p) || p.PlayerCombatState != s || s.Hand.Cards.Count >= CardPile.MaxCardsInHand) return;
        var bottom = QiArts.FromBottom(p);
        var top = QiArts.Window(p);
        if (top.Length == 0) return;
        var pick = top.Length == 1 ? top[0] : (await Choose(context, p, top, bottom ? "INHALE_BOTTOM" : "INHALE", optional:!shuffle)).FirstOrDefault();
        if (pick == null) return;
        var index = Array.IndexOf(top, pick);
        var before = top.Take(index).ToArray();
        CardModel? keep = null;
        if (preserve && before.Length > 0)
            keep = (await Choose(context, p, before, bottom ? "SKIP_BOTTOM" : "SKIP")).FirstOrDefault();
        if (!Live(p) || p.PlayerCombatState != s || !CanTake(p) || (manual && !CanInhale(p)) ||
            bottom != QiArts.FromBottom(p) || !QiArts.Window(p).Take(index + 1).SequenceEqual(top.Take(index + 1))) return;

        var b = Book(p);
        if (manual) b.Spent++;
        b.Inhaled++;
        p.GetRelic<HollowGourd>()?.Take();
        QiEntry.BeforeTake(p);
        int swallowed = await Swallow(context, p, before.Where(c => c != keep));
        if (!Live(p) || pick.Pile != s.DrawPile) return;
        // Moving the selected instance directly to hand must not trigger normal draw hooks.
        await CardPileCmd.Add(pick, PileType.Hand);
        if (pick.Pile != s.Hand || !Live(p)) return;
        QiEntry.AfterTake(p, pick);
        QiHeirlooms.Inhaled(p, swallowed);
        if (b.Inhaled == 1 && p.Creature.GetPower<DaQiPower>() is { Amount: > 0 } ocean && Live(p))
        {
            int damage = ocean.Amount * Kinds(p);
            if (damage > 0) await CreatureCmd.Damage(context, p.Creature.CombatState!.HittableEnemies.ToArray(), damage,
                ValueProp.Unpowered, p.Creature);
        }
        if (b.Inhaled == 1 && Live(p) && p.GetRelic<PrimordialBreath>() is { } breath) await breath.Inhaled(context);
    }

    private static bool Movable(Player p, CardModel card) => card.Owner == p &&
        card.Pile?.Type is PileType.Draw or PileType.Hand or PileType.Discard;

    internal static async Task<int> Swallow(PlayerChoiceContext context, Player p, IEnumerable<CardModel> source)
    {
        if (!Live(p)) return 0;
        var cards = source.Where(c => Movable(p, c)).Distinct().ToArray();
        if (cards.Length == 0) return 0;
        var pile = Sea(p);
        var b = Book(p);
        // Hand cards need the game's card-removal notification. Draw and discard
        // movements are batched silently, including Hu Ang's entire draw pile.
        await CardPileCmd.Add(cards, pile, skipVisuals:cards.All(c => c.Pile?.Type != PileType.Hand));
        var arrived = cards.Where(c => c.Pile == pile).ToArray();
        foreach (var c in arrived)
        {
            if (!Live(p)) break;
            if (c.Pile != pile) continue;
            if (!b.Entered.Add(c)) continue;
            if (c is QiJiaGu)
                await CreatureCmd.GainBlock(p.Creature, c.IsUpgraded ? 5 : 4, ValueProp.Unpowered, null);
            else if (c is StartQiPalm && p.Creature.CombatState!.HittableEnemies.OrderBy(e => e.CurrentHp).FirstOrDefault() is { } enemy)
                await CreatureCmd.Damage(context, enemy, c.IsUpgraded ? 3 : 2, ValueProp.Unpowered, p.Creature, c, null);
            else await QiEntry.Arrive(context, p, c);
        }
        if (arrived.Length == 0 || !Live(p)) return arrived.Length;
        await QiHeirlooms.Arrive(context, p, arrived);
        await QiHarvest.Arrive(context, p, arrived.Length);
        if (!Live(p) || Vital(p) == 0) return arrived.Length;
        int gained = Math.DivRem(b.Remainder + arrived.Length, EntriesPerMark, out b.Remainder);
        if (gained > 0) await PowerCmd.Apply<QiDaoDaoHenPower>(context, p.Creature, gained, p.Creature, null);
        return arrived.Length;
    }

    internal static async Task Release(PlayerChoiceContext context, Player p, IEnumerable<CardModel> source)
    {
        if (!Live(p)) return;
        var pile = Sea(p);
        var cards = source.Where(c => c.Owner == p && c.Pile == pile).Distinct().ToArray();
        if (cards.Length > 0) await CardPileCmd.Add(cards, PileType.Discard, skipVisuals:true);
    }

    internal static async Task ManualAbsorb(PlayerChoiceContext context, Player p)
    {
        if (!CanAbsorb(p)) return;
        var state = p.PlayerCombatState!;
        var choices = state.Hand.Cards.Concat(state.DiscardPile.Cards.Reverse()).ToArray();
        var c = (await Choose(context, p, choices, "ABSORB")).FirstOrDefault();
        if (c == null || !CanAbsorb(p) || p.PlayerCombatState != state || c.Pile != state.Hand && c.Pile != state.DiscardPile) return;
        if (!SpendXi(p)) return;
        Book(p).Absorbed = c;
        await Swallow(context, p, [c]);
    }

    internal static async Task ManualVent(PlayerChoiceContext context, Player p, Creature target, bool keep, bool split = false)
    {
        if (!CanVent(p) || split && !CanSplit(p)) return;
        var b = Book(p);
        bool hu = Hu(p);
        var cards = Held(p).ToArray();
        if (split)
        {
            var picked = await Choose(context, p, cards, "EXHALE", cards.Length);
            // Preserve arrival order even if the player selected in reverse.
            cards = cards.Where(picked.Contains).ToArray();
        }
        if (!CanVent(p) || b != Book(p) || hu != Hu(p) || cards.Length == 0 || cards.Any(c => c.Pile != Sea(p)) ||
            !QiAction.Targets(p).Contains(target) || keep && !CanKeep(p)) return;
        int damage = Damage(cards, hu) + (p.GetRelic<AgarwoodStopper>()?.Damage(cards.Length, true) ?? 0);
        p.GetRelic<PrimordialBreath>()?.Exhale(cards);
        var kinds = hu ? cards.Select(Flavor).ToLookup(f => f) : null;
        b.Vents++;
        b.FirstVentSpent = true;
        if (hu && Xi(p) && !b.Returned && b.Absorbed != null && cards.Contains(b.Absorbed))
        {
            b.Returned = true;
            b.Vents--;
        }
        if (!b.UsedFirstVent && Vital(p) >= 6)
        {
            b.UsedFirstVent = true;
            Grant(p, 1);
        }
        var release = keep ? cards.Except(cards.DistinctBy(Flavor)) : cards.AsEnumerable();
        await Release(context, p, release);
        if (Live(p)) await QiHeirlooms.Vent(context, p, cards.Length);
        if (kinds != null && Live(p))
        {
            if (kinds.Contains("风气")) Grant(p, 1);
            if (!b.Restored && kinds["元气"].Count() >= 3)
            {
                b.Restored = true;
                await PlayerCmd.GainEnergy(1, p);
            }
            if (kinds.Contains("罡气")) await CreatureCmd.GainBlock(p.Creature, 5, ValueProp.Unpowered, null);
            if (kinds.Contains("生气") && b.Healed < 3 && p.Creature.CurrentHp < p.Creature.MaxHp)
            {
                b.Healed++;
                await CreatureCmd.Heal(p.Creature, 1);
            }
            if (kinds.Contains("浊气") && target.IsAlive) await PowerCmd.Apply<WeakPower>(context, target, 1, p.Creature, null);
        }
        if (target.IsAlive && Live(p)) await CreatureCmd.Damage(context, target, damage, ValueProp.Unpowered, p.Creature);
    }

    private static void BeforeDeal(Player __1, PlayerChoiceContext __2, ref Task __result)
    {
        if (__1.PlayerCombatState is { } s && Accounts.TryGetValue(s, out _))
            __result = Recover(__result, __1, __2, s);
    }

    private static async Task Recover(Task original, Player p, PlayerChoiceContext context, PlayerCombatState s)
    {
        await original;
        if (Live(p) && p.PlayerCombatState == s && s.DrawPile.IsEmpty && s.DiscardPile.IsEmpty)
            await Release(context, p, Held(p));
    }

    private static void AfterGeneration(CardModel __1, Player? __2, ref Task __result)
    {
        if (__1.Type == CardType.Status && __2 == null && __1.Owner?.PlayerCombatState is { } state &&
            Accounts.TryGetValue(state, out var b) && b.Capturing)
            __result = CatchStatus(__result, __1, b);
    }

    private static async Task CatchStatus(Task original, CardModel card, Ledger b)
    {
        await original;
        var p = card.Owner;
        if (p == null || !Live(p) || !b.Capturing || !Movable(p, card)) return;
        b.Capturing = false;
        b.Captured = true;
        await Swallow(new ThrowingPlayerChoiceContext(), p, [card]);
    }
}

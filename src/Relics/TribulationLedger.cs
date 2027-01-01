using System.Runtime.CompilerServices;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;

namespace GZR_KZB.Relics;

[RegisterRelic(typeof(GuZhenRenRelicPool))]
public sealed class TribulationLedger : ExtensionRelicBase
{
    internal sealed record Mark(string Path, Func<PowerModel> Power, string[] Trials);
    internal static IReadOnlyList<Mark> Rewards { get; } =
    [
        new("fire", () => ModelDb.Power<YanDaoDaoHenPower>(),
            ["DI_ZAI_ZHUO_SHANG", "DI_ZAI_CHI_TONG_HUO_YI", "HUN_DUN_XIAO_NAN_HEI_HUO"]),
        new("earth", () => ModelDb.Power<TuDaoDaoHenPower>(),
            ["DI_ZAI_HUO_XI_NI", "DI_ZAI_SHUI_MU_TIAN_HUA_GU", "DI_ZAI_LANG_JING"]),
        new("wisdom", () => ModelDb.Power<ZhiDaoDaoHenPower>(),
            ["DI_ZAI_ZI_AI", "TIAN_JIE_XIAO_JIA_ZI_QI", "HAO_JIE_GUI_GUA_YI", "WAN_JIE_CHOU_HEN_GU", "WAN_JIE_TONG_XIN"]),
        new("soul", () => ModelDb.Power<SoulMarkPower>(), ["DI_ZAI_HUN_BAO_GU"]),
        new("time", () => ModelDb.Power<ZhouDaoDaoHenPower>(), ["TIAN_JIE_HUAN_MAN", "TIAN_JIE_SI_QI_JIANG_ZHI"]),
        new("rule", () => ModelDb.Power<LuDaoDaoHenPower>(),
            ["TIAN_JIE_ZHENG_CHANG", "HAO_JIE_DING_KONG", "HAO_JIE_GUAN", "HAO_JIE_ZHEN_SUO", "WAN_JIE_ZHEN_YU"]),
        new("metal", () => ModelDb.Power<JinDaoDaoHenPower>(), ["TIAN_JIE_TIE_BI", "WAN_JIE_MING_JIA"]),
        new("wood", () => ModelDb.Power<MuDaoDaoHenPower>(),
            ["TIAN_JIE_MU_MEI_GU", "TIAN_JIE_CAO_MANG", "HAO_JIE_SONG_ZHEN"]),
        new("light", () => ModelDb.Power<GuangDaoDaoHenPower>(), ["TIAN_JIE_HONG_LEI_GU", "WAN_JIE_LEI_DIAN_GU"]),
        new("theft", () => ModelDb.Power<TouDaoDaoHenPower>(), ["HAO_JIE_GUO_DE_QU", "HAO_JIE_XU_KONG"]),
        new("change", () => ModelDb.Power<BianHuaDaoDaoHenPower>(),
            ["HAO_JIE_YING_SHENG_CHONG", "HAO_JIE_DA_JIA_ZHI_QI", "WAN_JIE_DOU_ZHUAN", "HUN_DUN_DA_NAN_HUN_DUN"]),
        new("luck", () => ModelDb.Power<YunDaoDaoHenPower>(), ["WAN_JIE_TIAN_WANG"])
    ];
    internal static Mark? Find(string id) => Rewards.FirstOrDefault(mark => mark.Trials.Contains(id));

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Layers().Sum(x => x.Count);
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MarksVar()];

    // Save stable path names instead of localized titles, model indices or transient powers.
    [SavedProperty] public string EarnedPaths { get; set; } = "";
    private const int Limit = 3;
    private IEnumerable<(Mark Mark, int Count)> Layers()
    {
        var paths = EarnedPaths.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var mark in Rewards)
        {
            var count = paths.Count(p => p == mark.Path);
            if (count > 0) yield return (mark, Math.Min(count, Limit));
        }
    }

    private sealed class MarksVar() : DynamicVar("Marks", 0)
    {
        public override string ToString()
        {
            if (_owner is not TribulationLedger { IsMutable: true } ledger) return "—";
            var text = string.Join(" / ", ledger.Layers().Select(x => $"{ModSettingsPage.PathName(x.Mark.Path)} ×{x.Count}"));
            return text.Length == 0 ? "—" : text;
        }
    }

    internal bool Earn(Mark mark)
    {
        if (IsMelted || Layers().Any(x => x.Mark == mark && x.Count >= Limit)) return false;
        EarnedPaths = EarnedPaths.Length == 0 ? mark.Path : EarnedPaths + "," + mark.Path;
        InvokeDisplayAmountChanged();
        Flash();
        return true;
    }

    private static readonly ConditionalWeakTable<ICombatState, HashSet<Player>> Opened = new();
    public override async Task BeforeCombatStart()
    {
        var body = Owner.Creature;
        if (IsMelted || !body.IsAlive || Owner.GetRelic<TribulationLedger>() != this ||
            body.CombatState is not { } combat || !Opened.GetOrCreateValue(combat).Add(Owner)) return;
        var context = new ThrowingPlayerChoiceContext();
        foreach (var (mark, count) in Layers())
        {
            var power = mark.Power();
            if (power is SoulMarkPower) await SoulMarkPower.Gain(context, body, count, null);
            else await PowerCmd.Apply(context, power.ToMutable(), body, count, body, null);
        }
    }
}

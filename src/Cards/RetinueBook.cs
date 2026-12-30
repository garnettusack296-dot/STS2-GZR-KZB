#if !MY_GUZHENREN
using System.Globalization;
using GZR_KZB.Assets;
using GZR_KZB.Core;
using GZR_KZB.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace GZR_KZB.Cards;

internal readonly record struct RetainerRecord(ModelId Id, int Hp, int MaxHp, int Attack);

[RegisterCard(typeof(GuZhenRenCardPool))]
public sealed class YuLangGu() : PathVitalGu(1, CardType.Attack)
{
    private static readonly string MonsterCategory = ModelId.SlugifyCategory<MonsterModel>();

    public override IEnumerable<CardTag> Tags => [ExpansionDaoTags.NuDao];
    public override IEnumerable<CardKeyword> CanonicalKeywords => Rank >= 8 ? [CardKeyword.Innate] : [];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WolfPackPower>(2), new DamageVar(10m, ValueProp.Move), new DynamicVar("Bind", 9)];

    public override Task BeforeCombatStart() => Retinue.Muster(this);
    public override Task BeforeCombatStartLate() => Retinue.Muster(this, late: true);

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Retinue.Book(Owner) == this && Owner.Creature.CombatState == room.CombatState)
            SaveRoster(Retinue.LiveRecords(Owner));
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await WolfPackPower.Rally(context, this, DynamicVars[nameof(WolfPackPower)].IntValue);
        if (play.Target is { } enemy && Retinue.Book(Owner) != null && Retinue.CanBind(enemy))
            await PowerCmd.Apply<BindMarkPower>(context, enemy, DynamicVars["Bind"].BaseValue, Owner.Creature, this);
        await Hit(context, play);
    }

    protected override void Grow(int rank)
    {
        SetPower<WolfPackPower>(rank >= 9 ? 5 : rank >= 7 ? 4 : rank >= 4 ? 3 : 2);
        SetValue("Damage", rank + 9);
        SetValue("Bind", 6 + rank * 3);
    }

    // A combat copy can share the snapshot, never a writable list. Only the deck card persists.
    internal IReadOnlyList<RetainerRecord> Roster { get; private set; } = [];

    // Native SavedProperties stores strings in player JSON and multiplayer packets. Only write
    // the game's stable monster entry, never a CLR name or a translated display name.
    [SavedProperty]
    public string RosterData
    {
        get => string.Join(';', Roster.Select(m => FormattableString.Invariant($"{m.Id.Entry},{m.Hp},{m.MaxHp},{m.Attack}")));
        set => SaveRoster(ReadRows(value));
    }

    private static IEnumerable<RetainerRecord> ReadRows(string? data)
    {
        if (data is not { Length: > 0 and <= 4096 }) yield break;
        static bool Number(string text, out int n) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        foreach (var row in data.Split(';'))
        {
            if (row.Split(',') is [var entry, var hp, var max, var attack] &&
                Number(hp, out var h) && Number(max, out var limit) && Number(attack, out var power))
                yield return new RetainerRecord(new ModelId(MonsterCategory, entry), h, limit, power);
        }
    }

    internal void SaveRoster(IEnumerable<RetainerRecord> members)
    {
        AssertMutable();
        Roster = members.Where(m => m.Hp > 0 && m.Hp <= m.MaxHp && m.Attack is >= 1 and <= 25 &&
            m.Id is { Entry.Length: > 0 } && m.Id.Category == MonsterCategory &&
            ModelDb.GetByIdOrNull<AbstractModel>(m.Id) is MonsterModel monster && Retinue.Allowed(monster))
            .Take(Dominion.MaxSlots).ToList().AsReadOnly();
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            var owner = IsMutable ? Owner : null;
            var members = owner?.Creature.CombatState != null ? Retinue.LiveRecords(owner) : Roster;
            yield return Dominion.Tip(owner, members.Select(m => ModelDb.GetById<MonsterModel>(m.Id)));
            if (members.Count > 0)
                yield return new HoverTip(new LocString("card_keywords", "GZR_KZB_ROSTER.title"),
                    string.Join('\n', members.Select(Describe)));
            foreach (var tip in base.AdditionalHoverTips) yield return tip;
        }
    }

    private static string Describe(RetainerRecord member)
    {
        var monster = ModelDb.GetById<MonsterModel>(member.Id);
        var name = monster.Title;
        var line = new LocString("card_keywords", "GZR_KZB_ROSTER.description");
        line.Add("Name", name.Exists() ? name.GetFormattedText() : member.Id.Entry);
        line.Add("Cost", Dominion.Cost(monster));
        line.Add("Hp", member.Hp);
        line.Add("MaxHp", member.MaxHp);
        line.Add("Attack", member.Attack);
        return line.GetFormattedText();
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || options.OfType<RetinueRestSiteOption>().Any()) return false;
        var rest = new RetinueRestSiteOption(player, this);
        if (!rest.IsEnabled) return false;
        options.Add(rest);
        return true;
    }
}

internal sealed class RetinueRestSiteOption(Player owner, YuLangGu book) : ModRestSiteOptionTemplate(owner)
{
    public override string OptionId => "GZR_KZB_RETINUE";
    public override RestSiteOptionAssetProfile AssetProfile => new(ModAssetPaths.PowerIcon("WolfPackPower"));
    public override bool IsEnabled => Retinue.Book(Owner) == book && book.Roster.Any(m => m.Hp < m.MaxHp);

    public override Task<bool> OnSelect()
    {
        if (!IsEnabled) return Task.FromResult(false);
        book.SaveRoster(book.Roster.Select(m => m with
        {
            Hp = (int)Math.Min(m.MaxHp, m.Hp + Math.Max(1L, m.MaxHp * 35L / 100))
        }));
        return Task.FromResult(true);
    }
}
#endif

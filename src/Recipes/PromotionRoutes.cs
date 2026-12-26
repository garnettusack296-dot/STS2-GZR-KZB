using GZR_KZB.Cards;
using MegaCrit.Sts2.Core.Models;

namespace GZR_KZB.Recipes;

// One permanent deck card in, one ordinary card out. These are directed choices,
// not generic tag substitutions. Apart from the cited lines, they are tower adaptations.
internal static class PromotionRoutes
{
    internal static IEnumerable<(CardModel Source, CardModel Result)> Steps()
    {
        // 杀道：蓄意连击、藏锋自保、追击残血。
        yield return (ModelDb.Card<ShaNianGu>(), ModelDb.Card<AnShaGu>());
        yield return (ModelDb.Card<AnShaGu>(), ModelDb.Card<ShaQiGu>());
        yield return (ModelDb.Card<ShaQiGu>(), ModelDb.Card<BaiShaGu>());
        yield return (ModelDb.Card<ShaXinGu>(), ModelDb.Card<CangFengGu>());
        yield return (ModelDb.Card<ZhuiMingGu>(), ModelDb.Card<JueXiGu>());
        yield return (ModelDb.Card<SuoHouGu>(), ModelDb.Card<JueXiGu>());

        // 风道：旋风转群攻，凉风转闪避，最后分别强化道痕或周转。
        yield return (ModelDb.Card<XuanFengGu>(), ModelDb.Card<LongJuanGu>());
        yield return (ModelDb.Card<LongJuanGu>(), ModelDb.Card<FengLiGu>());
        yield return (ModelDb.Card<LiangFengGu>(), ModelDb.Card<FengHuaGu>());
        yield return (ModelDb.Card<FengHuaGu>(), ModelDb.Card<ZhuiFengGu>());
        yield return (ModelDb.Card<CanFengGu>(), ModelDb.Card<ZhuiFengGu>());

        // 偷道：未定转数的常规牌改为稳定的穿挡攻击；灰融·残式兼偷道。
        yield return (ModelDb.Card<DuBoGu>(), ModelDb.Card<Gu.TouXiGu>());
        yield return (ModelDb.Card<HuiRong>(), ModelDb.Card<Gu.TouXiGu>());

        // 食道：卷二127。七香是本命，四味至九眼压缩中间一步，不造五转酒虫。
        yield return (ModelDb.Card<JiuChong>(), ModelDb.Card<SiWeiJiuChong>());
        yield return (ModelDb.Card<SiWeiJiuChong>(), ModelDb.Card<JiuYanJiuChong>());
        yield return (ModelDb.Card<JiuNangHuaGu>(), ModelDb.Card<SiWeiJiuChong>());
        // 唯一跨组例外：卷一105，酒虫另可升炼白虫茧（食道 → 蛊虫组）。
        yield return (ModelDb.Card<JiuChong>(), ModelDb.Card<BaiChongJian>());

        // 蛊虫组：五色舍利按适用修为排列，不声称原著存在逐色互炼的秘方。
        yield return (ModelDb.Card<QingTongSheLiGu>(), ModelDb.Card<ChiTieSheLiGu>());
        yield return (ModelDb.Card<ChiTieSheLiGu>(), ModelDb.Card<BaiYinSheLiGu>());
        yield return (ModelDb.Card<BaiYinSheLiGu>(), ModelDb.Card<HuangJinSheLiGu>());
        yield return (ModelDb.Card<HuangJinSheLiGu>(), ModelDb.Card<ZiJingSheLiGu>());
        yield return (ModelDb.Card<QiangQuGu>(), ModelDb.Card<FengGu>());

        // 运道：察运已是五转，升级后是仙蛊。普通材料直通专属分支，不绕道造仙蛊。

        // 律道：合式是普通池的配套牌，不是第三只蛊。再择技能或攻击倍增。
        yield return (ModelDb.Card<GuiGu>(), ModelDb.Card<GuiJuGu>());
        yield return (ModelDb.Card<JuGu>(), ModelDb.Card<GuiJuGu>());
        yield return (ModelDb.Card<GuiJuGu>(), ModelDb.Card<GongBeiGu>());
        yield return (ModelDb.Card<GuiJuGu>(), ModelDb.Card<GongBeiAttackGu>());

        // 金道：卷二146明确金罡三转 → 金钟罩四转。铜皮可择轻甲或金罡。
        yield return (ModelDb.Card<JinZhenGu>(), ModelDb.Card<TieShouGu>());
        yield return (ModelDb.Card<TieShouGu>(), ModelDb.Card<YanChiGu>());
        yield return (ModelDb.Card<TongPiGu>(), ModelDb.Card<JinGangGu>());
        yield return (ModelDb.Card<TongPiGu>(), ModelDb.Card<JinLvYiGu>());
        yield return (ModelDb.Card<JinGangGu>(), ModelDb.Card<JinZhongZhaoGu>());

        // 木道：储物花系接兜率灯；草木防御、回春与真元补给分开走。
        yield return (ModelDb.Card<CaoRenGu>(), ModelDb.Card<Gu.MuJiaGu>());
        yield return (ModelDb.Card<CaoRenGu>(), ModelDb.Card<HuaBaoGu>());
        yield return (ModelDb.Card<HuaBaoGu>(), ModelDb.Card<DouShuaiHua>());
        yield return (ModelDb.Card<DiZangHuaGu>(), ModelDb.Card<DouShuaiHua>());
        yield return (ModelDb.Card<SanBuFangCaoGu>(), ModelDb.Card<Gu.TianYuanBaoLian>());
        yield return (ModelDb.Card<QingTengGu>(), ModelDb.Card<MuBenGu>());
        yield return (ModelDb.Card<MuBenGu>(), ModelDb.Card<CaoMuJieBingGu>());

        // 土道：积土成墙，或走石窍爆发。
        yield return (ModelDb.Card<ShaKengGu>(), ModelDb.Card<PanShiGu>());
        yield return (ModelDb.Card<PanShiGu>(), ModelDb.Card<Gu.TuQiangGu>());
        yield return (ModelDb.Card<Gu.TuQiangGu>(), ModelDb.Card<ShanQiuJuKuiGu>());
        yield return (ModelDb.Card<PanShiGu>(), ModelDb.Card<ShiQiaoGu>());
        yield return (ModelDb.Card<ShiQiaoGu>(), ModelDb.Card<TuBaWangGu>());

        // 骨道：避开进商店换钱的事件骨枪，分锻骨、飞行两支。
        yield return (ModelDb.Card<GuZhuGu>(), ModelDb.Card<Gu.LeiGuDunGu>());
        yield return (ModelDb.Card<Gu.LeiGuDunGu>(), ModelDb.Card<JingTieGuGu>());
        yield return (ModelDb.Card<JingTieGuGu>(), ModelDb.Card<SongGuGu>());
        yield return (ModelDb.Card<Gu.LeiGuDunGu>(), ModelDb.Card<Gu.WuZuNiao>());
        yield return (ModelDb.Card<Gu.WuZuNiao>(), ModelDb.Card<GuYiGu>());
        yield return (ModelDb.Card<GuYiGu>(), ModelDb.Card<YuGuGu>());

        // 光道：月光系列由经典方处理。这里分别走防护和手中光牌联动。
        yield return (ModelDb.Card<GuangHongGu>(), ModelDb.Card<LvYaoGu>());
        yield return (ModelDb.Card<Gu.JuGuangGu>(), ModelDb.Card<Gu.TaiGuangGu>());
        yield return (ModelDb.Card<Gu.JuGuangGu>(), ModelDb.Card<Gu.JiangHeRiXiaGu>());

        // 宙道：延时控场转为回溯或续防，不把月蛊当月光蛊。
        yield return (ModelDb.Card<KeGu>(), ModelDb.Card<YueGu>());
        yield return (ModelDb.Card<YueGu>(), ModelDb.Card<HuiSuGu>());
        yield return (ModelDb.Card<YueGu>(), ModelDb.Card<JiangRuGu>());

        // 变化道：龟、年兽、剑蛟各守一系。蛟爪改蛟角为同转改炼。
        yield return (ModelDb.Card<GuiXiGu>(), ModelDb.Card<LingJiaGu>());
        yield return (ModelDb.Card<NianShouLinGu>(), ModelDb.Card<NianShouTongGu>());
        yield return (ModelDb.Card<JiaoZhuaGu>(), ModelDb.Card<JiaoJiaoGu>());

        // 智道：念、意、转化、控心。不把能升到六转的星念作为产物。
        yield return (ModelDb.Card<Gu.ZhanNianGu>(), ModelDb.Card<Gu.ShaYiGu>());
        yield return (ModelDb.Card<Gu.ShaYiGu>(), ModelDb.Card<Gu.ZhuanYiGu>());
        yield return (ModelDb.Card<Gu.YiXinErYongGu>(), ModelDb.Card<Gu.YiNianGu>());
        yield return (ModelDb.Card<Gu.ZiYiGu>(), ModelDb.Card<Gu.SheXinGu>());

        // 力道：换的是能召来兽影的蛊，不是战斗中生成的虚影牌。
        yield return (ModelDb.Card<Gu.ChiMaJunLiGu>(), ModelDb.Card<Gu.HeiMangChanLiGu>());
        yield return (ModelDb.Card<Gu.QingNiuLaoLiGu>(), ModelDb.Card<Gu.ShiGuiFuLiGu>());
        yield return (ModelDb.Card<Gu.HeiMangChanLiGu>(), ModelDb.Card<Gu.BaiXiangYuanLiGu>());
        yield return (ModelDb.Card<Gu.ShiGuiFuLiGu>(), ModelDb.Card<Gu.BaiXiangYuanLiGu>());
        yield return (ModelDb.Card<Gu.ChiMaJunLiGu>(), ModelDb.Card<Gu.HengChongZhiZhuangGu>());

        // 血道：从失血周转切到回复或以血换攻。
        yield return (ModelDb.Card<Gu.XueZouGu>(), ModelDb.Card<Gu.XueQiGu>());
        yield return (ModelDb.Card<Gu.XueQiGu>(), ModelDb.Card<Gu.XueRenGu>());
        yield return (ModelDb.Card<Gu.XueRenGu>(), ModelDb.Card<Gu.XueHeMang>());
        yield return (ModelDb.Card<Gu.XueRenGu>(), ModelDb.Card<Gu.XueShouYinGu>());
        yield return (ModelDb.Card<Gu.ZhiXueGu>(), ModelDb.Card<Gu.XueKuangGu>());

        // 炎道：施加焚烧与处理自己的灼伤分开。
        yield return (ModelDb.Card<Gu.HuoYuanGu>(), ModelDb.Card<Gu.RongYanZhaLieGu>());
        yield return (ModelDb.Card<Gu.RongYanZhaLieGu>(), ModelDb.Card<Gu.YanTongGu>());
        yield return (ModelDb.Card<Gu.YanZhouGu>(), ModelDb.Card<Gu.FenShenGu>());
        yield return (ModelDb.Card<Gu.FenShenGu>(), ModelDb.Card<Gu.TunHuoGu>());

        // 剑道：剑影蛊与其衍生的剑影是两张不同卡。多重剑影升级后五转，不降回四转。
        yield return (ModelDb.Card<Gu.JianYingGu>(), ModelDb.Card<Gu.DuoChongJianYingGu>());
        yield return (ModelDb.Card<Gu.JianYingGu>(), ModelDb.Card<Gu.ShanJianGu>());
        yield return (ModelDb.Card<Gu.ShanJianGu>(), ModelDb.Card<Gu.DieYingGu>());
        yield return (ModelDb.Card<Gu.ShanJianGu>(), ModelDb.Card<Gu.JianQiaoGu>());

        // 魂道：以魂压攻伐，或把少量壮魂改为储魂、炼魂。
        yield return (ModelDb.Card<DanShiGu>(), ModelDb.Card<GuiHuoGu>());
        yield return (ModelDb.Card<GuiHuoGu>(), ModelDb.Card<GuiJiaoGu>());
        yield return (ModelDb.Card<GuiJiaoGu>(), ModelDb.Card<GuiLianGu>());
        yield return (ModelDb.Card<GuiLianGu>(), ModelDb.Card<LongHunGu>());
        yield return (ModelDb.Card<MuJiGu>(), ModelDb.Card<LingChiGu>());
        yield return (ModelDb.Card<SouHunGu>(), ModelDb.Card<ZangHunChan>());

        // 狼魂兼魂、奴。Kai 没有独立的普通狼群牌，不触碰其本命奴隶蛊或队伍。
        yield return (ModelDb.Card<DanShiGu>(), ModelDb.Card<LangHunGu>());
        yield return (ModelDb.Card<LangHunGu>(), ModelDb.Card<QianHunShouYiGu>());
#if !MY_GUZHENREN
        yield return (ModelDb.Card<LangHunGu>(), ModelDb.Card<LangHaoGu>());
        yield return (ModelDb.Card<LangHunGu>(), ModelDb.Card<LangYanGu>());
        yield return (ModelDb.Card<LangYanGu>(), ModelDb.Card<LangGuGu>());
#endif

        // 炼道：催火、温炉均能起步。只在常规凡蛊里换，不拿产物回炉套取仙蛊。
        yield return (ModelDb.Card<CuiHuoGu>(), ModelDb.Card<RongCaiGu>());
        yield return (ModelDb.Card<RongCaiGu>(), ModelDb.Card<FengXiangGu>());
        yield return (ModelDb.Card<FengXiangGu>(), ModelDb.Card<JingLianGu>());
        yield return (ModelDb.Card<WenLuGu>(), ModelDb.Card<NingCuiGu>());
        yield return (ModelDb.Card<NingCuiGu>(), ModelDb.Card<LengCuiGu>());
        yield return (ModelDb.Card<LengCuiGu>(), ModelDb.Card<DingHuoGu>());
        yield return (ModelDb.Card<DingHuoGu>(), ModelDb.Card<BaiZhanBuDaiGu>());
    }
}

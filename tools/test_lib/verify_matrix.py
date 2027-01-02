"""纯离线核对分级场景，不启动游戏，也不执行兼容脚本。"""
import re
import unittest
from pathlib import Path

from .matrix import ALL_FILTERS, FEATURES, expected, select


class MatrixTests(unittest.TestCase):
    def test_combat_only_contract(self):
        script = Path(__file__).resolve().parents[1] / 'check_compat.ps1'
        match = re.search(r'\[ValidateSet\(([^)]*)\)\]\s*\[string\[\]\]\s*\$CombatOnly\b',
                          script.read_text(encoding='utf-8-sig'), re.IGNORECASE)
        self.assertIsNotNone(match, '未找到 -CombatOnly 的 ValidateSet')
        self.assertCountEqual(ALL_FILTERS, re.findall(r'''['"]([^'"]+)['"]''', match[1]))
        self.assertEqual(ALL_FILTERS, tuple(
            'arts court moves realm comfort soul canon feast renewal exhaust marks all balance '
            'road tempo wolves crown seal soului act4 future voice time duke party slaves '
            'refine refinecamp refineevents refinepool refinemoves refinepaths refineroad opening openplay openroad rule theft wind earth bone metal luck roots taste foodoffers light lightmoves retinue retinuebook soulgrowth human humanroute ascend furnace opportunity market pace tribulation parentcards qi qimoves '
            'qiarts qifruit qigu qilegacy qiitems qiduke sanqi wilda wildb journey trails trade'.split()))
        for group in ALL_FILTERS:
            self.assertEqual(select(group), (group,))
        for name, groups in FEATURES.items():
            with self.subTest(name=name):
                self.assertTrue(groups)
                self.assertLessEqual(set(groups), set(ALL_FILTERS))
                self.assertEqual(select(name), groups)

    def test_features(self):
        self.assertEqual(select('气道二期'), ('qiarts','qifruit','qigu','qilegacy','qiitems','qiduke'))
        self.assertLessEqual(set(select('气道二期')), set(select('气道')))
        self.assertLessEqual({'sanqi','qiduke','duke','rule','opening','refine','exhaust'}, set(select('三气归来')))
        self.assertLessEqual({'qi','qimoves','ascend','opportunity','refinecamp','all'}, set(select('气道')))
        self.assertEqual(select('灾劫'), ('tribulation', 'ascend', 'opportunity', 'pace'))
        self.assertEqual(select('原版卡牌'), ('parentcards', 'comfort', 'opening', 'openplay', 'openroad', 'balance', 'exhaust'))
        self.assertLessEqual(set(select('升仙,炼蛊,宝黄天')), set(select('问道')))
        self.assertEqual(select('人道'), ('human', 'humanroute', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'rule', 'refine', 'refinecamp', 'refinepool', 'refinepaths', 'all'))
        self.assertEqual(select('光道'), ('light', 'lightmoves', 'openplay', 'balance', 'refine', 'refinecamp', 'refinepaths', 'opening', 'exhaust', 'marks', 'all', 'openroad'))
        self.assertEqual(select('食道'), ('taste', 'foodoffers', 'feast', 'canon', 'balance', 'openplay', 'exhaust', 'renewal', 'marks', 'refinepaths', 'refinecamp', 'refinepool', 'opening', 'openroad'))
        self.assertEqual(select('木道'), ('roots', 'renewal', 'balance', 'canon', 'earth', 'wind', 'marks', 'opening', 'openplay', 'refinepaths', 'exhaust', 'openroad'))
        self.assertEqual(select('杀道'), ('exhaust', 'opening', 'openplay', 'balance', 'refinecamp', 'refinepaths', 'marks', 'all', 'openroad'))
        self.assertEqual(select('运道'), ('luck', 'canon', 'openplay', 'balance', 'opening', 'openroad', 'marks', 'refinepaths', 'moves', 'feast', 'exhaust', 'refine', 'theft'))
        self.assertEqual(select('金道'), ('metal', 'balance', 'marks', 'openplay', 'canon', 'earth', 'bone', 'opening', 'openroad', 'exhaust', 'refinepool', 'refinepaths', 'refinecamp', 'theft'))
        self.assertEqual(select('骨道'), ('bone', 'marks', 'openplay', 'balance', 'exhaust', 'opening', 'openroad', 'refinepaths', 'refine', 'earth', 'theft'))
        self.assertEqual(select('土道'), ('earth', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'refine', 'refinepool', 'refinepaths', 'wind'))
        self.assertEqual(select('风道'), ('wind', 'balance', 'marks', 'openplay', 'opening', 'openroad', 'exhaust', 'refinepaths', 'refinepool'))
        self.assertEqual(select('偷道'), ('theft', 'rule', 'openplay', 'balance', 'canon', 'exhaust', 'opening', 'openroad', 'refinepool', 'refinepaths'))
        self.assertEqual(select('律道'), ('rule', 'canon', 'balance', 'opening', 'openplay', 'openroad', 'exhaust'))
        self.assertEqual(select('初始卡组,本命开局'), ('opening', 'openplay', 'openroad', 'exhaust'))
        self.assertEqual(select('阎帝'), ('court', 'moves', 'arts', 'realm', 'exhaust'))
        self.assertEqual(select('魂道'), ('soul', *select('阎帝'), 'soulgrowth', 'soului', 'comfort', 'openplay', 'refinepaths', 'crown', 'seal', 'road', 'tempo'))
        self.assertEqual(select('幽魂真传'), ('realm', 'soulgrowth', 'soul', 'soului'))
        self.assertLessEqual({'soul', 'exhaust', 'wolves', 'retinue', 'retinuebook', 'slaves'}, set(select('奴道')))
        self.assertEqual(select('合炼,蛊方'), ('exhaust', 'realm', 'all'))
        self.assertLessEqual({'balance', 'comfort', 'road', 'tempo', 'wolves'}, set(select('平衡')))

    def test_mixed_names_preserve_first_occurrence(self):
        self.assertEqual(select(' 食道，木道,FEAST, 道痕，原效,canon '),
                         (*select('食道'), 'roots', 'earth', 'wind'))
        self.assertEqual(select('soul,阎帝，魂道'), select('魂道'))

    def test_unknown_or_blank_is_not_silently_skipped(self):
        for name in ('', '  ', 'wood', '未覆盖'):
            with self.subTest(name=name), self.assertRaises(ValueError) as error:
                select('arts，' + name)
            self.assertIn(repr(name.strip()), str(error.exception))
            self.assertIn('木道', str(error.exception))
            self.assertIn('renewal', str(error.exception))

    def test_l1_and_l2(self):
        self.assertEqual(expected('L1', ALL_FILTERS), [])
        self.assertEqual(expected('L2', ('wolves',)), ['GuZhenRen/wolves'])
        self.assertEqual(expected('L2', ('slaves',)), ['MyGuZhenRen/slaves'])
        self.assertEqual(expected('L2', select('arts,wolves,all')), [
            'MyGuZhenRen/arts', 'MyGuZhenRen/all',
            'GuZhenRen/arts', 'GuZhenRen/wolves', 'GuZhenRen/all',
        ])
        with self.assertRaises(ValueError):
            expected('L4', ())

    def test_l3_full_run(self):
        cases = expected('L3', ())
        self.assertEqual(expected('L3', ('wolves',)), cases)
        self.assertEqual(len(cases), 2 * len(ALL_FILTERS) - 4 + 8)
        self.assertEqual(len(set(cases)), len(cases))
        self.assertEqual(cases[:2], ['MyGuZhenRen/only', 'GuZhenRen/only'])
        split = len(ALL_FILTERS) - 1
        self.assertEqual(cases[2:split], [f'MyGuZhenRen/{g}' for g in ALL_FILTERS if g not in ('wolves', 'retinue', 'retinuebook')])
        self.assertEqual(cases[split:-6], [f'GuZhenRen/{g}' for g in ALL_FILTERS if g != 'slaves'])
        self.assertEqual(cases[-6:], [
            'MyGuZhenRen/extension-first', 'MyGuZhenRen/parent-first',
            'GuZhenRen/extension-first', 'GuZhenRen/parent-first',
            'none/extension-first', 'both/extension-first',
        ])

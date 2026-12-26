"""Export the exact options from both disposable refinecamp simulations."""
import argparse
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
PARENTS = ('GuZhenRen', 'MyGuZhenRen')
ROW = '[RefineTree] '


def inventory(path: Path, expected: str):
    if path.parent.resolve() != (ROOT / 'obj').resolve():
        raise ValueError(f'仅接受本工程的隔离测试日志：{path}')
    data = path.read_text('utf-8-sig', errors='replace').splitlines()
    if not any(s.strip() == '[CombatCheck] PASS' for s in data) or any('[CombatCheck] FAIL' in s for s in data):
        raise ValueError(f'测试未通过：{path}')
    seen = set()
    for line in data:
        if not line.startswith(ROW):
            continue
        parent, source, target, sid, tid, paths, catalyst, before, after = line[len(ROW):].split('|')
        if parent != expected or sid == tid or (sid, tid) in seen or not source or not target:
            raise ValueError('无效或重复路线：' + line)
        seen.add((sid, tid))
        yield dict(parent=parent, source=source, result=target, sourceId=sid, resultId=tid,
                   paths=list(filter(None, paths.split(','))), catalyst=catalyst,
                   sourceRank=int(before), resultRank=int(after))
    for example in [('YueGuangGu', 'YueMangGu'), ('JiuChong', 'BaiChongJian'), ('LangHunGu', 'MingDengGu'),
                    ('JianJiaoXianGu', 'WanJiao'), ('WanWoXianGu', 'WanJiao')]:
        if example not in seen:
            raise ValueError(f'缺少 {example}：{path}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run_id', help='双端同批次 compat- 后的十位标识')
    args = parser.parse_args()
    if not re.fullmatch('[0-9a-f]{10}', args.run_id):
        parser.error('无效批次')
    records = []
    for parent in PARENTS:
        log = ROOT / 'obj' / f'compat-{args.run_id}-{parent}-refinecamp.log'
        rows = list(inventory(log, parent))
        print(parent, '原料', len({x['sourceId'] for x in rows}), '成品', len({x['resultId'] for x in rows}), '单步', len(rows))
        records.extend(rows)
    target = ROOT / 'obj' / 'refine' / 'tree.json'
    target.parent.mkdir(exist_ok=True)
    target.write_text(json.dumps(records, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(target)


if __name__ == '__main__':
    main()

"""Assert which parent actually received the expansion, not just that its DLL loaded."""
import argparse
from pathlib import Path
import re


def check(log, parent=None):
    errors = [line for line in log.splitlines() if '[ERROR]' in line and 'GZR_KZB' in line]
    assert not errors, errors[0]
    selected = re.findall(r'\[GZR_KZB\] Selected ((?:My)?GuZhenRen) ', log)
    assert len(selected) == 1 and (not parent or selected == [parent]), f'expected {parent or "one parent"}, got {selected}'
    parent = selected[0]
    assert f'({parent}).' in log, f'{parent} did not initialize'
    loaded = re.findall(r'Finished mod initialization .*\(GZR_KZB\.((?:My)?GuZhenRen)\)\.', log)
    assert loaded == [parent], f'expected exactly one game-loaded component for {parent}, got {loaded}'
    assert f"Processed assembly 'GZR_KZB.{parent}': 233 operation(s), 233 succeeded, 0 failed" in log
    for kind, expected, suffix in [('card', 162, 'CardPool'), ('relic', 44, 'RelicPool'), ('power', 25, '')]:
        entries = re.findall(rf'\[GZR_KZB\] \[Content\] Registered {kind}: \w+ \(id=(\w+)\)([^\r\n]*)', log)
        assert len(entries) == expected, f'{parent}: {len(entries)}/{expected} {kind}s registered'
        assert len({key for key, _ in entries}) == expected, f'duplicate {kind} ID'
        for key, pool in entries:
            assert key.startswith('GZR_KZB_' + kind.upper() + '_'), key
            if suffix:
                assert pool.strip() == f'-> {parent}{suffix}', (key, pool)
    print(f'PASS: {parent}: 162 cards, 44 relics, 25 powers, unique expansion IDs and matching pools')
    return parent


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('log', type=Path)
    parser.add_argument('parent', choices=['GuZhenRen', 'MyGuZhenRen'])
    args = parser.parse_args()
    check(args.log.read_text('utf-8', errors='replace'), args.parent)

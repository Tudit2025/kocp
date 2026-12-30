"""Export the selected consolidated workbook mode to a Unity TextAsset, without duplicate runtime defaults."""
from pathlib import Path
from decimal import Decimal
import argparse
import json
import openpyxl

ROOT = Path(__file__).resolve().parents[2]


def table(workbook, key):
    sheet = next(s for s in workbook if s.title.endswith('|' + key))
    rows = list(sheet.values)
    fields = rows[2]
    result = {}
    for row in rows[4:]:
        if row[0] is None:
            continue
        if row[0] in result:
            raise ValueError(f'Duplicate {key} identity {row[0]}')
        result[row[0]] = dict(zip(fields, row))
    return result


def export(source, mode):
    workbook = openpyxl.load_workbook(source, data_only=True)
    rule = table(workbook, 'MatchRule')[mode]
    scores = table(workbook, 'ScoreEvent')
    rings = sorted(table(workbook, 'RingPlan').values(), key=lambda r: r['order'])
    def number(value):
        if value is None:
            raise ValueError('A required numeric cell is empty or has no cached formula value.')
        d = Decimal(str(value))
        if not d.is_finite() or d < 0:
            raise ValueError(f'Invalid nonnegative value {value}')
        return format(d, 'f')
    def millis(value):
        result = Decimal(number(value)) * 1000
        if result != result.to_integral_value():
            raise ValueError('Flow timestamps require millisecond precision.')
        return int(result)
    if len({r['order'] for r in rings}) != len(rings) or sum(r['openBoss'] == 1 for r in rings) != 1:
        raise ValueError('Ring plan needs unique order values and exactly one Boss activation.')
    if any(r['openBoss'] not in (0, 1) for r in rings):
        raise ValueError('openBoss is a 0/1 flag.')
    times = [millis(r['atSec']) for r in rings]
    if not times or times[0] <= 0 or times[-1] >= millis(rule['duration']) or any(b <= a for a, b in zip(times, times[1:])):
        raise ValueError('Invalid ring times.')
    if len(set(b - a for a, b in zip(times, times[1:]))) > 1:
        raise ValueError('Ring intervals must be equal.')
    # Ordinary kill event IDs are the design's stable ScoreEvent identities. Boss/occupancy use explicit mode links.
    return dict(schemaVersion=1, modeId=mode, teamMin=rule['teamMin'], teamMax=rule['teamMax'], teamSize=rule['teamSize'],
                scoreDigits=rule['scoreDigits'], durationMs=millis(rule['duration']), preparationMs=millis(rule['respawnSec']),
                baseBudget=rule['base'], bonusCap=rule['bonusCap'], budgetPerPoint=number(rule['perPoint']),
                occupancyPerSecond=number(scores[rule['holdScoreId']]['points']), bossPoints=number(scores[rule['bossScoreId']]['points']),
                playerPoints=number(scores[1]['points']), enemyPoints=number(scores[2]['points']), elitePoints=number(scores[3]['points']),
                rings=[dict(order=r['order'], atMs=millis(r['atSec']), openBoss=bool(r['openBoss'])) for r in rings])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=ROOT / 'Docs/数据表/01_对局与任务_数据表.xlsx')
    parser.add_argument('--mode', type=int, default=1)
    parser.add_argument('--output', type=Path, default=ROOT / 'Assets/Game/MatchFlow/Rules.json')
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    text = json.dumps(export(args.source, args.mode), ensure_ascii=False, indent=2) + '\n'
    if args.check:
        if args.output.read_text(encoding='utf-8') != text:
            raise SystemExit('Export differs from the current workbook; regenerate MatchFlow rules.')
        print('PASS: exported match rules match the current workbook.')
    else:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(text, encoding='utf-8')
        print(f'Exported mode {args.mode}: {args.output}')


if __name__ == '__main__':
    main()

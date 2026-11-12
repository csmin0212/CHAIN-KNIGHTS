"""체험 시간 정리: 노트북마다 exe 옆에 남은 festival_times.csv를 모아 단계별 걸린 시간을 본다.

사용: python Tools/Festival/summarize_times.py 파일1.csv [파일2.csv ...]
나오는 것: 손님 수, 끝난 까닭(menu · idle · recover), 표식마다 처음 닿은 손님 수와 시작부터 걸린 시간(중앙값 · 25% · 75%), 손님 한 명 전체 시간.
"""
import csv
import statistics
import sys
from collections import defaultdict


def quart(values):
    values = sorted(values)
    if not values:
        return "-"
    if len(values) == 1:
        return f"{values[0] // 60}:{values[0] % 60:02d}"
    q = statistics.quantiles(values, n=4)
    med = statistics.median(values)
    fmt = lambda s: f"{int(s) // 60}:{int(s) % 60:02d}"
    return f"{fmt(med)} (25% {fmt(q[0])} · 75% {fmt(q[2])})"


def main(paths):
    guests = defaultdict(list)
    for path in paths:
        with open(path, encoding="utf-8") as f:
            for row in csv.DictReader(f):
                guests[path + "/" + row["guest"]].append(row)
    milestones = defaultdict(list)
    totals, reasons = [], defaultdict(int)
    order = []
    for rows in guests.values():
        for row in rows:
            sec = int(row["seconds"])
            if row["kind"] in ("flag", "win"):
                key = row["kind"] + ":" + row["detail"]
                if key not in order:
                    order.append(key)
                milestones[key].append(sec)
            elif row["kind"] == "end":
                totals.append(sec)
                reasons[row["detail"]] += 1
    print(f"손님 {len(guests)}명 · 끝난 까닭 {dict(reasons)}")
    print(f"한 명 전체: {quart(totals)}")
    print()
    for key in sorted(order, key=lambda k: statistics.median(milestones[k])):
        print(f"{key:<28} {len(milestones[key]):>4}명  {quart(milestones[key])}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    main(sys.argv[1:])

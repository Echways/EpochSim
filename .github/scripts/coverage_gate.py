#!/usr/bin/env python3
import argparse
import os
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def bar(rate: float, width: int = 20) -> str:
    filled = round(rate * width)
    return "#" * filled + "." * (width - filled)


LineKey = tuple[str, str, str]
Counts = tuple[int, int, int, int]


def merge_package(package: ET.Element, source: str, records: dict[LineKey, Counts]) -> None:
    for cls in package.iter("class"):
        filename = os.path.normpath(os.path.join(source, cls.get("filename", "")))
        # Coverlet also repeats these lines under each method.
        for line in cls.findall("lines/line"):
            key = (filename, cls.get("name", ""), line.attrib["number"])
            hit = int(line.get("hits", "0")) > 0
            covered = valid = 0
            coverage = line.get("condition-coverage", "")
            if "(" in coverage and "/" in coverage:
                covered, valid = map(int, coverage.split("(", 1)[1].rstrip(")").split("/"))

            # Cobertura lacks branch IDs. Keep the best observed count rather
            # than assuming different test projects hit disjoint branches.
            old_hit, _, old_covered, old_valid = records.get(key, (0, 0, 0, 0))
            records[key] = (max(old_hit, int(hit)), 1, max(old_covered, covered), max(old_valid, valid))


def gather(paths: list[str]) -> list[Path]:
    files: list[Path] = []
    for raw in paths:
        path = Path(raw)
        if path.is_dir():
            files.extend(sorted(path.rglob("*.cobertura.xml")))
        elif path.is_file():
            files.append(path)
    return files


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("paths", nargs="+", help="cobertura files or directories to scan")
    parser.add_argument("--min-line", type=float, default=0.0)
    parser.add_argument("--min-branch", type=float, default=0.0)
    parser.add_argument("--title", default="Coverage")
    args = parser.parse_args()

    files = gather(args.paths)
    if not files:
        emit(f"## {args.title}: no data\n\n> No Cobertura report was produced.\n")
        return 1

    records: dict[str, dict[LineKey, Counts]] = {}
    for file in files:
        report = ET.parse(file)
        source = report.findtext("sources/source", "")
        for package in report.iter("package"):
            name = package.get("name") or "(unnamed)"
            merge_package(package, source, records.setdefault(name, {}))

    packages = {}
    total = [0, 0, 0, 0]
    for name, entries in records.items():
        if not entries:
            continue
        counts = [sum(column) for column in zip(*entries.values())]
        packages[name] = counts
        for index, value in enumerate(counts):
            total[index] += value

    if not packages:
        emit(f"## {args.title}: no data\n\n> No class lines found in the reports.\n")
        return 1

    line_rate = total[0] / total[1] if total[1] else 0.0
    branch_rate = total[2] / total[3] if total[3] else 0.0
    min_line = args.min_line / 100
    min_branch = args.min_branch / 100
    ok = line_rate >= min_line and branch_rate >= min_branch

    lines = [
        f"## {args.title}: {'passed' if ok else 'failed'}",
        "",
        f"`{bar(line_rate)}` **{line_rate * 100:.1f}%** lines ({total[0]}/{total[1]}), floor {args.min_line:.0f}%",
        "",
        f"`{bar(branch_rate)}` **{branch_rate * 100:.1f}%** branches ({total[2]}/{total[3]}), floor {args.min_branch:.0f}%",
        "",
        "| Assembly | Lines | Branches |",
        "|---|---:|---:|",
    ]
    for name, (lc, lv, bc, bv) in sorted(packages.items(), key=lambda kv: kv[1][0] / max(kv[1][1], 1)):
        rate = lc / lv if lv else 0.0
        lines.append(
            f"| `{name}` | "
            f"{rate * 100:.1f}% <sub>{lc}/{lv}</sub> | "
            f"{(bc / bv * 100) if bv else 0:.1f}% <sub>{bc}/{bv}</sub> |"
        )
    lines.append("")

    if not ok:
        lines += [f"> Below the floor: lines {line_rate * 100:.1f}%, branches {branch_rate * 100:.1f}%.", ""]

    emit("\n".join(lines))

    if path := os.environ.get("GITHUB_OUTPUT"):
        with open(path, "a", encoding="utf-8") as handle:
            handle.write(f"line-rate={line_rate * 100:.1f}\nbranch-rate={branch_rate * 100:.1f}\n")

    return 0 if ok else 1


def emit(report: str) -> None:
    print(report)
    if path := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(path, "a", encoding="utf-8") as handle:
            handle.write(report + "\n")


if __name__ == "__main__":
    sys.exit(main())

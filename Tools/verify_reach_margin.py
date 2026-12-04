"""Reject arm poses that spend motion frames at the fully extended limit."""

import argparse
import csv
import math
from pathlib import Path


SOURCE_TOTAL_REACH = 3.0 + 1.5 + 0.9 + 0.3
MINIMUM_MOTION_SLACK = 0.30


def verify(csv_path: Path) -> None:
    with csv_path.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    assert rows, csv_path

    distances = []
    for row in rows:
        points = [tuple(map(float, point.split())) for point in row["jointPositions"].split("|")]
        distances.append(math.dist(points[0], points[-1]))

    highest = max(distances)
    near_hard_limit = sum(distance > SOURCE_TOTAL_REACH - 0.20 for distance in distances)
    print(
        f"{csv_path.parent.name}: maxRootSocket={highest:.4f} "
        f"nearHardLimit={near_hard_limit} samples={len(rows)}"
    )
    assert highest <= SOURCE_TOTAL_REACH - MINIMUM_MOTION_SLACK + 0.005, csv_path


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("captures", nargs="+", type=Path)
    args = parser.parse_args()
    for capture in args.captures:
        verify(capture / "arm-pose.csv" if capture.is_dir() else capture)
    print("reach margin validation passed")


if __name__ == "__main__":
    main()

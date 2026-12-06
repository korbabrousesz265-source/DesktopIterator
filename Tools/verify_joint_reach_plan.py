"""Check the Windows replay for coordinated body and carriage reach."""

import csv
import math
import sys
from pathlib import Path


def check(folder: Path) -> None:
    with (folder / "arm-pose.csv").open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    assert len(rows) > 100, folder
    distances = []
    for row in rows:
        points = [tuple(map(float, item.split())) for item in row["jointPositions"].split("|")]
        distances.append(math.dist(points[0], points[-1]))

    at_soft_limit = sum(distance > 5.30 for distance in distances)
    correction_count = int(rows[-1]["renderReachCorrections"])
    hard_projection_count = int(rows[-1]["bodyReachProjections"])
    fraction = at_soft_limit / len(rows)
    print(
        f"{folder.name}: nearLimit={at_soft_limit}/{len(rows)} ({fraction:.3f}) "
        f"renderCorrections={correction_count} bodyProjections={hard_projection_count}"
    )
    assert correction_count == 0, folder
    assert hard_projection_count == 0, folder
    assert fraction < 0.15, folder


if __name__ == "__main__":
    for path in sys.argv[1:]:
        check(Path(path))
    print("joint reach plan validation passed")

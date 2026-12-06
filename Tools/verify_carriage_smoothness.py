"""Catch a carriage that pauses repeatedly while its attached puppet keeps moving."""

import csv
import math
import struct
import sys
from pathlib import Path


def check(folder: Path) -> None:
    with (folder / "arm-pose.csv").open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    with next(folder.glob("frame-*.png")).open("rb") as image:
        image.seek(16)
        pixel_width, pixel_height = struct.unpack(">II", image.read(8))
    height = 7.8
    width = height * pixel_width / pixel_height
    lengths = (width, height, width, height)
    perimeter = 2 * (width + height)

    def distance(track: str) -> float:
        value = float(track) % 4
        edge = int(value)
        return sum(lengths[:edge]) + (value - edge) * lengths[edge]

    near_limit_samples = 0
    stall_run = 0
    longest_stall = 0
    previous_body_row = rows[0]
    for after in rows[1:]:
        root, *_, socket = [
            tuple(map(float, point.split()))
            for point in after["jointPositions"].split("|")
        ]
        body_step = math.dist(
            (float(previous_body_row["bodyX"]), float(previous_body_row["bodyY"])),
            (float(after["bodyX"]), float(after["bodyY"])),
        )
        if body_step < 0.04:
            continue
        active = (
            after["carriageMoving"] == "True"
            and math.dist(root, socket) > 4.8
        )
        if not active:
            stall_run = 0
            previous_body_row = after
            continue
        near_limit_samples += 1
        rail_step = abs(
            (distance(after["track"]) - distance(previous_body_row["track"]) + perimeter / 2)
            % perimeter - perimeter / 2
        )
        stall_run = stall_run + 1 if rail_step < 0.005 else 0
        longest_stall = max(longest_stall, stall_run)
        previous_body_row = after

    print(f"{folder.name}: nearLimitSamples={near_limit_samples} longestStall={longest_stall}")
    assert near_limit_samples >= 10, folder
    assert longest_stall <= 2, (folder, longest_stall)


if __name__ == "__main__":
    for argument in sys.argv[1:]:
        check(Path(argument))
    print("carriage smoothness validation passed")

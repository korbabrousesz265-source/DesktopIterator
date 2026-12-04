"""Check captured Windows player poses for a continuous perimeter route.

Run after recording the five Verified* scenarios with PreviewCapture.
"""

import argparse
import csv
import math
import struct
from pathlib import Path


CASES = {
    "VerifiedBottomToTop": (0.0, 3.2),
    "VerifiedTopToBottom": (0.0, -3.2),
    "VerifiedJitterTop": None,
    "VerifiedAutonomous": (0.0, 3.2),
    "VerifiedDragRelease": None,
}


def png_size(path: Path) -> tuple[int, int]:
    with path.open("rb") as image:
        assert image.read(8) == b"\x89PNG\r\n\x1a\n", path
        image.seek(16)
        return struct.unpack(">II", image.read(8))


def perimeter_position(track: float, width: float, height: float) -> float:
    track %= 4.0
    edge = int(track)
    lengths = (width, height, width, height)
    return sum(lengths[:edge]) + (track - edge) * lengths[edge]


def rail_delta(first: dict, second: dict, width: float, height: float) -> float:
    perimeter = 2.0 * (width + height)
    delta = perimeter_position(float(second["track"]), width, height) - perimeter_position(
        float(first["track"]), width, height
    )
    return (delta + perimeter / 2.0) % perimeter - perimeter / 2.0


def check_case(folder: Path, expected: tuple[float, float] | None, ortho: float) -> None:
    with (folder / "arm-pose.csv").open(newline="", encoding="utf-8-sig") as source:
        rows = list(csv.DictReader(source))
    assert rows and (folder / "Player.log").exists(), folder
    frames = sorted(folder.glob("frame-*.png"))
    assert len(frames) >= 30, folder
    pixel_width, pixel_height = png_size(frames[1])
    height = 2.0 * ortho
    width = height * pixel_width / pixel_height

    socket_error = max(float(row["socketError"]) for row in rows)
    chord_ratio = max(float(row["maxChordRatio"]) for row in rows)
    assert socket_error <= 0.001, (folder, socket_error)
    assert chord_ratio <= 1.0001, (folder, chord_ratio)

    steps = [
        (first, second, rail_delta(first, second, width, height))
        for first, second in zip(rows, rows[1:])
    ]
    speeds = [
        abs(delta) / (float(second["time"]) - float(first["time"]))
        for first, second, delta in steps
        if float(second["time"]) - float(first["time"]) > 0.001
    ]
    max_speed = max(speeds, default=0.0)
    assert max_speed <= 9.1, (folder, max_speed)

    reverse_steps = sum(
        delta * int(second["routeDirection"]) < -0.001
        for first, second, delta in steps
        if first["crossingRoute"] == second["crossingRoute"] == "True"
        and first["routeDirection"] == second["routeDirection"]
    )
    assert reverse_steps == 0, (folder, reverse_steps)

    if expected is not None:
        final = rows[-1]
        error = math.dist(
            (float(final["bodyX"]), float(final["bodyY"])), expected
        )
        assert error < 0.05, (folder, error)
        assert final["crossingRoute"] == "False", folder

    if folder.name in ("VerifiedBottomToTop", "VerifiedTopToBottom", "VerifiedJitterTop"):
        body_steps = [
            math.dist(
                (float(first["bodyX"]), float(first["bodyY"])),
                (float(second["bodyX"]), float(second["bodyY"])),
            )
            for first, second, _ in steps
            if 1.5 < float(second["time"]) < 3.0
        ]
        assert max(body_steps, default=0.0) < 0.1, folder

    if folder.name == "VerifiedJitterTop":
        route_directions = {
            row["routeDirection"] for row in rows if row["crossingRoute"] == "True"
        }
        requested_sides = {
            math.copysign(1, float(row["requestedPuppetX"]))
            for row in rows
            if row["crossingRoute"] == "True" and float(row["requestedPuppetX"]) != 0
        }
        assert len(route_directions) == 1 and len(requested_sides) == 2, folder

    if folder.name == "VerifiedDragRelease":
        assert {row["dragging"] for row in rows} == {"True", "False"}, folder

    print(
        f"{folder.name}: frames={len(frames)} maxRailSpeed={max_speed:.3f} "
        f"socketError={socket_error:.5f} chordRatio={chord_ratio:.5f} "
        f"reverseSteps={reverse_steps}"
    )


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("capture_root", type=Path)
    parser.add_argument("--orthographic-size", type=float, default=3.9)
    args = parser.parse_args()
    for name, expected in CASES.items():
        check_case(args.capture_root / name, expected, args.orthographic_size)
    print("carriage route validation passed")


if __name__ == "__main__":
    main()

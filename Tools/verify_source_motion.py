"""Verify Windows-player captures of source-style body/arm motion."""

import argparse
import csv
import math
import struct
from pathlib import Path


CASES = {
    "BottomToTopNoCursor": (0.0, 3.2),
    "TopToBottomClearCursor": (0.0, -3.2),
    "SideRouteClearCursor": (5.0, 0.0),
    "DragRelease": None,
}


def rail_distance(track: float, width: float, height: float) -> float:
    track %= 4.0
    edge = int(track)
    lengths = (width, height, width, height)
    return sum(lengths[:edge]) + (track - edge) * lengths[edge]


def check_capture(folder: Path, target: tuple[float, float] | None,
                  min_frames: int) -> None:
    with (folder / "arm-pose.csv").open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    frames = sorted(folder.glob("frame-*.png"))
    assert len(rows) > 100 and len(frames) >= min_frames, folder
    assert (folder / "Player.log").is_file(), folder

    with frames[0].open("rb") as frame:
        assert frame.read(8) == b"\x89PNG\r\n\x1a\n", frames[0]
        frame.seek(16)
        pixel_width, pixel_height = struct.unpack(">II", frame.read(8))
    height = 7.8  # MainScene camera orthographic size = 3.9.
    width = height * pixel_width / pixel_height
    perimeter = 2.0 * (width + height)

    socket_error = max(float(row["socketError"]) for row in rows)
    chord_ratio = max(float(row["maxChordRatio"]) for row in rows)
    assert socket_error <= 0.001, (folder, socket_error)
    assert chord_ratio <= 1.0001, (folder, chord_ratio)

    body_steps = []
    rail_speeds = []
    reverse_steps = 0
    for first, second in zip(rows, rows[1:]):
        time = float(second["time"])
        dt = time - float(first["time"])
        body_steps.append((
            math.dist(
                (float(first["bodyX"]), float(first["bodyY"])),
                (float(second["bodyX"]), float(second["bodyY"])),
            ),
            time,
            dt,
            second["dragging"] == "True",
        ))
        before = rail_distance(float(first["track"]), width, height)
        after = rail_distance(float(second["track"]), width, height)
        delta = (after - before + perimeter / 2.0) % perimeter - perimeter / 2.0
        if dt > 0.001:
            rail_speeds.append(abs(delta) / dt)
        if (first["crossingRoute"] == second["crossingRoute"] == "True"
                and first["routeDirection"] == second["routeDirection"]
                and delta * int(second["routeDirection"]) < -0.001):
            reverse_steps += 1

    max_body_step = max(step for step, _, _, _ in body_steps)
    max_rail_speed = max(rail_speeds)
    assert max_rail_speed <= 9.1, (folder, max_rail_speed)
    assert reverse_steps == 0, (folder, reverse_steps)
    assert all(
        step <= (13.0 * (dt + 0.025) + 0.01 if dragging else 0.15)
        for step, _, dt, dragging in body_steps
    ), (folder, max_body_step)

    if target is None:
        assert {row["dragging"] for row in rows} == {"True", "False"}, folder
        assert max((step for step, time, _, _ in body_steps if time > 2.6), default=0) < 0.15, folder
    else:
        last = rows[-1]
        error = math.dist((float(last["bodyX"]), float(last["bodyY"])), target)
        assert error < 0.05 and last["crossingRoute"] == "False", (folder, error)

    print(
        f"{folder.name}: frames={len(frames)} bodyStep={max_body_step:.3f} "
        f"railSpeed={max_rail_speed:.3f} socketError={socket_error:.5f} "
        f"chordRatio={chord_ratio:.5f} reverseSteps={reverse_steps}"
    )


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("capture_root", type=Path)
    parser.add_argument("--min-frames", type=int, default=40)
    args = parser.parse_args()
    for name, target in CASES.items():
        check_capture(args.capture_root / name, target, args.min_frames)
    print("source motion validation passed")


if __name__ == "__main__":
    main()

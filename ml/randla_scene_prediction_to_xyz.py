"""Convert a RandLA scene prediction JSON to a colored XYZ preview."""

from __future__ import annotations

import argparse
import json
from pathlib import Path
from typing import Any

import numpy as np

from ml.randla_custom_bridge import load_strict_xyzrgb_room_txt


S3DIS_COLORS: dict[int, tuple[int, int, int]] = {
    0: (65, 120, 255),    # ceiling
    1: (40, 170, 85),     # floor
    2: (230, 50, 45),     # wall
    3: (255, 135, 0),     # beam
    4: (125, 70, 20),     # column
    5: (255, 235, 0),     # window
    6: (150, 80, 255),    # door
    7: (170, 170, 170),   # bookcase -> clutter
    8: (170, 170, 170),   # chair -> clutter
    9: (170, 170, 170),   # sofa -> clutter
    10: (170, 170, 170),  # table -> clutter
    11: (170, 170, 170),  # board -> clutter
    12: (170, 170, 170),  # clutter
}

UNKNOWN_COLOR = (255, 255, 255)
MISSING_COLOR = (110, 110, 110)


def _load_predictions(path: Path) -> tuple[str, list[dict[str, Any]]]:
    payload = json.loads(path.read_text(encoding="utf-8"))
    label_space = str(payload.get("label_space") or "s3dis13")
    predictions = payload.get("predictions")
    if not isinstance(predictions, list):
        raise ValueError(f"{path}: expected a predictions list.")
    return label_space, predictions


def convert_scene_prediction_to_xyz(input_room: Path, scene_prediction_json: Path, output_xyz: Path) -> dict[str, Any]:
    room = load_strict_xyzrgb_room_txt(input_room)
    label_space, predictions = _load_predictions(scene_prediction_json)

    colors = np.zeros((room.point_count, 3), dtype=np.uint8)
    colors[:, :] = np.asarray(MISSING_COLOR, dtype=np.uint8)
    assigned = np.zeros(room.point_count, dtype=bool)

    duplicate_count = 0
    out_of_range_count = 0
    unknown_class_count = 0

    for row in predictions:
        if not isinstance(row, dict):
            continue
        point_index = int(row.get("point_index", -1))
        class_id = int(row.get("class_id", -1))
        if point_index < 0 or point_index >= room.point_count:
            out_of_range_count += 1
            continue
        if assigned[point_index]:
            duplicate_count += 1
        color = S3DIS_COLORS.get(class_id)
        if color is None:
            color = UNKNOWN_COLOR
            unknown_class_count += 1
        colors[point_index, :] = np.asarray(color, dtype=np.uint8)
        assigned[point_index] = True

    output_xyz = output_xyz.expanduser().resolve()
    output_xyz.parent.mkdir(parents=True, exist_ok=True)
    with output_xyz.open("w", encoding="utf-8", newline="\n") as handle:
        handle.write("# X Y Z R G B\n")
        handle.write(f"# Source room: {input_room.expanduser().resolve()}\n")
        handle.write(f"# Scene prediction: {scene_prediction_json.expanduser().resolve()}\n")
        handle.write(f"# Label space: {label_space}\n")
        for xyz, rgb in zip(room.xyz, colors):
            handle.write(
                f"{xyz[0]:.6f} {xyz[1]:.6f} {xyz[2]:.6f} "
                f"{int(rgb[0])} {int(rgb[1])} {int(rgb[2])}\n"
            )

    summary = {
        "output_xyz": str(output_xyz),
        "input_room": str(input_room.expanduser().resolve()),
        "scene_prediction_json": str(scene_prediction_json.expanduser().resolve()),
        "label_space": label_space,
        "point_count": int(room.point_count),
        "prediction_count": int(len(predictions)),
        "colored_point_count": int(np.count_nonzero(assigned)),
        "missing_point_count": int(room.point_count - np.count_nonzero(assigned)),
        "duplicate_prediction_count": int(duplicate_count),
        "out_of_range_prediction_count": int(out_of_range_count),
        "unknown_class_count": int(unknown_class_count),
    }
    return summary


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input-room", type=Path, required=True)
    parser.add_argument("--scene-prediction-json", type=Path, required=True)
    parser.add_argument("--output-xyz", type=Path, required=True)
    parser.add_argument("--summary-json", type=Path)
    parser.add_argument("--pretty", action="store_true")
    args = parser.parse_args()

    summary = convert_scene_prediction_to_xyz(args.input_room, args.scene_prediction_json, args.output_xyz)
    if args.summary_json:
        summary_path = args.summary_json.expanduser().resolve()
        summary_path.parent.mkdir(parents=True, exist_ok=True)
        summary_path.write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(json.dumps(summary, indent=2 if args.pretty else None))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

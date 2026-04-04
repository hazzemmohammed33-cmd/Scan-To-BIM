import argparse
import json


def read_segments(filepath):
    segments = {}

    with open(filepath, "r", encoding="utf-8") as handle:
        for line in handle:
            if line.startswith("#") or not line.strip():
                continue

            parts = line.strip().split()
            if len(parts) < 6:
                continue

            x, y, z = float(parts[0]), float(parts[1]), float(parts[2])
            r, g, b = int(parts[3]), int(parts[4]), int(parts[5])
            color = f"{r},{g},{b}"

            if color not in segments:
                segments[color] = []

            segments[color].append((x, y, z))

    return segments


def classify_segment(points, color):
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    zs = [p[2] for p in points]

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)

    dx = max_x - min_x
    dy = max_y - min_y
    dz = max_z - min_z

    if dz < dx and dz < dy and dz < 0.2:
        elem_type = "floor"
    else:
        elem_type = "wall"

    return {
        "color": color,
        "type": elem_type,
        "point_count": len(points),
        "dx": dx,
        "dy": dy,
        "dz": dz,
        "min_x": min_x,
        "max_x": max_x,
        "min_y": min_y,
        "max_y": max_y,
        "min_z": min_z,
        "max_z": max_z,
    }


def to_mm(value_meters):
    return round(value_meters * 1000.0, 3)


def to_revit_payload(elements):
    walls = []
    floors = []

    for element in elements:
        if element["type"] == "floor":
            min_x = to_mm(element["min_x"])
            max_x = to_mm(element["max_x"])
            min_y = to_mm(element["min_y"])
            max_y = to_mm(element["max_y"])
            base_z = to_mm(element["min_z"])
            thickness = max(150.0, to_mm(element["dz"]))

            outer_loop = [
                {
                    "p0": {"x": min_x, "y": min_y, "z": base_z},
                    "p1": {"x": max_x, "y": min_y, "z": base_z},
                },
                {
                    "p0": {"x": max_x, "y": min_y, "z": base_z},
                    "p1": {"x": max_x, "y": max_y, "z": base_z},
                },
                {
                    "p0": {"x": max_x, "y": max_y, "z": base_z},
                    "p1": {"x": min_x, "y": max_y, "z": base_z},
                },
                {
                    "p0": {"x": min_x, "y": max_y, "z": base_z},
                    "p1": {"x": min_x, "y": min_y, "z": base_z},
                },
            ]

            floors.append(
                {
                    "name": f"Segment floor {element['color']}",
                    "category": "OST_Floors",
                    "boundary": {"outerLoop": outer_loop},
                    "thickness": thickness,
                    "baseLevel": 0,
                    "baseOffset": base_z,
                }
            )
            continue

        thickness = max(120.0, min(to_mm(element["dx"]), to_mm(element["dy"])))
        height = max(100.0, to_mm(element["dz"]))
        base_offset = to_mm(element["min_z"])

        if element["dx"] >= element["dy"]:
            center_y = to_mm((element["min_y"] + element["max_y"]) / 2.0)
            start = {
                "x": to_mm(element["min_x"]),
                "y": center_y,
                "z": base_offset,
            }
            end = {
                "x": to_mm(element["max_x"]),
                "y": center_y,
                "z": base_offset,
            }
        else:
            center_x = to_mm((element["min_x"] + element["max_x"]) / 2.0)
            start = {
                "x": center_x,
                "y": to_mm(element["min_y"]),
                "z": base_offset,
            }
            end = {
                "x": center_x,
                "y": to_mm(element["max_y"]),
                "z": base_offset,
            }

        walls.append(
            {
                "category": "OST_Walls",
                "locationLine": {"p0": start, "p1": end},
                "thickness": thickness,
                "height": height,
                "baseLevel": 0,
                "baseOffset": base_offset,
            }
        )

    return {"walls": walls, "floors": floors}


def build_output(filepath):
    raw_segments = read_segments(filepath)
    elements = [
        classify_segment(points, color)
        for color, points in sorted(raw_segments.items())
    ]
    return {
        "source": filepath,
        "elements": elements,
        "revit": to_revit_payload(elements),
    }


def main():
    parser = argparse.ArgumentParser(
        description="Classify segmented XYZ clusters into walls and floors."
    )
    parser.add_argument("filepath", help="Path to the segmented XYZ file")
    parser.add_argument(
        "--revit-only",
        action="store_true",
        help="Print only the Revit payload",
    )
    args = parser.parse_args()

    output = build_output(args.filepath)
    if args.revit_only:
        print(json.dumps(output["revit"], indent=2))
    else:
        print(json.dumps(output, indent=2))


if __name__ == "__main__":
    main()

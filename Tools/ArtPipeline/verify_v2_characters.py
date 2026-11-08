"""Validate delivered v2 character PNGs without modifying the images."""
import hashlib
import json
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[2]
manifest = json.loads((root / "Docs/Art/v2_character_delivery.json").read_text(encoding="utf-8"))
report = {"assets": [], "errors": []}
for entry in manifest["assets"]:
    path = root / "Assets/Resources/Art" / entry["name"]
    expected = tuple(map(int, entry["size"].split("x")))
    with Image.open(path) as image:
        alpha = image.getchannel("A") if "A" in image.getbands() else None
        extrema = alpha.getextrema() if alpha is not None else None
        valid = image.size == expected and extrema == (0, 255)
        if not valid:
            report["errors"].append(entry["name"])
        report["assets"].append({"name": entry["name"], "size": list(image.size),
                                 "alpha_extrema": extrema, "valid": valid,
                                 "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
report["count"] = len(report["assets"])
if report["count"] != 34:
    report["errors"].append("Expected 28 Arthur assets and 6 clerk assets")
(root / "Docs/Art/v2_character_audit.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"count": report["count"], "errors": report["errors"]}, ensure_ascii=False))
raise SystemExit(bool(report["errors"]))

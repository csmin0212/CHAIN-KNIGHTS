"""Normalize Full Chain artwork and preview the battle strip geometry."""

import hashlib
import json
import math
from pathlib import Path
import uuid

from PIL import Image, ImageDraw, ImageOps


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Docs/Art"
DELIVERY = ART / "fullchain_art_delivery.json"
ORDER = ("mage", "guardian", "priest", "warrior")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def export(asset):
    source = ROOT / asset["source"]
    target = ROOT / asset["output"]
    with Image.open(source) as original:
        art = original.convert("RGBA")
    if art.getchannel("A").getextrema() != (0, 255):
        raise ValueError(f"{source.name}: expected a transparent cutout")

    if asset["key"] == "logo":
        art = art.crop(art.getchannel("A").getbbox())
        art = ImageOps.contain(art, (1510, 334), Image.Resampling.LANCZOS)
        position = ((1600 - art.width) // 2, (400 - art.height) // 2)
    else:
        # Translate by the measured face midpoint. The image and face proportions stay uniform.
        scale = 1000 / art.width
        art = art.resize((1000, round(art.height * scale)), Image.Resampling.LANCZOS)
        face_x, face_y = asset["source_face"]
        position = (round(500 - face_x * scale), round(480 - face_y * scale))
        asset["export_face"] = [500, 480]

    canvas = Image.new("RGBA", tuple(asset["size"]))
    canvas.paste(art, position)
    canvas.save(target)
    meta = target.with_suffix(".png.meta")
    if not meta.exists():
        meta.write_text(
            f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n"
            "TextureImporter:\n  serializedVersion: 13\n  textureType: 8\n"
            "  spriteMode: 1\n  spriteMeshType: 0\n  nPOTScale: 0\n"
            "  maxTextureSize: 4096\n  alphaIsTransparency: 1\n"
            "  mipmaps:\n    enableMipMap: 0\n"
            "  textureSettings:\n    filterMode: 1\n    wrapU: 1\n    wrapV: 1\n"
            "  platformSettings:\n  - serializedVersion: 4\n"
            "    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 4096\n"
            "    textureCompression: 0\n    overridden: 0\n",
            encoding="utf-8",
        )
    with Image.open(target) as check:
        if check.size != tuple(asset["size"]) or check.getchannel("A").getextrema() != (0, 255):
            raise ValueError(f"{target.name}: invalid export")
    asset.update(source_sha256=digest(source), sha256=digest(target))
    return canvas


def preview(images, path):
    # Same face pin, art height, strip width and rotation as BattleScreen.FullChain.cs.
    # Static inspection canvas at half size; effect colors and lighting are illustrative.
    width, height = 960, 540
    theta = math.radians(8)
    c, s = math.cos(theta), math.sin(theta)

    def screen(x, y):
        return (width / 2 + c*x - s*y, height / 2 + s*x + c*y)

    back = Image.new("RGBA", (width, height), "#20332e")
    for index, key in enumerate(ORDER):
        center = -360 + index * 240
        left = center - 120 - (180 if index == 0 else 0)
        right = center + 120 + (180 if index == 3 else 0)
        corners = [screen(x, y) for x, y in [(left, -400), (right, -400), (right, 400), (left, 400)]]
        mask = Image.new("L", back.size)
        ImageDraw.Draw(mask).polygon(corners, fill=255)
        strip = Image.new("RGBA", back.size, "#3e6655")
        art = images[key].resize((469, 750), Image.Resampling.LANCZOS)
        face_x, face_y = screen(center, -70)
        strip.alpha_composite(art, (round(face_x - 469/2), round(face_y - 225)))
        back.paste(strip, mask=mask)

    draw = ImageDraw.Draw(back)
    for x in (-240, 0, 240):
        draw.line((screen(x, -400), screen(x, 400)), fill="#b5f4c9", width=2)
    shade = Image.new("RGBA", back.size)
    draw = ImageDraw.Draw(shade)
    for y in range(280, height):
        draw.line((0, y, width, y), fill=(0, 0, 0, round(213*(y-280)/(height-280))))
    back.alpha_composite(shade)
    back.alpha_composite(images["logo"].resize((640, 160), Image.Resampling.LANCZOS), (160, 352))
    back.convert("RGB").save(path, quality=95)


def main():
    data = json.loads(DELIVERY.read_text(encoding="utf-8"))
    if len(data["assets"]) != 5 or {asset["key"] for asset in data["assets"]} != {*ORDER, "logo"}:
        raise ValueError("Expected four portraits and one logo")
    images = {asset["key"]: export(asset) for asset in data["assets"]}
    preview(images, ART / "fullchain_cut_in_preview.jpg")
    DELIVERY.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print("Verified five transparent Full Chain PNG exports")


if __name__ == "__main__":
    main()

#!/usr/bin/env python
"""87.4.1: build dock/hover unit portraits from the HD art pack.

Source: <art repo>/hd/portraits/<unitId>.png -- white-background RGB, 1024x1024
or 512x512. The file name IS the game's unit id, so the mapping is direct.

Framing rules (87.4.2 "one framing for every card, no bust/full mixing"):
  * background = near-white pixels connected to the image border, so interior
    whites (armour, eyes) stay opaque
  * content box = opaque pixels of the kept foreground components
  * bust frame  = square, top edge = content top, centred on the content
    centre, side = 0.45 x content height clamped to 35%..75% of the content
    width. Every unit gets the same treatment, so no card shows a bust while
    its neighbour shows a whole figure.
  * full frame  = square around the content box (side = max(w, h)), centred
  * RGB of every non-solid pixel is bled from the nearest solid pixel so the
    cut edge never shows a white halo on the dark card

Head framing overrides (87.4.3, "龙只有翅膀没有头"):
  The mechanical rule above assumes the face sits at the top centre of the
  figure. That is true for people on foot, but wrong for creatures whose
  head is off to one side or below the top of the wings (dragons, serpents,
  multi-headed beasts, riders on a mount). For those the rule cropped a
  patch of wing, tentacle, belly or weapon instead of a face.

  HEAD_FRAME_OVERRIDES below is a hand-verified table of those units. Each
  entry is (x0, y0, side, mode) in source sprite pixel coordinates
  <unitId>.png: x0/y0 are the top-left corner of the square crop and side is
  its edge length in source pixels. The square is clamped to the source
  image bounds. Every override was picked by eye on a zoomed copy of the
  source art (see artifacts/portrait_fix/) so that the real head -- face,
  muzzle, eye -- fills roughly 35%..75% of the crop width.

  Units that are not listed keep the mechanical rule. index.json records
  "headSource": "override" | "rule" for every portrait so the gate test can
  check both paths independently.

Outputs: assets/portraits/<unitId>_head.png (128x128), <unitId>_full.png
(256x256), index.json, LICENSE.md and two contact sheets under artifacts/.
"""

from __future__ import annotations

import json
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

REPO = Path(__file__).resolve().parents[1]
SOURCE = Path(os.environ.get("CF_PORTRAIT_SOURCE", REPO.parent / "bastion-duel-art-assets" / "hd" / "portraits"))
OUT = REPO / "assets" / "portraits"
ARTIFACTS = REPO / "artifacts"

HEAD_SIZE = 128
FULL_SIZE = 256
BUST_RATIO = 0.45
BUST_MIN_WIDTH_RATIO = 0.35
BUST_MAX_WIDTH_RATIO = 0.75
WIDE_ASPECT = 1.15
WHITE_MIN = 232
WHITE_SPREAD = 18
KEEP_AREA_RATIO = 0.20
SOLID_ALPHA = 250

# The framing constants that index.json publishes; the gate test feeds the
# same dictionary back in so both sides always agree.
INDEX_PARAMS = {
    "bustRatio": BUST_RATIO,
    "bustMinWidthRatio": BUST_MIN_WIDTH_RATIO,
    "bustMaxWidthRatio": BUST_MAX_WIDTH_RATIO,
    "wideAspect": WIDE_ASPECT,
}

# ---------------------------------------------------------------------------
# 87.4.3 hand-verified head frames.  (x0, y0, side, mode) in SOURCE PIXELS.
# ---------------------------------------------------------------------------
HEAD_FRAME_OVERRIDES: dict[str, tuple[int, int, int, str]] = {
    # --- creatures whose face is not at the top centre of the figure -------
    "e000": (580, 235, 235, "bust"),     # blue dragon: head at the right, wings on the left
    "h01V": (430, 155, 200, "bust"),     # bald imp: face right of the ear crest
    "n002": (415, 185, 200, "bust"),     # green dragon warrior: head under the crown
    "n00H": (700, 425, 190, "bust"),     # winged serpent: head at the far right of the coil
    "n010": (600, 230, 230, "bust"),     # frost dragon: head at the right, wing fills the left
    "n01C": (478, 24, 205, "bust"),      # tentacle: the spiky crown and hooked tip at the top
    "n01D": (625, 330, 230, "bust"),     # void dragon: head at the right of the wing span
    "n028": (650, 350, 200, "bust"),     # phoenix: head on the right, wings on the left
    "n02D": (450, 240, 135, "bust"),     # ice queen: face below the crown, staff orb was cropped
    "n02M": (675, 380, 220, "bust"),     # blue dragon: head at the right of the wings
    "n02J": (340, 45, 240, "bust"),      # ice elemental: head is the crystal crest on top
    "u000": (700, 475, 230, "bust"),     # skeleton dragon: skull at the right of the wing
    "u00D": (450, 220, 160, "bust"),     # crowned skeleton: skull below the ice staff
    "z000": (400, 155, 190, "bust"),     # dark elf: face sits below the spiked helm
    "n001": (695, 415, 235, "bust"),     # red dragon: head at the right, low in the body
    "n004": (618, 285, 248, "bust"),     # green lizard: full snout, eye and purple frill with margin
    "n007": (725, 490, 225, "bust"),     # spiked turtle: head at the right
    "n017": (690, 265, 260, "bust"),     # white wolf: head at the right
    "n018": (740, 335, 265, "bust"),     # polar bear: full head including black nose tip
    "n01B": (640, 425, 235, "bust"),     # black dragon: head at the right
    "n01G": (712, 122, 280, "bust"),     # hellhound: include glowing green eye, ears, snout and fangs
    "n01P": (715, 295, 205, "bust"),     # hydra: the leading head at the right
    "n029": (705, 395, 240, "bust"),     # lava beast: head at the right
    "n02B": (445, 225, 265, "bust"),     # mammoth: head and tusks on the right
    "n02X": (775, 355, 220, "bust"),     # coral turtle: head at the right
    "n02Y": (690, 125, 200, "bust"),     # red serpent: head at the top right
    "o007": (635, 410, 250, "bust"),     # armoured rhino: horned head at the right

    # --- mounted units: the rider's head sits well below the raised weapon --
    "o008": (420, 235, 145, "bust"),     # rider on a bull: plumed helm
    "o009": (600, 280, 200, "bust"),     # griffin rider: griffin head with the golden beak
    "o00B": (660, 400, 250, "bust"),     # rider on a tiger: tiger head
    "h00Y": (362, 130, 150, "bust"),     # griffin rider: griffin head with the golden beak
    "h016": (372, 115, 140, "bust"),     # griffin rider: griffin head with the golden beak
    "n01Y": (385, 175, 115, "bust"),     # red griffin: golden head and beak on the right

    # --- rule frame cut the face in half or showed only equipment ----------
    "e003": (475, 50, 140, "bust"),      # hooded elf: face sat on the right frame edge
    "e00B": (400, 45, 170, "bust"),      # moss golem: head is the rounded mass on top
    "h04I": (450, 150, 130, "bust"),     # necromancer: pale face below the spiked helm
    "hmtm": (235, 95, 115, "bust"),     # mortar dwarf: the face is squeezed under the barrel
    "n00X": (370, 150, 180, "bust"),     # gold knight: the rule cropped the spear blade
    "z002": (205, 200, 200, "bust"),     # dwarf sniper: head is high on the left
    "n00D": (445, 60, 215, "bust"),      # skeleton archer: hood + skull profile centred instead of shoulder
    "n01S": (442, 35, 205, "bust"),      # nightmare: spiked dark helm and glowing eye centred
    "n027": (330, 92, 230, "bust"),      # void reaver: helmet with purple glowing visor centred (was shoulder)
    "u001": (418, 58, 275, "bust"),      # banshee: face and glowing eye centred, hair top kept
}


def background_mask(rgb: np.ndarray) -> np.ndarray:
    arr = rgb.astype(np.int16)
    low = arr.min(axis=2)
    spread = arr.max(axis=2) - low
    candidate = (low >= WHITE_MIN) & (spread <= WHITE_SPREAD)
    labels, count = ndimage.label(candidate)
    if count == 0:
        return np.zeros(candidate.shape, dtype=bool)
    border = set(np.unique(np.concatenate([labels[0, :], labels[-1, :], labels[:, 0], labels[:, -1]])).tolist())
    border.discard(0)
    if not border:
        return np.zeros(candidate.shape, dtype=bool)
    return np.isin(labels, sorted(border))


def keep_main_foreground(alpha: np.ndarray, only_largest: bool = False) -> np.ndarray:
    """Drop specks and neighbouring characters that a 2x2 grid crop left behind."""
    solid = alpha > 24
    labels, count = ndimage.label(solid)
    if count <= 1:
        return solid
    areas = ndimage.sum(solid, labels, index=range(1, count + 1))
    largest = float(areas.max())
    if only_largest:
        keep = [int(np.argmax(areas)) + 1]
    else:
        keep = [index + 1 for index, area in enumerate(areas) if area >= largest * KEEP_AREA_RATIO]
    return np.isin(labels, keep)


def build_alpha(rgb: np.ndarray, background: np.ndarray) -> np.ndarray:
    alpha = np.where(background, 0, 255).astype(np.uint8)
    ring = ndimage.binary_dilation(background, iterations=2) & ~background
    low = rgb.min(axis=2).astype(np.float32)
    soft = np.clip((255.0 - low) / 40.0, 0.0, 1.0) * 255.0
    alpha[ring] = np.minimum(alpha[ring], soft[ring].astype(np.uint8))
    return alpha


def bleed_rgb(rgb: np.ndarray, alpha: np.ndarray) -> np.ndarray:
    solid = alpha >= SOLID_ALPHA
    if not solid.any():
        return rgb
    _, (iy, ix) = ndimage.distance_transform_edt(~solid, return_indices=True)
    return rgb[iy, ix]


def content_box(solid: np.ndarray) -> tuple[int, int, int, int]:
    rows = np.nonzero(solid.any(axis=1))[0]
    cols = np.nonzero(solid.any(axis=0))[0]
    return int(cols[0]), int(rows[0]), int(cols[-1]) + 1, int(rows[-1]) + 1


def bust_frame(
    box: tuple[int, int, int, int],
    shape: tuple[int, int],
    params: dict | None = None,
) -> tuple[int, int, int, str]:
    """One framing rule for the whole dock, chosen by the figure's own aspect.

    Tall or square figures (people, beasts) get a top-anchored bust; wide
    figures (wingspans, vehicles) get the whole subject, because a top-centre
    crop of a winged creature is a patch of wing texture, not a portrait.
    """
    p = INDEX_PARAMS if params is None else params
    left, top, right, bottom = box
    width = right - left
    height = bottom - top
    if width > p["wideAspect"] * height:
        side = max(width, height)
        x0 = (left + right) // 2 - side // 2
        y0 = (top + bottom) // 2 - side // 2
        mode = "wide"
    else:
        side = min(
            max(p["bustRatio"] * height, p["bustMinWidthRatio"] * width),
            p["bustMaxWidthRatio"] * width,
        )
        side = max(8, int(round(side)))
        x0 = (left + right) // 2 - side // 2
        y0 = top
        mode = "bust"
    image_height, image_width = shape
    if side <= image_width:
        x0 = int(np.clip(x0, 0, image_width - side))
    if side <= image_height:
        y0 = int(np.clip(y0, 0, image_height - side))
    return x0, y0, side, mode


def resolve_head_frame(
    unit_id: str,
    box: tuple[int, int, int, int],
    source_size: tuple[int, int],
    params: dict | None = None,
) -> tuple[int, int, int, str, str]:
    """Resolve the head crop for one unit.

    Pure function so the gate test can replay it exactly.  Returns
    (x0, y0, side, mode, source) where source is "override" for the
    hand-verified table and "rule" for the mechanical framing rule.
    source_size is (width, height) of the source PNG, as stored in index.json.
    """
    override = HEAD_FRAME_OVERRIDES.get(unit_id)
    if override is not None:
        x0, y0, side, mode = override
        width, height = source_size
        side = int(side)
        x0 = int(min(max(int(x0), 0), max(0, width - side)))
        y0 = int(min(max(int(y0), 0), max(0, height - side)))
        return x0, y0, side, mode, "override"
    x0, y0, side, mode = bust_frame(box, (source_size[1], source_size[0]), params)
    return x0, y0, side, mode, "rule"


def full_frame(box: tuple[int, int, int, int]) -> tuple[int, int, int]:
    left, top, right, bottom = box
    side = max(right - left, bottom - top)
    return (left + right) // 2 - side // 2, (top + bottom) // 2 - side // 2, side


def crop_square(image: Image.Image, x0: int, y0: int, side: int) -> Image.Image:
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.paste(image.crop((x0, y0, x0 + side, y0 + side)), (0, 0))
    return canvas


def contact_sheet(images: list[tuple[str, Image.Image]], cell: int, columns: int, path: Path) -> None:
    rows = (len(images) + columns - 1) // columns
    sheet = Image.new("RGBA", (columns * cell, rows * cell), (27, 31, 39, 255))
    for index, (_, image) in enumerate(images):
        thumb = image.resize((cell, cell), Image.LANCZOS)
        sheet.alpha_composite(thumb, ((index % columns) * cell, (index // columns) * cell))
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path)


def main() -> int:
    if not SOURCE.is_dir():
        print(f"portrait source not found: {SOURCE}")
        return 1

    OUT.mkdir(parents=True, exist_ok=True)
    entries: list[dict] = []
    head_sheet: list[tuple[str, Image.Image]] = []
    full_sheet: list[tuple[str, Image.Image]] = []
    warnings: list[str] = []

    for path in sorted(SOURCE.glob("*.png")):
        unit_id = path.stem
        source_image = Image.open(path).convert("RGB")
        rgb = np.asarray(source_image)
        height, width = rgb.shape[:2]
        background = background_mask(rgb)
        alpha = build_alpha(rgb, background)
        solid = keep_main_foreground(alpha)
        if not solid.any():
            warnings.append(f"{unit_id}: no foreground")
            continue

        box = content_box(solid)
        if box[0] <= 2 or box[1] <= 2 or box[2] >= width - 2 or box[3] >= height - 2:
            narrower = keep_main_foreground(alpha, only_largest=True)
            narrower_box = content_box(narrower)
            if narrower_box != box:
                warnings.append(f"{unit_id}: dropped neighbour component {box} -> {narrower_box}")
                solid = narrower
                box = narrower_box

        head_x, head_y, head_side, head_mode, head_source = resolve_head_frame(
            unit_id, box, (width, height), INDEX_PARAMS
        )
        head = (head_x, head_y, head_side)
        full = full_frame(box)
        rgba = Image.fromarray(np.dstack([bleed_rgb(rgb, alpha), alpha]), "RGBA")
        head_image = crop_square(rgba, *head).resize((HEAD_SIZE, HEAD_SIZE), Image.LANCZOS)
        full_image = crop_square(rgba, *full).resize((FULL_SIZE, FULL_SIZE), Image.LANCZOS)
        head_image.save(OUT / f"{unit_id}_head.png", optimize=True)
        full_image.save(OUT / f"{unit_id}_full.png", optimize=True)

        entries.append(
            {
                "unitId": unit_id,
                "head": f"{unit_id}_head.png",
                "full": f"{unit_id}_full.png",
                "sourceSize": [width, height],
                "contentBox": list(box),
                "headMode": head_mode,
                "headSource": head_source,
                "headFrame": list(head),
                "fullFrame": list(full),
            }
        )
        head_sheet.append((unit_id, head_image))
        full_sheet.append((unit_id, full_image))

    index = {
        "version": 4,
        "source": "bastion-duel-art-assets/hd/portraits",
        "license": "CC BY 4.0",
        "headSize": HEAD_SIZE,
        "fullSize": FULL_SIZE,
        "bustRatio": BUST_RATIO,
        "bustMinWidthRatio": BUST_MIN_WIDTH_RATIO,
        "bustMaxWidthRatio": BUST_MAX_WIDTH_RATIO,
        "wideAspect": WIDE_ASPECT,
        "headFrameOverrides": sorted(HEAD_FRAME_OVERRIDES),
        "portraits": entries,
    }
    (OUT / "index.json").write_text(json.dumps(index, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    license_text = (
        "# 立绘来源与许可\n\n"
        "本目录全部 PNG 由 tools/build_portraits.py 从素材仓 "
        "bastion-duel-art-assets 的 hd/portraits/ 高清立绘原稿生成。\n\n"
        "- 原稿仓库：<https://github.com/wjt0321/bastion-duel-art-assets>\n"
        "- 原稿许可：Creative Commons Attribution 4.0 International（CC BY 4.0），许可全文见该仓库 LICENSE。\n"
        "- 本目录改动（CC BY 4.0 §3(a)(1)(B)）：去除白底、按统一规则裁切胸像与全身取景、"
        "缩放为 128x128（胸像）与 256x256（全身）。\n"
        "- 87.4.3 追加：龙、翼蛇、多头兽、骑乘等生物的头部位置由人工核定表 "
        "tools/build_portraits.py::HEAD_FRAME_OVERRIDES 单独指定，避免裁到翅膀或肚皮。\n"
    )
    (OUT / "LICENSE.md").write_text(license_text, encoding="utf-8", newline="\n")

    contact_sheet(head_sheet, 128, 14, ARTIFACTS / "portraits_head_sheet.png")
    contact_sheet(full_sheet, 128, 14, ARTIFACTS / "portraits_full_sheet.png")

    sides = [entry["headFrame"][2] for entry in entries]
    bust_count = sum(1 for entry in entries if entry["headMode"] == "bust")
    wide_count = sum(1 for entry in entries if entry["headMode"] == "wide")
    override_count = sum(1 for entry in entries if entry["headSource"] == "override")
    print(f"portraits={len(entries)} head={HEAD_SIZE} full={FULL_SIZE} warnings={len(warnings)}")
    print(f"bust={bust_count} wide={wide_count} headOverride={override_count}")
    print(f"frame side min/median/max = {min(sides)}/{int(np.median(sides))}/{max(sides)}")
    for warning in warnings:
        print("WARN " + warning)
    return 0


if __name__ == "__main__":
    sys.exit(main())

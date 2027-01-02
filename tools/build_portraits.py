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


def bust_frame(box: tuple[int, int, int, int], shape: tuple[int, int]) -> tuple[int, int, int, str]:
    """One framing rule for the whole dock, chosen by the figure's own aspect.

    Tall or square figures (people, beasts) get a top-anchored bust; wide
    figures (wingspans, vehicles) get the whole subject, because a top-centre
    crop of a winged creature is a patch of wing texture, not a portrait.
    """
    left, top, right, bottom = box
    width = right - left
    height = bottom - top
    if width > WIDE_ASPECT * height:
        side = max(width, height)
        x0 = (left + right) // 2 - side // 2
        y0 = (top + bottom) // 2 - side // 2
        mode = "wide"
    else:
        side = min(max(BUST_RATIO * height, BUST_MIN_WIDTH_RATIO * width), BUST_MAX_WIDTH_RATIO * width)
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

        head_x, head_y, head_side, head_mode = bust_frame(box, (height, width))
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
                "headFrame": list(head),
                "fullFrame": list(full),
            }
        )
        head_sheet.append((unit_id, head_image))
        full_sheet.append((unit_id, full_image))

    index = {
        "version": 3,
        "source": "bastion-duel-art-assets/hd/portraits",
        "license": "CC BY 4.0",
        "headSize": HEAD_SIZE,
        "fullSize": FULL_SIZE,
        "bustRatio": BUST_RATIO,
        "bustMinWidthRatio": BUST_MIN_WIDTH_RATIO,
        "bustMaxWidthRatio": BUST_MAX_WIDTH_RATIO,
        "wideAspect": WIDE_ASPECT,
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
    )
    (OUT / "LICENSE.md").write_text(license_text, encoding="utf-8", newline="\n")

    contact_sheet(head_sheet, 128, 14, ARTIFACTS / "portraits_head_sheet.png")
    contact_sheet(full_sheet, 128, 14, ARTIFACTS / "portraits_full_sheet.png")

    sides = [entry["headFrame"][2] for entry in entries]
    bust_count = sum(1 for entry in entries if entry["headMode"] == "bust")
    wide_count = sum(1 for entry in entries if entry["headMode"] == "wide")
    print(f"portraits={len(entries)} head={HEAD_SIZE} full={FULL_SIZE} warnings={len(warnings)}")
    print(f"bust={bust_count} wide={wide_count}")
    print(f"frame side min/median/max = {min(sides)}/{int(np.median(sides))}/{max(sides)}")
    for warning in warnings:
        print("WARN " + warning)
    return 0


if __name__ == "__main__":
    sys.exit(main())

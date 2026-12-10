"""Tiñe la prenda principal de un aspecto Rocketbox (MIT) para crear variantes de ropa sin modelos nuevos.
Lee los aspectos con «dye» de Art/Characters/Wardrobe~/wardrobe.json: cada tinte elige píxeles por tono (hue ± spread),
saturación y brillo, y los lleva al color destino conservando pliegues, costuras y estampados (solo cambia tono y escala
el brillo). La piel (≈15°) queda fuera de todos los rangos. Escribe Art/Characters/Rocketbox/Tintes/<id>_body.png y una
lámina de revisión en Art/Previews~/ropa_tintes.png. Uso: python build_outfit_dyes.py
"""
import colorsys
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ART = Path(__file__).resolve().parent.parent
ROCKETBOX = ART / "Characters" / "Rocketbox"
OUT = ROCKETBOX / "Tintes"


def rgb_to_hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = a.max(-1), a.min(-1)
    d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    rc = np.where(m, (mx - r) / np.where(m, d, 1), 0)
    gc = np.where(m, (mx - g) / np.where(m, d, 1), 0)
    bc = np.where(m, (mx - b) / np.where(m, d, 1), 0)
    h = np.where(r == mx, bc - gc, np.where(g == mx, 2 + rc - bc, 4 + gc - rc))
    h = (h / 6) % 1
    s = np.where(mx > 0, d / np.where(mx > 0, mx, 1), 0)
    return np.stack([h, s, mx], -1)


def hsv_to_rgb(hsv):
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    i = np.floor(h * 6).astype(int) % 6
    f = h * 6 - np.floor(h * 6)
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    r = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [v, q, p, p, t, v])
    g = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [t, v, v, q, p, p])
    b = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [p, p, t, v, v, q])
    return np.stack([r, g, b], -1)


def dye(image, spec):
    a = np.asarray(image.convert("RGB")).astype(np.float32) / 255
    hsv = rgb_to_hsv(a)
    dist = np.abs(((hsv[..., 0] * 360 - spec["hue"]) + 180) % 360 - 180)
    mask = ((dist <= spec["spread"]) & (hsv[..., 1] >= spec["min_sat"]) & (hsv[..., 1] <= spec["max_sat"])
            & (hsv[..., 2] >= spec["min_val"]) & (hsv[..., 2] <= spec["max_val"]))
    # Borde suave: evita un halo duro entre la prenda teñida y lo demás.
    soft = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
    target = tuple(int(spec["target"][i:i + 2], 16) / 255 for i in (0, 2, 4))
    th, ts, tv = colorsys.rgb_to_hsv(*target)
    mean_s = float(hsv[..., 1][mask].mean()) if mask.any() else 1
    mean_v = float(hsv[..., 2][mask].mean()) if mask.any() else 1
    new = hsv.copy()
    new[..., 0] = th
    new[..., 1] = np.clip(hsv[..., 1] * (ts / max(mean_s, 1e-3)), 0, 1)
    new[..., 2] = np.clip(hsv[..., 2] * (tv / max(mean_v, 1e-3)), 0, 1)
    out = a * (1 - soft[..., None]) + hsv_to_rgb(new) * soft[..., None]
    return Image.fromarray((out * 255 + .5).astype(np.uint8)), float(mask.mean())


def main():
    wardrobe = json.loads((ART / "Characters" / "Wardrobe~" / "wardrobe.json").read_text(encoding="utf-8"))
    OUT.mkdir(exist_ok=True)
    tiles = []
    for look in wardrobe["street"]:
        if not look.get("dye"):
            continue
        source = Image.open(ROCKETBOX / look["model"] / "body_color.png")
        result = source
        for spec in look["dye"]:
            result, share = dye(result, spec)
            print(f"{look['id']}: {share * 100:.1f} % de la textura teñida")
        result.save(OUT / f"{look['id']}_body.png")
        tiles.append((look["id"], source.convert("RGB").resize((256, 256)), result.convert("RGB").resize((256, 256))))
    sheet = Image.new("RGB", (4 * 256, 18 + ((len(tiles) + 1) // 2) * 274), (40, 44, 50))
    draw = ImageDraw.Draw(sheet)
    for k, (name, before, after) in enumerate(tiles):
        x, y = (k % 2) * 512, (k // 2) * 274
        draw.text((x + 4, y + 2), name, fill=(240, 240, 240))
        sheet.paste(before, (x, y + 16))
        sheet.paste(after, (x + 256, y + 16))
    sheet.save(ART / "Previews~" / "ropa_tintes.png")


if __name__ == "__main__":
    main()

"""Genera variantes de vestimenta con los mapas de región del ZIP local."""

from argparse import ArgumentParser
from io import BytesIO
import json
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from PIL import Image


WARDROBE = {
    "rp_eric_rigged_001": {
        "marino": ("344759", "ABC7DE"),
        "oliva": ("3F483C", "B6CBB9"),
        "arena": ("55443C", "DDC5A1"),
        "granate": ("513542", "D5C1CC"),
    },
    "rp_carla_rigged_001": {
        "ciruela": ("564357", "AC977F"),
    },
    "rp_claudia_rigged_002": {
        "jade": ("4A8276", "BCAC92"),
        "terracota": ("B76C54", "536270"),
    },
}
POLICE = {
    "rp_eric_rigged_001": {"policia": ("22394E", "416586")},
    "rp_carla_rigged_001": {"policia": ("385A78", "28394F")},
}
SECURITY = {
    "rp_eric_rigged_001": {"seguridad": ("323833", "535F54")},
    "rp_claudia_rigged_002": {"seguridad": ("414B43", "333A39")},
}
RESOLUTION = (1024, 1024)
WARDROBE_CATALOG = Path(__file__).with_name("wardrobe.json")


def commercial_palette():
    catalog = json.loads(WARDROBE_CATALOG.read_text(encoding="utf-8"))
    palettes = {}
    for model in WARDROBE:
        name = model.split("_")[1]
        palette = {entry["look"]: entry["colors"] for entry in catalog["street"]
                   if entry["model"] == name and "colors" in entry}
        palette.update({entry["id"]: entry[name] for entry in catalog["uniforms"]})
        palettes[model] = palette
    return palettes


def load(archive, path):
    return Image.open(BytesIO(archive.read(path))).convert("RGB")


def strength(mask, channel):
    other = 3 - channel
    lead = mask[:, :, channel] - np.maximum(mask[:, :, 0], mask[:, :, other])
    return np.clip((lead - 20) / 60, 0, 1)


def recolor(base, brightness, coverage, target):
    solid = coverage >= 0.95
    if not solid.any():
        raise ValueError("El atlas no contiene la región de vestimenta prevista.")
    reference = np.median(brightness[solid])
    detail = ((brightness + 8) / (reference + 8)) ** 0.82
    # Un poco del color y contraste originales mantiene las costuras y pliegues.
    color = np.asarray(tuple(bytes.fromhex(target)), dtype=np.float32)
    cloth = np.clip(detail[:, :, None] * color + (base - brightness[:, :, None]) * 0.15, 0, 255)
    return (cloth - base) * coverage[:, :, None]


def generate(archive, destination, model, looks):
    filename = f"tex/{model}"
    diffuse = load(archive, filename + "_dif.jpg").resize(RESOLUTION, Image.Resampling.LANCZOS)
    mask = np.asarray(load(archive, filename + "_gm.tga").resize(RESOLUTION, Image.Resampling.BILINEAR),
                      dtype=np.float32)
    base = np.asarray(diffuse, dtype=np.float32)
    light = base @ np.array((0.2126, 0.7152, 0.0722), dtype=np.float32)
    green = strength(mask, 1)
    blue = strength(mask, 2)
    outside = (green == 0) & (blue == 0)
    for look, (green_color, blue_color) in looks.items():
        result = base + recolor(base, light, green, green_color) + recolor(base, light, blue, blue_color)
        pixels = np.clip(np.rint(result), 0, 255).astype(np.uint8)
        if not np.array_equal(pixels[outside], base[outside]):
            raise ValueError(f"{model}/{look}: cambió una región ajena a la ropa.")
        Image.fromarray(pixels).save(destination / f"{model}_ropa_{look}.png", optimize=True)


def main():
    args = ArgumentParser(description=__doc__)
    args.add_argument("source_zip", type=Path, help="Paquete Renderpeople Rigged People para Unity")
    args.add_argument("output", type=Path, help="Carpeta local Assets/Party/Generated/RenderpeoplePilot")
    mode = args.add_mutually_exclusive_group()
    mode.add_argument("--police", action="store_true", help="Genera solo los uniformes de policía.")
    mode.add_argument("--uniforms", action="store_true", help="Genera solo los uniformes de policía y seguridad.")
    mode.add_argument("--businesses", action="store_true", help="Genera el vestuario nuevo de peatones y negocios.")
    settings = args.parse_args()
    uniforms = {model: {**POLICE.get(model, {}), **SECURITY.get(model, {})} for model in WARDROBE}
    palette = POLICE if settings.police else uniforms if settings.uniforms else {
        model: {**looks, **uniforms[model]} for model, looks in WARDROBE.items()
    }
    if settings.businesses:
        palette = commercial_palette()
    with ZipFile(settings.source_zip) as source:
        for model, looks in palette.items():
            directory = settings.output / model
            if not (directory / f"{model}_u3d.fbx").is_file():
                raise FileNotFoundError(f"Falta el FBX importado en {directory}")
            with ZipFile(BytesIO(source.read(f"{model}_U3D.zip"))) as wardrobe:
                generate(wardrobe, directory, model, looks)
            print(f"{model}: {len(looks)} variantes de ropa")


if __name__ == "__main__":
    main()

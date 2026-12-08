"""Prepare the maps of the locally exported Character Creator evaluation model."""

import csv
import json
import shutil
from pathlib import Path


def prepare(root):
    name = "Civil_Cazadora"
    document = json.loads((root / f"{name}.json").read_text(encoding="utf-8-sig"))
    meshes = document[name]["Object"][name]["Meshes"]
    packed = {file.name: file for file in (root / "textures" / name).rglob("*_MetallicAlpha.png")}
    local_maps = root / "PbrMaps"
    local_maps.mkdir(exist_ok=True)

    def copy_map(path):
        if not path:
            return ""
        source = root / path if isinstance(path, str) else path
        destination = local_maps / source.name
        shutil.copyfile(source, destination)
        return destination.relative_to(root).as_posix()

    file = root / "Pbr.tsv"
    with file.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream, delimiter="\t")
        writer.writerow(("material", "base", "normal", "metal_smooth", "ao", "cutout", "two_sided"))
        for mesh in meshes.values():
            for name, material in mesh["Materials"].items():
                textures = material.get("Textures", {})

                def channel(key):
                    return textures.get(key, {}).get("Texture Path", "")

                base = channel("Base Color")
                cutout = base and base == channel("Opacity") and Path(base).suffix.lower() == ".png"
                writer.writerow((
                    name, copy_map(base), copy_map(channel("Normal")), copy_map(packed.get(f"{name}_MetallicAlpha.png")),
                    copy_map(channel("AO")), int(bool(cutout)), int(material.get("Two Side", False)),
                ))
    print(f"{len(meshes)} mallas CC5, {len(list(local_maps.iterdir()))} mapas URP")


def prepare_camila(root):
    from PIL import Image, ImageOps
    key = "Civil_Camila"
    meshes = json.loads((root / (key + ".json")).read_text(encoding="utf-8-sig"))[key]["Object"][key]["Meshes"]
    with (root / "Camila.tsv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream, delimiter="\t")
        writer.writerow(("material","base","normal","metal_smooth","ao","cutout","two_sided"))
        for mesh in meshes.values():
            for name, material in mesh["Materials"].items():
                def channel(key):
                    return material["Textures"].get(key, {}).get("Texture Path", "").removeprefix("./")
                base, opacity = channel("Base Color"), channel("Opacity")
                if opacity and opacity != base:
                    with Image.open(root / opacity) as mask:
                        alpha = mask.getchannel("A") if "A" in mask.getbands() and mask.getchannel("A").getextrema()[0] < 255 else mask.convert("L")
                        if base:
                            color = Image.open(root / base).convert("RGBA")
                        elif material.get("Custom Shader",{}).get("Shader Name") == "RLHair":
                            shader = material["Custom Shader"]
                            gradient = Image.open(root / shader["Image"]["Hair Root Map"]["Texture Path"]).convert("L")
                            values = shader["Variable"]
                            if values["InvertRootTip"]:
                                gradient = ImageOps.invert(gradient)
                            color = ImageOps.colorize(gradient,tuple(map(int,values["RootColor"])),
                                                      tuple(map(int,values["TipColor"]))).convert("RGBA")
                        else:
                            color = Image.new("RGBA",alpha.size,tuple(map(int,material["Diffuse Color"]))+(255,))
                        color.putalpha(alpha.resize(color.size))
                        base = "Camila_" + name + ".png"
                        color.save(root / base)
                packed = "textures/" + name + "_MetallicAlpha.png"
                row = [base, channel("Normal"), packed if (root / packed).is_file() else "", channel("AO")]
                for path in filter(None,row):
                    if not (root/path).is_file():
                        raise FileNotFoundError(path)
                writer.writerow([name,*row,int(bool(opacity)),int(material.get("Two Side",False))])

if __name__ == "__main__":
    import sys
    workspace = Path(__file__).resolve().parents[4]
    (prepare_camila if "--camila" in sys.argv else prepare)(workspace / "Assets/Party/Generated/CC5Review")

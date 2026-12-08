"""Character Creator 5 > Script > Load Python. Exportación local para la ciudad."""
from datetime import datetime
from pathlib import Path

import RLPy


def checked(status, operation):
    if status.IsError():
        raise RuntimeError(f"{operation} (CC5: {status.GetStatusCode()})")


def export_camila():
    root = Path(__file__).resolve().parents[2] / "Generated" / "CC5Review"
    template = Path(r"C:\Users\Public\Documents\Reallusion\Reallusion Templates\Actor\Character\Clothed\CC4 Camila 1.ccAvatar")
    destination = root / "Civil_Camila.fbx"
    if destination.exists():
        print(f"Ya existe {destination}")
        return
    if not template.is_file():
        raise FileNotFoundError(template)
    root.mkdir(parents=True, exist_ok=True)
    recovery = root / ("Sesion_antes_de_Camila_" + datetime.now().strftime("%Y%m%d_%H%M%S_%f") + ".ccProject")
    checked(RLPy.RFileIO.SaveProject(str(recovery)), "Guardar la sesión abierta")
    if not recovery.is_file() or not recovery.stat().st_size:
        raise IOError("CC5 no confirmó la copia de la sesión")
    checked(RLPy.RFileIO.LoadFile(str(template)), "Abrir la plantilla vestida de Camila")
    avatars = RLPy.RScene.GetAvatars()
    if len(avatars) != 1:
        raise RuntimeError(f"Se esperaba un personaje en la escena. Hay {len(avatars)}.")
    options = RLPy.RExportFbxSetting()
    options.SetOption(RLPy.EExportFbxOptions_ExportPbrTextureAsImageInOneDirectory
                      | RLPy.EExportFbxOptions_ExportMetallicAlpha
                      | RLPy.EExportFbxOptions_MergeDiffuseOpacityMap)
    options.SetOption2(RLPy.EExportFbxOptions2_UnityPreset | RLPy.EExportFbxOptions2_YUp)
    options.SetOption3(RLPy.EExportFbxOptions3_ExportJson)
    options.EnableBasicBindPose(True)
    options.EnableExportMotion(False)
    checked(RLPy.RFileIO.ExportFbxFile(avatars[0], str(destination), options), "Exportar Camila")
    if not destination.is_file() or not destination.stat().st_size:
        raise IOError("Falta el archivo FBX tras exportar")
    print(f"Camila exportada a {destination}. Sesión previa en {recovery}")


export_camila()

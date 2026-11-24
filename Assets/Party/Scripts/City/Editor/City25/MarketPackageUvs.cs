using System;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Las mallas torneadas originales no traen UV. Proyecta bandas continuas alrededor del cuerpo.
    internal sealed class MarketPackageUvs : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        private void OnPostprocessModel(GameObject model)
        {
            const string folder = "Assets/Party/Art/Props/ShopObjects/";
            string prefix;
            if (assetPath == folder + "LataCola.fbx") prefix = "Lata";
            else if (assetPath == folder + "Aceite.fbx") prefix = "Botella_hombros";
            else return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith(prefix, StringComparison.Ordinal) || filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var uv = new Vector2[vertices.Length];
                var size = mesh.bounds.size;
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                int u = (axis + 1) % 3;
                var center = mesh.bounds.center;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = vertices[i] - center;
                    // Proyección continua sin costura de atan2. Las bandas horizontales usan el eje largo.
                    uv[i] = new Vector2(.5f + p[u] / Mathf.Max(.0001f, size[u]), .5f + p[axis] / Mathf.Max(.0001f, size[axis]));
                }
                mesh.uv = uv;
            }
        }
    }
}

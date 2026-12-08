using System.IO;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Economy
{
    // Guardado en un archivo local de la máquina (persistentDataPath).
    public sealed class JsonFileProgressStore : IProgressStore
    {
        private readonly string path;

        public JsonFileProgressStore(string fileName = "alarma_banda.json") => path = Path.Combine(Application.persistentDataPath, fileName);

        public bool TryLoad(out string json)
        {
            json = null;
            if (!File.Exists(path)) return false;
            try { json = File.ReadAllText(path); return true; }
            catch (IOException) { return false; }
        }

        public void Save(string json)
        {
            try { File.WriteAllText(path, json); }
            catch (IOException e) { Debug.LogWarning("No se pudo guardar la banda: " + e.Message); }
        }

        public void Delete()
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

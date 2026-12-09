using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Alarma.DevBridge.Editor
{
    // Puente de pruebas del editor: lee pedidos de Library/Alarma/bridge.request y deja respuestas en bridge.log.
    // No depende de los módulos del juego, así que sigue respondiendo aunque el juego no compile.
    // Pedidos (uno por línea): refresh, tests, play, stop, menu:<ruta del menú>; en Play, los pasos de DevBridgeDriver.
    [InitializeOnLoad]
    public static class DevBridge
    {
        private const string Folder = "Library/Alarma";
        private const string Request = Folder + "/bridge.request";
        private const string Answer = Folder + "/bridge.log";
        private const string Console = Folder + "/bridge.console.txt";
        private const string Compile = Folder + "/bridge.compile.txt";
        private static double nextPoll;

        static DevBridge()
        {
            Directory.CreateDirectory(Folder);
            EditorApplication.update += Poll;
            Application.logMessageReceived += Record;
            CompilationPipeline.compilationStarted += _ => File.WriteAllText(Compile, "compilando " + Now() + "\n");
            CompilationPipeline.assemblyCompilationFinished += Compiled;
            EditorApplication.playModeStateChanged += state => Write("modo " + state);
            DevBridgeDriver.Init(Write);
            Write("listo (dominio cargado)");
        }

        private static string Now() => DateTime.Now.ToString("HH:mm:ss");

        private static void Write(string line) => File.AppendAllText(Answer, Now() + " " + line + "\n");

        private static void Compiled(string assembly, CompilerMessage[] messages)
        {
            var errors = messages.Where(m => m.type == CompilerMessageType.Error).ToArray();
            if (errors.Length == 0) return;
            var text = new StringBuilder();
            foreach (var error in errors) text.AppendLine(Path.GetFileName(assembly) + ": " + error.message);
            File.AppendAllText(Compile, text.ToString());
        }

        // Guarda avisos, errores y excepciones (con la primera línea de la pila) para leerlos desde fuera.
        private static void Record(string condition, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            string where = stack?.Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim();
            File.AppendAllText(Console, Now() + " " + type + ": " + condition + (where != null ? "  @ " + where : "") + "\n");
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string[] lines = File.ReadAllLines(Request);
            File.Delete(Request);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                try { Run(line); }
                catch (Exception error) { Write("fallo " + line + ": " + error.Message); }
            }
        }

        private static void Run(string line)
        {
            if (DevBridgeDriver.Handles(line)) { DevBridgeDriver.Enqueue(line); return; }
            Write("pedido " + line);
            if (line == "refresh") { AssetDatabase.Refresh(); Write("refresh hecho, compilando=" + EditorApplication.isCompiling); }
            else if (line == "play") EditorApplication.EnterPlaymode();
            else if (line == "stop") EditorApplication.ExitPlaymode();
            else if (line == "tests") RunTests();
            else if (line.StartsWith("menu:")) Write("menú " + (EditorApplication.ExecuteMenuItem(line.Substring(5)) ? "ejecutado" : "no encontrado"));
            else Write("pedido desconocido");
        }

        private static void RunTests()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results());
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));
        }

        private sealed class Results : ICallbacks
        {
            private readonly StringBuilder failed = new StringBuilder();
            public void RunStarted(ITestAdaptor tests) => Write("tests iniciados");
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren || result.TestStatus != TestStatus.Failed) return;
                failed.AppendLine("  FALLA " + result.FullName + ": " + result.Message?.Trim());
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Write($"tests: {result.PassCount} ok, {result.FailCount} fallan, {result.SkipCount} omitidas\n" + failed);
            }
        }
    }
}

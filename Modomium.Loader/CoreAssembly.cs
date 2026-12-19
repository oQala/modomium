using System.IO;
using System.Reflection;
using BepInEx;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Modomium.Loader
{
    /// <summary>
    /// Reads Modomium.Core.dll (and its .pdb if there is one), then loads it from its bytes under a unique name: two
    /// versions with the same assembly name would be mixed up (Unity ties MonoBehaviours to their assembly by name,
    /// and so does type resolution by name); same technique as ScriptEngine. The file is never locked, it can be
    /// replaced while the game runs.
    /// </summary>
    internal sealed class CoreAssembly
    {
        public readonly string Path;
        private readonly byte[] m_dll;
        private readonly byte[] m_pdb;

        private CoreAssembly(string path, byte[] dll, byte[] pdb)
        {
            Path = path;
            m_dll = dll;
            m_pdb = pdb;
        }

        public static CoreAssembly Read(string path)
        {
            string pdb = System.IO.Path.ChangeExtension(path, ".pdb");
            return new CoreAssembly(path, File.ReadAllBytes(path), File.Exists(pdb) ? File.ReadAllBytes(pdb) : null);
        }

        /// <summary>A new assembly on each call (suffixed name), with symbols if the .pdb can be read.</summary>
        public Assembly Load()
        {
            string name = "Modomium.Core-" + System.DateTime.Now.Ticks;
            if (m_pdb != null)
            {
                try { return LoadRenamed(name, true); }
                catch (System.Exception e) { ModomiumLoader.Log.LogWarning($"Cannot read the symbols of {Path}, loading without them: {e.Message}"); }
            }
            return LoadRenamed(name, false);
        }

        private Assembly LoadRenamed(string name, bool symbols)
        {
            using (var resolver = new DefaultAssemblyResolver())
            {
                resolver.AddSearchDirectory(Paths.ManagedPath);
                resolver.AddSearchDirectory(Paths.BepInExAssemblyDirectory);
                resolver.AddSearchDirectory(System.IO.Path.GetDirectoryName(Path));
                var reader = new ReaderParameters { AssemblyResolver = resolver };
                if (symbols)
                {
                    reader.ReadSymbols = true;
                    reader.SymbolStream = new MemoryStream(m_pdb);
                    reader.SymbolReaderProvider = new PortablePdbReaderProvider();
                }
                using (AssemblyDefinition definition = AssemblyDefinition.ReadAssembly(new MemoryStream(m_dll), reader))
                {
                    definition.Name.Name = name;
                    return Write(definition, symbols);
                }
            }
        }

        private static Assembly Write(AssemblyDefinition definition, bool symbols)
        {
            var dll = new MemoryStream();
            if (!symbols)
            {
                definition.Write(dll);
                return Assembly.Load(dll.ToArray());
            }
            var pdb = new MemoryStream();
            definition.Write(dll, new WriterParameters
            {
                WriteSymbols = true,
                SymbolStream = pdb,
                SymbolWriterProvider = new PortablePdbWriterProvider(),
            });
            return Assembly.Load(dll.ToArray(), pdb.ToArray());
        }
    }
}

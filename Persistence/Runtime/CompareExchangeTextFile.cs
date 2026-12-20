using System;
using System.IO;

namespace GGFramework.Core.Persistence
{
    /// <summary>Raw text CAS for cooperating writers using an exclusive sidecar gate.</summary>
    public sealed class CompareExchangeTextFile : ITextStore
    {
        readonly string path;
        public CompareExchangeTextFile(string path) { this.path = Path.GetFullPath(path); }
        public string Read() => File.Exists(path) ? File.ReadAllText(path) : null;

        public void Write(string expected, string value)
        {
            if (!CompareExchange(expected, value)) throw new IOException("Save conflict; reload before continuing.");
        }

        /// <summary>False means a stale expected value; I/O failures propagate without fallback overwrite.</summary>
        public bool CompareExchange(string expected, string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var gate = new FileStream(path + ".writer", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (!string.Equals(Read(), expected, StringComparison.Ordinal)) return false;
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, value);
                if (File.Exists(path)) File.Replace(temporary, path, path + ".backup");
                else File.Move(temporary, path);
                return true;
            }
        }
    }
}

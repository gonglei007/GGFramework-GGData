using System;
using System.IO;

namespace GGFramework.Core.SecureStorage.Tests
{
    public static class SecureStorageScenarios
    {
        public static void Run(string root)
        {
            Directory.CreateDirectory(root);
            SecureDirectory Open() => new SecureDirectory(root,"framework.test.keys",_=>new[]{"draft","original"},s=>s=="original");
            string path=Path.Combine(root,"draft");
            string original=Path.Combine(root,"original");
            File.WriteAllText(path,"before");
            File.WriteAllText(original,"source");
            var dir=Open();
            var file=dir.FileAt("draft");
            if (file.Read()!="before" || File.ReadAllText(path).Contains("before")) throw new Exception();
            if (dir.FileAt("original").Read()!="source" || File.ReadAllText(original)!="source") throw new Exception();
            file.Write("before","after");
            if (Open().FileAt("draft").Read()!="after") throw new Exception();
            try { file.Write("before","stale"); throw new Exception(); } catch(IOException) {}
            try { dir.FileAt("../other"); throw new Exception(); } catch(ArgumentException) {}
            File.Copy(path,Path.Combine(root,"other"));
            try { dir.FileAt("other").Read(); throw new Exception(); } catch(IOException) {}
            File.WriteAllText(path,"unsealed");
            try { Open().FileAt("draft").Read(); throw new Exception(); } catch(IOException) {}
        }
    }
#if UNITY_INCLUDE_TESTS && UNITY_EDITOR_WIN
    public sealed class SecureStorageTests
    {
        string root;

        [NUnit.Framework.SetUp]
        public void CreateRoot()
        {
            root = Path.Combine(Path.GetTempPath(), "GGData-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [NUnit.Framework.TearDown]
        public void CleanRoot() => Directory.Delete(root, true);

        [NUnit.Framework.Test]
        public void Contract() => SecureStorageScenarios.Run(root);

        // Stop after the first record and its sidecars, before completing the plan.
        [NUnit.Framework.TestCase(".backup", true)]
        [NUnit.Framework.TestCase(".tmp", true)]
        [NUnit.Framework.TestCase(".backup", false)]
        [NUnit.Framework.TestCase(".tmp", false)]
        public void ResumeAfterSidecar(string suffix, bool preserve)
        {
            string first = Path.Combine(root, "first");
            string side = first + suffix;
            string last = Path.Combine(root, "last");
            File.WriteAllText(first, "current");
            File.WriteAllText(side, "previous");
            File.WriteAllText(last, "later");
            var original = File.ReadAllBytes(side);
            SecureDirectory Open(bool retry) => new SecureDirectory(root, "ggdata.tests",
                _ => retry ? throw new Exception("Unexpected second inventory") : new[] { "first", "last" },
                _ => preserve);

            using (File.Open(last + ".writer", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                NUnit.Framework.Assert.Throws<IOException>(() => Open(false).FileAt("first").Read());

            string copy = preserve ? side + ".sealed" : side;
            var staged = File.ReadAllBytes(copy);
            NUnit.Framework.StringAssert.StartsWith("SG1.", File.ReadAllText(copy));
            NUnit.Framework.Assert.AreEqual("later", File.ReadAllText(last));
            var reopened = Open(true);
            NUnit.Framework.Assert.AreEqual("current", reopened.FileAt("first").Read());
            NUnit.Framework.Assert.AreEqual("later", reopened.FileAt("last").Read());
            NUnit.Framework.CollectionAssert.AreEqual(staged, File.ReadAllBytes(copy));
            if (preserve)
            {
                NUnit.Framework.CollectionAssert.AreEqual(original, File.ReadAllBytes(side));
                NUnit.Framework.Assert.AreEqual("current", File.ReadAllText(first));
            }
            reopened.FileAt("first").Write("current", "updated");
            NUnit.Framework.Assert.AreEqual("updated", Open(true).FileAt("first").Read());
        }
    }
#endif
}

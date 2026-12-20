using System;
using System.IO;

namespace GGFramework.Core.Persistence.Tests
{
    public static class OperationScenarios
    {
        sealed class Entry { public string Id; }
        sealed class Memory : ITextStore
        {
            public string Text;
            public bool Fail;
            public string Read() => Text;
            public void Write(string expected, string value)
            {
                if (Fail || expected != Text) throw new IOException();
                Text = value;
            }
        }
        static void Check(bool ok) { if (!ok) throw new Exception("Operation contract failed."); }

        public static void Run(string root)
        {
            Check(ProfilePaths.Slot(root,"one","A") != ProfilePaths.Slot(root,"two","A"));
            Check(ProfilePaths.Slot(root,"one","A") != ProfilePaths.Slot(root,"one","B"));
            try { ProfilePaths.Slot(root, "one", "../A"); throw new Exception(); } catch (ArgumentException) {}
            var store = new Memory();
            PendingOperation<Entry> Open() => new PendingOperation<Entry>(store, s => new Entry { Id=s }, e => e.Id, "-");
            var first=Open();
            var stale=Open();
            var a=first.Begin(new Entry {Id="sync"});
            try { stale.Begin(new Entry {Id="extra"}); throw new Exception(); } catch (IOException) {}
            Check(stale.Pending==null && Open().Pending.Id=="sync");
            store.Fail=true;
            try { first.Update(a,e=>e.Id="failed"); throw new Exception(); } catch (IOException) {}
            Check(first.Pending==a && a.Id=="sync" && store.Text=="sync");
            store.Fail=false;
            var b=first.Update(a,e=>e.Id="receipt");
            try { first.Finish(a); throw new Exception(); } catch (InvalidOperationException) {}
            Check(Open().Pending.Id=="receipt");
            first.Finish(b);
            Check(Open().Pending==null);

            var owner=new Memory();
            var target=new Memory {Fail=true};
            var claim=new ProfileClaim(new Memory{Text="legacy"},owner,id=>target,id=>new Memory(),
                ()=>new MemoryStream(),id=>true);
            try { claim.Choose("one",true); throw new Exception(); } catch (IOException) {}
            Check(owner.Text=="one" && claim.Available("one") && !claim.Available("two"));
            target.Fail=false;
            claim.Choose("one",true);
            Check(target.Text=="legacy" && !claim.Available("one"));
        }
    }
#if UNITY_INCLUDE_TESTS
    public sealed class OperationTests
    {
        [NUnit.Framework.Test] public void Contract() => OperationScenarios.Run(Path.GetTempPath());
    }
#endif
}

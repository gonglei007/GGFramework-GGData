using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using NUnit.Framework;

namespace GGFramework.GGData.Config.Tests
{
    public sealed class ConfigTests
    {
        sealed class Item
        {
            [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; }
            [JsonProperty("cost", Required = Required.Always)] public int Cost { get; private set; }
            [JsonProperty("next")] public string Next { get; private set; }
        }

        const string Original = @"{""version"":""a"",""items"":[{""id"":""p"",""cost"":1,""next"":""q""},{""id"":""q"",""cost"":2}]}";
        const string Updated = @"{""version"":""b"",""items"":[{""id"":""p"",""cost"":3}]}";
        static ConfigTable<Item> Create() => new ConfigTable<Item>(x => x.Id,
            x => x.Cost > 0 ? null : "cost must be positive",
            x => x.Next == null ? null : new[] { x.Next });

        [Test]
        public void ReadsTypedRowsAndForwardReferencesWithoutAnAdapter()
        {
            var table = Create();
            Assert.IsTrue(table.TryReplace(Original, out var error), error);
            var view = table.Current;
            Assert.AreEqual("a", view.Version);
            Assert.IsTrue(view.TryGet("p", out var p));
            Assert.AreSame(view.Items[0], p);
            Assert.AreEqual(2, view.Get(p.Next).Cost);
            Assert.IsFalse(view.TryGet("P", out _));
            Assert.IsFalse(view.TryGet(null, out _));
            Assert.Throws<KeyNotFoundException>(() => view.Get("missing"));
            Assert.Throws<NotSupportedException>(() => ((IList<Item>)view.Items).Clear());
        }

        [Test]
        public void FailedFirstLoadAndRetryLeaveOlderSnapshotsIntact()
        {
            var table = Create();
            Assert.IsFalse(table.TryReplace(null, out _));
            Assert.IsNull(table.Current);
            Assert.IsTrue(table.TryReplace(Original, out _));
            var previous = table.Current;
            Assert.IsTrue(table.TryReplace(Updated, out var error), error);
            Assert.IsNull(error);
            Assert.AreEqual(3, table.Current.Get("p").Cost);
            Assert.IsFalse(table.Current.TryGet("q", out _));
            Assert.AreEqual(1, previous.Get("p").Cost);
            Assert.AreEqual(2, previous.Items.Count);
        }

        [TestCase("broken")]
        [TestCase("{}")]
        [TestCase(Original + "{}")]
        [TestCase(@"{""version"":""b"",""items"":[]}")]
        [TestCase(@"{""version"":""b"",""version"":""c"",""items"":[{""id"":""x"",""cost"":1}]}")]
        [TestCase(@"{""items"":[{""id"":""p"",""cost"":1}]}")]
        public void BadDocumentDoesNotPublish(string candidate) => Reject(candidate);

        [TestCase("null")]
        [TestCase(@"{""id"":""x"",""cost"":2}")]
        [TestCase(@"{""id"":"" z"",""cost"":2}")]
        [TestCase(@"{""id"":""z""}")]
        [TestCase(@"{""cost"":2}")]
        [TestCase(@"{""id"":""z"",""cost"":-1}")]
        [TestCase(@"{""id"":""z"",""cost"":""bad""}")]
        [TestCase(@"{""id"":""z"",""cost"":1,""typo"":2}")]
        [TestCase(@"{""id"":""z"",""cost"":1,""next"":""p""}")]
        public void BadLaterRowCannotLeakAnEarlierRow(string row) =>
            Reject(@"{""version"":""b"",""items"":[{""id"":""x"",""cost"":9}," + row + "]}");

        static void Reject(string candidate)
        {
            var table = Create();
            Assert.IsTrue(table.TryReplace(Original, out _));
            var previous = table.Current;
            Assert.IsFalse(table.TryReplace(candidate, out var error));
            Assert.IsNotEmpty(error);
            Assert.AreSame(previous, table.Current);
            Assert.IsFalse(previous.TryGet("x", out _));
            Assert.IsTrue(table.TryReplace(Updated, out _));
        }

        [Test]
        public void NestedUpdateAndValidatorFailureKeepPublishedRows()
        {
            ConfigTable<Item> table = null;
            bool nested = true;
            table = new ConfigTable<Item>(item =>
            {
                if (item.Cost != 3) return item.Id;
                nested = table.TryReplace(Original, out _);
                throw new InvalidOperationException("host error");
            });
            Assert.IsTrue(table.TryReplace(Original, out _));
            var before = table.Current;
            Assert.IsFalse(table.TryReplace(Updated, out var error));
            StringAssert.Contains("host error", error);
            Assert.IsFalse(nested);
            Assert.AreSame(before, table.Current);
            Assert.IsTrue(table.TryReplace(Original, out _));
        }
    }
}

using System;
using System.IO;

namespace GGFramework.Core.Persistence
{
    /// <summary>Read returns null for a missing value. Write must reject a stale expected value.</summary>
    public interface ITextStore
    {
        string Read();
        void Write(string expected, string value);
    }

    /// <summary>Single pending operation. Payloads are snapshots: never edit Pending in place.
    /// The owner decides what is safe to replay and when a remote result is final.</summary>
    public sealed class PendingOperation<T> where T : class
    {
        readonly ITextStore store;
        readonly Func<string, T> decode;
        readonly Func<T, string> encode;
        readonly string empty;
        string raw;
        public T Pending { get; private set; }

        public PendingOperation(ITextStore store, Func<string, T> decode, Func<T, string> encode, string empty)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.decode = decode ?? throw new ArgumentNullException(nameof(decode));
            this.encode = encode ?? throw new ArgumentNullException(nameof(encode));
            this.empty = empty ?? throw new ArgumentNullException(nameof(empty));
            raw = store.Read();
            if (!string.IsNullOrEmpty(raw) && raw != empty)
                Pending = decode(raw) ?? throw new InvalidDataException("Invalid operation.");
        }

        public T Begin(T value)
        {
            if (Pending != null) throw new InvalidOperationException("Another operation is pending.");
            return Save(value);
        }

        public T Update(T expected, Action<T> change)
        {
            RequireCurrent(expected);
            var next = decode(raw);
            if (next == null || ReferenceEquals(next, expected))
                throw new InvalidOperationException("Decoder must return a fresh record.");
            change(next);
            RequireCurrent(expected);
            return Save(next);
        }

        public void Finish(T expected)
        {
            RequireCurrent(expected);
            store.Write(raw, empty);
            raw = empty;
            Pending = null;
        }

        void RequireCurrent(T expected)
        {
            if (expected == null || !ReferenceEquals(expected, Pending))
                throw new InvalidOperationException("Stale operation.");
        }

        T Save(T value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            string text = encode(value);
            if (string.IsNullOrEmpty(text) || text == empty)
                throw new InvalidDataException("Missing operation payload.");
            store.Write(raw, text);
            raw = text;
            return Pending = value;
        }
    }
}

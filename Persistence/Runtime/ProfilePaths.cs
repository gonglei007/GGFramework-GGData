using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GGFramework.Core.Persistence
{
    public static class ProfilePaths
    {
        public static string DirectoryFor(string root, string identity)
        {
            if (string.IsNullOrWhiteSpace(identity)) throw new ArgumentException("Identity required.", nameof(identity));
            using var hash = SHA256.Create();
            var key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", "").ToLowerInvariant();
            return Path.Combine(root, key);
        }

        public static string Slot(string root, string identity, string slot)
        {
            if (string.IsNullOrWhiteSpace(slot) || slot == "." || slot == ".." ||
                slot.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || slot.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Expected a file name.", nameof(slot));
            return Path.Combine(DirectoryFor(root, identity), slot);
        }
    }

    /// <summary>Claim one unbound record for one identity. An interrupted copy is resumable
    /// by that identity only. The supplied gate must exclude all other claim writers.</summary>
    public sealed class ProfileClaim
    {
        readonly ITextStore source, owner;
        readonly Func<string, ITextStore> target, declined;
        readonly Func<IDisposable> acquire;
        readonly Func<string, bool> canWrite;

        public ProfileClaim(ITextStore source, ITextStore owner, Func<string, ITextStore> target,
            Func<string, ITextStore> declined, Func<IDisposable> acquire, Func<string, bool> canWrite)
        {
            this.source = source;
            this.owner = owner;
            this.target = target;
            this.declined = declined;
            this.acquire = acquire;
            this.canWrite = canWrite;
        }

        public bool Available(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Identity required.", nameof(id));
            string reserved = owner.Read();
            return (string.IsNullOrEmpty(reserved) || reserved == id) && string.IsNullOrEmpty(target(id).Read()) &&
                string.IsNullOrEmpty(declined(id).Read()) && source.Read() != null;
        }

        public void Choose(string id, bool inherit)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Identity required.", nameof(id));
            using var gate = acquire();
            if (!canWrite(id)) throw new IOException("Profile changed.");
            if (!Available(id)) return;
            if (!inherit)
            {
                var flag = declined(id);
                flag.Write(flag.Read(), "1");
                return;
            }
            var reserved = owner.Read();
            if (!string.IsNullOrEmpty(reserved) && reserved != id) return;
            owner.Write(reserved, id);
            var destination = target(id);
            string previous = destination.Read();
            if (!string.IsNullOrEmpty(previous)) return;
            string value = source.Read();
            if (!canWrite(id)) throw new IOException("Profile changed.");
            if (value != null) destination.Write(previous, value);
        }
    }
}

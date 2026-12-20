# GGData Persistence (preview)

[Git installation and migration](../README.md#安装与迁移) · [Release notes](../CHANGELOG.md)

`com.gonglei.ggframework.core.persistence` is an optional UPM package for Unity 2021.3 or newer. In Unity's Package Manager, choose **Add package from disk** and open `Persistence/package.json` in a checkout of this repository.

## Compare and exchange raw text

```csharp
using System.IO;
using GGFramework.Core.Persistence;
using UnityEngine;

var path = Path.Combine(Application.persistentDataPath, "player.json");
var file = new CompareExchangeTextFile(path);
string original = file.Read();

// Pass the raw text you originally read and the replacement produced by your save logic.
bool saved = file.CompareExchange(original, "{\"coins\":10}");
if (!saved)
{
    // Read the latest text before continuing with your conflict handling.
    string current = file.Read();
}
```

The constructor resolves relative paths against the current directory. `Read()` returns `null` for a missing file and preserves empty text as `""`. `CompareExchange` compares the original text ordinally. It returns `false` for a stale expected value. Existing values are compared after `File.ReadAllText` decoding, and the replacement is written as UTF-8 without a BOM. A `null` replacement writes empty text.

Writers that use this API coordinate through the exclusive `.writer` sidecar. The writer stages the new value in `.tmp`, then moves it into place on the first write or replaces the destination and keeps the previous bytes in `.backup`. I/O errors during the update, including failure to acquire the gate, propagate to the caller. A failure after staging can leave the temporary file available for diagnosis, and later attempts can overwrite it. The caller owns serialization, storage location, conflict or retry policy and backup recovery. Keep the sidecar names reserved for the package and validate the target filesystem when deploying.

With a freshly created save, two writers can read the same text. The first
replacement retains the previous file. The second writer's stale comparison
leaves both files as they were after the first replacement.

```mermaid
flowchart TD
    Initial["After initial creation<br/>Current: coins=10<br/>Backup: absent"]
    First["After A writes coins=20<br/>Current: coins=20<br/>Backup: coins=10"]
    Stale["After B receives false<br/>Current: coins=20<br/>Backup: coins=10"]
    Initial -->|"A expects coins=10 and writes coins=20"| First
    First -->|"B still expects coins=10 and tries coins=99"| Stale
```

## Run tests

Install Unity Test Framework, add `com.gonglei.ggframework.core.persistence` to the project's `Packages/manifest.json` top-level `testables` array and run the **Edit Mode** tests from `GGFramework.Core.Persistence.Tests`. The tests use temporary files and cover legacy backup bytes, exclusive locking, stale values, failed writes and retry.

The 17 current tests include the profile and pending-operation contract. The earlier 16 file tests passed on Windows in Unity 2021.3.45f1 and Unity 6000.3.13f1.

The [November 2026 validation record](validation-20261120.md) describes an earlier archived build, including game and emulator coverage.

## Profiles and pending operations (0.1.0-preview.2)

ITextStore.Write rejects stale values. CompareExchangeTextFile retains its existing bool API.
ProfilePaths hashes the caller-provided identity and accepts individual slot file names.
ProfileClaim reserves an unbound record under an exclusive gate before copying and leaves
the original in place. The host provides storage, authorization and the inheritance decision.

PendingOperation<T> persists one snapshot through Begin, Update and Finish. Supply a decoder
that creates fresh objects and an encoder that preserves all necessary request fields.
Treat Pending as immutable. Verify ownership, service, product and response in the adapter
before use. Resume with the original ID. Never infer fulfillment from local state.

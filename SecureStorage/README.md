# GGData SecureStorage (experimental)

[Dual-package installation](../README.md#安装与迁移). No independent release yet. The Windows tests include interrupted migration of .backup and .tmp. The preserveSource predicate receives each physical name including its suffix. Keep this policy consistent across restarts.

Optional Unity package for Windows, Android and iOS. Install GGData Persistence 0.1.0-preview.2 first.
Create one SecureDirectory per private, app-owned root and key alias. Use FileAt with stable,
case-sensitive relative paths separated by forward slashes. Call on the Unity thread.
The alias must stay constant across app upgrades. Keep the installation key record with its directory.

```csharp
var directory = new SecureDirectory(root, "app.v1", _ => new [] { "settings" });
var slot = directory.FileAt("settings");
string before = slot.Read();
slot.Write(before, nextJson);
```

Known legacy names are registered on first open. Pass a preserveSource predicate to retain an
original and use a sealed working copy. Existing sidecars are processed in the same migration.
Reserved file endings and traversal are rejected. Use trusted, link-free application directories.
The SG1 record format authenticates the logical path. No fallback to plaintext is attempted.
Changing alias, root policy or spelling can make records inaccessible. Restoring old valid
ciphertext, prior edits to legacy files and client-side cheating require server-side controls.

The provider uses Windows user DPAPI, Android Keystore (API 23+) or iOS Keychain. Unsupported
platforms fail closed. Run SecureStorageTests on Windows and validate native builds on devices
before shipping. The native plugin must only be installed once.

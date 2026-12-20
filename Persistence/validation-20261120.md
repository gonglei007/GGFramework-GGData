# Persistence validation, bounded candidate c3

Source base: 7e0fa45c3b514fde135d04f5449a2e0bc9202b4a plus the new optional package. Package remains draft/unpublished, 0.1.0-preview.1, SHA256 6e47ec32953f9381cf8e497a2c58c3e164ae091b2ca49aec5b0442d72ca5da3d. This validation record was added after the immutable archive and is not an archived input. All 16 archived files were rechecked against canonical source unchanged.

Windows .NET 10.0.401 compiled the actual runtime and shared scenarios: 15/15 passed, including two actual writer processes. Unity 6000.3.13f1 imported the fixed archive in an isolated minimal project: 14/14 shared filesystem scenarios, zero failed or skipped, exit 0. The scenarios throw on failed predicates; NUnit asserts=0 is not presented as zero checks.

Final game c3: Windows 720x1280 and 390x844 each passed 1,049 checks across 21 reports and 20 ordinary/hard captures. Nine schema-6 build identity mutation/recovery guards passed with all original bytes restored. Android ARM64 IL2CPP development APK passed the same 1,049 checks and 20 captures on a dedicated API36 x86_64 emulator using ARM64 translation, including 23 real native file/legacy checks and the actual packaged backend identity. Six AOT modules, signature, 16KiB alignment and 2,538 scoped payload files passed. APK actual bytes 394,824,357; SHA256 94a2de938f05f991cc2c291a3d4d79faf67596f91a13733e4717cc339bd564ff.

Earlier failures remain: a Windows Pip hold timeout with unexplained pause menu; a verifier's fixed-hour clock assumption; a 400ms cancellation test race. Only verifier clock and explicit fixture hold/release were changed for c3, preserving assertions and production implementation. Android c2 native completion was recovered from the same private files after ADB log collection timeout, without rerun; final c3 collected normally. A c3 build launcher environment-variable typo used the builder's valid default output; existing artifacts were inspected and used, not rebuilt.

Evidence: client RecoveryEvidence/ggframework-persistence-20261120.json and .md; D:/Works/GGValidation/sticker-storage-20261120/Builds/GGFrameworkPersistence-20261120. Full project inputs, final Windows Player, APK/AOT and failed/passed reports are sealed there. Source/game are uncommitted and unpublished.

Game path, UID, schema, original conflict text, recovery decisions and fixed oracles are unchanged. Existing Core archive remains 1928b7b72e7a728ce8c5a22d75720a7aa20db249298df7e1550df38a358e45fa; newer canonical cache/queue and GUID changes were excluded.

This is not the new persistence production-release APK, physical ARM64 Android, iPhone, hardware input/audio/display, production services, power-loss durability or protection against non-cooperating external writers. The larger framework adoption goal remains active.

## Follow-up production-config build

The exact original client production builder was restored in the isolated Android project; 1,191 inputs still match sealed c3 before and after build, settings restored byte-for-byte, no runtime/oracle changes. Non-Development ARM64 IL2CPP build succeeded with zero errors and three warnings. Lossless repack produced 358,190,199 bytes, SHA256 85724de4faef4ed1f788c7fe626d5b71cc0bfe76a3952a389b6db974aa022329; 2,538 scoped payloads and 2,935 retained decoded files remain intact, zero native Sprites omitted, 6.04% smaller than raw release. Six actual AOT modules, signature and 16KiB alignment passed.

The optimized APK was installed and its device SHA256 rechecked on the dedicated API36 emulator. Native log confirms Release/IL2CPP/arm64-v8a/Stripping Enabled, run-as is denied. Reference login and masked/shown/remasked password states were actually observed through Android system input; synthetic input was cleared, no username or login submitted. Network-unavailable login message was observed. This is startup evidence, not 1,049 release checks or successful production authentication.

Follow-up source and evidence: client RecoveryEvidence/ggframework-release-20261120.json and Docs/GGFRAMEWORK-RELEASE.md. The earlier sealed development evidence remains unchanged. Physical hardware, full release account/gameplay and iPhone remain unverified; larger goal stays active. This post-archive record does not change the fixed optional package bytes.

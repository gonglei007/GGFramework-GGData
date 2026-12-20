# GGFramework · GGData

[![Unity Regression](https://github.com/gonglei007/GGFramework-GGData/actions/workflows/unity-regression.yml/badge.svg?branch=main)](https://github.com/gonglei007/GGFramework-GGData/actions/workflows/unity-regression.yml) [![Persistence](https://img.shields.io/badge/Persistence-0.1.0--preview.2-orange)](https://github.com/gonglei007/GGFramework-GGData/releases/tag/persistence-v0.1.0-preview.2)

GGData 管理游戏本地数据。两个 UPM 包均保留原 Core 包标识，安装时无需 Core 主包。Unity 清单最低版本为 2021.3，本次回归使用 Windows 上的 6000.7.0f1。

| 包 | 适用场景 | 依赖与状态 |
|---|---|---|
| [Persistence](Persistence/README.md) | 文本写入冲突、上一版备份、账号目录、存档认领、待处理操作 | 纯 C#，独立预览版 |
| [SecureStorage](SecureStorage/README.md) | 平台密钥、受保护的文本读写与旧档迁移 | 实验性源码，依赖 Persistence 0.1.0-preview.2 和 Android JNI，尚未单独发布 |

[Demo 音频 / 存档页](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/optional-core-showcase.md#persistence) · [框架文档](https://github.com/gonglei007/GGFramework-Docs) · [迭代计划](https://github.com/gonglei007/GGFramework-Docs/blob/main/roadmap/feature-iterations.md) · [发布记录](CHANGELOG.md)

## 快速开始

用 Unity Package Manager 的 **Install package from Git URL** 添加下列地址。只需普通存档时安装这一项即可。

```text
https://github.com/gonglei007/GGFramework-GGData.git?path=/Persistence#persistence-v0.1.0-preview.2
```

```csharp
using GGFramework.Core.Persistence;
using System.IO;
using UnityEngine;

var slot = new CompareExchangeTextFile(Path.Combine(Application.persistentDataPath, "save.json"));
var snapshot = slot.Read();
if (!slot.CompareExchange(snapshot, "{\"coins\":20}"))
    Debug.LogWarning("存档已变化，请重新读取后处理冲突。");
```

缺失文件读为 null。写入成功后上一版保存在 `.backup`。比较失败返回 false，文件占用等 I/O 错误由调用方处理。序列化、身份确认和冲突决策由宿主负责。

## 安装与迁移

- 从旧 `Optional~/Persistence` 升级时替换 manifest 同一键 `com.gonglei.ggframework.core.persistence` 的 URL，交给 Unity 更新锁文件。迁移前备份存档目录和原 manifest、lock。回退时一起还原两份包清单。原 Demo 的[固定旧提交](https://github.com/gonglei007/GGFramework-Core/tree/10dcb4e05dfaed3fdb683028c5400360c44bd49d/Optional~/Persistence)仍可用。
- 试用双包可克隆本仓库，按顺序从磁盘安装 `Persistence/package.json` 和 `SecureStorage/package.json`，或参考 [Validation 清单](Validation/Packages/manifest.json)。保留原包 ID、命名空间、运行时与测试程序集、GUID 和原生插件配置。不要同时保留旧源码副本。
- 安全存储使用相同的 `ITextStore` 接口。开启迁移前备份整个私有目录，保持密钥别名、文件名及原件保留策略稳定。包版本回退不会把加密存档变回明文。依赖 SecureStorage 或新增 API 的项目需同步回退调用代码和兼容数据。

## 回归验证

用 Unity 6000.7.0f1 打开 `Validation`，在 Windows Edit Mode 运行两个测试程序集。共享 [Unity Regression](ci/unity-regression.json) 使用 Demo [固定执行器](https://github.com/gonglei007/GGFramework-Demo/tree/d7df814badcafa1297f0e7b5679bde265845ff37/tools/ci) 和 [一次性 Windows runner](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/README.md#ci-触发与-runner-启动)。本地在本仓库根目录运行以下命令，需要 Windows 构建支持、PowerShell 7 及 Python。

```powershell
& ../GGFramework-Demo/tools/ci/Invoke-UnityRegression.ps1 -RepositoryRoot $PWD -OutputRoot "../ggdata-results-$([guid]::NewGuid())"
```

独立克隆已通过 22 项 Edit Mode（Persistence 17、SecureStorage 5）和 Windows Player 的 4 项检查。通过占用下一条记录的写锁模拟中断，验证重开后继续原计划、保留备份与临时文件、拒绝过期写入。未覆盖突然断电或 Android、iOS 真机。历史 [旧版文件契约验收](Persistence/validation-20261120.md) 单独保留。

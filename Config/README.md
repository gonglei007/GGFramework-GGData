# GGData Config

用 `ConfigTable<T>` 从 JSON 构建有序的强类型行和 ID 索引。独立包 `com.gonglei.ggframework.ggdata.config` 仅依赖 Unity 的 `com.unity.nuget.newtonsoft-json` 3.2.2。主程序集不引用 UnityEngine。宿主负责提供文本、选择版本和加载资源。

## 安装

在 Unity Package Manager 中通过 Git URL 安装，或从磁盘选择本目录的 `package.json`。

```text
https://github.com/gonglei007/GGFramework-GGData.git?path=/Config#config-v0.1.0-preview.1
```

业务程序集请引用 `GGFramework.GGData.Config.Runtime`。若使用了下面的 JSON 特性且限制了预编译程序集引用，显式加入 `Newtonsoft.Json.dll`。

## 从本地文本读取

下面是一张可用的表。首行引用第二行，交换顺序也能通过。

```json
{
  "version": "v1",
  "items": [
    { "id": "kit", "price": 20, "related": "gem" },
    { "id": "gem", "price": 90 }
  ]
}
```

```csharp
using GGFramework.GGData.Config;
using Newtonsoft.Json;

public sealed class Product
{
    [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; }
    [JsonProperty("price", Required = Required.Always)] public int Price { get; private set; }
    [JsonProperty("related")] public string Related { get; private set; }
}

public sealed class Catalog
{
    readonly ConfigTable<Product> table = new ConfigTable<Product>(
        p => p.Id,
        p => p.Price > 0 ? null : "price must be positive",
        p => p.Related == null ? null : new[] { p.Related });

    public bool Reload(string json, out string error) => table.TryReplace(json, out error);

    public int? PriceOf(string id)
    {
        var view = table.Current;
        if (view != null && view.TryGet(id, out var product)) return product.Price;
        return null;
    }
}
```

将文件文本传入同一个 Catalog 实例的 Reload。首次成功前 Current 为 null。一次读取多行时先保存 Current，使用同一快照的 Items、TryGet 和 Get。Get 找不到键会抛出异常。

## 校验与回退

1. 表头需要非空字符串 version 和非空数组 items。版本号是宿主提供的标签，不会自动排序。JSON 采用 Newtonsoft 语法及类型转换规则，重复属性和未知行字段报错。用 Required.Always 区分缺失字段和数值零。
2. 提取区分大小写的字符串 ID。空白、首尾空格或重复 ID 均拒绝。业务校验返回 null 或空字符串表示通过，其他字符串为错误原因。
3. 所有行通过后再检查引用，引用必须存在于同一候选表。跨表约束由调用方根据固定的外部快照校验。验证函数应无副作用。
4. 整张表只发布一次。解析、验证或回调失败时返回 false 和错误信息，旧快照及索引不变。嵌套和重叠写入会被拒绝。行对象不会被深拷贝，应设计为只读。调用方自行处理异步加载顺序和过期回调。

回退只在内存中生效。应用重启、缓存文件和资源生命周期由上层管理。移除包时同步还原消费代码、manifest、testables 和锁文件。

## 验证

在清单 testables 中加入包 ID，通过 Unity Test Runner 运行 `GGFramework.GGData.Config.Tests` 的 18 项 Edit Mode 用例。仓库 Validation 宿主另跑 Windows Player 查表、拒绝错误价格与再次更新。Demo 的「配置 / 商店」进一步检查异步图标和关页行为。

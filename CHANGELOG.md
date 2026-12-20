# 版本记录

## Config 0.1.0-preview.1

新增独立 [Config](https://github.com/gonglei007/GGFramework-GGData/tree/config-v0.1.0-preview.1/Config) 包。支持强类型 JSON 行、ID 查询、必填与业务规则、候选表内部引用校验。只有完整候选通过时才替换快照。更新失败保留上一版。无 Core、资源或存储包依赖。原有存储包的接口与版本不变。

## Persistence 0.1.0-preview.2

首个 GGData 独立预览版。沿用 [Core 源码版本](https://github.com/gonglei007/GGFramework-Core/tree/3197cca882e5b6d23e3d75f1b9cdc185174902cc/Optional~/Persistence) 的运行时与测试。相对 Demo 旧版新增 ITextStore、ProfilePaths、ProfileClaim 和 PendingOperation，保留 CompareExchange、写锁和上一版备份格式。仅发布 Persistence，见[安装和回退](README.md#安装与迁移)。

## SecureStorage 0.1.0-preview.1 源码（实验性，未发布）

迁移到本仓库。修复保留原件时 .backup 和 .tmp 在断点恢复中使用的逻辑路径不一致，补充测试程序集对 Persistence Runtime 的直接引用。原有 SG1 格式不变。移动端尚待设备验证。

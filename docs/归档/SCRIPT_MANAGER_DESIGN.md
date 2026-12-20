# 脚本管理器（Script Manager）设计方案 v1.8

> **状态（2026-12-13）**：
> - 窗口布局、侧栏、编辑器、弹窗等 UI 已实现并实机验证；
> - 存储方案 **v1.8（运行时目录 + zip 存档快照 + 保守清理）已实现并实机验证**；
> - zip 读写已在玩家构建（无 `files`）中验证通过；
> - 已移除保存按钮/脏标记/未保存弹窗，编辑自动写运行时目录。
>
> **命名**：正式名称为 **脚本管理器 / Script Manager**。设计期间曾用名“I 菜单”，
> 因打开快捷键可改绑，该叫法已废弃；文档文件名同步改为 `SCRIPT_MANAGER_DESIGN.md`。
>
> 日期：2026-12-13（v1.6：2026-12-12）
> 相关文档：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)、[DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)、[PROVIDER_SPEC.md](PROVIDER_SPEC.md)

---

## 0. 本轮结论

| 项 | 结论 |
|---|---|
| 存储方案 | **v1.8**：运行时工作副本 `ModData/storehand/runtime/scripts/` + 每次存档一个 zip 快照 `ModData/storehand/scriptsets/<scriptSetId>.zip`；`scriptSetId` 存进 `modData` |
| 快照格式 | 单 zip 文件，内含 `meta.txt` + `scripts/*.pssh`；用 `ZipArchive` + `MemoryStream` + `ModHelper.*ModDataFileBytes`，**不用 `ZipFile`** |
| zip 命名 | `s<slot>_d<day>_<utcstamp>_<nonce>.zip`；载入只认 `scriptSetId`，清理按文件名 slot/day/time 索引，`meta.txt` 仅作删除前校验 |
| 存档隔离 | 每次游戏存档生成新 `scriptSetId`；旧当前档旋转成历史档时保留旧 ID，因此每个存档文件各自指向自己的 zip |
| 保存拦截 | **Harmony Prefix on `PlayerStore.SaveGame`**；覆盖睡觉、F5 存档 mod、新游戏初始存档；`OnGoingSleepLate` 仅作 fallback |
| 文件访问 | 使用官方 `ModHelper` 免能力文件方法；**不使用 `SaveFiles` / `File` / `Directory` / 不新增 `files` 能力** |
| 全局脚本目录 | **不读**；`Mods/Storehand/scripts/` 不再是游戏内脚本来源 |
| 跨存档分享 | 玩家把 `.pssh` 复制进运行时目录，游戏内点“刷新”导入；下次游戏存档时生成新 zip |
| 同名优先级 | 不存在（没有全局目录参与） |
| 编码 | 读兼容 UTF-8 BOM；运行时写无 BOM；zip entry 写无 BOM |
| 外部变化 | 不自动监听；提供“刷新”按钮 |
| 编译消息 | 默认英文；内置中文；其他语言留注册口 |
| `test` | 只对当前脚本发送；同一脚本内所有绑 `test` 的块各执行一次；`pssh test <脚本名>` 只针对指定脚本，不广播 |
| 测试按钮 | 直接编译当前内存/运行时代码后测试；**不再自动保存** |
| 新建文件 | 自带 `-- lang: <zh/en>` 头 |
| 删除 | 二次确认 |
| 保存按钮 | **取消**；页面上不再有“保存”概念，只有游戏存档才是真正保存 |
| 未保存切换 | **不再弹窗**；编辑自动写入运行时目录，切换/关闭/刷新都不丢 |
| 快照清理 | **只清当前 slot**；游戏存档后（`OnWakingUpLate`）清理；`R = 2 × N`；最新 R 份或最近 R 个游戏日任一满足即保留；当前快照永远保留；不依赖 `files` |
| 窗口 | 标题栏可拖动；位置持久化；跑出屏幕后自动夹回可拖动区域 |
| 名称 | **脚本管理器 / Script Manager**；不再用快捷键命名 |
| 打开快捷键 | 游戏原生可改绑按键；默认 `I`，可在游戏按键设置中修改 |
| F8 | 本期不做；玩家 DLL 不引用 Quantum Console |
| 游戏操作 | 禁止启停/点击游戏；只允许探测 |

**D21=A 已确认**：玩家构建拆掉开发自检/请求/报告代码，manifest 不声明 `files`。

---

## 1. 需求

### 1.1 必须满足

- 脚本管理器给**玩家**用，管理脚本文件。
- 侧边栏单层列表；允许新增；鼠标操作。
- 右侧纯文本编辑器；允许编辑；不做格式高亮；允许外部编辑后粘贴。
- 键盘编辑；删除 / 测试用鼠标；**没有“保存”按钮**。
- 按钮文本跟随语言，只做中/英；非中文回落英文。
- 脚本名由玩家输入。
- 打开不暂停游戏。
- 脚本管理器不能有开发/作弊功能。
- 脚本编辑自动写入运行时目录；**只有游戏存档才会把运行时目录快照进当前存档**，不读 mod 目录的全局脚本。
- 运行时/快照路径使用官方 ModHelper 文件方法；不直接写任意路径，不新增 `files` 能力。
- 读取兼容 BOM；写无 BOM。
- 提供“刷新”按钮；玩家把外部 `.pssh` 复制进运行时目录后点刷新导入。
- 编译消息默认英文，内置中文，其他语言留口子。
- `test` 只对当前脚本发送；`pssh test` 带脚本名，不广播。
- 新建文件带 `-- lang:` 头。
- 删除二次确认；**不再有未保存切换弹窗**。

### 1.2 不做

- 不做 F8 注册（本期）。
- 不做开发者命令界面（脚本管理器内不出现任何 `pssh` 命令）。
- 不做全局脚本目录读取/合并/优先。
- 不做自动文件监听。
- 不做精确引用计数的快照清理；采用 §2.6 的保守窗口（只清当前 slot、`2×N`）。
- 不使用 `SaveFiles`、不枚举游戏存档目录、不新增 `files` 能力。
- 不做语法高亮、文件夹、标签、搜索、重命名。
- 不暂停游戏，不改 `Time.timeScale`。
- 不做中英文以外的 UI 翻译（编译消息保留扩展口）。

---

## 2. 存储：运行时工作副本 + zip 存档快照（v1.8）

### 2.0 为什么换掉 S1-M

v1.6 的 S1-M 按 `saveSlotId` 把脚本放在
`ModData/storehand/slots/<saveSlotId>/scripts/`。游戏的一个 slot 下同时存在
当前档和多个历史档，它们共用这个目录，所以同 slot 的不同存档会串脚本。

不能直接用 `runID`（一局一个，同局历史档共享）或存档文件名（无法零能力枚举/预测，
且会随历史旋转变化）。v1.7 起改为：

- **运行时目录**：玩家编辑和外部导入的工作副本；
- **存档快照**：每次游戏存档时，把运行时目录打包成一份新的、由 MOD 自己命名的 zip；
- **间接层**：存档文件只通过 `modData` 记住当前快照的 `scriptSetId`。

v1.8 在 v1.7 基础上确定：

- 快照从“目录 + 多个 `.pssh`”改为**单 zip 文件**；
- 确定零能力下的清理策略（只清当前 slot、存档后清理、`2×N` 保守窗口）。

### 2.1 官方依据与验证

官方模组指南（开发者审阅）：
[ModdingGuide.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/f1ec77b3021af7124d01478aae58e7a754d43609/ModdingGuide.zh-CN.md)。

本方案只使用以下免能力 API：

- `ModHelper.SetModData` / `GetModData`：把 `scriptSetId` 存进当前存档文件；
- `ModHelper.ListModDataFiles`：列出 `runtime/` 和 `scriptsets/` 下的文件；
- `ModHelper.ReadModDataFileBytes` / `WriteModDataFileBytes`：读写 zip 快照；
- `ModHelper.ReadModDataFileText` / `WriteModDataFileText` / `DeleteModDataFile` /
  `ModDataFileExists`：读写运行时 `.pssh`、删除旧 zip；
- `ModHelper.GetModDataFolder("storehand")`：给玩家显示目录。
- **Harmony**（游戏自带 `0Harmony.dll`）Patch `PlayerStore.SaveGame`：
  覆盖所有存档入口；对游戏代码打补丁不需要能力。
  `[HarmonyPatch]` 属性由游戏 mod loader 自动应用（owner `mod.storehand`），不要自己 `PatchAll`。

明确不使用：

- `SaveFiles` 的任何方法都是 `[ModRestricted]`，调用会被扫描器按 `files` 能力处理；
- 不使用 `System.IO.File` / `Directory` / `FileStream`，不访问游戏存档目录；
- **不使用 `ZipFile`**（扫描器明确封禁），只用 `ZipArchive` + `MemoryStream`。

**2026-12-13 已用玩家构建验证**：

```text
[STOREHAND] OnEnable (hooks=32)
[STOREHAND] zip probe ok bytes=173 text=39
[ModLoader] audit: storehand ... running=True trust=Updated caps=none
```

结论：`ZipArchive` + `MemoryStream` + `ModHelper.Write/ReadModDataFileBytes`
可以在**无 `files` 能力**的玩家构建中加载并读写 zip；`ZipFile` 仍不可用。
验证探针已移除，玩家构建已恢复干净。

### 2.2 目录布局

```text
persistentDataPath/ModData/storehand/
  runtime/
    scripts/
      daily.pssh
      selftest.pssh

  scriptsets/
    <scriptSetId>.zip
```

- `runtime/scripts/`：**全局共用一个**工作副本。编辑自动写这里；玩家把外部脚本复制到这里后点“刷新”导入。
- `scriptsets/<id>.zip`：某个存档的快照；创建后不再修改。
- 存档文件里的 `modData`：

```text
storehand:scriptSetId = "<scriptSetId>"
```

- `scriptSetId` 是 zip 文件名去掉 `.zip`；严格格式见 §2.2.1。
- **每次游戏存档生成新的 ID**；不按 slot、不按 runID、不按存档文件名。
- 没有 `scriptSetId` 的存档（新游戏初始档、旧版本存档）视为“无快照”。
- 旧 zip 由 §2.6 的保守窗口清理；不再是“永不清理”。

本机实际路径（2026-12-13）：

```text
C:\Users\Administrator\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\storehand\
```

#### 2.2.1 zip 命名规范

```text
s<slot>_d<day>_<utcstamp>_<nonce>.zip
```

示例：

```text
s04_d0121_20261213t073012z_a1b2.zip
s12_d0004_20261214t001503z_9f3c.zip
```

| 段 | 含义 | 规则 |
|---|---|---|
| `s<slot>` | 保存时的存档槽位 | 十进制，至少 2 位补零；`s04`、`s12`、`s100` |
| `d<day>` | 保存时的游戏内天数 | 十进制，至少 4 位补零；`d0121`、`d0004` |
| `<utcstamp>` | 保存时间 | UTC，`yyyyMMdd't'HHmmss'z'`，小写 `t`/`z` |
| `<nonce>` | 防同秒冲突 | 4 位小写十六进制；冲突时重试 |
| `.zip` | 固定扩展名 | 仅此一种 |

- 文件名只使用 ASCII 小写字母、数字、`_`、`-`、`.`。
- 生成时用 `slot.ToString("D2")` / `day.ToString("D4")`：这是**最少位数**，不是固定宽度。
  slot 100 生成 `s100`，day 12345 生成 `d12345`；超出位数时自然变长。
- 解析时必须按十进制变长处理：`s(\d+)_d(\d+)_...`，禁止按固定宽度 `Substring`；
  slot/day 比较用数值，不按字符串长度或补零个数。
- `scriptSetId` 存**不带 `.zip` 的 stem**：
  ```text
  storehand:scriptSetId = "s04_d0121_20261213t073012z_a1b2"
  ```
  实际路径由代码拼成 `scriptsets/<scriptSetId>.zip`。
- `meta.txt` 冗余记录以下字段，作为权威校验：
  ```text
  format=1
  id=s04_d0121_20261213t073012z_a1b2
  slot=4
  day=121
  created=2026-12-13T07:30:12Z
  ```
- **载入不依赖文件名里的 slot/day**：按 `modData.scriptSetId` 直接拼路径打开 zip。
  因此存档被复制到其他 slot 后，只要 zip 还在，仍能正常载入到运行时。
- **清理依赖文件名做第一层过滤**：按 `s<slot>_` 只处理当前 slot，按 `<utcstamp>` 排序，
  按 `d<day>` 判断天数窗口；删除候选才打开 `meta.txt` 校验。
- 复制/移动存档到其他槽位后，新槽位下次游戏存档会生成以新槽位命名的新 zip；
  旧 zip 不保证永久保留（旧槽位清理可能删除它），但保守窗口通常足够完成一次“载入 → 存档”。
- 用户手动改名导致加载失败或漏删，由用户自己负责；清理跳过无法解析的文件，不做额外修复。

### 2.3 两个目录的职责

| 路径 | 角色 | 谁写 | 载入时 |
|---|---|---|---|
| `runtime/scripts/` | 工作副本 / 导入区 | 编辑器自动写；玩家外部复制 | 被当前存档的 zip 快照**覆盖** |
| `scriptsets/<id>.zip` | 某个存档的不可变快照 | 只在游戏存档时由 MOD 写 | 作为来源，不直接给编辑器用 |

- 运行时目录**不是存档数据**；载入任何存档时它都会被该存档的 zip 快照覆盖。
- 载入时必须是**覆盖**，不能合并，否则会把上一个存档的脚本带进来。
- 玩家在运行时目录里改过但还没游戏存档的内容，载入存档时会丢；这对应“只有游戏存档才是真正的保存”。

### 2.4 生命周期

#### 载入存档

1. `OnGameLoadedInit` 只设置“需要重新载入”标记（此时 `PlayerStore` 还没读完）；
2. 第一次访问 `ScriptStore`（通常在 `WorldReady` 后的 `ScriptRuntime.Load`）时：
   - 读 `ModHelper.GetModData("storehand", "scriptSetId", "")`；
   - 有 ID 且 zip 存在：清空运行时目录，把 zip 中的 `scripts/*.pssh` 解到 `runtime/scripts/`；
   - 有 ID 但 zip 不存在/损坏：运行时目录清空，记警告；
   - 无 ID：
     - 当前档（`NewGameData.saveFile` 为空）：可从旧 `slots/<slot>/scripts/` 导入一次到运行时；
     - 历史档（`NewGameData.saveFile` 非空）：运行时目录清空，不读旧 slot 目录（避免再次串档）；
3. `ScriptRuntime.Load` 从运行时目录列出并编译脚本。

载入只使用 `modData.scriptSetId` 拼 zip 路径，**不校验文件名里的 slot/day**。
因此存档被复制/移动到其他槽位后，只要 zip 还在，仍能正常载入运行时；
新槽位下一次游戏存档会生成以新槽位命名的新 zip，旧 zip 之后由旧槽位的清理窗口决定。

#### 编辑

- 编辑器改内存；短 debounce 后自动写 `runtime/scripts/<name>.pssh`；
- 没有“保存”按钮、没有 `*` 脏标记、没有保存/放弃弹窗；
- 切换脚本、关闭菜单都不丢；运行时目录就是当前草稿；
- 只在文本实际变化后写，不做定时全量写，避免外部导入被旧内存覆盖。

#### 游戏存档

脚本快照不绑定某个固定菜单流程，而是拦截所有 `PlayerStore.SaveGame()`：

```text
PlayerStore.SaveGame()
  -> Harmony Prefix: ScriptStore.CommitForSave()
  -> 原 SaveGame() 旋转旧档、写入新档
```

因此以下入口都会保存脚本：

- 游戏睡觉（`EndOfDayUIManager` 闭包里的 `SaveGame`）；
- F5 存档 mod（`F5ForceSave.QuickSave.Save` 直接调用 `SaveGame`）；
- 新游戏初始存档（`InitialSave`）。

实现：

```csharp
[HarmonyPatch(typeof(PlayerStore), "SaveGame")]
internal static class SaveGamePatch
{
    [HarmonyPrefix]
    private static void Prefix() { ScriptStore.CommitForSave(); }
}
```

- `0Harmony.dll` 由游戏自带，引用它不增加能力；
- 游戏 mod loader 会自动应用 `[HarmonyPatch]`（owner `mod.storehand`）；
  **不要自己再 `PatchAll`**，否则 Prefix 会执行两次、一次存档生成两个快照。
- 如果某些环境下 Patch 不可用，`OnGoingSleepLate` 保留为 fallback；Patch 可用时 fallback 不执行。

`CommitForSave()` 执行：

1. 把运行时目录 flush 到磁盘；
2. 按 §2.2.1 生成新 `scriptSetId`（含 slot/day/UTC/nonce）；
3. 在内存中构造 zip：
   - `meta.txt`：`format=1`、`id=<scriptSetId>`、`slot=<PlayerStore.saveSlotId>`、`day=<StoreStation.dayCounter>`、`created=<UTC ISO8601>`；
   - `scripts/<name>.pssh`：运行时中的全部脚本；
4. `ModHelper.WriteModDataFileBytes("storehand", "scriptsets/<newId>.zip", bytes)`；
5. `ModHelper.SetModData("storehand", "scriptSetId", newId)`；
6. 原 `SaveGame()` 继续：
   - 旧的当前档（里面是旧 ID）被旋转成历史档 → 继续指向旧 zip；
   - 新的当前档写入新 ID → 指向新 zip。

如果第 4 步 zip 写入失败：记录错误，**不执行第 5 步**，保留旧 ID；
本次存档不会指向缺失的 zip，但也不会得到独立的脚本快照。宁可少隔离一次，不制造坏引用。

正常情况下即使脚本没有改动，也必须生成新 ID；否则旧历史档和新当前档会共享同一个 zip，之后编辑当前档时会污染历史档。

#### 游戏存档后的清理

`OnWakingUpLate`（`SaveGame` 之后，历史裁剪已完成）执行 §2.6 的清理：

- 只清理**当前 slot** 的 zip，别的 slot 一律不动；
- 当前载入的 `scriptSetId` 永远保留；
- 保守窗口 `R = 2 × N`；
- 两个条件都不满足才删除。

#### 载入历史档后继续游玩

- 历史档文件里的 ID 不变，仍指向旧 zip；
- 从它继续游玩并游戏存档时，新当前档获得新 ID；旧历史档保持只读。
- 分支之间的脚本互不影响。

#### 导入 / 跨存档分享

1. 玩家把 `.pssh` 复制到 `runtime/scripts/`；
2. 游戏内点“刷新”；
3. `ScriptStore` 重新读运行时目录，重建列表和内存；
4. 下次游戏存档时，运行时目录被打包成新 zip。

玩家不需要知道 `scriptSetId`，也不需要操作 `scriptsets/`。跨玩家分享就是发 `.pssh` 文件；
跨存档分享就是“复制到运行时目录 → 刷新 → 游戏存档”。

### 2.5 zip 格式与读写

```text
<scriptSetId>.zip
  meta.txt
  scripts/daily.pssh
  scripts/selftest.pssh
```

写入：

```csharp
using (var ms = new MemoryStream())
{
    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
    {
        WriteEntry(zip, "meta.txt", metaText);       // UTF-8 无 BOM
        foreach (var script in scripts)
            WriteEntry(zip, "scripts/" + name + ".pssh", text);
    }
    ModHelper.WriteModDataFileBytes("storehand", "scriptsets/" + id + ".zip", ms.ToArray());
}
```

读取：

```csharp
byte[] bytes = ModHelper.ReadModDataFileBytes("storehand", "scriptsets/" + id + ".zip");
using (var ms = new MemoryStream(bytes))
using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
{
    // 只接受 meta.txt 与 scripts/<合法脚本名>.pssh
    // 拒绝 ../、绝对路径、额外目录、未知 entry
}
```

- **禁止** `ZipFile.OpenRead` / `ExtractToDirectory`（`files` 能力）。
- entry 必须使用 `/`，脚本名在打包前走统一的名称校验。
- 每个 entry 用 `new UTF8Encoding(false)` 写入，避免 BOM；读取兼容 BOM。
- zip 损坏、缺 `meta.txt`、entry 非法：不部分写入；清空运行时目录（避免混入上一个存档的脚本）并报错。
- zip 为单文件，清理时 `DeleteModDataFile` 一次删除，无空目录残留。

### 2.6 快照清理（v1.8 确定）

#### 参数

```text
N = EmporiumOption.SaveHistoryDays   // 1..10，默认 3
R = 2 × N
```

`SaveHistoryDays` 的语义是**每局保留的已保存游戏天数（含当前档）**；游戏内部按历史条数裁剪，
因此实际也是“最近 N 次保存”。取 2 倍作安全余量。

#### 文件名过滤

- 文件名严格按 §2.2.1：
  ```text
  s<slot>_d<day>_<utcstamp>_<nonce>.zip
  ```
- 第一层只处理当前 slot：解析 `s<slot>` token 后按**数值**比较，`slot != 当前 slot` 的 zip 一律不动。
- 解析失败的文件名**跳过**（可能漏删），不猜测、不删除；用户手动改名由用户负责。
- 当前 slot 内按 `<utcstamp>` 倒序（同秒按 `<nonce>`），得到“最新 R 份”。
- 当前 slot 的最新 day 取所有可解析文件名中最大的 `d<day>`；不使用其他 slot 的天数。
- `meta.txt` 不参与第一层过滤；只在准备删除时做一致性校验。

#### 范围与时机

- **只清理当前 slot**：其他 slot 的 zip 一律不动。被删除的 slot 不会再存档，
  因此它的 zip 不会被自动清理；这是“只清当前 slot”的代价，需手动处理。
- **只在游戏存档后清理**：`OnWakingUpLate`。此时游戏已按当前 `N` 完成历史裁剪，
  即使玩家刚把 N 调小，2N 窗口也不会误删仍被引用的旧档。
- **当前载入的 `scriptSetId` 永远保留**，即使它超出下面两个窗口。

#### 判定

对当前 slot 的每个 zip：

```text
keepByCount = 该 zip 在“当前 slot 最新 R 份”之内
keepByDay   = 当前 slot 最新 day - zip.day <= R
keep        = keepByCount || keepByDay
delete      = !keepByCount && !keepByDay
```

即“游戏内天数”和“存档数”任一满足就保留，两个都不满足才删除。

#### 枚举与删除

- 用 `ListModDataFiles("storehand")` 列出 `scriptsets/*.zip`；
- 解析文件名：`s<slot>_d<day>_<utcstamp>_<nonce>.zip`；
- 只保留 `slot == 当前 slot` 的 zip，按 `<utcstamp>` 倒序；
- 计算 `keepByCount` / `keepByDay`；当前 `scriptSetId` 直接加入保留集；
- 对每个“候选删除”的 zip，打开并只读 `meta.txt`：
  - `meta.id` 必须等于文件名 stem；
  - `meta.slot` 必须等于文件名 slot；
  - `meta.day` 必须等于文件名 day；
  - 任一不一致或 `meta.txt` 缺失/损坏：**不删除**，跳过（可能漏删）；
- 校验通过才 `DeleteModDataFile("storehand", "scriptsets/<id>.zip")`；
- 不调用 `SaveFiles`，不枚举游戏存档目录，不需要 `files`。

#### 安全性说明

- 游戏自身保留“当前档 + N-1 份历史档”；我们保留 2N，任何仍被正常存档引用的快照
  都应落在这个窗口内。
- 失败保存可能留下没有 `.es3` 引用的孤儿 zip；它们会被 2N 窗口逐步清掉。
- 复制/移动存档到其他槽位时：
  - 载入仍按 `modData.scriptSetId` 直接打开 zip，**不检查文件名里的 slot/day**，所以能正常载入；
  - 新槽位下一次游戏存档会生成以新槽位命名的新 zip；
  - 旧 zip 可能被旧槽位清理删除；2N 窗口通常足够玩家完成一次“载入 → 存档”。
- 文件名解析失败、`meta.txt` 不一致、用户手动改名：跳过删除；可能漏删，由用户负责。
- 这是**保守的保留窗口**，不是精确引用计数。若玩家手动把游戏外备份的极旧 `.es3`
  放回存档目录，其快照可能已被清掉。
- 清理只删 zip，不删 `runtime/`，不影响当前编辑内容。

### 2.7 编码与文件规则

- 运行时读取兼容 UTF-8 BOM；进入编辑器前剥掉 BOM。
- 运行时写入 UTF-8 无 BOM；保留玩家换行，不主动改写。
- zip 内 entry 写入 UTF-8 无 BOM；读取兼容 BOM。
- 只管理 `.pssh`，扁平目录，不支持子目录。
- 文件名由玩家输入；自动补 `.pssh`；最多 64 字符。
- 拒绝路径分隔符、`..`、以点开头、Windows 非法字符、保留设备名。
- 同名：运行时目录内拒绝新建；导入时同名需确认覆盖/改名。
- 排序：脚本名字典序（ordinal）。
- 删除：二次确认；只删运行时目录文件；zip 快照不动。下次游戏存档时新 zip 自然不含它。

### 2.8 迁移与旧数据

- v1.6 的 `slots/<saveSlotId>/scripts/` 只作为**旧数据**保留，不再直接参与新逻辑。
- 当前档首次载入且没有 `scriptSetId` 时，可以把旧 slot 目录导入运行时目录一次；
  历史档不自动导入，避免把当前 slot 的脚本复制进每个旧档。
- `Mods/Storehand/scripts/` 仍不参与游戏内读取；开发构建的示例播种逻辑除外。
- v1.7 的目录式快照从未实现，不需要迁移；若存在旧 `scriptsets/<id>/` 目录，忽略并保留。

### 2.9 非目标与已知限制

- 清理是保留窗口，不是精确引用计数；见 §2.6。
- 不自动监听文件系统；外部改动必须点“刷新”。
- 存档失败时可能留下孤儿 zip（新 ID/zip 已写、`.es3` 未写成）；由后续清理逐步移除。
- 不用 `SaveFiles`、不用 `files` 能力、不直接访问游戏存档目录。
- `ZipArchive` 的可用性基于当前游戏版本验证；游戏升级后需重跑玩家构建扫描探针。

---

## 3. 脚本管理器

### 3.1 布局

```
┌──────────────────────────────────────────────────────────────┐
│  店伙计 · 脚本管理器                                   ×     │
│  当前存档的 .pssh 脚本（编辑自动写入运行时目录）              │
├────────────────────┬─────────────────────────────────────────┤
│ [+ 新建] [刷新]    │  日常补货                               │
│                    │  ┌────────────────────────────────────┐  │
│ 日常补货           │  │ -- lang: zh                        │  │
│ 清仓               │  │ after close_store do               │  │
│ 示例               │  │     take from front                │  │
│                    │  │     put to hidden                  │  │
│                    │  │ end                                │  │
│                    │  └────────────────────────────────────┘  │
│                    │  [测试]                          [删除] │
│                    │  状态 / 编译诊断 / 脚本数 / 块数        │
└────────────────────┴─────────────────────────────────────────┘
```

- 首次打开居中；之后恢复上次位置（见 §3.7）。
- 标题栏可拖动。
- 左侧：新建、刷新、单层列表；没有来源标签。
- 右侧：脚本名；编辑器；测试/删除；状态区。**没有保存按钮、没有脏标记。**
- 无存档：不显示脚本；新建/删除禁用，提示“请先载入存档”。
- 状态区可显示运行时目录路径（只读文本），方便玩家把 `.pssh` 复制进去后点刷新。

### 3.2 操作

| 操作 | 方式 | 行为 |
|---|---|---|
| 打开 | 打开快捷键（默认 `I`，可改绑） | 按当前存档的 `scriptSetId` 把快照覆盖到运行时目录；恢复上次选择；编译 |
| 关闭 | 打开快捷键 / `Esc` / × | 直接关闭，无保存/放弃弹窗 |
| 选择 | 鼠标点列表 | 直接载入；当前脚本的编辑已自动写入运行时目录 |
| 新建 | 鼠标点“新建” | 输入名称；在运行时目录创建；带 `-- lang:` 头；自动选中 |
| 刷新 | 鼠标点“刷新” | 重新读运行时目录（外部导入入口）；重建列表、重编译；以磁盘为准 |
| 编辑 | 键盘 | 多行纯文本；换行、退格、方向键、复制粘贴；修改自动写运行时目录 |
| 测试 | 鼠标点“测试” | 编译当前内存/运行时脚本；有错弹窗且不触发；无错只对当前脚本发一次 `test`；**不先保存** |
| 删除 | 鼠标点“删除” | 二次确认；删除运行时目录中的当前脚本；快照不动 |

- 新建内容：

  ```text
  -- lang: zh
  ```

  或

  ```text
  -- lang: en
  ```

  - `zh`：游戏 locale 以 `zh` 开头；
  - 其他 locale：`en`；
  - 头之后留一个空行，不写其它内容。

### 3.3 编辑、导入与删除

- 编辑：
  - 修改内存后自动写 `runtime/scripts/<name>.pssh`；
  - 不弹“保存/放弃”，没有“未保存”状态；
  - 切换脚本、关闭菜单都不丢；运行中的脚本编译以内存/运行时为准。
- 导入：
  1. 玩家游戏外把 `.pssh` 复制到 `runtime/scripts/`；
  2. 游戏内点“刷新”；
  3. 重新读运行时目录，重建列表和内存；
  4. 下次游戏存档时生成新快照。
- 载入存档会**覆盖**运行时目录；未游戏存档的编辑/导入内容会丢。这是 v1.8 的明确语义：
  **只有游戏存档才是真正的保存。**
- 删除：
  1. 点删除 → 二次确认弹窗，说明删除哪个脚本；
  2. 弹窗内点“删除”才真正删除；取消不动；
  3. 只删运行时目录文件，`scriptsets/` 中的 zip 快照不动。
- 删除后重新编译；如果当前选择消失，选第一个或空。

### 3.4 刷新

- 位置：左侧顶部 `[刷新]`。
- 行为：
  1. 以运行时目录为准，重新读取 `runtime/scripts/`；
  2. 重建脚本列表；
  3. 重新编译；更新诊断；
  4. 尽量保持当前选择；
  5. 丢弃编辑器里尚未落盘的短暂内容（自动写入应已覆盖正常编辑；导入时以磁盘文件为准）。
- 用途：外部导入 `.pssh`、手动修改运行时目录后重新加载。
- 不自动监听文件系统；载入存档、刷新、新建、删除、测试后刷新状态。
- 不再有“当前文件脏 → 保存/放弃/取消”的前置流程。

### 3.5 诊断与状态

- 当前脚本错误数/警告数 + 前 2–3 条；
- 全部脚本数、已加载块数；
- 最近操作结果（已删除/已刷新/测试执行 N 块、搬动 M 件）；
- 错误红色、成功绿色、普通灰色；
- 状态区可显示运行时目录路径：
  `ModHelper.GetModDataFolder("storehand") + "/runtime/scripts"`；
- 编译消息按 §5 本地化。

### 3.6 焦点、输入与不暂停

- 打开快捷键（默认 `I`，可在游戏按键设置中改绑）打开；编辑器聚焦时该快捷键是普通字符，不关闭。
- 游戏输入框聚焦时，该快捷键不打开菜单。
- `Esc`：对话框 → 关闭对话框；编辑器 → 取消焦点；否则直接关闭菜单（无脏检查）。
- 不修改 `Time.timeScale`；不暂停游戏。
- 已知限制：CustomUI/TMP 输入框无法在游戏 `Update` 前吞掉所有按键；游戏可能收到其它按键。
  本期接受，打开快捷键做焦点保护。
- 输入法不作为方案依赖：能键盘输入/系统粘贴即可；中文 IME 不阻塞，
  必要时玩家外部编辑后粘贴。

### 3.7 窗口拖动与位置持久化

- **拖动**：鼠标按住标题栏（关闭按钮以外的区域）拖动窗口；拖动事件由 `UIDragHandler` 处理。
  与其他菜单鼠标操作一样，不暂停游戏，不保证游戏世界完全收不到鼠标事件（见 §3.6）。
- **位置持久化**：
  - 只持久化窗口左上角 `(x, y)`，窗口大小仍由分辨率缩放决定；
  - 存储位置：`ModData/storehand/ui/window.json`（模组级 UI 偏好，跨存档共享；
    走 `ModHelper` 免能力文件方法，不依赖 `files`）；
  - 保存时机：拖动结束（MouseUp）以及关闭菜单时；
  - 载入时机：菜单创建/打开时；文件缺失或损坏则居中。
- **跑出屏幕的自动夹回**：
  - 恢复位置或分辨率变化后，必须保证标题栏至少有一部分在屏幕内，
    用户还能继续拖动；
  - 不要求窗口完整回到屏幕内（允许一部分在屏幕外）；
  - 建议夹取规则：至少在水平方向保留约 80px、垂直方向保留完整标题栏高度，
    使标题栏可抓取；窗口完全在屏幕外时移回最近边缘；
  - 拖动过程中允许越界，MouseUp 后夹回可拖动区域。
- 多显示器游戏窗口：以游戏窗口坐标系 `Screen.width/height` 为准；
  不跨物理显示器保存绝对桌面坐标。

### 3.8 本地化

- UI 语言：游戏 locale 以 `zh` 开头 → 中文；其它 → 英文。
- 按钮、标题、对话框、状态、校验错误走 zh/en 文案。
- 脚本名、脚本内容不翻译。
- 编译消息按 §5 单独本地化。

---

### 3.9 打开快捷键与改绑

- 菜单名称固定为 **脚本管理器 / Script Manager**；不要按快捷键叫它。
- 快捷键必须接游戏自己的按键系统，不能硬编码 `Input.GetKeyDown(KeyCode.I)`。
- 注册方式（P0 先验证）：
  - 使用游戏 `KeyBindHelper` 增加一个绑定；
  - id：`storehand.script_manager`；
  - 默认键：`I`（P0 需确认 `I` 未被游戏保留；若被占用，选一个空闲默认键并记录）；
  - 显示名：本地的“打开脚本管理器” / “Open Script Manager”；
  - 绑定加入 `KeyBindHelper.Bindings`，让游戏按键设置界面能显示并改绑；
  - 菜单打开判定用 `KeyBindHelper.GetKeyDown("storehand.script_manager")`；
  - 菜单底部显示当前键名：`KeyBindHelper.KeyName(KeyBindHelper.Get(id))`；
  - 改绑捕获期间用 `KeyBindHelper.IsCapturing` / `SuppressHotkeys` 防止误开菜单；
  - 按键持久化由 `KeyBindHelper` 自己的存档完成，不额外写文件。
- 若 P0 发现 `KeyBindHelper` 不能安全加入新绑定或不会显示在按键设置里：
  - 不静默硬编码；回到设计会话确认替代方案（例如模组配置键位 + 说明无法进原生改绑 UI）。
- 文档中涉及“打开/关闭”的地方统一写“打开快捷键”，默认值只在括号里注明，不作为名称。

---

## 4. `test` 事件

> **v0.41 契约更新（2026-12-15）**：`SCRIPT_SPEC.md` v0.41 已把 `test` 的合法时机收敛为 `before test`、`after test`、`on test` 三种且完全等价；`very_before test`、`very_after test`、`init test` 废弃。实现已同步迁移；下方六词表与旧验收项保留为脚本管理器 v1.8 的历史记录。

### 4.1 语义

- 事件名 `test`，mod 自定义，不是原生 `ModHook`。
- **只对当前脚本发送**。
- 所有时机词接受，且全部映射到同一内部派发名：

| 写法 | 一次测试执行次数 |
|---|---|
| `on test` | 1 |
| `before test` | 1 |
| `after test` | 1 |
| `very_before test` | 1 |
| `very_after test` | 1 |
| `init test` | 1 |

- 重复绑定（`on test, test`）在绑定层去重。
- **同一脚本内多个 `test` 块：每个块都收到一次，全部各执行一次**；
  这就是“一个事件被该脚本的每个绑定块各处理一次”，与其他事件的行为一致。
- 不跨脚本。

### 4.2 脚本身份

- 脚本名（不含 `.pssh`）即身份。
- 运行时的块记录来源脚本名；测试过滤用这个身份。
- 当前存档的脚本集合来自 `runtime/scripts/`；快照只用于载入时覆盖运行时，不直接参与身份比较。
- 已无“全局/存档同名覆盖”。

### 插入物品

先在编辑器放置光标，再点击“测试”旁的“插入物品”。左键选择物品，右键或 Esc 取消。核心词单选，TYPE、已启用的 TAG 和当前可见的 Feature 可多选。选择“（无）”并清空所有附加项时，原文保持不变。

左侧“核心名（单选）”同时列出 UID、内部名和标头各语言的可用译名，同名去重。玩家已改名时以改名代替译名。右侧“附加名语言”仅切换附加名，括号内只统计该页已选附加项。默认打开标头首选语言，日语代码为 `ja`。切换语言保留选择。底部预览始终显示完整插入代码，右键点击核心名或附加项可取消该项，左键点击不会改变选择。

Feature 只显示当前可见状态。内部名页使用类别和状态标识，如 `[feature.CATEGORY_SHABBY=shabby]`。水质使用稳定的本地化键，如 `mech_condition_pure_water`。没有状态标识的自由文本只在游戏语言页展示。多选时在 TYPE、TAG 后追加一组方括号，逗号表示同时满足。例如 `[feature.水质纯度=纯水,feature.破旧=破旧]`。含空格的类别名或状态名自动加引号。

### 4.3 测试按钮流程

1. 不保存、不写快照；直接以当前内存/运行时脚本为准；
2. 重新编译所有脚本；
3. 当前文件有编译错误 → **不触发**，弹出明确提示：
   - 标题：“无法测试：当前脚本有 N 个错误”；
   - 正文前 1–3 条错误（行号 + 消息）；
   - 按钮“知道了”；
   - 同时右侧诊断区保持红色错误列表。
4. 无错误 → 调用一次 `TriggerTestEvent(scriptName)`；
5. 状态显示执行块数、搬动件数；没有块监听 `test` 时明确提示。

### 4.4 与 F8 的关系（本期不实现）

- 未来 `pssh test <脚本名>`：只触发指定脚本；不传参数报错，不广播。
- 本期 F8 不做，脚本管理器测试按钮是唯一入口。

### 4.5 验收

- 6 个时机词可编译；`on test` 只登记 1 个钩子。
- 两个脚本都有 `on test` 时，测试 A 只执行 A 的块。
- **同一脚本内有 3 个 `on test` 块时，一次点击使这 3 个块各执行一次**。
- 一次点击只派发一次。
- 测试前不要求保存；有错误时弹窗且不触发。

---

## 5. 编译消息本地化

### 5.1 目标

- 默认英文；内置中文；其他语言留口子。
- 覆盖词法/语法/编译/加载期诊断；运行期/UI 状态尽量复用。

### 5.2 结构

- `Diagnostic` 增加：
  - `Code`：稳定消息键，如 `compile.unknown_event`；
  - `Args`：格式化参数（事件名、候选列表等）；
  - `Fallback`：英文兜底文本。
- `MessageCatalog`（Core，纯 .NET）：
  - 内置英文表（默认）；
  - 内置中文表；
  - `RegisterLocale(locale, table)` 扩展口；
  - `Format(code, args, locale)`：缺表/缺键回落英文，再回落 `Fallback`。
- UI 按当前语言渲染诊断；日志默认英文。
- 第三方 provider 可用已知键 + 参数，或提供自定义 fallback 文本；
  未来可加载 `localization/<locale>.json`（只留口子，不做其他语言内容）。

### 5.3 语言选择

- 游戏 locale `zh*` → 中文表；
- 其他 → 英文；
- 注册了对应 locale 的表则使用（未来）；
- 缺表 → 英文。

### 5.4 风险

- 当前诊断点约 30 处；改造要把中文硬编码换成键 + 参数。
- 现有测试断言中文消息，需要同步改成断言 `Code` 或英文文本。
- 候选列表作为参数，不翻译。

---

## 6. 玩家侧架构（概念层）

| 组件 | 职责 |
|---|---|
| `ScriptMenuWindow` | 脚本管理器布局、焦点、对话框、按钮、状态 |
| `ScriptFileStore` | 存档侧 slot 路径、列表、读写、删除、BOM、名称校验、ModHelper 封装 |
| `ScriptSaveSlot` | `PlayerStore.saveSlotId` + `Application.persistentDataPath`；无存档/切档 |
| `MenuText` | UI zh/en 文案与语言判定 |
| `MessageCatalog` | 编译消息英文默认 + 中文 + 扩展注册 |
| `ScriptRuntime` | 从存档侧加载有效脚本、按脚本过滤 `test`、最近编译结果 |
| `Compiler` / `EventTable` | `test` 事件：6 个时机词 → 同一内部钩子 |
| `StorehandDriver` | 打开快捷键、菜单开关、不暂停、存档载入后重载脚本 |
| 旧 `ConsoleWindow` | 从 I 入口移除；开发者命令本期不暴露 |

- 无 UI 资源；使用游戏原生 CustomUI，不再使用 IMGUI。
- 字体：游戏原生 TMP 字体/回退。
- 文件操作全部走 `ModHelper`；不做每帧 IO。

### 6.1 `ScriptLoader` 的改动方向

- 不再扫描 `Mods/Storehand/scripts/*.pssh`（开发构建的示例播种除外）。
- 通过 `ScriptStore.ListScriptNames()` 列出运行时 `runtime/scripts/` 下的 `.pssh`，
  再用 `Read` 读取；载入存档时运行时目录已经由当前快照覆盖。
- 没有存档时返回空结果，不抛异常。
- 文件名（相对路径最后一段）作为 `CompileResult.File.Path`，保证 `test` 按脚本过滤。
- 开发自检依赖脚本的用例需要改成在运行时目录创建测试脚本；
  或者只在开发构建中保留测试脚本通道。

---

## 7. 存档切换与生命周期

- 当前存档的脚本集合由存档内 `modData.scriptSetId` 决定，不再只看 `saveSlotId`。
- 载入存档（当前档或历史档）时，`ScriptStore` 必须：
  - 重置内存缓存；
  - 按该存档自己的 `scriptSetId` 把 zip 快照覆盖到 `runtime/scripts/`；
  - 无 ID 的当前档可从旧 `slots/<slot>/scripts/` 迁移一次；无 ID 的历史档不读旧 slot 目录；
  - zip 缺失/损坏时清空运行时并记警告，不猜测旧内容。
- 切换存档后，旧存档的脚本不能混入新存档；运行时目录是共享的，因此必须在载入时覆盖。
- 无存档：只显示提示；不读任何脚本。
- 快照清理只发生在当前 slot 游戏存档之后：
  - 只删除当前 slot 中超出 `2×N` 窗口的 zip；
  - 其他 slot 的 zip 一律不动；那些 slot 的旧 zip 会在该 slot 下次游戏存档后自行清理；
  - 当前载入的 zip 永远保留。
- 现有 `Mods/Storehand/scripts/` 不再加载；首次打开菜单提示：
  “如需继续使用旧脚本，请把它们复制到运行时目录（<路径>），然后点刷新”。

---

## 8. F8 开发者控制台（本期不做）

### 8.1 已核实的阻塞

1. 玩家 DLL 直接引用 `QFSW.QC` → 扫描器判定 `reflection-external`，
   MOD 不加载（`trust=Changed`）。
2. 只在主 DLL 放 `[Command]` 特性 → MOD 能加载，但 F8 报
   `Command 'pssh' could not be found`；命令表在 MOD 加载前已生成。
3. MOD 自己调用 `ModLoader.SetDeveloperMode` 会被拒绝。
4. 新本地 MOD 被扫描拒绝后，模组面板没有开发者模式入口。
5. Quantum Console 对 MOD 开放的白名单成员只有界面/日志类，没有命令注册。

### 8.2 本期决定

- **不做 F8 注册**。
- 玩家构建不引用 `QFSW.QC`；脚本管理器移除旧 `pssh` 命令行。
- 开发者命令本期不可用；等 F8 问题有受支持方案后再单独立项。
- 不通过反射、改信任文件、伪装程序集名绕过扫描器。

### 8.3 未来接口

- `pssh test <脚本名>`：只触发指定脚本，不广播。
- 其他命令保持 `pssh` 前缀。

---

## 9. 玩家构建能力（D21=A）

当前 `manifest.xml` 声明了 `files`。脚本管理改成 ModHelper 后，**脚本功能本身
不再需要 `files`**，但现有开发自检代码仍在同一个程序集里使用 `System.IO`：

| 代码 | 用途 | 是否玩家需要 |
|---|---|---|
| `SelfTest.cs` | 游戏内自检、读写报告 | 否（开发用） |
| `Paths` 的 `selftest.request` 方法 | 热重跑自检 | 否（开发用） |
| `StorehandDriver.PollRequest` | 轮询自检请求 | 否（开发用） |
| `DeveloperCommands` | `pssh` 命令实现 | 否（本期无入口） |

### D21 决定：A（拆开发自检）

- **A（已选）：玩家构建拆掉开发自检**
  - 用编译符号或独立开发组件排除 `SelfTest`/`DeveloperCommands`/
    `selftest.request` 轮询；
  - 玩家 `manifest.xml` 改成 `<Capabilities />`；
  - 开发构建保留 `files`，用独立 manifest 或开发部署；
  - 玩家不再看到 `files` 的 Severe 提示。
  - 代价：构建/部署分两种；自检脚本用例要适配。
- **B（未选）**：保留 `files`；实现量小，但玩家仍看到 Severe 提示。

---

## 10. 决策表

| ID | 问题 | 选项 | 建议 | 你的决定 |
|---|---|---|---|---|
| D0 | 存储方案 | S1-M / v1.8 运行时+快照 | **v1.8**：运行时工作副本 + 每存档 zip 快照 + `scriptSetId` | 已确认（v1.8） |
| D1 | 存档侧路径 | 按 slot / 按快照 ID | `runtime/scripts/` + `scriptsets/<scriptSetId>.zip` | 已确认（v1.8） |
| D2 | 是否读全局目录 | 读 / 不读 | **不读** | 已确认 |
| D3 | 跨存档分享 | 游戏内导出 / 玩家手动复制 | **运行时目录 + 刷新** | 已确认 |
| D4 | 同名优先级 | 无 / 有 | **无**（单目录） | 已确认 |
| D5 | 刷新按钮 | 有 / 无 | **有** | 已确认 |
| D6 | 读 BOM / 写无 BOM | 是 / 否 | **是** | 已确认 |
| D7 | 编译消息语言 | 英文默认 + 中文 / 只有中文 | **英文默认 + 中文，留扩展口** | 已确认 |
| D8 | `test` 范围 | 当前脚本 / 全局广播 | **当前脚本** | 已确认 |
| D9 | `pssh test` 参数 | 必填脚本名 / 无参数广播 | **必填，不广播** | 已确认（未来） |
| D10 | 测试自动保存 | 是 / 否 | **否**：直接编译当前内存/运行时代码 | 已确认（v1.7） |
| D11 | 新建文件头 | `-- lang:` / 无 | **有** | 已确认 |
| D12 | 删除确认 | 二次确认 / 直接删 | **二次确认** | 已确认 |
| D13 | 未保存切换 | 弹窗 / 自动写运行时 | **自动写运行时；不再弹窗** | 已确认（v1.7） |
| D14 | F8 | 本期做 / 不做 | **不做** | 已确认 |
| D15 | 有编译错误时测试 | 不触发+弹窗 / 触发其它块 | **不触发 + 明确错误弹窗** | 已确认 |
| D16 | 新建名重名 | 拒绝 / 覆盖 | **拒绝（单目录）** | 已确认 |
| D17 | 脚本管理器技术形态 | IMGUI / 游戏原生 CustomUI | **游戏原生 CustomUI（CustomUIManager/CustomUIBuilder）** | 已实现 |
| D18 | 窗口位置持久化 | 不做 / 做 | **做**：标题栏可拖动；保存位置；越界自动夹回可拖动区域 | 已确认 |
| D19 | 游戏输入 | 不暂停、不吞键 / 暂停 | **不暂停、不吞键** | 已确认 |
| D20 | 开发者命令实现 | 本期保留但不可达 / 移除 | **从 脚本管理器移除；玩家构建不引用 QC** | 已确认 |
| D21 | 玩家构建是否去掉 `files` | 拆开发自检 / 保留 | **拆（A）** | 已确认 |
| D22 | 打开快捷键 | 硬编码 `I` / 游戏原生可改绑 | **原生 `KeyBindHelper`，默认 I，可改绑** | 已确认（P0 验证技术可行性） |
| D23 | 快照清理 | 精确引用 / 保守窗口 / 不清理 | **只清当前 slot；存档后；`2×N` 窗口；当前快照永留** | 已确认（v1.8） |
| D24 | 快照格式 | 目录 + pssh / 单 JSON / 单 zip | **单 zip**（`ZipArchive` + `MemoryStream`，玩家构建验证通过） | 已确认（v1.8） |
| D25 | zip 命名 | 自由 ID / 结构化 | **`s<slot>_d<day>_<utcstamp>_<nonce>.zip`**；载入只认 ID，清理按文件名索引 | 已确认（v1.8） |

---

## 11. 实施计划（v1.8 已执行）

### 11.0 文件级清单

> 这里只写“要做什么”，不写实现代码。确认后按顺序执行。

#### A. 存储层（v1.8 修订）

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Scripts/ScriptStore.cs` | **重做**：`runtime/scripts` 工作副本 + `scriptsets/<id>.zip` 快照；按 §2.2.1 生成/解析 `scriptSetId`；`scriptSetId` 读写；zip 打包/解包（`ZipArchive` + `MemoryStream`，禁止 `ZipFile`）；载入时按 ID 直接打开，不校验文件名 slot/day；编辑自动写运行时；`CommitForSave` 生成新 ID 并写 zip；`meta.txt`（id/slot/day/created）；BOM/名称校验 |
| `src/Storehand.Game/SaveGamePatch.cs` | **新增**：`[HarmonyPatch(typeof(PlayerStore), "SaveGame")]` + `[HarmonyPrefix]` 调用 `CommitForSave`；由游戏 mod loader 自动应用，禁止再手动 `PatchAll` |
| `src/Storehand.Game/Scripts/ScriptStore.Cleanup.cs`（或同文件） | **新增**：`OnWakingUpLate` 后只清当前 slot；按文件名 `s<slot>_` 过滤/排序；`R=2×N`；最新 R 份或最近 R 个游戏日任一满足即保留；当前快照永留；候选删除前读 `meta.txt` 校验，不一致/损坏则跳过；删除 zip 用 `DeleteModDataFile` |
| `src/Storehand.Game/Scripts/ScriptLoader.cs` | **改**：从 `ScriptStore` 列/读运行时脚本；玩家构建去除 `File`/`Directory`（示例播种仅保留在 `#if STOREHAND_DEV_BUILD`） |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | **改**：增加 `LastResults`、`Reload(out results)`；按脚本过滤的 `TriggerTestEvent(scriptName)`；从运行时内存/文件加载 |
| `src/Storehand.Game/StorehandMod.cs` | **改**：`OnGameLoadedInit`/`OnNewGameStarted` 重置脚本缓存；Harmony 自动应用，fallback `OnGoingSleepLate` 提交；`OnWakingUpLate` 执行清理 |
| `src/Storehand.Game/Paths.cs` | **改**：`selftest.request` / 报告方法用 `#if STOREHAND_DEV_BUILD` 包住；玩家构建不引用 `File` |

#### B. 脚本管理器

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Menu/MenuText.cs` | **新增**：zh/en UI 文案；新增 refresh/no_save/folder_hint/test_error 等键 |
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **改**：双栏窗口、列表、编辑器、测试/删除、新建、刷新；**移除保存按钮、脏标记、未保存弹窗**；编辑自动写运行时；刷新重新读运行时；删除确认、测试错误弹窗、中文字体回退、标题栏拖动 |
| `src/Storehand.Game/Menu/WindowPlacement.cs` | **新增**：位置读取/保存/夹回；`ModHelper` 的 `ui/window.json`；分辨率变化时重夹 |
| `src/Storehand.Game/Menu/KeyBindHook.cs` | **新增**：向 `KeyBindHelper.Bindings` 注册 `storehand.script_manager`；默认 `I`；提供“是否按下”“当前键名” |
| `src/Storehand.Game/ConsoleWindow.cs` | **删除**：旧 脚本管理器控制台；开发命令不再从这里进入 |
| `src/Storehand.Game/StorehandDriver.cs` | **改**：打开快捷键改为可改绑按键 + `ScriptMenuWindow`；不暂停；存档载入/切换后重载；开发轮询/自检用 `#if` 包住 |
| `src/Storehand.Game/StorehandMod.cs` | **检查**：只保留生命周期/事件桥；移除对旧控制台的隐含依赖 |

#### C. `test` 事件

| 文件 | 动作 |
|---|---|
| `src/Storehand.Core/Lang/Compiler.cs` | **核对/调整**：已有 `test` 事件 6 个时机词绑同一钩子；确认 `on/before/after/very_*/init test` 都能编译 |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | **改**：`TriggerTestEvent(scriptName)` 用 `Block.Path` 过滤；遍历**所有**匹配块，每个块执行一次，不在第一个块后提前结束 |
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **改**：测试按钮直接编译当前内存/运行时脚本；有错时弹窗不触发；无错调用一次；**不保存/不写快照** |
| `src/Storehand.Game/ConsoleWindow.cs` | 删除后不再有 `pssh test` 入口；F8 本期不做 |

#### D. 编译消息本地化

| 文件 | 动作 |
|---|---|
| `src/Storehand.Core/Lang/Diagnostics.cs` | **改**：`Diagnostic` 增加 `Code`/`Args`/`Fallback`；默认英文 `ToString` |
| `src/Storehand.Core/Lang/MessageCatalog.cs` | **新增**：英文默认表、中文表、`RegisterLocale` 扩展口、缺键回落 |
| `src/Storehand.Core/Lang/*` 的 30 处诊断点 | **改**：中文硬编码换成 key + 参数 |
| `src/Storehand.Game` 注册中文表 | 由 Game 层在启动时注册；UI 按当前 locale 渲染 |
| `tests/Storehand.Core.Tests/*` | **改**：断言 `Code` 或英文文本，避免依赖中文 |

#### E. 构建分层（D21=A）

| 文件/配置 | 动作 |
|---|---|
| `src/Storehand.Game/Storehand.Game.csproj` | **改**：`StorehandDevBuild=true` 时定义 `STOREHAND_DEV_BUILD`；玩家默认不定义 |
| `src/Storehand.Game/SelfTest.cs` | **改**：整文件用 `#if STOREHAND_DEV_BUILD` 包住；玩家构建不编译 |
| `src/Storehand.Game/Paths.cs` | **改**：请求/报告方法只在开发构建存在 |
| `src/Storehand.Game/StorehandDriver.cs` | **改**：`PollRequest` / `SelfTest` 只在开发构建存在 |
| `mod/manifest.xml` | **改**：玩家版 `<Capabilities />`，无 `files` |
| `mod/manifest.dev.xml` | **新增**：开发版声明 `files`（自检/报告需要） |
| `tools/deploy.ps1` | **改**：`-DevBuild` 构建/部署开发版；玩家版不写 `selftest.request`；选择对应 manifest |
| `src/Storehand.Game/Scripts/ScriptStore.cs` 等 | 确认玩家构建无 `System.IO.File/Directory`、无 `QFSW.QC` 引用 |

> 若现有 `SelfTest` 太大不便整文件 guard，可把它移到独立开发工程/程序集；
> 目标相同：玩家 DLL 不包含文件 IO 与自检代码。

#### F. 自检适配（开发构建）

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/SelfTest.cs` | **改**：P20/I01 等依赖 `Mods/Storehand/scripts` 的用例改为 ModData 临时脚本，或仅在存在脚本时运行；新增 `menu` 套件覆盖存储/测试事件 |
| `mod/scripts/*.pssh` | **改**：不再作为运行时数据；保留为示例/测试夹具时需在文档里注明不加载 |

### 11.1 分期

| 期 | 内容 | 备注 |
|---|---|---|
| P0 | 静态核实 ModHelper API/递归列表/BOM、`PlayerStore.saveSlotId`、无存档/切档；核对现有 `test` 事件；核实 `OnGoingSleepLate` 在 `SaveGame` 之前的时序、`scriptSetId` 写入；**核实 `KeyBindHelper` 能否加入新绑定并显示在按键设置/保存** | 不操作游戏 |
| P1 | 存储层（v1.8 A）：运行时目录 + zip 快照 + ID + 清理；移除保存语义 | 纯逻辑可单测 |
| P2 | 脚本管理器（B）+ 窗口拖动/位置持久化 + 可改绑快捷键 | 不暂停 |
| P3 | `test` 按脚本过滤（C） | 一次点击一次 |
| P4 | 编译消息 i18n（D） | 同步改测试 |
| P5 | 构建分层（E）+ 自检适配（F） | 玩家版无 `files` |
| P6 | 硬化、文档、静态验收 | 游戏空闲时再做游戏内验证 |

### 11.2 验收

| ID | 验收点 |
|---|---|
| M1 | 打开快捷键（默认 I，可改绑）打开；快捷键/`Esc`/× 关闭；编辑器聚焦时快捷键不关闭 |
| M2 | 不改变 `Time.timeScale`；游戏继续运行 |
| M3 | 默认/首次打开时三种分辨率不越界、文字不裁切；恢复保存位置后夹回可拖动区域 |
| M4 | zh/en 按钮文案；非中文 locale 英文 |
| M5 | 新建带 `-- lang:` 头；名称校验；重名拒绝 |
| M6 | 编辑、复制粘贴、长脚本滚动正常；写运行时无 BOM；不依赖游戏内 IME |
| M7 | 有 BOM 的脚本能正常读取并在编辑器显示 |
| M8 | 载入存档时按 `scriptSetId` 把 zip 快照覆盖到运行时；不同存档/历史档互不串脚本 |
| M9 | 删除二次确认；删除后列表/编辑器/块数更新 |
| M10 | 刷新能同步运行时目录的外部新增/修改/删除；以磁盘为准，不再弹脏确认 |
| M11 | 测试只影响当前脚本；两个脚本都有 test 时互不影响 |
| M12 | `on/before/after/very_*/init test` 都可编译；**同一脚本 3 个 on test 块时 3 个各执行一次**；点一次只派发一次 |
| M13 | 测试前不保存；当前文件有错误时**弹窗提示且不触发**；无监听块也有提示 |
| M14 | 脚本管理器无任何 `pssh`/selftest/run/fire/作弊入口 |
| M15 | 编译消息英文默认、中文可用；未知键回退英文；第三方可注册 |
| M16 | 不读 `Mods/Storehand/scripts`；无存档时不显示脚本、禁用写操作 |
| M17 | 玩家构建扫描通过；若 D21=A，玩家构建无 `files` 能力、无 QC 引用 |
| M18 | 现有脚本/事件/自检不回归（自检用例按新存储适配） |
| M19 | 标题栏可拖动；关闭后重开/重启后位置保持 |
| M20 | 位置在屏幕外或分辨率变化后，标题栏仍有可拖动区域；不要求完整回到屏幕内 |
| M21 | 打开快捷键在游戏按键设置中可见、可改绑；改绑后菜单按新键打开；菜单底部显示当前键名 |
| M22 | 游戏存档生成单个 `scriptsets/<id>.zip`；玩家构建无 `files` 时 zip 写入/读取正常；无快照空目录 |
| M23 | 载入 zip 时校验 `meta.txt` 与 `scripts/*.pssh`；损坏/缺 entry 时清空运行时（不混入上一个存档）并报错 |
| M24 | 清理只在当前 slot 游戏存档后发生；只删当前 slot 超出 `2×N` 的 zip；其他 slot 不变；当前快照永远保留 |
| M25 | 清理后“最新 R 份或最近 R 个游戏日”任一满足的 zip 都保留；两个都不满足才删除 |
| M26 | 复制存档到其他槽位后，载入仍按 `scriptSetId` 直接打开 zip 并覆盖运行时；新槽位再存档后生成新槽位命名的 zip |
| M27 | 文件名无法解析或与 `meta.txt` 不一致时跳过删除；用户手动改名的漏删不做修复 |

---

## 12. 风险与开放问题

### 12.1 清理方案（v1.8 已定）

- **范围**：只清理当前 slot 的 zip；其他 slot 一律不动。其他 slot 的旧 zip
  会在该 slot 下次游戏存档后自行清理。
- **时机**：`OnWakingUpLate`，即 `SaveGame()` 完成、历史裁剪完成之后；不在载入/打开菜单时清理。
- **窗口**：`N = EmporiumOption.SaveHistoryDays`（1..10，默认 3），`R = 2 × N`。
- **判定**：对当前 slot 的 zip，
  - `keepByCount`：在最新 R 份之内；
  - `keepByDay`：当前 slot 最新 day - 该 zip 的 `meta.day <= R`；
  - 两者任一满足即保留，两个都不满足才删除。
- **当前快照**：当前载入的 `scriptSetId` 永远保留，即使超出窗口。
- **实现**：`ListModDataFiles` 枚举 `scriptsets/*.zip`，按 `s<slot>_` 前缀过滤当前 slot，
  按 `<utcstamp>` 排序；候选删除前读 `meta.txt` 校验 `id/slot/day`；不一致或损坏则跳过。
  `DeleteModDataFile` 删除 zip；不需要 `SaveFiles` / `files`。
- **安全性**：游戏保留“当前档 + N-1 份历史档”；`2N` 是保守余量。
  清理是保留窗口，不是精确引用计数。
- **复制的存档**：载入按 `modData.scriptSetId` 直接打开 zip，不检查文件名 slot/day；
  复制到其他槽位仍能载入。新槽位再存档一次会生成新 zip，之后恢复正常。
  旧 zip 可能被旧槽位清理；2N 窗口通常足够完成“载入 → 存档”。
- **手动改名**：可能加载失败或漏删，由用户自己负责；清理跳过无法解析的文件，不做修复。
- **已知边界**：
  - 保存失败会留下无 `.es3` 引用的孤儿 zip，后续窗口会逐步清掉；
  - 玩家手动把游戏外备份的极旧 `.es3` 放回存档目录时，其快照可能已被清理；
  - 其他 slot 的 zip 不会被主动清理，直到该 slot 再次游戏存档；
  - 被删除的 slot 不会再存档，其 zip 不会被自动清理，需要手动处理。

### 12.2 其他风险

1. **运行时覆盖语义**：载入存档必须用该存档 zip 覆盖 `runtime/scripts/`；
   未游戏存档的编辑/导入会丢。玩家需要理解“只有游戏存档才是真正保存”。
2. **zip 损坏/半写**：`WriteModDataFileBytes` 是整文件写，但存档失败/进程中断仍可能留下坏 zip；
   读取失败时清空运行时并报错，不猜测旧内容。`meta.txt` 可读时由清理窗口移除；
   `meta.txt` 也损坏时按“不参与删除”保守保留并告警。
3. **自动保存与外部导入的竞态**：编辑自动写运行时；玩家把文件复制进运行时后点刷新，
   必须以磁盘为准，不能再用编辑器里的旧内存回写。实现上只在文本实际变化后写，
   并让刷新丢弃未落盘草稿。
4. **旧数据迁移**：v1.6 `slots/<slot>/scripts/` 只在当前档首次载入且无 `scriptSetId` 时导入一次；
   历史档不自动导入，避免再次串档。旧 `Mods/Storehand/scripts/` 不参与游戏内读取。
5. **BOM / zip entry 编码**：运行时读兼容 BOM；运行时和 zip entry 都写 UTF-8 无 BOM；
   实现时需用 `UTF8Encoding(false)` 并测试中文脚本名。
6. **`scriptSetId` 写入时机**：必须在 `PlayerStore.SaveGame()` 写入前 `SetModData`；
   当前由 `SaveGame` Harmony Prefix 保证（覆盖睡觉、F5、InitialSave）。
   若 Harmony patch 失效，`OnGoingSleepLate` fallback 只覆盖游戏睡觉路径。
7. **`ZipArchive` 可用性依赖游戏版本**：当前 1.0.1.5 玩家构建验证通过；
   游戏升级后需重跑扫描探针，确认 `ZipArchive` 未被新扫描规则归为 `files`。
8. **Harmony patch 重复**：游戏 mod loader 会自动应用 `[HarmonyPatch]`（owner `mod.storehand`）；
   若代码再手动 `PatchAll`，`SaveGame` Prefix 会执行两次、一次存档生成两个 zip。
   已实测并修复：只保留 `[HarmonyPatch]`，不在 `OnEnable` 里手动 PatchAll。
8. **输入法**：不阻塞；复制粘贴即可。
9. **不暂停的输入副作用**：游戏仍可能收到菜单里的按键/鼠标；本期接受。
10. **编译消息改造**：30 处诊断换键 + 参数，现有测试需同步调整。
11. **禁止操作游戏**：开发期间不能启停/点击游戏；游戏内验收等空闲时。
12. **旧 ConsoleWindow**：从 I 入口移除后，开发命令本期无入口。
13. **窗口位置持久化**：跨分辨率/多显示器需要夹回；JSON 损坏要回落居中；
    拖动标题栏不能误触关闭按钮；位置写入失败不能阻塞菜单。
14. **快捷键改绑**：`KeyBindHelper` 加入新绑定是否会被按键设置界面显示、
    默认 `I` 是否被保留、冲突检测是否覆盖 MOD 绑定，都需要 P0 验证；
    验证失败时不硬编码，回到设计会话确认替代方案。
15. **`files` 能力（D21）**：脚本功能本身不需要，但现有自检/请求/报告仍在同一程序集；
    玩家构建必须拆掉开发自检，manifest 才能保持 `<Capabilities />`。
16. **自检适配**：P20/I01 等依赖 `Mods/Storehand/scripts` 的用例需要改成
    运行时目录临时脚本，或只在开发构建中保留测试脚本通道。

## 13. 状态

- **2026-12-13 v1.8 存储实现完成**：运行时目录 + zip 存档快照 + `scriptSetId` + 保守清理已实现并通过玩家构建实机验证。
  - 命名规范：`s<slot>_d<day>_<utcstamp>_<nonce>.zip`（§2.2.1）；载入只认 `scriptSetId`，清理按文件名索引。
  - 已实现：`ScriptStore` 的 runtime/zip/ID、`SaveGame` Harmony Prefix 提交、`OnWakingUpLate` 清理、载入覆盖运行时、移除保存按钮/脏标记/未保存弹窗、刷新重读运行时。
  - 实机验证：
    - 旧 `slots/4/scripts` 自动迁移 8 个脚本到运行时目录；
    - 真实睡觉存档生成 `s04_d0121_20261213t083102z_641c.zip`（8 脚本，1983 B），`.es3` 内写入同一 `scriptSetId`；
    - `SaveGame` Prefix 提交后 `OnWakingUpLate` 触发，天数 121 → 122；
    - 重启后载入该存档，从 zip 恢复 8 个脚本到运行时目录；
    - F5 存档 mod（`F5ForceSave.QuickSave.Save`）不触发 `OnGoingSleepLate`，但触发 `PlayerStore.SaveGame` Prefix：
      实测一次 F5 存档只生成一个新快照 `s04_d0122_20261213t091239z_d1fd.zip`（8 脚本），
      当前 `.es3` 写入同一 ID；修复前手动 `PatchAll` 会导致一次存档生成两个快照，已移除。
    - 用 15 个测试快照验证清理（当前配置 `N=7`，`R=14`）：只删除最旧的 1 个过期快照，当前快照保留；实现按 `slot` 过滤；
    - 外部导入 `imported.pssh` → 刷新可见；删除后刷新消失；
    - 编辑器输入触发运行时自动写入（1023 → 1024 B），刷新可回读；
    - 玩家构建 0 错误、`caps=none`、mod 正常加载。
- **2026-12-13 zip 扫描器验证**：玩家构建（`<Capabilities />`）中 `ZipArchive` + `MemoryStream`
  + `ModHelper.*ModDataFileBytes` 通过扫描器与运行时读写；
  日志 `zip probe ok bytes=173 text=39`、`running=True caps=none`。探针已移除，干净玩家包已恢复。
- **2026-12-12 v1.6 UI**：窗口布局/侧栏/编辑器/弹窗已实机验证；保存按钮、脏标记、未保存弹窗是 v1.6 的旧语义，v1.8 已移除。
- D21 选 **A**：玩家构建拆掉开发自检/请求/报告代码，`<Capabilities />`；
  开发构建保留 `files` 和自检。
- D0–D25 已确认。
- **v1.6 实现完成（2026-12-12 23:45）**：P0、P1、P2、P3、P4、P5 完成；P6 已做自动可验证部分。
  **P2 最终改为游戏原生 CustomUI**（CustomUIManager/CustomUIBuilder，API 参考
  [CUSTOM_UI_API.md](CUSTOM_UI_API.md)），不再使用 IMGUI；
  窗口、标题栏、关闭/拖动、按钮、输入框和弹窗都使用游戏 prefab，与 F5 存档等 mod 同款风格。
  P4 覆盖 `MessageCatalog` + `Diagnostic.Code/Args/Fallback`，词法/编译/解析三类诊断全部迁移
  （`lex.*` 8 条、`compile.*` 14 条、`parse.*` 45 条）；旧的无键构造仅留 `LegacyError` API。
- 原生窗口实测（v1.6 玩家构建 + 真实按键/鼠标注入）：
  - 按 I 打开：`[menu] open slot=4 scripts=2`；
  - 截图确认：游戏风格窗口、左栏脚本列表、右侧多行编辑器从首行显示、保存/测试/删除/关闭按钮
    （v1.8 已改为“测试/删除”，去掉保存）；
  - 新建弹窗为原生小窗口，支持关闭 X、名称输入；
  - 原生标题栏关闭按钮已替换为 `AttemptClose`（v1.6 有未保存修改时先弹确认；v1.8 已取消该弹窗）；
  - Tab 键插入 4 个空格（导航事件已临时关闭）；
  - 列表按钮统一 236×36、工具栏按钮 120×36；移除 ">" 选中前缀，选中用按钮底色；
    超长名称用 TMP 实测宽度截断并加 "…"；标题栏固定高度（内容面板定高）；
    编辑器输入框 prefab 无 Scrollbar（实测 `editor scrollbars=0`），暂无滚动条。
  - 位置写入 `ModData/storehand/ui/window.native.json`（与旧 IMGUI 位置文件分离）。
  - 已知限制：TMP_InputField 无法安全做语法高亮；Windows 输入法候选框是系统浮层。
- 已落地文件（v1.8 更新）：
  - `ScriptStore.cs`（v1.8：runtime/scripts + scriptsets/<id>.zip；scriptSetId；zip 打包/解包；清理；名称校验/BOM）
  - `ScriptLoader.cs`/`ScriptRuntime.cs`（从运行时加载；`Reload`/`LastResults`/`TriggerTestEvent(name)`）
  - `Menu/MenuText.cs`、`KeyBindHook.cs`、`WindowPlacement.cs`、`ScriptMenuWindow.cs`（v1.8 移除保存/脏/未保存弹窗，加入自动写运行时与刷新重读）
  - `StorehandDriver.cs`（KeyBindHelper 打开、菜单替换旧控制台、自检/请求 `#if STOREHAND_DEV_BUILD`）
  - `ConsoleWindow.cs` 已删除；`SelfTest.cs`/`Paths.cs` 整文件 dev guard；`StorehandDevBuild` 默认 true
  - `mod/manifest.xml`（玩家，`<Capabilities />`）/ `mod/manifest.dev.xml`（开发，`files`）
  - `tools/deploy.ps1 -DevBuild`：开发版写 request/脚本、选 dev manifest；玩家版清掉 request/脚本、选玩家 manifest
- P0 静态结论：`ModHelper` 文件方法是 **static**；`ListModDataFiles` 递归返回相对路径；
  `WriteModDataFileText` 用 `File.WriteAllText`（UTF-8 无 BOM）；`PlayerStore.Instance.saveSlotId` 可读；
  `KeyBindHelper.Bindings` 是 public 静态列表，`GetKeyDown` 对未加载 id 回落 `GetDefault`，
  因此运行期追加 Binding 可生效（MENU2 实测键名 I）。
- 玩家构建验证：`DevBuild=false` 编译 0 错误；玩家 manifest `<Capabilities />` 下 mod 正常加载；
  `ZipArchive` 探针与真实快照读写均通过（`caps=none`）；`QFSW` / `SelfTest` 引用为 0。
- 开发自检新增 `menu` 套件（MENU1–MENU5），当前结果 **55 通过 / 0 失败 / 1 跳过（M07）**。
- 迁移提示已加（列表为空时在左栏常驻显示）；仍非“只首次显示”的严格实现。
- 旧 IMGUI 实现（MenuSkin.cs）已删除；ScriptMenuWindow 只保留原生 UI。
- 待办：自检用例按 v1.8 存储适配、原生窗口的按钮/拖动/改绑最终人工验收；
  P6 验收表；语法高亮（TMP 输入框限制）。
- 注意：开发构建与玩家构建的 capabilities 不同，切换后扫描器会要求重新信任（本次切回玩家版后开发版被拒载）。

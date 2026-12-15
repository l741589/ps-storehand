# 深空当铺 / Probably Stolen — 游戏 i18n 文本导出

导出时间：2026-12-15T22:26:30+08:00

- 游戏：Probably Stolen（Steam AppID `4348910`，buildid `27316719`，Unity `2021.3.45f2`）
- 来源目录：`D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\StreamingAssets\aa\StandaloneWindows64`
- 来源文件：`localization-assets-shared_assets_all.bundle`、`localization-locales_assets_all.bundle` 及 11 个 `localization-string-tables-*_assets_all.bundle`。
- 工具：UnityPy 1.25.4 只读解包 + XlsxWriter 3.2.9 生成表格；未修改游戏文件。

## 先打开哪个？

| 文件 | 用途 |
|---|---|
| `ProbablyStolen-i18n-中英总表.xlsx` | **推荐先看**。全部 7,374 个键合成一张表，列为分类、Key、中文、English；可筛选、全表搜索。中文缺 2 个键，显示为空并标浅黄色。 |
| `ProbablyStolen-i18n-全语言对照.xlsx` | 11 种语言的完整对照。含 `总览`、14 个分类明细表、`缺失词条`；`it / ko / ptBR` 三个占位语言列在明细表中默认隐藏，可取消隐藏。 |
| `json/<locale>.json` | 每种语言的原始导出，结构为 `tables → 表名 → Key → 原文`，缺少的键不出现，空字符串按原值保留。 |
| `manifest.json` | 导出统计、来源 bundle 文件名、大小与 SHA-256，方便对照游戏版本。 |

## 语言覆盖

基准：14 张 Shared Data 表共 **7,374** 个键。下表的“非空文本”包含该语言实际存在的词条；空字符串不计入，缺少的键也不计入。

| 代码 | 语言（游戏 Locale） | 非空文本 | 空字符串 | 表内缺少的键 | 状态 |
|---|---|---:|---:|---:|---|
| `zh` | Chinese (Simplified) (zh) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `en` | English (en) | 7,374 | 0 | 0 | 完整 |
| `de` | German (de) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `es` | Spanish (es) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `fr` | French (fr) | 7,369 | 0 | 5 | 可用，缺 5 个键 |
| `ja` | Japanese (ja) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `pl` | Polish (pl) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `ru` | Russian (ru) | 7,372 | 0 | 2 | 可用，缺 2 个键 |
| `it` | Italian (it) | 2 | 1 | 7371 | 占位（基本未完成） |
| `ko` | Korean (ko) | 2 | 1 | 7371 | 占位（基本未完成） |
| `ptBR` | Portuguese (Brazil) (ptBR) | 0 | 1 | 7373 | 占位（基本未完成） |

- **en**：7,374 个键全部有非空文本。
- **zh、de、ja、pl、ru、es**：各 7,372 条非空文本，各缺 2 个键。
- **fr**：7,369 条非空文本，缺 5 个键。
- **it、ko、ptBR**：游戏里的占位表。`it`、`ko` 各只有 2 条游戏菜单文本有内容（外加 1 条空字符串）；`ptBR` 只有 1 条空字符串。它们没有完整的本地化文本，故没有放进中英总表。

## 8 个主要可用语言中缺失的词条

以下 5 个键合计缺失 17 次（同一键在多种语言中缺失合并为一行）；占位语言的大量空白不在此列出。

| 表 | 键 | 缺失语言 | 中文 | English |
|---|---|---|---|---|
| `Interactable` | `door_agoraphobia` | zh、de、es、fr、ja、pl、ru |  | You can't leave the store due to your agoraphobia! |
| `Mechanic` | `mech_drag_insert_into_owned` | fr | 将{0}<b>放入</b>{1}的{2} | <b>Insert</b> {0} into {1}'s {2} |
| `Mechanic` | `mech_drag_give_to` | fr | 将{0}<b>交给</b>{1} | <b>Give</b> {0} to {1} |
| `Mechanic` | `mech_drag_cant_give` | fr | 无法将{0}交给{1}！ | Can't give {0} to {1}! |
| `PerkTable` | `perk_agoraphobia_desc` | zh、de、es、fr、ja、pl、ru |  | You are unable leave the Store to visit any after-hours locations. |

## 文件结构与格式说明

```
exports/game-i18n/
├─ ProbablyStolen-i18n-中英总表.xlsx
├─ ProbablyStolen-i18n-全语言对照.xlsx
├─ json/  (11 个 <locale>.json)
├─ manifest.json
└─ README.md
```

- 所有文本都是游戏字符串表的**原始值**，没有翻译、润色或删改；`{0}`、`{count}` 等 SmartFormat 占位符，`<b>` 等富文本标签，以及原文中的换行、制表符都保留。
- Excel 里为了让单元格正常显示，把换行统一为 LF（`\n`）；JSON 保留原始字符（英文有 4 条含 `\r`）。空白/浅黄色单元格仅表示该语言在此键上缺失或为空字符串，不代表原文为空。
- 导出仅覆盖 Unity Localization 的字符串表；未包含字体、贴图、代码里硬编码的文本等非 StringTable 内容。游戏更新后这些 bundle 可能变化，请以来源哈希区分版本。

## 分类表

| 表名 | 内容 | 键数 |
|---|---|---:|
| `ClientName` | 客户 / 角色名 | 192 |
| `Dialogue` | 剧情与角色对话 | 2,553 |
| `Hint` | 悬停提示 | 34 |
| `Interactable` | 交互提示 | 12 |
| `Item` | 物品名称与描述 | 1,160 |
| `MainMenu` | 主菜单 | 266 |
| `Mechanic` | 机制说明与提示 | 1,704 |
| `NetworkUpgrade` | 关系网升级 | 131 |
| `NewGame` | 开局出身与初始配置 | 78 |
| `PerkTable` | 天赋 | 113 |
| `PhoneDialogue` | 电话对话 | 82 |
| `RepPerkTable` | 声望天赋 | 141 |
| `Tutorial` | 教程 | 26 |
| `UI` | 界面文本 | 882 |

# roottree — 根 / 容器 / 标签页 / 物品完整导出

一个**不需要 agent**的命令行工具：连接游戏内的 PS Bridge Lite MCP，导出当前存档的
根 → 容器 → 标签页（tab）→ 物品完整树。

- 每个**物品实例**一行，不按 itemId 折叠；
- 每个**容器实例**的 uid、`tabs`、`content_tabs` 单独列在 `containers.tsv`；
- 树里显示容器声明的标签页（如 `材料/矿石/酿酒/农业`）、命名栏位（如 `toolbox_slot_0`、`smuggler_bay`）；
- 只依赖 Python 3.8+ 标准库，不需要 `pip install`。

## 依赖 / 前提

1. `python` 3.8+ 在 PATH 中，或用本目录的 `roottree.cmd`（会自动找 `py -3` / `python` / DSH 自带 Python）。
2. 游戏已启动；
3. MOD 管理界面里启用 **PS Bridge Lite**；
4. 已经**载入存档**（桥接 `ready=true`，主菜单不算）；
5. `PSBridgeLite` 的 MCP 端口可访问（默认 `127.0.0.1:18775`）。

工具只读，不会存档、不会移动物品。

## 用法

在线导出请显式指定 `--url`。当前脚本的自动发现仍指向旧桥。以下命令在仓库根目录执行。

```bat
tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp

tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp --out D:\dump\roottree
tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp --root inv --root doc
tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp --format tree
tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp --with-tags

```

直接运行 Python：

```bat
python tools\roottree\roottree.py --help
python tools\roottree\roottree.py --url http://127.0.0.1:18775/mcp --out .\out
```

## 输出（默认 `./roottree-out`）

| 文件 | 内容 |
|---|---|
| `tree.txt` | 完整树；每个 leaf 是一个独立物品实例（带 uid / itemId / displayName / count / owned / itemTypes）；容器节点带 uid 列表和 `tabs` |
| `items.tsv` | 每个物品实例一行：`root / container_path / item_id / uid / display_name / unit_count / owned / item_types / pane / depth / is_container / tabs` |
| `containers.tsv` | 每个容器实例一行：`path / container_id / uid / display_name / tabs / tabs_source / content_tabs / pane / depth` |
| `roots.json` | 原始 `query_items` + `get_item_details` 数据（含完整 item tags，供二次处理） |
| `meta.json` | 世界 / 存档 / 参数 / 各根件数 |
| `item_tags.tsv` | 仅 `--with-tags` 时生成；每个物品的系统标签（tag），不是标签页 |

## 离线重生成（不连游戏）

把一次导出的 `roots.json` 留着，之后可以离线重建：

```bat
tools\roottree\roottree.cmd --from-json .\roottree-out\roots.json --out .\out2
```

`--from-json` 不连 MCP，适合二次处理、换输出格式、或在桥接容量满后重建。

## 实际运行时精确导出（dev build / graphdump）

MCP 桥不暴露 `MachineryPanelRow` / `MachineryPanel`，所以“物品→tab”无法从桥接精确得到。
Storehand 的 **dev build** 里有一个只读的 `GraphDump`（玩家构建不包含）：

1. `tools\cycle.cmd -DevBuild` 部署 dev build；
2. 在 MOD 面板信任 dev 版新增的 `files` 权限（`graphdump.json` 要写文件）；
3. 载入存档；
4. 任选一种触发方式：
   - **游戏内菜单**：按 `I` 打开店伙计脚本管理器，点右下角 **“导出运行时图”**；
   - **文件触发**：写入 `Mods\Storehand\graphdump.request`（dev build 轮询，完成后写 `graphdump.request.done`）；
   - **F8 控制台**：输入 `call-static Storehand.Game.GraphConsole Run`（这是 Quantum Console 自带的 `call-static`，不是自定义命令）；
5. 生成 `Mods\Storehand\graphdump.json`，然后：

```bat
tools\roottree\roottree.cmd --url http://127.0.0.1:18775/mcp --graph-json "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Mods\Storehand\graphdump.json" --out .\exact-out
```

这个模式按真实的 `GameInventory → MachineryPanelRow → MachineryTabs → MachineryIntake` 层级输出，
每个容器实例、每个 tab、每个物品实例都逐行保留，不再有同名容器合并或 tab 归属猜测。
`items.tsv` 的 `tab_path` 会直接给出例如 `储藏 > 材料`、`machine > 模组` 的路径。

> 游戏 MOD 加载器明确禁止 MOD 自己调用/注册开发者控制台命令（扫描器的 `ConsoleAllowedMembers`
> 只放行 `LogToConsole` 等日志成员），所以这里**不能**注册一个自定义的 `graphdump` QC 命令。
> 上面的 `call-static` 是游戏/Quantum Console 已存在的命令，只是调用公开入口。

`GraphDump` 目前覆盖 `GameInventory` / `MachineryTabs`；少数**仅作为 UI 面板存在**的物品
（例如 Document Storage Plus 的 `MemoArchiveItem` 归档、`GridPixelElement` 机器面板里的
饲料分配器/屠宰机）不在 `GameInventory.childItems` 里，可能比 MCP 的统计少；
它们不是普通存储格物品，会在后续版本再补。

当前仓库示例（save 6 / 第 121 天，实际运行时导出）：

```text
test-results\roottree-graph-save6-d121\tree.txt
test-results\roottree-graph-save6-d121\items.tsv
test-results\roottree-graph-save6-d121\containers.tsv
```

也可以写 `Mods\Storehand\graphdump.request` 触发（dev build 会轮询，并向 `graphdump.request.done` 写结果）。

## 桥接容量

桥接最多保留 **4096 个操作**。一次全量导出约：

- `query_items`：12 根 × 约 31 页 ≈ 35 次；
- `get_item_details`：每件一次，当前 save 约 1671 次；
- 合计约 1700 次，**一次全量导出会占用一半以内**。

如果反复跑或之前做过很多探测，会报：

```text
Bridge operation capacity reached; finish work and restart the bridge
```

处理：**重启游戏 / 桥接**，再运行。`--from-json` 不受此限制。

## 标签页（tab）的口径

- `tabs` 来自容器物品的 `STORAGE_TAB_NAMES_STRING` 标签，例如：
  - `storage_bay_large` → `材料/矿石/酿酒/农业/...`
  - `hypertech_bay` → `机器/模组`、`养殖/净水`、`商品/能量`
  - `storage_bay_chem` → `化学/成品/原材料/废料/容器`
- `fridge` 使用已核实的静态表 `power/chill/freeze`（来源：游戏内机器 panel，不是 MCP 字段）。
- `toolbox_slot_0..N`、`smuggler_bay`、`document_memo_archive_v1` 这类**命名 inventory** 会作为 `栏位:` 出现。
- **桥接限制**：`query_items` / `get_item_details` 不返回“每个 tab 的独立 inventory 引用”，因此：
  - 容器级的 tabs 是准确的；
  - **物品属于哪个 tab** 无法从 MCP 唯一确定，工具不会伪造 `item → tab`；
  - 物品只会挂在容器的 `内部栏` 下，`pane` 列仅在有命名 inventory 时填写。

## 同名容器 / 实例限制

桥接的 `ancestorContainers` 只给容器 **itemId**，不给容器实例 uid；因此：

- 5 个 `storage_bay_large` 在 `tree.txt` 里合并成一个容器节点，`uid=[...]` 列出全部实例；
- 每个实例的准确 `tabs`、`content_tabs` 在 `containers.tsv`；
- `items.tsv` 是“每个物品一行”的完整清单，但 `container_path` 只到 itemId 级；
- 无法从现有 MCP 数据判断某件物品具体属于哪个同名容器实例。

## 桥接覆盖范围

`roottree` 默认导出 12 个桥接根：

```text
inv, back, back_counter, front, doc, showcase,
trash, trashcan, hidden, afterhours,
vending_machine, vending_fountain
```

桥接**不暴露** `faucet`、`drain`、`cassette_player`；也不提供 inventor / commissary / dumping_ground 场景的自动切换。工具只读取“当前场景”。

## 退出码 / 故障排查

| 现象 | 处理 |
|---|---|
| `无法连接 http://127.0.0.1:18775/mcp` | 游戏没开 / PS Bridge Lite 没启用；或端口变了，见下 |
| `游戏未就绪（ready=false）` | 先进存档；主菜单不算 |
| 端口不是 18775 | 读 `%LOCALAPPDATA%\PSBridgeLite\.runtime\instances\*.json` ，核对 `diagnosticUrl` 返回的实例 ID 后，将对应的 `mcpUrl` 传给 `--url` |
| 输出只有空根 | 当前场景确实为空（如打烊时的 front/hidden），或根名不在桥接覆盖范围 |
| Python 找不到 | 安装 Python 3.8+，或检查本目录 `roottree.cmd` 的 DSH 兜底路径 |

`--format` 可选：`all`（默认）、`tree`、`items`、`containers`、`json`。

# tools/Dump — 游戏程序集反编译与检索

> 开发辅助目录，不属于 MOD 运行时，也不会被 `tools/deploy.ps1` 部署。
> 除本说明、`Dump.cs` / `Probe.cs` 源码和两个编译依赖外，
> `*.txt`、`*.exe` 都是本机生成物，已由根目录 `.gitignore` 忽略。

## 1. 用途

现行 `docs/` 里的游戏 API/探测结论（如 [GAME_FACTS.md](../../docs/GAME_FACTS.md)、
[CUSTOM_UI_API.md](../../docs/CUSTOM_UI_API.md)）很多是靠这里的小工具反编译 `Assembly-CSharp.dll` 得到的
（类型、字段/方法签名、IL 调用链、TagSystem 常量、ModHook 名称等）；另一部分来自游戏实机只读探测。报告只摘录经核对的结论，不提交 dump：

- 确认某个类型是否存在，字段、属性、方法签名是什么；
- 查看指定方法的 IL，反推调用链（例如 `EmporiumEntry` 的库存成员/窗口挂接、
  `MachineHelper.GetBodyStorage` 的槽位来源）；
- 全量检索字符串与整数常量，定位 `*_TAG`、ModHook 名称等硬编码值。

## 2. 文件说明

| 文件 | 作用 | 是否入库 |
|---|---|---|
| `Dump.cs` | 反编译主程序源码（基于 DseCecil 的 IL 读取 API） | ✅ |
| `Probe.cs` | 反射冒烟测试：`Assembly.LoadFrom` 后打印程序集名、类型数、命名空间 | ✅ |
| `DseCecil.dll` | 随附的 Cecil 0.11.6，`Dump` 和 `tools/IlScan` 的 IL 读取依赖 | ✅ |
| `netstandard.dll` | 编译 `Dump.exe` 时引用的 netstandard 门面程序集 | ✅ |
| `Dump.exe` / `Probe.exe` | 本机编译产物，可由源码重建 | ❌（`*.exe`） |
| `*.txt` | 反编译输出快照：类型表、字符串表、类型结构、临时检索结果 | ❌（`*.txt`） |
| `README.md` | 本说明 | ✅ |

`*.txt` 可能包含游戏原始类型名/字符串，而且都能用下面的命令重新生成，因此不入库。
如果某个结论需要长期保留，应摘录进 `docs/` 下对应的现行文档（游戏事实→[GAME_FACTS.md](../../docs/GAME_FACTS.md)、原生 UI→[CUSTOM_UI_API.md](../../docs/CUSTOM_UI_API.md)、语言/字段→[SCRIPT_LANGUAGE.md](../../docs/SCRIPT_LANGUAGE.md)/[FIELDS_AND_I18N.md](../../docs/FIELDS_AND_I18N.md)），而不是提交整份 dump。`docs/归档/` 是冻结历史，不是结论的现行落点。

`DseCecil.dll`、`netstandard.dll` 是构建 `Dump.exe` 与 `tools/IlScan` 所需的二进制依赖，
不是生成物，必须保留；`Dump.exe` 运行时也需要 `DseCecil.dll` 与它在同一目录。

## 3. 前置条件

- Windows + .NET Framework 4.x（使用系统自带的 `csc.exe`，`Dump.exe` 目标运行时为
  `v4.0.30319`）；
- 游戏 Managed 目录：
  `<Steam>\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll`；
- `.NET SDK 3.1`（只有 `tools/IlScan` 需要）。

以下命令如无特别说明，都在本目录（`tools/Dump`）执行。

## 4. 编译

```powershell
# Dump.exe：需要同目录的 DseCecil.dll / netstandard.dll
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" `
  /nologo /target:exe /out:Dump.exe `
  /r:DseCecil.dll /r:netstandard.dll Dump.cs

# Probe.exe：只依赖 .NET Framework 自带的程序集
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" `
  /nologo /target:exe /out:Probe.exe Probe.cs
```

编译时出现的 `CS1701`（`netstandard` 2.0/2.1 匹配）警告是预期的，不影响运行。

## 5. 用法

```powershell
$asm = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll"

.\Dump.exe $asm -l                                # 全部类型名
.\Dump.exe $asm GameItem                          # 类型结构（子串/短名匹配，会连带 GameItemElement 等）
.\Dump.exe $asm -il:GameInventory.TryAcceptAll    # 单个方法的 IL（也接受 Type::Method 写法）
.\Dump.exe $asm -strings                          # 全部字符串常量
.\Dump.exe $asm -str:backpack                     # 搜字符串，定位使用它的方法
.\Dump.exe $asm -field:childItems                 # 搜字段引用
.\Dump.exe $asm -typeof:GameInventory             # 哪些字段/属性使用了该类型
.\Dump.exe $asm -refs                             # 程序集引用与运行时版本
```

`Probe.exe` 只用于快速确认程序集能否被 .NET 反射加载：

```powershell
.\Probe.exe $asm
```

> `Probe.exe` 走的是 `Assembly.LoadFrom`。在受限令牌/沙箱 shell 中，.NET Framework 可能
> 以 `loadFromRemoteSources`（HRESULT `0x80131515`）拒绝加载本地程序集；换普通
> （非沙箱）PowerShell 再试。该限制只影响 Probe，不影响 `Dump.exe`。

## 6. 重新生成快照

现有 `*.txt` 是不同时期的快照，命名并不严格对应某一条命令。常用复现方式：

```powershell
# 当前游戏版本的类型表 / 字符串表
#（与 types_new.txt、strings_new.txt 的行数一致：3101 / 18404）
.\Dump.exe $asm -l        > types_new.txt
.\Dump.exe $asm -strings  > strings_new.txt

# 按类型名导出结构（d_gameitem.txt 这类）
.\Dump.exe $asm GameItem  > d_gameitem.txt

# d_core.txt 是多个类型的合集，分节标题为：
# GameInventory / MachineryContainer / ModHook / ItemFeature /
# TagSystem / SlotMarker / GridShape / GraphNodeStorage / GameInventoryFunc
.\Dump.exe $asm GameInventory > gameinventory.txt
```

`types.txt`、`strings.txt`、`s.txt`、`sn.txt`、`br.txt`、`btypes.txt` 是游戏更新前或
临时检索留下的旧快照，只用于对照，不需要随代码更新。

## 7. 相关工具

- `tools/IlScan/`：用同一个 `DseCecil.dll` 做全程序集 IL 关键词检索，支持 `int:9999`
  搜整数常量：

  ```powershell
  dotnet build ..\IlScan\IlScan.csproj -c Release
  dotnet ..\IlScan\bin\Release\netcoreapp3.1\IlScan.dll $asm TryAcceptAll
  ```

- 反编译结论的现行归档位置：游戏基线/场景根/事件与同步性等已核对结论在 [docs/GAME_FACTS.md](../../docs/GAME_FACTS.md)，CustomUI 结构见 [docs/CUSTOM_UI_API.md](../../docs/CUSTOM_UI_API.md)；较长的旧探测原文保留在 `docs/归档/`（如 `归档/PLAN.md` §1/§4、`归档/SCRIPT_SPEC.md` 的旧容器/事件表），仅供追溯，不是现行规范。程序集哈希/版本变化后按当前源码与实机重新核对。

## 8. 注意

- 本目录只读游戏程序集，不要往游戏安装目录写文件。
- 不要把 `*.txt` 重新加入版本库；需要共享时摘录结论或提供复现命令。

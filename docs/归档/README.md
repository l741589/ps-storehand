# 文档归档（历史只读）

本目录保存 2026-12-20 整理时从 `docs/` **原样移动**的旧文档与配图，仅用于追溯历史决策、探测过程和旧版本对照。
它们不代表当前实现或现行语法；请从仓库根 [README.md](../../README.md) 的“文档导航”进入现行文档。
本次整理只对旧文档执行“读取”和“移动到归档”，没有改写其中任何正文或配图。

- 旧文档内部的相对链接按原位置书写；同目录与 `assets/` 下的目标仍一起归档，但指向 `../src/…`、`../mod/…`、`../tools/…` 的链接会因新增一层目录而失效，另有指向原 `docs/` 现行文档的链接可能落到归档旧版或已不存在的锚点。这是冻结历史的已知限制，不在旧文上修补。
- `CUSTOM_UI_API.md`（游戏 CustomUI 组件结构参考）没有移入归档：它是仍适用于游戏 1.0.1.5 的独立 API 资料，保留在现行 `docs/` 下。
- 文件内容完整性指纹（SHA-256 前 16 位，移动前计算）见 [整理报告](../DOC_CLEANUP_REPORT.md) 及验证结果；原始全量哈希记录在本地忽略的 `.tmp/doc-audit/original-sha256.txt`。

| 分组 | 归档文档 | 为什么归档 / 有效信息去向 |
|---|---|---|
| 早期方案与一次性提示 | [PLAN.md](PLAN.md)、[ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md](ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md)、[SCRIPT_SESSION_PROMPT.md](SCRIPT_SESSION_PROMPT.md) | 已完成或已被取代的实施计划/会话提示；少量游戏 API、风险线索并入 [GAME_FACTS.md](../GAME_FACTS.md)，不再作规范。 |
| 根注册表设计/探测 | [ROOT_REGISTRY_PLAN.md](ROOT_REGISTRY_PLAN.md)、[ROOT_REGISTRY_P0_PROBE.md](ROOT_REGISTRY_P0_PROBE.md)、[GAME_ENUM_MAP.md](GAME_ENUM_MAP.md)、[ROOT_TREE_SAVE6_D121.md](ROOT_TREE_SAVE6_D121.md) | v0.40 方案、点时刻样本与多次更正混写，已被统一选择器/新根名取代；有效场景、根/成员/垃圾桶/ModHelper 事实提炼进 [GAME_FACTS.md](../GAME_FACTS.md)。 |
| 事件与帧时序探测 | [OUTDOOR_EVENT_PROBE.md](OUTDOOR_EVENT_PROBE.md)、[EVENT_FRAME_PROBE.md](EVENT_FRAME_PROBE.md) | v0.40 基线已改（旧事件数/字段未实现等）；仍有效的 v0.41 事件边界、同步派发与过夜顺序并入 [GAME_FACTS.md](../GAME_FACTS.md) 和语言文档事件章节。 |
| 旧语言规范/选择器设计 | [SCRIPT_SPEC.md](SCRIPT_SPEC.md)、[SELECTOR_DESIGN.md](SELECTOR_DESIGN.md) | 现行规则与明确标记已过期的章节、迁移史混在长文里；提取并核对后的统一参考为 [SCRIPT_LANGUAGE.md](../SCRIPT_LANGUAGE.md)。旧事件表/字段/语法只作历史。 |
| Provider / 本地化 | [PROVIDER_SPEC.md](PROVIDER_SPEC.md)、[PROVIDER_I18N.md](PROVIDER_I18N.md)、[SCRIPT_LOCALIZATION.md](SCRIPT_LOCALIZATION.md)、[FIELD_I18N_AUDIT.md](FIELD_I18N_AUDIT.md)、[FIELD_I18N_TABLES.md](FIELD_I18N_TABLES.md) | 草案/改造前记录/已落地决策/生成附表混写，并含未实现扩展和旧计数；现行架构、26 字段、翻译范围与差异并入 [FIELDS_AND_I18N.md](../FIELDS_AND_I18N.md)，原始大表保留为证据。 |
| 脚本管理器设计 | [SCRIPT_MANAGER_DESIGN.md](SCRIPT_MANAGER_DESIGN.md) | v1.8 存储主体有效，但 UI/诊断/测试/回退等多处已落后代码；按当前源码重写为 [SCRIPT_MANAGER.md](../SCRIPT_MANAGER.md)。 |
| 测试计划/验收 | [DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)、[ACCEPTANCE.md](ACCEPTANCE.md) | 历史计划、旧语法门禁与旧版通过数不能作为当前验收；现行入口与 2026-12-20 实测记录为 [TESTING.md](../TESTING.md)。 |
| 原始配图 | [`assets/root-regions.png`](assets/root-regions.png)、[`assets/afterhours-regions.png`](assets/afterhours-regions.png)、[`assets/scavenge-regions.png`](assets/scavenge-regions.png) | 原 `docs/assets/` 随对应旧根容器文档归档；是当时截图的区域标注证据，不是现行根名表。 |

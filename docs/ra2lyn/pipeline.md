# 编译流水线

```mermaid
flowchart TD
    A[Lexer] --> B[Preprocessor]
    B --> C[Parser]
    C --> D[SymbolizerPass]
    D --> E[MergePass]
    E --> F[TemplateExpansionPass]
    F --> G[ValueResolutionPass]
    G --> H[NullCleanupPass]
    H --> I[AnalyzerRunner]
    I --> J[Emit]
```

## 各阶段职责

| 阶段 | 职责 |
|---|---|
| **Lexer** | 字符流 → token 流 |
| **Preprocessor** | 条件指令剔除、pragma 收集（priority / template 模式） |
| **Parser** | token 流 → AST（节、键值对、继承、模板节） |
| **SymbolizerPass** | 扫描所有 frontends，建立符号表（不合并） |
| **MergePass** | 按 `#pragma priority` 排序合并同 `(Group, Name)` 实体，保留 History 链 |
| **TemplateExpansionPass** | 评估 `where` 表达式，把模板 body 应用到匹配节；模板节自身剔除。注入的属性带上来源模板名（`PropertyModel.TemplateName`） |
| **ValueResolutionPass** | 变量替换 + `$` 占位符 + `$null` 常量求值（递归） |
| **NullCleanupPass** | 剔除值为 `$null` 的 key |
| **AnalyzerRunner** | Classification / Reference / Reachability / IniRule |
| **Emit** | 输出最终 INI |

## 为什么这样排序

- **Symbolizer 在 Merge 之前**：符号表统一登记，后续 ValueResolution / 模板 where 可直接查。
- **Template 在 ValueResolution 之前**：模板 body 里的 `$` 占位符由 ValueResolution 统一处理。
- **模板名在 Template 阶段就写死**：`TemplateExpansionPass` 注入属性时把来源模板名记进
  `PropertyModel.TemplateName`，后续 Pass（ValueResolution / NullCleanup）原样透传，不重新推导。
- **NullCleanup 在 ValueResolution 之后**：`$null` 求值结果要等所有变量替换完成后才能确定。
- **Analyzer 在最后**：跑在最终值上，引用分析 / 可达性分析基于真实值。

## 模板相关的不变量

- 模板节**不进入**最终 `context.Entities`：`TemplateExpansionPass` 应用后整体剔除。
- 模板**只应用一遍**（模板的模板不允许），因此 `TemplateExpansionPass` 的输入里不含已被展开过的模板。
- 模板注入的属性：
  - `Origin` 指向模板源文件里的位置（诊断回指模板）；
  - `TemplateName` 指向模板名（含 `$` 前缀）；
  - 在目标节里被覆盖时，被覆盖的旧值进 `History` 链。

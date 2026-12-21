# Ra2lyn 规则文件（Standard v1）

Ra2lyn 使用编译后的 **JSON 规则包（`.ra2rules.json`）** 来描述《命令与征服：尤里的复仇》及其引擎扩展（Ares、Phobos、Kratos 等）的 INI 节角色、继承链、类型/枚举、参数化键、引用图与隐式发现规则。

规则包以 **`INI Docs`（Markdown + YAML Frontmatter）** 作为单一事实来源，通过 `ra2lyn rules compile` 编译生成；运行时由 `Shimakaze.Sdk.Ra2lyn.Analyzer.Common` 基于 `System.Text.Json` Source Generator 零依赖加载。

完整的 `INI Docs` 编写与 Frontmatter 元数据规范详见 [rules-standard.md](rules-standard.md)。

---

## 1. 生成按引擎拆分的规则包（`ra2lyn rules compile`）

使用 CLI 将 `INI Docs` 仓库按引擎分别编译为 `{engine}.json`（如 `vanilla.json`、`ares.json`、`phobos.json`、`kratos.json`），及可选的 `{engine}.docs.json`：

```powershell
ra2lyn rules compile `
  --input "path\to\INI Docs" `
  --output rules `
  --docs-output rules\docs `
  --indented
```

| 选项 | 简写 | 说明 |
|---|---|---|
| `--input` | `-i` | `INI Docs` 根目录路径（须包含 `ReadMe.md`） |
| `--output` | `-o` | 输出目录，按引擎生成 `vanilla.json`、`ares.json`、`phobos.json`、`kratos.json` 等 |
| `--docs-output` | — | 可选：LSP 文档索引输出目录，按引擎生成 `{engine}.docs.json` |
| `--indented` | — | 可选：格式化缩进输出 JSON（默认紧凑输出） |

编译阶段会自动执行静态自检（诊断代码 `RUL000`～`RUL035`）：
- 校验 UTF-8 编码与 YAML 1.2 Frontmatter 语法；
- 校验 `valueType` 表达式是否符合 BNF 文法；
- 校验所有 `ref(...)` 目标是否指向有效的 `entity` / `abstract` / 跨组规范 ID，禁止引用 `global` 单例节；
- 校验所有命名类型与参数化键 `{param}` 的 `params` 绑定是否已定义；
- 校验节继承链无缺失基类、无循环继承。

存在错误级诊断时命令返回退出码 `1`，不写出产物，可直接用于 `INI Docs` 仓库的 CI 门禁。

---

## 2. 在编译中组合使用多个规则文件

规则输入是一个**集合**，可以按需传入多个引擎/自定义规则文件（引擎会自动先跨文件汇总 `defines` 蕴含表，再按顺序合并）：

### CLI

```powershell
ra2lyn build `
  --input rulesmd.ini `
  --rules rules\vanilla.json `
  --rules rules\ares.json `
  --rules rules\phobos.json `
  --defines ARES_3_0,PHOBOS_0_4_0_2 `
  --output out
```

### MSBuild（`.ra2proj`）

```xml
<ItemGroup>
  <IniRuleFile Include="rules\vanilla.json" />
  <IniRuleFile Include="rules\ares.json" />
  <IniRuleFile Include="rules\phobos.json" />
</ItemGroup>
```

多个规则文件按声明顺序依次合并，后载入的规则可增量扩展枚举或覆盖/移除前置键。

---

## 3. 特性开关（`defines` / `implies` / `when`）

规则包不假设引擎版本号遵循 SemVer，而是通过与 INI 预处理器统一的 `--defines` 机制动态启用规则：

- **默认激活**：未传入 `--defines` 时默认激活 `VANILLA`。
- **蕴含展开（`implies`）**：传入 `--defines=ARES_3_0` 时，`RuleBundleLoader` 会沿规则包内的 `defines` 蕴含表自动激活 `ARES`、`VANILLA` 及 `ARES_0_1`～`ARES_2_0`。
- **条件裁剪（`when`）**：每条类型、节、键、注册表、发现规则均支持布尔表达式（`!`、`&&`、`||`、`()`），加载时按当前激活的宏集合过滤，并在多版本覆盖键中按 `order` 选择最高优先级条目。

---

## 4. `.ra2rules.json` 顶层结构

```json
{
  "schemaVersion": 1,
  "defines": {
    "VANILLA": [],
    "ARES": ["VANILLA"],
    "ARES_0_1": ["ARES", "VANILLA"]
  },
  "types": {
    "Armor": {
      "kind": "enum",
      "values": { "none": "无甲", "light": "轻甲" },
      "dynamicFrom": [
        { "group": "rule", "section": "ArmorTypes", "from": "key", "when": "ARES_0_1" }
      ],
      "when": "VANILLA",
      "order": 0
    },
    "RGBColor": {
      "kind": "tuple",
      "separator": ",",
      "fields": [
        { "name": "R", "valueType": { "kind": "primitive", "name": "int" }, "min": 0, "max": 255 },
        { "name": "G", "valueType": { "kind": "primitive", "name": "int" }, "min": 0, "max": 255 },
        { "name": "B", "valueType": { "kind": "primitive", "name": "int" }, "min": 0, "max": 255 }
      ]
    }
  },
  "groups": {
    "rule": {
      "globals": { "General": { "role": "global", "keys": { ... } } },
      "registries": { "InfantryTypes": { "element": { "kind": "ref", "target": "InfantryType" } } },
      "enumSections": { "ArmorTypes": { "exportsEnum": { "target": "Armor", "from": "key" } } },
      "sections": {
        "InfantryType": {
          "role": "entity",
          "extends": "TechnoType",
          "registeredBy": "InfantryTypes",
          "keys": { ... },
          "patternKeys": { ... }
        }
      },
      "discover": [ ... ]
    }
  }
}
```

---

## 5. 校验模式

通过 `IniValidationMode`（或 `--validation-mode`）控制：
- `Loose`（默认）：布尔值接受 `T/t/Y/y/1` 或 `F/f/N/n/0` 开头；百分比接受任意数字开头；未知类型放行。
- `Strict`：布尔值只接受 `true/false`、`yes/no` 或 `1/0`；百分比必须在 `0`～`100`（可带 `%`）；未知类型报错。

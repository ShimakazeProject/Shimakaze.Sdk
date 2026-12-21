# Ra2lyn INI Docs & Rules 规范（Standard v1）

本文档定义 `INI Docs` 仓库的目录结构、Markdown Frontmatter 元数据规范、类型系统、特性开关（`define` / `when`）以及面向 `Ra2lyn` 规则生成器的编译契约。

`INI Docs` 是**单一事实来源（Single Source of Truth, Docs-as-Rules）**：
- **人类可读**：全仓库 100% 为 Markdown 文件，每个目录以 `ReadMe.md` 作为 Git 渲染文档；
- **机器可读**：所有规则元数据统一写入 YAML Frontmatter（YAML 1.2 Core Schema），由规则生成器编译为 `.ra2rules.json`（供 `Ra2lyn.Analyzer.Common` 零依赖加载）与 `.ra2docs.json`（供 `Ra2lyn.Lsp` 文档提示）。

---

## 1. 目录结构与约定优于配置

仓库按「引擎 → 层（可选）→ 节/类型 → 键文档」组织，不引入任何独立 `.yaml` 配置文件，目录级元数据全部写在对应目录的 `ReadMe.md` Frontmatter 中：

```text
INI Docs/
├── standard.md                         # 本规范文档
├── ReadMe.md                           # 仓库总览（kind: workspace）
├── vanilla/
│   ├── ReadMe.md                       # 基础层清单（kind: layer, define: VANILLA）
│   ├── Types/                          # 枚举、复合元组、标量别名、外部资源类型
│   │   ├── ReadMe.md
│   │   ├── Armor.md
│   │   ├── RGBColor.md
│   │   └── SHPFile.md
│   ├── General/
│   │   ├── ReadMe.md                   # kind: section, role: global
│   │   └── ParachuteMaxFallRate.rule.md
│   ├── TechnoTypes/
│   │   ├── ReadMe.md                   # kind: section, role: abstract
│   │   ├── Strength.rule.md
│   │   └── Weapon{i}.rule.md
│   └── InfantryTypes/
│       ├── ReadMe.md                   # kind: section, role: entity
│       └── NotHuman.rule.md
├── ares/
│   ├── ReadMe.md                       # 引擎清单（kind: engine）
│   ├── 0.1/
│   │   ├── ReadMe.md                   # 层清单（kind: layer, define: ARES_0_1）
│   │   ├── Types/Armor.md              # 增量扩展（action: extend）
│   │   └── Warheads/Versus.{armor}.rule.md
│   └── 3.0/
│       └── ReadMe.md
├── phobos/
│   ├── ReadMe.md                       # kind: engine
│   └── 0.4.0.2/
│       └── ReadMe.md
└── kratos/
    ├── ReadMe.md                       # kind: engine
    └── 0.2.3/
        └── ReadMe.md
```

### 路径自动推断规则（Convention over Configuration）

生成器按文件路径自动推断以下默认值，文档 Frontmatter 中**无需重复书写**（仅在需要覆写时显式声明）：

1. **引擎与层**：从根目录起定位所属 `engine` 与 `layer`，自动继承该层的 `define` 作为默认 `when` 条件。
2. **所属节（`section`）**：键文档所在父目录名映射为对应节定义（见第 4 节规范映射表）。
3. **规则组（`group`）**：键文件名 `{Key}.{group}.md` 最后一个 `.md` 前的后缀即为 `group`（如 `rule`、`art`、`ai`、`sound`、`eva`）。
4. **键名（`key`）**：键文件名去掉 `.{group}.md` 即为键名；若键名含文件系统非法字符，可在 Frontmatter 用 `key:` 显式指定。
5. **类型名（`name`）**：`Types/{Name}.md` 去掉 `.md` 即为类型名。

---

## 2. 特性开关与版本分层（Define / Implies / When）

**本规范不假定版本号遵循 SemVer**（如 Ares 的 `0.a`~`0.e`、Phobos 的 `0.4.0.2`、自定义扩展标签等均视为不透明字符串）。引擎与特性的启用完全通过 **`define` + `implies` + `when`** 机制控制，与 `Ra2lyn` 预处理器的 `--defines` 和布尔条件表达式（`!`、`&&`、`||`、`()`）保持一致。

### 2.1 仓库入口（`ReadMe.md`）

```markdown
---
schemaVersion: 1
kind: workspace
engines:
  - vanilla
  - ares
  - phobos
  - kratos
---
```

### 2.2 引擎清单（`{engine}/ReadMe.md`）

声明该引擎的总宏（`define`）、前置依赖（`requires`），以及**显式有序的层列表（`layers`）**。列表顺序即为合并优先级与默认蕴含顺序（启用靠后的层时，自动 `implies` 前面所有层的 `define` 与引擎总宏）：

```markdown
---
schemaVersion: 1
kind: engine
id: ares
define: ARES
requires: [VANILLA]
layers:
  - { path: "0.1", define: ARES_0_1 }
  - { path: "0.2", define: ARES_0_2 }
  - { path: "0.3", define: ARES_0_3 }
  - { path: "0.4", define: ARES_0_4 }
  - { path: "0.5", define: ARES_0_5 }
  - { path: "0.6", define: ARES_0_6 }
  - { path: "0.7", define: ARES_0_7 }
  - { path: "0.8", define: ARES_0_8 }
  - { path: "0.9", define: ARES_0_9 }
  - { path: "0.a", define: ARES_0_A }
  - { path: "0.b", define: ARES_0_B }
  - { path: "0.c", define: ARES_0_C }
  - { path: "0.d", define: ARES_0_D }
  - { path: "0.e", define: ARES_0_E }
  - { path: "2.0", define: ARES_2_0 }
  - { path: "3.0", define: ARES_3_0 }
---
```

### 2.3 层清单（`{engine}/{layer}/ReadMe.md` 或 `vanilla/ReadMe.md`）

```markdown
---
schemaVersion: 1
kind: layer
id: vanilla
define: VANILLA
# 可选：额外蕴含的 define 或独立功能宏
implies: []
# 可选：本层额外声明的跨节注册表/枚举节/隐式发现规则
---
```

### 2.4 条件生效（`when`）

任意节、键、枚举值、发现规则均可声明 `when` 布尔表达式：
- 默认值：所在层的 `define`（无需手动填写）；
- 显式写法示例：`when: ARES_3_0 && PHOBOS_0_4`、`when: ARES || PHOBOS`。

---

## 3. 节定义规范（`{Section}/ReadMe.md`）

为彻底区分**全局唯一节**（如 `[General]`）、**注册表节**（如 `[InfantryTypes]`）与**可实例化实体**（如 `[E1]`），每个节目录的 `ReadMe.md` 必须声明 `kind: section` 与互斥的 `role`：

| `role` | 语义 | INI 节名 | 是否全局入口 | 能否被 `ref(...)` | 必填/常用字段 |
|---|---|---|---|---|---|
| `global` | 全局单例节 | 固定字面名（`section`） | 是 | 否 | `section`, `groups` |
| `entity` | 可实例化实体类型 | 任意自定义名（如 `[E1]`） | 否 | **是**（按 `id`） | `id`, `extends?`, `registeredBy?`, `groups` |
| `abstract` | 抽象基类 | 无（不可直接实例化） | 否 | **是**（多态匹配子类） | `id`, `extends?`, `groups`, `discover?` |
| `registry` | 独立注册表节 | 固定字面名（`section`） | 是 | 否 | `section`, `element`, `groups` |
| `enumSection` | 枚举节 | 固定字面名（`section`） | 是 | 否 | `section`, `keyType`, `valueType`, `exportsEnum?`, `groups` |

> **语法糖 `registeredBy`**：在 `role: entity` 的节定义上填写 `registeredBy: InfantryTypes`，生成器会自动在对应 `group` 登记一个 `role: registry`、字面名为 `[InfantryTypes]`、元素为 `ref(InfantryType)` 的注册表规则，避免重复声明。

### 3.1 `INI Docs` 规范节映射表（权威对照）

全仓库所有 `ref(...)` 与 `extends` 统一使用下表中的规范 `id`（实体/抽象类统一单数，全局节/注册表保持原版 INI 字面名）：

#### 抽象基类（`role: abstract`）
| 目录名 | `id` | `extends` | `groups` | 说明 |
|---|---|---|---|---|
| `AbstractTypes` | `AbstractType` | — | `[rule]` | 最顶层抽象对象 |
| `ObjectTypes` | `ObjectType` | `AbstractType` | `[rule, art]` | 场景物体基类 |
| `TechnoTypes` | `TechnoType` | `ObjectType` | `[rule, art]` | 单位与建筑基类；含隐式发现 `Image` → `ref(art.TechnoType)`（默认 `@self.name`） |

#### 可实例化实体（`role: entity`）
| 目录名 | `id` | `extends` | `registeredBy` | `groups` |
|---|---|---|---|---|
| `InfantryTypes` | `InfantryType` | `TechnoType` | `InfantryTypes` | `[rule, art]` |
| `VehicleTypes` | `VehicleType` | `TechnoType` | `VehicleTypes` | `[rule, art]` |
| `AircraftTypes` | `AircraftType` | `TechnoType` | `AircraftTypes` | `[rule, art]` |
| `BuildingTypes` | `BuildingType` | `TechnoType` | `BuildingTypes` | `[rule, art]` |
| `Animations` | `Animation` | `ObjectType` | `Animations` | `[rule, art]` |
| `OverlayTypes` | `OverlayType` | `ObjectType` | `OverlayTypes` | `[rule, art]` |
| `TerrainTypes` | `TerrainType` | `ObjectType` | `TerrainTypes` | `[rule, art]` |
| `SmudgeTypes` | `SmudgeType` | `ObjectType` | `SmudgeTypes` | `[rule]` |
| `VoxelAnims` | `VoxelAnim` | `ObjectType` | `VoxelAnims` | `[rule, art]` |
| `Particles` | `Particle` | `ObjectType` | `Particles` | `[rule, art]` |
| `ParticleSystems` | `ParticleSystem` | `ObjectType` | `ParticleSystems` | `[rule]` |
| `Weapons` | `Weapon` | `AbstractType` | *(无，靠引用发现)* | `[rule]` |
| `Warheads` | `Warhead` | `AbstractType` | `Warheads` | `[rule]` |
| `Projectile` | `Projectile` | `AbstractType` | *(无，靠引用发现)* | `[rule, art]` |
| `SuperWeaponTypes` | `SuperWeaponType` | `AbstractType` | `SuperWeaponTypes` | `[rule]` |
| `Houses` | `House` | `AbstractType` | `Countries` | `[rule]` |
| `Tiberiums` | `Tiberium` | `AbstractType` | `Tiberiums` | `[rule]` |

#### 全局单例节（`role: global`）
| 目录名 | `section` | `groups` |
|---|---|---|
| `General` | `General` | `[rule]` |
| `AudioVisual` | `AudioVisual` | `[rule]` |
| `CombatDamage` | `CombatDamage` | `[rule]` |
| `AI` | `AI` | `[rule]` |
| `CrateRules` | `CrateRules` | `[rule]` |
| `ElevationModel` | `ElevationModel` | `[rule]` |
| `IQ` | `IQ` | `[rule]` |
| `Maximums` | `Maximums` | `[rule]` |
| `MultiplayerDialogSettings` | `MultiplayerDialogSettings` | `[rule]` |
| `Radiation` | `Radiation` | `[rule]` |

#### 跨组目标引用约定（即使暂无对应目录也统一使用以下规范 ID）
- `sound.Sound`：对应 `soundmd.ini` 中的音效条目（替代旧 `[Sound]` / `[SoundList]`）
- `eva.EvaEvent`：对应 `evamd.ini` 中的语音事件（替代旧 `[EVA]`）
- `Side`：对应 `[Sides]` 枚举节导出的动态枚举（替代旧 `[Sides]`）

---

## 4. 类型与枚举规范（`Types/*.md`）

原 `Enums/` 统一演进为 `Types/`，支持 4 种 `kind`：

### 4.1 枚举（`kind: enum`）
```markdown
---
kind: enum
values:
  none: 无甲
  flak: 防空甲
  plate: 板甲
  light: 轻甲
  medium: 中甲
  heavy: 重甲
  wood: 木甲
  steel: 钢甲
  concrete: 混凝土
  special_1: 特殊护甲 1
  special_2: 特殊护甲 2
---

护甲类型。
```

**动态枚举扩展**（如 Ares 0.1 中 `ares/0.1/Types/Armor.md`）：
```markdown
---
kind: enum
action: extend
dynamicFrom:
  group: rule
  section: ArmorTypes
  from: key
---

Ares 0.1 起支持通过 `[ArmorTypes]` 节动态扩展护甲类型。
```

### 4.2 复合元组（`kind: tuple`）
```markdown
---
kind: tuple
separator: ","
fields:
  - { name: R, valueType: int, min: 0, max: 255 }
  - { name: G, valueType: int, min: 0, max: 255 }
  - { name: B, valueType: int, min: 0, max: 255 }
---

RGB 颜色值，格式为 `R,G,B`（0~255）。
```

### 4.3 标量别名（`kind: scalar`）
```markdown
---
kind: scalar
base: int
min: 0
---
```

### 4.4 外部资源类型（`kind: external`）
```markdown
---
kind: external
extensions: [".shp"]
---

SHP 图像文件名（不含扩展名）。
```

### 标准内置类型清单（`vanilla/Types/`）
- 枚举：`Armor`、`BuildCat`、`DetailLevel`、`Foundation`、`InfDeath`（合并原 `InfDeathType`）、`Land`、`Layer`、`NamedColor`（合并原 `ColorType`，并绑定 `[Colors]`）、`ParticleBehavesLike`、`SuperWeaponAction`、`Side`（绑定 `[Sides]`）
- 复合元组：`RGBColor`、`HSVColor`、`Coord2D`、`Coord3D`
- 外部资源：`SHPFile`、`PALFile`、`VXLFile`、`CSFKey`、`WAVFile`

---

## 5. 键文档 Frontmatter 规范（`{Key}.{group}.md`）

### 5.1 `valueType` 类型表达式语法

`valueType` 是**纯字符串表达式**（禁止使用会触发 YAML 数组解析的 `[...]` 语法），由 6 种构造块组成：

```ebnf
TypeExpr   := Atom ( "|" Atom )*
Atom       := "list" "<" TypeExpr ">"
            | "ref" "(" GroupAndId ")"
            | "literal" "(" LiteralText ")"
            | Ident
GroupAndId := Ident ( "." Ident )?
```

| 构造块 | 示例 | 含义 |
|---|---|---|
| 内置原语 | `boolean`、`int`、`float`、`percent`、`string` | 5 种基础值类型 |
| 自定义类型 | `Armor`、`RGBColor`、`SHPFile`、`CSFKey` | 引用 `Types/*.md` 定义 |
| 实体引用 | `ref(Warhead)`、`ref(TechnoType)`、`ref(art.Animation)`、`ref(sound.Sound)` | 指向 `entity` / `abstract` 节，自动参与引用图与发现 |
| 列表 | `list<int>`、`list<ref(BuildingType)>`、`list<RGBColor>` | 列表（默认 `,` 分隔） |
| 哨兵字面量 | `literal(none)`、`literal(<none>)`、`literal(-1)` | 特殊字面值（大小写不敏感） |
| 联合类型 | `ref(Weapon) \| literal(none)`、`RGBColor \| NamedColor` | 满足任一分支即可 |

### 5.2 键 Frontmatter 完整字段表

| 字段 | 必填 | 默认值 | 说明 |
|---|---|---|---|
| `valueType` | 是（`remove`/`deprecate` 可省） | — | 类型表达式（见 5.1） |
| `key` | 否 | 文件名去 `.{group}.md` | 显式覆写键名 |
| `section` | 否 | 父目录映射的节 ID | 显式覆写所属节 |
| `group` | 否 | 文件名后缀（`rule`/`art` 等） | 显式覆写所属规则组 |
| `action` | 否 | `add` | 合并动作：`add` \| `extend` \| `override` \| `deprecate` \| `remove` |
| `when` | 否 | 所在层的 `define` | 生效条件表达式 |
| `params` | 否 | — | 参数化键占位符绑定（见 5.3） |
| `separator` | 否 | `,` | `list<T>` 分隔符 |
| `min` / `max` | 否 | — | 数值上下界 |
| `minItems` / `maxItems` | 否 | — | 列表元素数量上下界 |
| `pattern` | 否 | — | 正则约束 |
| `default` | 否 | — | 默认值 |
| `allowEmpty` | 否 | `false` | 是否允许空值 `Key=` |
| `replacedBy` | 否 | — | 废弃时的替代键名 |
| `docsUrl` | 否 | — | 官方文档外链 |

> 注意：旧规范中的 `type: <Section>` 与 `references: [...]` 字段**不再使用**——所属节由目录自动推断，跨层覆盖统一使用 `action: override`（或 `extend`）。

### 5.3 参数化键（Pattern Keys）

键名中使用 `{param}` 占位符，并在 `params` 中绑定参数类型或上下界：

```markdown
---
valueType: ref(Weapon) | literal(none)
params:
  i:
    valueType: int
    min: 1
    maxKey: WeaponCount
---

多武器单位的第 `i` 号武器。
```

```markdown
---
valueType: percent
params:
  armor:
    valueType: Armor
docsUrl: http://ares-developers.github.io/Ares-docs/new/additionalarmortypesandverses.html
---

指定弹头对某护甲的伤害百分比。
```

---

## 6. 旧文档迁移映射规则

将旧版 `INI Docs` 迁移到本规范时遵循以下规则：

1. **移除冗余字段**：删除 Frontmatter 中的 `type: <Section>`（已由目录推断）。
2. **转换 `references`**: 若原文件存在 `references: [...]`（表示在原版/前版本基础上修改或重新启用），改为 `action: override`（若仅在同引擎更高版本补充说明/放宽类型则按语义选 `override` 或 `extend`）。
3. **规范化 `valueType`**：
   - `Array<X>` → `list<X>`（递归转换内部 `X`）
   - `[Warheads]` / `[WarheadTypes]` → `ref(Warhead)`
   - `[Weapons]` / `[WeaponTypes]` → `ref(Weapon)`
   - `[Animations]` / `AnimationTypes` / `'[Animations]'` → `ref(Animation)`
   - `[BuildingTypes]` → `ref(BuildingType)`
   - `[InfantryTypes]` → `ref(InfantryType)`
   - `[VehicleTypes]` → `ref(VehicleType)`
   - `[AircraftTypes]` → `ref(AircraftType)`
   - `[TechnoTypes]` → `ref(TechnoType)`
   - `[ObjectTypes]` → `ref(ObjectType)`
   - `[OverlayTypes]` → `ref(OverlayType)`
   - `[SmudgeTypes]` → `ref(SmudgeType)`
   - `[VoxelAnims]` → `ref(VoxelAnim)`
   - `[Particles]` / `[ParticleTypes]` → `ref(Particle)`
   - `[ParticleSystems]` / `'[ParticleSystems]'` → `ref(ParticleSystem)`
   - `[Projectile]` → `ref(Projectile)`
   - `[SuperWeaponTypes]` → `ref(SuperWeaponType)`
   - `[Houses]` / `[HouseTypes]` → `ref(House)`
   - `[Sound]` / `[SoundList]` → `ref(sound.Sound)`
   - `[EVA]` → `ref(eva.EvaEvent)`
   - `[Sides]` → `Side`
   - `RGB` → `RGBColor`
   - `ColorType` → `NamedColor`
   - `InfDeathType` → `InfDeath`
4. **合并重复类型与示例动态键**：
   - `vanilla/Enums/` 迁移为 `vanilla/Types/`，删除重复的 `ColorType.md` 与 `InfDeathType.md`（内容并入 `NamedColor.md` 与 `InfDeath.md`），修正 `RGBColor.md` 为 `kind: tuple`，补全 `SHPFile.md`、`PALFile.md`、`VXLFile.md`、`CSFKey.md`、`WAVFile.md`、`HSVColor.md`、`Coord2D.md`、`Coord3D.md`、`Side.md`。
   - 将 `ares/0.1/Warheads/` 中的示例护甲键 `Versus.magic.rule.md`、`Versus.clingfilm.PassiveAcquire.rule.md`、`Versus.magic.ForceFire.rule.md`、`Versus.steel.Retaliate.rule.md` 规范化为参数化键 `Versus.{armor}.rule.md`、`Versus.{armor}.PassiveAcquire.rule.md`、`Versus.{armor}.ForceFire.rule.md`、`Versus.{armor}.Retaliate.rule.md`。
   - 将 `ConvertN.*` / `Insignia.WeaponN.*` / `PrerequisiteX` 等占位键规范化为 `{n}` / `{x}` 参数化键并补充 `params`。
5. **提取外链**：正文末尾单独成行的官方链接（如 `[Key - Ares Docs](http://...)`）可保留在正文，同时提取到 Frontmatter 的 `docsUrl:` 中便于工具索引。

---

## 7. 编译产物概览（`.ra2rules.json`）

规则生成器对 `INI Docs` 执行静态自检（校验 `ref(...)` 目标合法、无循环继承、`params` 绑定合法、无未声明 `action` 的跨层冲突）后，输出：
- **`.ra2rules.json`**：包含 `schemaVersion`、`defines`（`implies` 映射表）、`types`、`enums`、`groups`（每组含 `globals`、`registries`、`enumSections`、`sections`、`discover`），其中每条规则均附带编译后的结构化 `valueType` AST、`when` 条件与合并优先级 `order`。
- **`.ra2docs.json`**（可选）：提取 Markdown 正文摘要、完整内容、枚举值说明与 `docsUrl`，供 `Ra2lyn.Lsp` 使用。

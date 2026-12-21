# Shimakaze.Sdk 参考

Shimakaze.Sdk 是一个面向 RA2/YR 模组构建的 MSBuild SDK。项目不产出程序集，只负责把 INI / CSF 源文件编译成最终游戏资源，并把这些产物复制到输出目录。

## 使用方式

推荐用 `.ra2proj` 扩展名（与 RA2/YR 模组语义对应），但任意扩展名（`.csproj` / `.proj` 等）都可以加载同一套 props/targets，行为与扩展名无关：

```xml
<Project Sdk="Shimakaze.Sdk">

  <!-- 项目体：声明属性、Item、自定义 Target -->

</Project>
```

NuGet 包名：`Shimakaze.Sdk`。

---

## 可用属性

### 核心属性（Sdk.props）

| 属性 | 默认值 | 说明 |
|---|---|---|
| `OutputPath` | `$(MSBuildProjectDirectory)\bin\` | 最终输出目录，编译产物与 `CopyToOutputDirectory` 项都落到这里 |
| `CopyVanillaGame` | `false` | 是否把原版游戏文件复制到输出目录（见 Game 模块） |

> `TargetFramework` 仅用于 NuGet 还原，纯打包项目一般不需要设置。

### Ra2lyn 模块（Sdk/Ra2lyn/Shimakaze.Sdk.Ra2lyn.props）

| 属性 | 默认值 | 说明 |
|---|---|---|
| `IniCompile` | `true` | 是否在构建时编译 INI 源文件 |
| `IniEnableTreeShaking` | `false` | 编译时是否启用 TreeShaking（丢弃不可达实体） |
| `IniValidationMode` | `Loose` | 规则分析的校验模式，可选 `Loose` / `Strict` 等 |
| `IniOutputDirectory` | `$(OutputPath)` | INI 编译输出目录，延迟求值（依赖用户最终的 `OutputPath`） |
| `UseDefaultInclude` | `true` | 是否按扩展名自动收集 INI 输入文件 |

#### Item：`IniCompile`

INI 源文件，带 `Group` 元数据指定编译组。默认按扩展名自动收集（`UseDefaultInclude=true` 时）：

| 扩展名 | Group |
|---|---|
| `*.ai` | `ai` |
| `*.art` | `art` |
| `*.eva` | `eva` |
| `*.rule` | `rule` |
| `*.sound` | `sound` |
| `*.theme` | `theme` |
| `*.ui` | `ui` |

#### Item：`IniTarget`

组名 → 输出文件名映射。默认映射：

| Include（组名） | TargetName（输出文件名） |
|---|---|
| `ai` | `aimd.ini` |
| `art` | `artmd.ini` |
| `eva` | `evamd.ini` |
| `rule` | `rulesmd.ini` |
| `sound` | `soundmd.ini` |
| `theme` | `thememd.ini` |
| `ui` | `uimd.ini` |

未列出的组回退到 `{组名}.ini`。使用方可追加或 Remove 覆盖：

```xml
<ItemGroup>
  <IniTarget Include="rule" TargetName="myrules.ini" />
</ItemGroup>
```

#### Item：`IniRuleFile`

规则 XML 文件，多个按声明顺序合并。需在项目体里自行添加：

```xml
<ItemGroup>
  <IniRuleFile Include="rules\*.xml" />
</ItemGroup>
```

### Csf 模块（Sdk/Csf/Shimakaze.Sdk.Csf.props）

| 属性 | 默认值 | 说明 |
|---|---|---|
| `CsfCompile` | `true` | 是否在构建时编译 CSF 源文件 |
| `ImportDefaultCsfItems` | `true` | 是否按扩展名自动收集 Csf 输入文件 |
| `OutputCsfFileName` | `ra2md.csf` | 最终合并输出的 CSF 文件名 |
| `OutputCsfFormat` | `Csf` | 最终输出格式，可选 `Csf` / `Yaml` / `Xml` / `JsonV1` / `JsonV2` |
| `CsfOutputPath` | `$(OutputPath)` | CSF 最终输出目录 |
| `CsfIntermediateOutputPath` | `$(IntermediateOutputPath)csf\` | CSF 编译中间产物目录 |

#### Item：`CsfResource`

CSF 源文件，带 `Format` 元数据。默认按扩展名自动收集：

| 扩展名 | Format |
|---|---|
| `*.csf` | `Csf` |
| `*.yaml` / `*.yml` | `Yaml` |
| `*.xml` | `Xml` |
| `*.v1.json` | `JsonV1` |
| `*.v2.json` / `*.json` | `JsonV2` |

#### Item：`CsfResourceDestination`

CSF 合并目标，默认包含 `$(OutputCsfFileName)`。

### Game 模块（Sdk/Game/CopyVanillaGame.targets）

| 属性 | 默认值 | 说明 |
|---|---|---|
| `VanillaGamePath` | （空） | 原版游戏目录。不设置时从注册表 `Westwood\Yuri's Revenge\installpath` 解析 |
| `VanillaGamePathDefault` | （空） | 注册表不可用时的回退目录 |

#### Item：`VanillaGameAsset`

原版游戏文件。`CopyVanillaGame=true` 时自动收集 `$(VanillaGamePath)\**\*` 并汇入 `None`，以 `PreserveNewest` 复制到输出目录。

---

## 可用 Target

| Target | 触发时机 | 说明 |
|---|---|---|
| `IniCompile` | `BeforeTargets="CoreCompile"` | 编译 `@(IniCompile)` 源文件，按 Group 分组，按 `@(IniTarget)` 映射输出到 `$(IniOutputDirectory)` |
| `CsfBuild` | `BeforeTargets="CoreCompile"` | 编译 `@(CsfResource)` 到中间目录 |
| `CsfMerge` | `AfterTargets="CsfBuild"` | 把中间产物合并为 `@(CsfResourceDestination)` 指定的 CSF 文件 |
| `Ra2lynResolveVanillaGamePath` | `BeforeTargets="AssignTargetPaths"` | 从注册表或 `$(VanillaGamePath)` 解析原版游戏路径，门控于 `$(CopyVanillaGame) == 'true'` |
| `Ra2lynCollectVanillaGame` | `BeforeTargets="AssignTargetPaths"` | 把 `@(VanillaGameAsset)` 汇入 `None`，触发 `CopyToOutputDirectory` |

> 这些 Target 通常由构建管线自动触发，用户一般无需手动调用。

---

## 典型示例

```xml
<Project Sdk="Shimakaze.Sdk">

  <!-- 输出到 mod\bin -->
  <OutputPath>mod\bin\</OutputPath>

  <!-- 启用原版游戏复制 -->
  <CopyVanillaGame>true</CopyVanillaGame>

  <!-- 自定义 CSF 输出 -->
  <OutputCsfFileName>my-mod.csf</OutputCsfFileName>

  <!-- 添加规则文件 -->
  <ItemGroup>
    <Ra2lynRuleFile Include="rules\*.xml" />
  </ItemGroup>

</Project>
```

构建命令：

```bash
dotnet build my-mod.ra2proj
```

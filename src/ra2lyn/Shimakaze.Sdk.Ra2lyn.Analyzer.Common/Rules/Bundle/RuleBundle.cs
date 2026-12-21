namespace Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

/// <summary>
/// 编译后的规则包根模型（对应 <c>.ra2rules.json</c>）。
/// </summary>
public sealed class RuleBundle
{
    /// <summary>
    /// 规范版本号（当前为 <c>1</c>）。
    /// </summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>
    /// 特性宏蕴含表：启用某个 define 时自动激活的前置 define 列表。
    /// </summary>
    public Dictionary<string, List<string>> Defines { get; init; } = [];

    /// <summary>
    /// 全局类型与枚举定义（<c>Types/*.md</c>）。
    /// </summary>
    public Dictionary<string, RuleTypeEntry> Types { get; init; } = [];

    /// <summary>
    /// 按规则组（<c>rule</c>、<c>art</c> 等）组织的规则集合。
    /// </summary>
    public Dictionary<string, RuleGroupBundle> Groups { get; init; } = [];
}

/// <summary>
/// 类型或枚举定义条目。
/// </summary>
public sealed class RuleTypeEntry
{
    /// <summary>
    /// 类型种类：<c>enum</c>、<c>tuple</c>、<c>scalar</c> 或 <c>external</c>。
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// 标量别名的基础类型名（用于 <c>scalar</c>）。
    /// </summary>
    public string? Base { get; set; }

    /// <summary>
    /// 复合元组分隔符（用于 <c>tuple</c>）。
    /// </summary>
    public string? Separator { get; set; }

    /// <summary>
    /// 数值下界（用于 <c>scalar</c>）。
    /// </summary>
    public double? Min { get; set; }

    /// <summary>
    /// 数值上界（用于 <c>scalar</c>）。
    /// </summary>
    public double? Max { get; set; }

    /// <summary>
    /// 外部资源允许的扩展名列表（用于 <c>external</c>）。
    /// </summary>
    public List<string>? Extensions { get; set; }

    /// <summary>
    /// 静态枚举取值及说明（用于 <c>enum</c>）。
    /// </summary>
    public Dictionary<string, string>? Values { get; set; }

    /// <summary>
    /// 动态枚举来源列表（用于由 INI 节动态扩充的 <c>enum</c>）。
    /// </summary>
    public List<DynamicEnumSource>? DynamicFrom { get; set; }

    /// <summary>
    /// 复合元组字段列表（用于 <c>tuple</c>）。
    /// </summary>
    public List<RuleTupleField>? Fields { get; set; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; set; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; set; }
}

/// <summary>
/// 动态枚举的 INI 节来源声明。
/// </summary>
public sealed class DynamicEnumSource
{
    /// <summary>
    /// 来源规则组名。
    /// </summary>
    public required string Group { get; init; }

    /// <summary>
    /// 来源字面节名。
    /// </summary>
    public required string Section { get; init; }

    /// <summary>
    /// 从键（<c>key</c>）或值（<c>value</c>）提取枚举成员。
    /// </summary>
    public required string From { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }
}

/// <summary>
/// 复合元组中的字段定义。
/// </summary>
public sealed class RuleTupleField
{
    /// <summary>
    /// 字段名。
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// 字段值类型。
    /// </summary>
    public required ValueTypeNode ValueType { get; init; }

    /// <summary>
    /// 数值下界。
    /// </summary>
    public double? Min { get; init; }

    /// <summary>
    /// 数值上界。
    /// </summary>
    public double? Max { get; init; }
}

/// <summary>
/// 单个规则组（如 <c>rule</c>、<c>art</c>）的编译规则集合。
/// </summary>
public sealed class RuleGroupBundle
{
    /// <summary>
    /// 全局单例节集合（键为固定字面节名）。
    /// </summary>
    public Dictionary<string, RuleSectionEntry> Globals { get; init; } = [];

    /// <summary>
    /// 注册表节集合（键为固定字面节名）。
    /// </summary>
    public Dictionary<string, RuleRegistryEntry> Registries { get; init; } = [];

    /// <summary>
    /// 枚举节集合（键为固定字面节名）。
    /// </summary>
    public Dictionary<string, RuleEnumSectionEntry> EnumSections { get; init; } = [];

    /// <summary>
    /// 抽象与可实例化节类型集合（键为规范实体类型 ID）。
    /// </summary>
    public Dictionary<string, RuleSectionEntry> Sections { get; init; } = [];

    /// <summary>
    /// 组级隐式发现规则集合。
    /// </summary>
    public List<RuleDiscoverEntry> Discover { get; init; } = [];
}

/// <summary>
/// 注册表节规则。
/// </summary>
public sealed class RuleRegistryEntry
{
    /// <summary>
    /// 登记的元素引用类型。
    /// </summary>
    public required ValueTypeNode Element { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; init; }
}

/// <summary>
/// 枚举节规则。
/// </summary>
public sealed class RuleEnumSectionEntry
{
    /// <summary>
    /// 键类型。
    /// </summary>
    public ValueTypeNode? KeyType { get; init; }

    /// <summary>
    /// 值类型。
    /// </summary>
    public ValueTypeNode? ValueType { get; init; }

    /// <summary>
    /// 将本节成员导出到目标动态枚举的规则。
    /// </summary>
    public EnumExportRule? ExportsEnum { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; init; }
}

/// <summary>
/// 枚举节导出规则。
/// </summary>
public sealed class EnumExportRule
{
    /// <summary>
    /// 目标枚举名。
    /// </summary>
    public required string Target { get; init; }

    /// <summary>
    /// 导出源（<c>key</c> 或 <c>value</c>）。
    /// </summary>
    public required string From { get; init; }
}

/// <summary>
/// 隐式发现规则。
/// </summary>
public sealed class RuleDiscoverEntry
{
    /// <summary>
    /// 来源实体类型 ID；为 <see langword="null"/> 表示不限制。
    /// </summary>
    public string? From { get; init; }

    /// <summary>
    /// 承载目标节名的键名。
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// 键缺省时的默认值（如 <c>@self.name</c>）。
    /// </summary>
    public string? DefaultValue { get; init; }

    /// <summary>
    /// 目标实体引用类型。
    /// </summary>
    public required ValueTypeNode Target { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; init; }
}

/// <summary>
/// 节定义条目（用于 <c>global</c>、<c>entity</c> 与 <c>abstract</c>）。
/// </summary>
public sealed class RuleSectionEntry
{
    /// <summary>
    /// 节角色：<c>global</c>、<c>entity</c> 或 <c>abstract</c>。
    /// </summary>
    public required string Role { get; init; }

    /// <summary>
    /// 父类型 ID（用于继承）。
    /// </summary>
    public string? Extends { get; set; }

    /// <summary>
    /// 关联的注册表字面节名（用于 <c>entity</c>）。
    /// </summary>
    public string? RegisteredBy { get; set; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; set; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; set; }

    /// <summary>
    /// 静态键定义集合（键为键名，值为按层有序排列的规则列表）。
    /// </summary>
    public Dictionary<string, List<RuleKeyEntry>> Keys { get; init; } = [];

    /// <summary>
    /// 参数化键定义集合（键为含 <c>{param}</c> 占位符的模板键名）。
    /// </summary>
    public Dictionary<string, List<RuleKeyEntry>>? PatternKeys { get; set; }

    /// <summary>
    /// 节级隐式发现规则。
    /// </summary>
    public List<RuleDiscoverEntry>? Discover { get; set; }
}

/// <summary>
/// 单条分层键规则。
/// </summary>
public sealed class RuleKeyEntry
{
    /// <summary>
    /// 编译后的值类型 AST；在 <c>remove</c>/<c>deprecate</c> 时可为 <see langword="null"/>。
    /// </summary>
    public ValueTypeNode? ValueType { get; init; }

    /// <summary>
    /// 合并动作：<c>override</c>、<c>extend</c>、<c>deprecate</c> 或 <c>remove</c>；为 <see langword="null"/> 表示 <c>add</c>。
    /// </summary>
    public string? Action { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// 参数化键的占位符绑定表。
    /// </summary>
    public Dictionary<string, RuleParamBinding>? Params { get; init; }

    /// <summary>
    /// 列表分隔符覆写（省略时默认 <c>,</c>）。
    /// </summary>
    public string? Separator { get; init; }

    /// <summary>
    /// 数值下界。
    /// </summary>
    public double? Min { get; init; }

    /// <summary>
    /// 数值上界。
    /// </summary>
    public double? Max { get; init; }

    /// <summary>
    /// 列表最小元素数。
    /// </summary>
    public int? MinItems { get; init; }

    /// <summary>
    /// 列表最大元素数。
    /// </summary>
    public int? MaxItems { get; init; }

    /// <summary>
    /// 字符串正则约束。
    /// </summary>
    public string? Pattern { get; init; }

    /// <summary>
    /// 默认值文本。
    /// </summary>
    public string? Default { get; init; }

    /// <summary>
    /// 是否允许空值。
    /// </summary>
    public bool? AllowEmpty { get; init; }

    /// <summary>
    /// 废弃时的替代键名。
    /// </summary>
    public string? ReplacedBy { get; init; }

    /// <summary>
    /// 官方文档外链。
    /// </summary>
    public string? DocsUrl { get; init; }

    /// <summary>
    /// 规则来源文档相对路径。
    /// </summary>
    public string? Source { get; init; }
}

/// <summary>
/// 参数化键占位符绑定规则。
/// </summary>
public sealed class RuleParamBinding
{
    /// <summary>
    /// 参数类型名（如 <c>int</c> 或枚举名 <c>Armor</c>）。
    /// </summary>
    public required string ValueType { get; init; }

    /// <summary>
    /// 整数下标下界。
    /// </summary>
    public int? Min { get; init; }

    /// <summary>
    /// 整数下标上界。
    /// </summary>
    public int? Max { get; init; }

    /// <summary>
    /// 动态读取同节另一键的值作为上界。
    /// </summary>
    public string? MaxKey { get; init; }
}

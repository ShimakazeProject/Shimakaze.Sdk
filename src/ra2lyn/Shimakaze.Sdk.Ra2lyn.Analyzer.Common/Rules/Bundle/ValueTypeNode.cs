namespace Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

/// <summary>
/// <c>valueType</c> 类型表达式的结构化 AST 节点。
/// </summary>
public sealed class ValueTypeNode
{
    /// <summary>
    /// 节点种类：<c>primitive</c>、<c>named</c>、<c>ref</c>、<c>list</c>、<c>literal</c> 或 <c>union</c>。
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// 内置原语名或自定义类型名（用于 <c>primitive</c> / <c>named</c>）。
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// 跨组引用的目标规则组名；为 <see langword="null"/> 表示当前组（用于 <c>ref</c>）。
    /// </summary>
    public string? Group { get; init; }

    /// <summary>
    /// 引用目标的规范节类型 ID（用于 <c>ref</c>）。
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// 列表元素类型（用于 <c>list</c>）。
    /// </summary>
    public ValueTypeNode? Element { get; init; }

    /// <summary>
    /// 字面量哨兵值（用于 <c>literal</c>）。
    /// </summary>
    public string? Value { get; init; }

    /// <summary>
    /// 联合类型的分支列表（用于 <c>union</c>）。
    /// </summary>
    public List<ValueTypeNode>? Items { get; init; }

    /// <summary>
    /// 创建内置基础类型节点。
    /// </summary>
    public static ValueTypeNode Primitive(string name) => new() { Kind = "primitive", Name = name };

    /// <summary>
    /// 创建自定义命名类型节点。
    /// </summary>
    public static ValueTypeNode Named(string name) => new() { Kind = "named", Name = name };

    /// <summary>
    /// 创建实体引用节点。
    /// </summary>
    public static ValueTypeNode Ref(string? group, string target) => new() { Kind = "ref", Group = group, Target = target };

    /// <summary>
    /// 创建列表类型节点。
    /// </summary>
    public static ValueTypeNode List(ValueTypeNode element) => new() { Kind = "list", Element = element };

    /// <summary>
    /// 创建字面量哨兵节点。
    /// </summary>
    public static ValueTypeNode Literal(string value) => new() { Kind = "literal", Value = value };

    /// <summary>
    /// 创建联合类型节点。
    /// </summary>
    public static ValueTypeNode Union(List<ValueTypeNode> items) => new() { Kind = "union", Items = items };
}

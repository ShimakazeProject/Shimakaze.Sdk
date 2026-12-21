using Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

namespace Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

/// <summary>
/// Standard v1 <c>valueType</c> 类型表达式递归下降解析器。
/// </summary>
public static class ValueTypeParser
{
    private static readonly HashSet<string> Primitives =
    [
        with(StringComparer.Ordinal),
        "boolean",
        "int",
        "float",
        "percent",
        "string",
    ];

    /// <summary>
    /// 尝试将 <c>valueType</c> 表达式字符串解析为结构化 <see cref="ValueTypeNode"/>。
    /// </summary>
    public static bool TryParse(string expression, out ValueTypeNode? node, out string? error)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            node = null;
            error = "valueType 不能为空";
            return false;
        }

        ParserState state = new(expression);
        node = state.ParseTypeExpr();
        if (state.Error is not null)
        {
            node = null;
            error = state.Error;
            return false;
        }

        state.SkipWhitespace();
        if (!state.IsEnd)
        {
            node = null;
            error = $"在位置 {state.Position} 存在多余字符 '{expression[state.Position..]}'";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// 判断名称是否为内置基础类型。
    /// </summary>
    public static bool IsPrimitive(string name) => Primitives.Contains(name);

    private ref struct ParserState(string text)
    {
        private readonly string _text = text;

        public int Position { get; private set; }

        public string? Error { get; private set; }

        public readonly bool IsEnd => Position >= _text.Length;

        public ValueTypeNode? ParseTypeExpr()
        {
            var first = ParseAtom();
            if (first is null)
                return null;

            SkipWhitespace();
            if (IsEnd || _text[Position] != '|')
                return first;

            List<ValueTypeNode> items = [first];
            while (!IsEnd && _text[Position] == '|')
            {
                Position++;
                var next = ParseAtom();
                if (next is null)
                    return null;

                items.Add(next);
                SkipWhitespace();
            }

            return ValueTypeNode.Union(items);
        }

        private ValueTypeNode? ParseAtom()
        {
            SkipWhitespace();
            if (IsEnd)
            {
                Error = "意外的表达式结尾";
                return null;
            }

            string ident = ReadIdent();
            if (ident.Length is 0)
            {
                Error = $"在位置 {Position} 期望标识符，实际遇到 '{_text[Position]}'";
                return null;
            }

            SkipWhitespace();

            if (ident == "list" && !IsEnd && _text[Position] == '<')
                return ParseList();

            if (ident == "ref" && !IsEnd && _text[Position] == '(')
                return ParseRef();

            if (ident == "literal" && !IsEnd && _text[Position] == '(')
                return ParseLiteral();

            return IsPrimitive(ident)
                ? ValueTypeNode.Primitive(ident)
                : ValueTypeNode.Named(ident);
        }

        private ValueTypeNode? ParseList()
        {
            Position++; // '<'
            var element = ParseTypeExpr();
            if (element is null)
                return null;

            SkipWhitespace();
            if (IsEnd || _text[Position] != '>')
            {
                Error = $"在位置 {Position} 缺少 list<...> 的闭合 '>'";
                return null;
            }

            Position++; // '>'
            return ValueTypeNode.List(element);
        }

        private ValueTypeNode? ParseRef()
        {
            Position++; // '('
            SkipWhitespace();

            string first = ReadIdent();
            if (first.Length is 0)
            {
                Error = $"在位置 {Position} 期望 ref(...) 目标名";
                return null;
            }

            string? group = null;
            string target = first;

            if (!IsEnd && _text[Position] == '.')
            {
                Position++; // '.'
                string second = ReadIdent();
                if (second.Length is 0)
                {
                    Error = $"在位置 {Position} 期望 ref(group.Target) 中的目标名";
                    return null;
                }

                group = first;
                target = second;
            }

            SkipWhitespace();
            if (IsEnd || _text[Position] != ')')
            {
                Error = $"在位置 {Position} 缺少 ref(...) 的闭合 ')'";
                return null;
            }

            Position++; // ')'
            return ValueTypeNode.Ref(group, target);
        }

        private ValueTypeNode? ParseLiteral()
        {
            Position++; // '('
            int start = Position;
            while (!IsEnd && _text[Position] != ')')
                Position++;

            if (IsEnd)
            {
                Error = $"在位置 {start} 缺少 literal(...) 的闭合 ')'";
                return null;
            }

            string value = _text[start..Position].Trim();
            Position++; // ')'

            if (value.Length is 0)
            {
                Error = "literal(...) 内容不能为空";
                return null;
            }

            return ValueTypeNode.Literal(value);
        }

        private string ReadIdent()
        {
            int start = Position;
            while (!IsEnd && IsIdentChar(_text[Position]))
                Position++;

            return _text[start..Position];
        }

        public void SkipWhitespace()
        {
            while (!IsEnd && char.IsWhiteSpace(_text[Position]))
                Position++;
        }

        private static bool IsIdentChar(char c)
            => char.IsLetterOrDigit(c) || c == '_';
    }
}

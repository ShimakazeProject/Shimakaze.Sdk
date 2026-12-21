using System.Globalization;
using System.Text;

using SharpYaml.Model;

namespace Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

/// <summary>
/// 解析后的 Markdown 文档：包含可选的 YAML Frontmatter 与正文。
/// </summary>
/// <param name="Frontmatter">解析得到的 YAML 映射根节点；无 Frontmatter 时为 <see langword="null"/>。</param>
/// <param name="Body">去掉 Frontmatter 后的 Markdown 正文。</param>
public sealed record class MarkdownDocument(YamlMapping? Frontmatter, string Body);

/// <summary>
/// 基于 <c>SharpYaml</c> 的 Markdown YAML Frontmatter 解析器。
/// </summary>
public static class MarkdownFrontmatter
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// 异步读取文件并解析其 YAML Frontmatter 与正文。
    /// </summary>
    public static async Task<MarkdownDocument> ParseFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        using StreamReader reader = new(path, StrictUtf8, detectEncodingFromByteOrderMarks: true);
        string content = await reader.ReadToEndAsync(cancellationToken);
        return Parse(content);
    }

    /// <summary>
    /// 从 Markdown 文本解析 YAML Frontmatter 与正文。
    /// </summary>
    public static MarkdownDocument Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!TryExtractFrontmatter(content, out string? yamlText, out string body))
            return new MarkdownDocument(null, content.Trim());

        if (string.IsNullOrWhiteSpace(yamlText))
            return new MarkdownDocument([], body);

        using StringReader yamlReader = new(yamlText);
        YamlStream stream = YamlStream.Load(yamlReader);
        if (stream.Count is 0 || stream[0].Contents is null)
            return new MarkdownDocument([], body);

        if (stream[0].Contents is not YamlMapping mapping)
            throw new FormatException("YAML Frontmatter 根节点必须是映射（Mapping）。");

        return new MarkdownDocument(mapping, body);
    }

    /// <summary>
    /// 从正文提取首段摘要（去除首尾空白并压缩内部换行）。
    /// </summary>
    public static string ExtractSummary(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        using StringReader reader = new(markdown);
        List<string> paragraph = [];
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length is 0)
            {
                if (paragraph.Count > 0)
                    break;

                continue;
            }

            if (trimmed.StartsWith('#'))
                continue;

            paragraph.Add(trimmed);
        }

        return string.Join(' ', paragraph);
    }

    private static bool TryExtractFrontmatter(string content, out string? yamlText, out string body)
    {
        var span = content.AsSpan();
        if (!StartsWithFence(span, out int afterOpen))
        {
            yamlText = null;
            body = content.Trim();
            return false;
        }

        int pos = afterOpen;
        while (pos < span.Length)
        {
            int lineStart = pos;
            int lineEnd = span[pos..].IndexOf('\n');
            int nextPos;
            ReadOnlySpan<char> line;
            if (lineEnd < 0)
            {
                line = span[pos..];
                nextPos = span.Length;
            }
            else
            {
                line = span.Slice(pos, lineEnd);
                nextPos = pos + lineEnd + 1;
            }

            if (line.Length > 0 && line[^1] == '\r')
                line = line[..^1];

            if (line.SequenceEqual("---"))
            {
                yamlText = content[afterOpen..lineStart];
                body = content[nextPos..].Trim();
                return true;
            }

            pos = nextPos;
        }

        throw new FormatException("YAML Frontmatter 缺少闭合分隔线 `---`。");
    }

    private static bool StartsWithFence(ReadOnlySpan<char> span, out int afterFirstLine)
    {
        if (span.Length < 3 || !span[..3].SequenceEqual("---"))
        {
            afterFirstLine = 0;
            return false;
        }

        if (span.Length is 3)
        {
            afterFirstLine = 3;
            return true;
        }

        if (span[3] == '\n')
        {
            afterFirstLine = 4;
            return true;
        }

        if (span.Length >= 5 && span[3] == '\r' && span[4] == '\n')
        {
            afterFirstLine = 5;
            return true;
        }

        afterFirstLine = 0;
        return false;
    }
}

/// <summary>
/// <see cref="YamlMapping"/> 的强类型读取扩展方法（AOT 安全，不依赖反射）。
/// </summary>
internal static class YamlMappingExtensions
{
    public static bool TryGetElement(this YamlMapping mapping, string key, out YamlElement? element)
    {
        foreach (var pair in mapping)
        {
            if (pair.Key is YamlValue keyScalar && string.Equals(keyScalar.Value, key, StringComparison.Ordinal))
            {
                element = pair.Value;
                return true;
            }
        }

        element = null;
        return false;
    }

    public static string? GetString(this YamlMapping mapping, string key)
    {
        if (!mapping.TryGetElement(key, out var element))
            return null;

        return element is YamlValue scalar ? scalar.Value : null;
    }

    public static int? GetInt(this YamlMapping mapping, string key)
    {
        string? raw = mapping.GetString(key);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;
    }

    public static double? GetDouble(this YamlMapping mapping, string key)
    {
        string? raw = mapping.GetString(key);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out double parsed)
            ? parsed
            : null;
    }

    public static bool? GetBool(this YamlMapping mapping, string key)
    {
        string? raw = mapping.GetString(key);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return bool.TryParse(raw, out bool parsed) ? parsed : null;
    }

    public static YamlMapping? GetMapping(this YamlMapping mapping, string key)
    {
        if (!mapping.TryGetElement(key, out var element))
            return null;

        return element as YamlMapping;
    }

    public static YamlSequence? GetSequence(this YamlMapping mapping, string key)
    {
        if (!mapping.TryGetElement(key, out var element))
            return null;

        return element as YamlSequence;
    }

    public static List<string> GetStringList(this YamlMapping mapping, string key)
    {
        List<string> result = [];
        if (mapping.GetSequence(key) is not { } seq)
            return result;

        foreach (var item in seq)
        {
            if (item is YamlValue scalar && !string.IsNullOrEmpty(scalar.Value))
                result.Add(scalar.Value);
        }

        return result;
    }
}

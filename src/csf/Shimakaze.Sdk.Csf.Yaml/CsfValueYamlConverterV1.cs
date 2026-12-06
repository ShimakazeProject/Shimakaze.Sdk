using SharpYaml;
using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// Csf 值 Yaml 转换器
/// </summary>
public sealed class CsfValueYamlConverterV1 : YamlConverter<CsfValue>
{
    /// <inheritdoc/>
    public override CsfValue? Read(YamlReader reader) => reader.TokenType switch
    {
        YamlTokenType.Scalar => ReadScalar(reader),
        YamlTokenType.StartMapping => ReadMapping(reader),
        _ => throw new YamlException(
            reader.Start,
            reader.End,
            $"Unknown CSF value format: {reader.TokenType}."),
    };

    /// <inheritdoc/>
    public override void Write(YamlWriter writer, CsfValue value)
    {
        if (value.Extra is null)
        {
            writer.WriteString(value.Value);
            return;
        }

        writer.WriteStartMapping();
        writer.WritePropertyName("value");
        writer.WriteString(value.Value);
        writer.WritePropertyName("extra");
        writer.WriteString(value.Extra);
        writer.WriteEndMapping();
    }

    internal static CsfValue ReadPair(YamlReader reader, string firstKey)
    {
        string? value = null;
        string? extra = null;
        string key = firstKey;

        while (true)
        {
            switch (key)
            {
                case "value":
                    value = reader.GetScalarValue();
                    reader.Read();
                    break;

                case "extra":
                    extra = reader.GetScalarValue();
                    reader.Read();
                    break;

                default:
                    reader.Skip();
                    break;
            }

            if (reader.TokenType is YamlTokenType.EndMapping)
            {
                reader.Read();
                break;
            }

            key = reader.GetScalarValue();
            reader.Read();
        }

        return value is null
            ? throw new YamlException(reader.Start, reader.End, "CSF value does not contain value.")
            : new(value, extra);
    }

    private static CsfValue? ReadScalar(YamlReader reader)
    {
        string value = reader.GetScalarValue();
        var style = reader.ScalarStyle;
        reader.Read();

        return value == "null" && style is ScalarStyle.Plain
            ? null
            : new(value, null);
    }

    private static CsfValue ReadMapping(YamlReader reader)
    {
        reader.Read();

        if (reader.TokenType is YamlTokenType.EndMapping)
        {
            reader.Read();
            throw new YamlException(reader.Start, reader.End, "CSF value does not contain value.");
        }

        string firstKey = reader.GetScalarValue();
        reader.Read();

        return ReadPair(reader, firstKey);
    }
}

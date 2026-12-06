using SharpYaml;
using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// Csf 标签集合 Yaml 转换器
/// </summary>
public sealed class CsfLabelsYamlConverterV1 : YamlConverter<List<CsfLabel>>
{
    /// <inheritdoc/>
    public override List<CsfLabel>? Read(YamlReader reader)
    {
        List<CsfLabel> labels = [];

        reader.Read();

        while (reader.TokenType is not YamlTokenType.EndMapping)
        {
            string name = reader.GetScalarValue();
            reader.Read();

            labels.Add(ReadLabel(reader, name));
        }

        reader.Read();

        return labels;
    }

    /// <inheritdoc/>
    public override void Write(YamlWriter writer, List<CsfLabel> value)
    {
        if (!writer.TryGetConverter<CsfValueYamlConverterV1>(out var valueConverter))
            valueConverter = new();

        writer.WriteStartMapping();

        foreach (var label in value)
        {
            writer.WritePropertyName(label.Name);

            switch (label.Count)
            {
                case 0:
                    writer.WriteNullValue();
                    break;

                case 1:
                    valueConverter.Write(writer, label[0]);
                    break;

                default:
                    writer.WriteStartMapping();
                    writer.WritePropertyName("values");
                    writer.WriteStartSequence();

                    foreach (var item in label)
                        valueConverter.Write(writer, item);

                    writer.WriteEndSequence();
                    writer.WriteEndMapping();
                    break;
            }
        }

        writer.WriteEndMapping();
    }

    private static CsfLabel ReadLabel(YamlReader reader, string name)
    {
        if (!reader.TryGetConverter<CsfValueYamlConverterV1>(out var valueConverter))
            valueConverter = new();

        switch (reader.TokenType)
        {
            case YamlTokenType.Scalar:
                {
                    var value = valueConverter.Read(reader);
                    return new(name, value is null ? [] : [value]);
                }

            case YamlTokenType.StartSequence:
                {
                    reader.Read();

                    List<CsfValue> values = [];

                    while (reader.TokenType is not YamlTokenType.EndSequence)
                    {
                        var item = valueConverter.Read(reader);
                        if (item is not null)
                            values.Add(item);
                    }

                    reader.Read();

                    return new(name, values);
                }

            case YamlTokenType.StartMapping:
                {
                    reader.Read();

                    if (reader.TokenType is YamlTokenType.Scalar && reader.ScalarValue == "values")
                    {
                        reader.Read();

                        List<CsfValue> values = [];

                        reader.Read();

                        while (reader.TokenType is not YamlTokenType.EndSequence)
                        {
                            var item = valueConverter.Read(reader);
                            if (item is not null)
                                values.Add(item);
                        }

                        reader.Read();
                        reader.Read();

                        return new(name, values);
                    }

                    if (reader.TokenType is YamlTokenType.EndMapping)
                    {
                        reader.Read();
                        throw new YamlException(reader.Start, reader.End, "CSF value does not contain value.");
                    }

                    string firstKey = reader.GetScalarValue();
                    reader.Read();

                    return new(name, [CsfValueYamlConverterV1.ReadPair(reader, firstKey)]);
                }

            default:
                throw new YamlException(
                    reader.Start,
                    reader.End,
                    $"Unknown CSF label format: {reader.TokenType}.");
        }
    }
}

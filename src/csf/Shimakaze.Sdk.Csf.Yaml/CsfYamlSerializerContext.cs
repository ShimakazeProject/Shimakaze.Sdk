using SharpYaml;
using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// 
/// </summary>
[YamlSourceGenerationOptions(
    GenerationMode = YamlSourceGenerationMode.Serialization,
    IndentSize = 2,
    WriteIndented = true)]
[YamlSerializable(typeof(CsfData))]
[YamlSerializable(typeof(CsfLabel))]
[YamlSerializable(typeof(CsfValue))]
[YamlSerializable(typeof(CsfMetadata))]
[YamlSerializable(typeof(CsfLanguage))]
public sealed partial class CsfYamlV1YamlSerializerContext : CsfYamlV1YamlSerializerContextBase
{
}

/// <inheritdoc/>
public closed class CsfYamlV1YamlSerializerContextBase : YamlSerializerContext
{
    /// <inheritdoc/>
    protected CsfYamlV1YamlSerializerContextBase() : base(InitializeOptions(null))
    {
    }

    /// <inheritdoc/>
    protected CsfYamlV1YamlSerializerContextBase(YamlSerializerOptions options) : base(InitializeOptions(options))
    {
    }

    private static YamlSerializerOptions InitializeOptions(YamlSerializerOptions? options)
    {
        IReadOnlyList<YamlConverter> converters = [
            new CsfLabelsYamlConverterV1(),
            new CsfValueYamlConverterV1(),
            new CsfMetadataYamlConverterV1(),
            new CsfLanguageYamlConverterV1(),
            ..options?.Converters ?? [],
        ];

        return options switch
        {
            null => new()
            {
                Converters = converters,
                ScalarStylePreferences = new()
                {
                    MultilineStringStyle = ScalarStyle.Literal,
                },
            },
            _ => options with
            {
                Converters = converters,
                ScalarStylePreferences = new()
                {
                    MultilineStringStyle = ScalarStyle.Literal,
                },
            }
        };
    }
}

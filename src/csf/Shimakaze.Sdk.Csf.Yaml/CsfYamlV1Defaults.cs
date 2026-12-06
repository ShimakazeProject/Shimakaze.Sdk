using SharpYaml;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// CSF YAML v1 的默认 SharpYaml 序列化选项
/// </summary>
internal static class CsfYamlV1Defaults
{
    /// <summary>
    /// 默认选项
    /// </summary>
    public static YamlSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        ScalarStylePreferences = new YamlScalarStylePreferences
        {
            MultilineStringStyle = ScalarStyle.Literal,
        },
        Converters =
        [
            new CsfMetadataYamlConverterV1(),
            new CsfLabelsYamlConverterV1(),
            new CsfValueYamlConverterV1(),
            new CsfLanguageYamlConverterV1(),
        ],
    };
}

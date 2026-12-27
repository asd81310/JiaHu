namespace JiaHu.Core;

public static class CoreInfo
{
    public const string ProjectName = "JiaHu";
    public const int MinSupportedSchemaVersion = 1;
    public const int SchemaVersion = 2;

    public static string GetBootBanner() => $"{ProjectName}.Core ready (Schema v{SchemaVersion})";
}

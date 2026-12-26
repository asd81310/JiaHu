namespace JiaHu.Core;

public static class CoreInfo
{
    public const string ProjectName = "JiaHu";
    public const int SchemaVersion = 1;

    public static string GetBootBanner() => $"{ProjectName}.Core ready (Schema v{SchemaVersion})";
}

namespace Alba.Build.Logging;

[Flags]
public enum SarifLoggerOptions
{
    None = 0,

    IncludeMessageLow = 1 << 0,
    IncludeMessageNormal = 1 << 1,
    IncludeMessageHigh = 1 << 2,

    IncludeInfo = 1 << 3,
    IncludeWarning = 1 << 4,
    IncludeError = 1 << 5,

    PrettyPrint = 1 << 6,

    Default = IncludeInfo | IncludeWarning | IncludeError,
}
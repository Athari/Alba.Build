using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Alba.Build.Logging;

public partial class SarifLogger
{
  #if !NET9_0_OR_GREATER
    [field: MaybeNull]
    private static partial Regex ReMessageWithLink => field ??= GetRegexAttr(nameof(ReMessageWithLink));

    private static Regex GetRegexAttr(string propName)
    {
        var attr = typeof(SarifLogger)
            .GetProperty(propName, BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetCustomAttribute<GeneratedRegexAttribute>() ?? throw new ArgumentOutOfRangeException(nameof(propName));
        return new(attr.Pattern, attr.Options | RegexOptions.Compiled, TimeSpan.FromMilliseconds(attr.MatchTimeoutMilliseconds));
    }
  #endif
}
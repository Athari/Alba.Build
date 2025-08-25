using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Sarif;

namespace Alba.Build.Logging;

internal static class Exts
{
    extension(IPropertyBagHolder @this)
    {
        public IDictionary<string, string> Properties {
            get => @this.PropertyNames.ToDictionary(p => p, @this.GetProperty);
            set {
                foreach (var (k, v) in value)
                    @this.SetProperty(k, v);
            }
        }
    }

    extension(PropertyBagHolder @this)
    {
        public IEnumerable<string?> NewTags {
            get => @this.Tags;
            set {
                foreach (var v in value.Where(v => v?.IsEmpty == false))
                    @this.Tags.Add(v!);
            }
        }
    }

    extension<T>(IEnumerable<T> @this)
    {
        public string JoinString(string separator) =>
            string.Join(separator, @this);
    }

    extension(IEnumerable<string?> @this)
    {
        public string JoinString(string separator) =>
            string.Join(separator, @this);
    }

    extension(string @this)
    {
        public string ReReplace(Regex pattern, string replacement) =>
            pattern.Replace(@this, replacement);

        public Match? ReMatch(Regex pattern)
        {
            var match = pattern.Match(@this);
            return match.Success ? match : null;
        }
    }

    extension(string? @this)
    {
        public bool IsEmpty => string.IsNullOrEmpty(@this);

        [return: NotNullIfNotNull(nameof(@this))]
        public string? FormatIf(Func<string, string> formatter) => @this?.IsEmpty == false ? formatter(@this) : null;
    }

    extension(Match @this)
    {
        public string Value(string name) => @this.Groups[name].Value;
    }

    extension<T>(T @this)
    {
        public T As(out T var) => var = @this;
    }

    extension<T>(T @this) where T : notnull
    {
        public TTo Chain<TTo>(Func<T, TTo> selector) => selector(@this);
    }
}
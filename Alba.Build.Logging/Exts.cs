using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Sarif;
using Newtonsoft.Json;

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

        public int IndexOf(T value, IEqualityComparer<T> comparer)
        {
            int index = 0;
            using var it = @this.GetEnumerator();
            while (it.MoveNext()) {
                if (comparer.Equals(it.Current, value))
                    return index;
                index++;
            }
            return -1;
        }

        public int IndexOf(T value) =>
            @this.IndexOf(value, EqualityComparer<T>.Default);
    }

    extension(IEnumerable<string?> @this)
    {
        public string JoinString(string separator) =>
            string.Join(separator, @this);
    }

    extension<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> @this)
    {
        public IEnumerable<T> KeysOfType<T>() where T : TKey
        {
            foreach (var (key, _) in @this)
                if (key is T k)
                    yield return k;
        }

        public IEnumerable<KeyValuePair<T, TValue>> WithKeysOfType<T>() where T : TKey
        {
            foreach (var (key, value) in @this)
                if (key is T k)
                    yield return new(k, value);
        }

        public IEnumerable<T> ValuesOfType<T>() where T : TValue
        {
            foreach (var (_, value) in @this)
                if (value is T v)
                    yield return v;
        }

        public IEnumerable<KeyValuePair<TKey, T>> WithValuesOfType<T>() where T : TValue
        {
            foreach (var (key, value) in @this)
                if (value is T v)
                    yield return new(key, v);
        }
    }

    extension<T>(ICollection<T> @this)
    {
        public void RemoveAll(IEnumerable<T> values) =>
            values.ToList().ForEach(i => @this.Remove(i));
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

        public T With(Action<T> act)
        {
            act(@this);
            return @this;
        }

        public void SaveToJsonFile(string filePath, Formatting formatting = Formatting.None)
        {
            var serializer = new JsonSerializer();
            var encoding = new UTF8Encoding(false, false);
            using var file = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            using var jsonWriter = new JsonTextWriter(new StreamWriter(file, encoding));
            jsonWriter.Formatting = formatting;
            serializer.Serialize(jsonWriter, @this);
            jsonWriter.Flush();
        }
    }

    extension<T>(T @this) where T : notnull
    {
        public TTo Chain<TTo>(Func<T, TTo> selector) => selector(@this);
    }
}
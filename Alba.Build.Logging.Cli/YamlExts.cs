using System.Collections;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Helpers;
using YamlDotNet.RepresentationModel;

namespace Alba.Build.Logging.Cli;

internal static class YamlExts
{
    public static readonly YamlDeserializer Deserializer = new();
    public static readonly YamlSerializer Serializer = new();

    extension(YamlNode @this)
    {
        public string? Value {
            get => @this.Scalar.Value;
            set => @this.Scalar.Value = value;
        }

        public IOrderedDictionary<YamlNode, YamlNode> Properties =>
            @this.Mapping.Children;

        public IList<YamlNode> Keys =>
            @this.Mapping.Children.KeyList;

        public IList<YamlNode> Values => @this switch {
            YamlMappingNode n => n.Mapping.Children.ValueList,
            YamlSequenceNode n => n.Sequence.Children,
            _ => throw UnsupportedNode(@this),
        };

        public T GetValue<T>(YamlDeserializer? deserializer = null) =>
            (deserializer ?? Deserializer).Deserialize<T>(@this.ToEventStream().ToParser());

        private YamlScalarNode Scalar => @this switch {
            YamlScalarNode scalar => scalar,
            YamlMappingNode or YamlSequenceNode => throw NotScalar(),
            _ => throw UnsupportedNode(@this),
        };

        private YamlMappingNode Mapping => @this switch {
            YamlMappingNode mapping => mapping,
            YamlScalarNode or YamlSequenceNode => throw NotMapping(),
            _ => throw UnsupportedNode(@this),
        };

        private YamlSequenceNode Sequence => @this switch {
            YamlSequenceNode sequence => sequence,
            YamlScalarNode or YamlMappingNode => throw NotSequence(),
            _ => throw UnsupportedNode(@this),
        };

        public IEnumerable<ParsingEvent> ToEventStream() =>
            @this switch {
                YamlScalarNode scalar => ToEventStream(scalar),
                YamlSequenceNode sequence => ToEventStream(sequence),
                YamlMappingNode mapping => ToEventStream(mapping),
                _ => throw UnsupportedNode(@this),
            };
    }

    extension(YamlScalarNode @this)
    {
        private IEnumerable<ParsingEvent> ToEventStream()
        {
            yield return new Scalar(@this.Anchor, @this.Tag, @this.Value!, @this.Style, false, false);
        }
    }

    extension(YamlSequenceNode @this)
    {
        private IEnumerable<ParsingEvent> ToEventStream()
        {
            yield return new SequenceStart(@this.Anchor, @this.Tag, false, @this.Style);
            foreach (var evt in @this.Children.SelectMany(ToEventStream))
                yield return evt;
            yield return new SequenceEnd();
        }
    }

    extension(YamlMappingNode @this)
    {
        private IEnumerable<ParsingEvent> ToEventStream()
        {
            yield return new MappingStart(@this.Anchor, @this.Tag, false, @this.Style);
            foreach (var evt in @this.Children.SelectMany(pair => pair.Key.ToEventStream().Concat(pair.Value.ToEventStream())))
                yield return evt;
            yield return new MappingEnd();
        }
    }

    extension(YamlDocument @this)
    {
        public IEnumerable<ParsingEvent> ToEventStream()
        {
            yield return new DocumentStart();
            foreach (var evt in ToEventStream(@this.RootNode))
                yield return evt;
            yield return new DocumentEnd(false);
        }
    }

    extension(YamlStream @this)
    {
        public IEnumerable<ParsingEvent> ToEventStream()
        {
            yield return new StreamStart();
            foreach (var evt in @this.Documents.SelectMany(ToEventStream))
                yield return evt;
            yield return new StreamEnd();
        }
    }

    extension(IEnumerable<ParsingEvent> @this)
    {
        public IParser ToParser() => new EventStreamParserAdapter(@this);
    }

    extension(IEnumerable<YamlNode> @this)
    {
        public IEnumerable<YamlScalarNode> Scalars => @this.OfType<YamlScalarNode>();
        public IEnumerable<YamlMappingNode> Mappings => @this.OfType<YamlMappingNode>();
        public IEnumerable<YamlSequenceNode> Sequences => @this.OfType<YamlSequenceNode>(); }

    extension(IEnumerable<KeyValuePair<YamlNode, YamlNode>> @this)
    {
        public IEnumerable<YamlScalarNode> ScalarValues => @this.ValuesOfType<YamlNode, YamlNode, YamlScalarNode>();
        public IEnumerable<YamlMappingNode> MappingValues => @this.ValuesOfType<YamlNode, YamlNode, YamlMappingNode>();
        public IEnumerable<YamlSequenceNode> SequenceValues => @this.ValuesOfType<YamlNode, YamlNode, YamlSequenceNode>();

        public IEnumerable<KeyValuePair<YamlNode, YamlScalarNode>> ScalarProperties => @this.WithValuesOfType<YamlNode, YamlNode, YamlScalarNode>();
        public IEnumerable<KeyValuePair<YamlNode, YamlMappingNode>> MappingProperties => @this.WithValuesOfType<YamlNode, YamlNode, YamlMappingNode>();
        public IEnumerable<KeyValuePair<YamlNode, YamlSequenceNode>> SequenceProperties => @this.WithValuesOfType<YamlNode, YamlNode, YamlSequenceNode>();
    }

    extension<TKey, TValue>(IOrderedDictionary<TKey, TValue> @this)
        where TKey : notnull
    {
        public OrderedDictionaryKeys<TKey, TValue> KeyList => new(@this);
        public OrderedDictionaryValues<TKey, TValue> ValueList => new(@this);
    }

    private static NotSupportedException NotScalar() =>
        new("YAML node is not a scalar.");

    private static NotSupportedException NotMapping() =>
        new("YAML node is not a mapping.");

    private static NotSupportedException NotSequence() =>
        new("YAML node is not a sequence.");

    private static NotSupportedException UnsupportedNode(YamlNode? node) =>
        new($"Unsupported node type: {node?.GetType().Name ?? "null"}");

    private class EventStreamParserAdapter(IEnumerable<ParsingEvent> events) : IParser
    {
        private readonly IEnumerator<ParsingEvent> _source = events.GetEnumerator();

        public bool MoveNext() => _source.MoveNext();
        public ParsingEvent Current => _source.Current;
    }
}

internal class OrderedDictionaryKeys<TKey, TValue>(IOrderedDictionary<TKey, TValue> source)
    : IList<TKey>, IReadOnlyList<TKey>
    where TKey : notnull
{
    public int Count => source.Count;
    public bool IsReadOnly => true;

    public TKey this[int index] => source[index].Key;

    TKey IList<TKey>.this[int index] {
        get => this[index];
        set => throw ReadOnly();
    }

    TKey IReadOnlyList<TKey>.this[int index] => this[index];

    void ICollection<TKey>.Add(TKey item) => throw ReadOnly();
    void ICollection<TKey>.Clear() => throw ReadOnly();
    bool ICollection<TKey>.Remove(TKey item) => throw ReadOnly();
    void IList<TKey>.Insert(int index, TKey item) => throw ReadOnly();
    void IList<TKey>.RemoveAt(int index) => throw ReadOnly();

    public bool Contains(TKey item) => source.ContainsKey(item);
    void ICollection<TKey>.CopyTo(TKey[] array, int index) => source.Keys.CopyTo(array, index);
    public int IndexOf(TKey item) => this.AsEnumerable().IndexOf(item);

    public IEnumerator<TKey> GetEnumerator() => source.Keys.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static NotSupportedException ReadOnly() => new("Collection is read-only.");
}

internal class OrderedDictionaryValues<TKey, TValue>(IOrderedDictionary<TKey, TValue> source)
    : IList<TValue>, IReadOnlyList<TValue>
    where TKey : notnull
{
    public int Count => source.Count;
    public bool IsReadOnly => true;

    public TValue this[int index] => source[index].Value;

    TValue IList<TValue>.this[int index] {
        get => this[index];
        set => throw ReadOnly();
    }

    TValue IReadOnlyList<TValue>.this[int index] => this[index];

    void ICollection<TValue>.Add(TValue item) => throw ReadOnly();
    void ICollection<TValue>.Clear() => throw ReadOnly();
    bool ICollection<TValue>.Remove(TValue item) => throw ReadOnly();
    void IList<TValue>.Insert(int index, TValue item) => throw ReadOnly();
    void IList<TValue>.RemoveAt(int index) => throw ReadOnly();

    public bool Contains(TValue item) => IndexOf(item) != -1;
    void ICollection<TValue>.CopyTo(TValue[] array, int index) => source.Values.CopyTo(array, index);
    public int IndexOf(TValue item) => this.AsEnumerable().IndexOf(item);

    public IEnumerator<TValue> GetEnumerator() => source.Values.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static NotSupportedException ReadOnly() => new("Collection is read-only.");
}
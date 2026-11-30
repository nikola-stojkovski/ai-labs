using Microsoft.Extensions.AI;
using System.Text.RegularExpressions;

namespace Labs.Common;

/// <summary>
/// An IEmbeddingGenerator with no model behind it: each word adds 1 to a bucket picked by a stable hash,
/// then the vector is normalised. Texts that share words get similar vectors, so search works in tests offline.
/// </summary>
public sealed partial class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private readonly int _dimensions;

    public FakeEmbeddingGenerator(int dimensions)
    {
        _dimensions = dimensions;
    }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var embeddings = new GeneratedEmbeddings<Embedding<float>>(
            values.Select(value => new Embedding<float>(Embed(value))));

        return Task.FromResult(embeddings);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is not null ? null
        : serviceType == typeof(EmbeddingGeneratorMetadata) ? new EmbeddingGeneratorMetadata("fake", null, "fake", _dimensions)
        : serviceType.IsInstanceOfType(this) ? this
        : null;

    public void Dispose()
    {
    }

    private float[] Embed(string text)
    {
        var vector = new float[_dimensions];

        foreach (Match word in Word().Matches(text.ToLowerInvariant()))
        {
            vector[Bucket(word.Value)] += 1f;
        }

        var length = MathF.Sqrt(vector.Sum(value => value * value));
        if (length > 0)
        {
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] /= length;
            }
        }

        return vector;
    }

    // FNV-1a: the same bucket on every run, unlike string.GetHashCode
    private int Bucket(string word)
    {
        var hash = 2166136261u;
        foreach (var character in word)
        {
            hash ^= character;
            hash *= 16777619u;
        }

        return (int)(hash % (uint)_dimensions);
    }

    [GeneratedRegex(@"\p{L}+|\d+")]
    private static partial Regex Word();
}
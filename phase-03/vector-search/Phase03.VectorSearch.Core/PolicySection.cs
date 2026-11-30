using Microsoft.Extensions.VectorData;

namespace Phase03.VectorSearch.Core;

/// <summary>One "##" section of a corpus document, as stored in the vector store.</summary>
public sealed class PolicySection
{
    // qwen3-embedding:0.6b returns 1024 dimensions. Another model needs another size and a new collection.
    public const int Dimensions = 1024;

    // Guid because Qdrant only accepts Guid or ulong keys
    [VectorStoreKey]
    public Guid Id { get; set; }

    [VectorStoreData(IsIndexed = true)]
    public string File { get; set; } = string.Empty;

    [VectorStoreData]
    public string Title { get; set; } = string.Empty;

    [VectorStoreData]
    public string Section { get; set; } = string.Empty;

    // Empty = a company policy that applies in every country of its tenant
    [VectorStoreData(IsIndexed = true)]
    public string Country { get; set; } = string.Empty;

    // Empty = law, which applies to every tenant
    [VectorStoreData(IsIndexed = true)]
    public string Tenant { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true)]
    public string Type { get; set; } = string.Empty;

    [VectorStoreData]
    public DateOnly EffectiveFrom { get; set; }

    // Null while the document is in force
    [VectorStoreData]
    public DateOnly? EffectiveTo { get; set; }

    // What gets embedded, and later what the model reads (Phase 4)
    [VectorStoreData]
    public string Text { get; set; } = string.Empty;

    // Cosine similarity in every store, so scores mean the same thing everywhere: higher = closer.
    // No IndexKind: each store uses its default, which is part of what this lab compares.
    [VectorStoreVector(Dimensions, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public string Embedding => Text;
}
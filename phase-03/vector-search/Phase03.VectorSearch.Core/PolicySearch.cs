using Microsoft.Extensions.VectorData;
using System.Linq.Expressions;

namespace Phase03.VectorSearch.Core;

public sealed record SearchFilter(string? Country = null, string? Tenant = null);

public sealed record SearchHit(PolicySection Record, double? Score);

/// <summary>
/// Indexes and searches policy sections through VectorData only.
/// Which store sits behind VectorStore is decided by the registration, never here.
/// </summary>
public sealed class PolicySearch
{
    private readonly VectorStoreCollection<Guid, PolicySection> _collection;

    public PolicySearch(VectorStore store, string collectionName)
    {
        _collection = store.GetCollection<Guid, PolicySection>(collectionName);
    }

    // Lab runs start from an empty collection, so indexing time is measured from zero
    public async Task RecreateAsync(CancellationToken cancellationToken = default)
    {
        await _collection.EnsureCollectionDeletedAsync(cancellationToken);
        await _collection.EnsureCollectionExistsAsync(cancellationToken);
    }

    // Upsert: a section with an existing key replaces the stored one
    public Task IndexAsync(IEnumerable<PolicySection> sections, CancellationToken cancellationToken = default) =>
        _collection.UpsertAsync(sections, cancellationToken);

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query,
        int top,
        SearchFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        var options = new VectorSearchOptions<PolicySection> { Filter = BuildFilter(filter) };
        var hits = new List<SearchHit>(top);

        await foreach (var result in _collection.SearchAsync(query, top, options, cancellationToken))
        {
            hits.Add(new SearchHit(result.Record, result.Score));
        }

        return hits;
    }

    // Filters are code: exact rules the store applies before ranking, not something similarity has to get right.
    // An empty Country or Tenant means "applies to everyone", so it always passes.
    private static Expression<Func<PolicySection, bool>>? BuildFilter(SearchFilter? filter) =>
        (filter?.Country, filter?.Tenant) switch
        {
            (null, null) => null,
            ({ } country, null) => section => section.Country == country || section.Country == "",
            (null, { } tenant) => section => section.Tenant == tenant || section.Tenant == "",
            ({ } country, { } tenant) => section =>
                (section.Country == country || section.Country == "") &&
                (section.Tenant == tenant || section.Tenant == ""),
        };
}
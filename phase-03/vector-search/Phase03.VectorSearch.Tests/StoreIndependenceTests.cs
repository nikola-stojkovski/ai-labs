using Phase03.VectorSearch.Core;
using Xunit;

namespace Phase03.VectorSearch.Tests;

public class StoreIndependenceTests
{
    // Assembly names of vector store providers and their database clients. Core may reference none of them.
    private static readonly string[] StoreAssemblyPrefixes =
    [
        "CommunityToolkit.VectorData",
        "Npgsql",
        "Pgvector",
        "Qdrant",
    ];

    [Fact]
    public void Core_does_not_reference_any_store_assembly()
    {
        var storeReferences = typeof(PolicySearch).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .Where(name => StoreAssemblyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(storeReferences);
    }
}
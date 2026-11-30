using CommunityToolkit.VectorData.InMemory;
using Labs.Common;
using Phase03.VectorSearch.Core;
using Xunit;

namespace Phase03.VectorSearch.Tests;

public class PolicySearchTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Finds_the_section_that_matches_the_question()
    {
        var search = await CreateSearchAsync();

        var hits = await search.SearchAsync("How many days a week can I work from home?", top: 3, cancellationToken: Ct);

        Assert.Equal("Remote days", hits[0].Record.Section);
    }

    [Fact]
    public async Task Country_filter_keeps_that_country_and_policies_for_every_country()
    {
        var search = await CreateSearchAsync();

        var hits = await search.SearchAsync("overtime supplement percent", top: 3, new SearchFilter(Country: "MK"), Ct);

        Assert.Equal("law/mk/working-time.md", hits[0].Record.File);
        Assert.DoesNotContain(hits, hit => hit.Record.Country == "RS");
        Assert.Contains(hits, hit => hit.Record.Country == "");
    }

    [Fact]
    public async Task Indexing_the_same_sections_twice_does_not_duplicate_them()
    {
        var search = await CreateSearchAsync();

        await search.IndexAsync(Sections(), Ct);
        var hits = await search.SearchAsync("overtime", top: 10, cancellationToken: Ct);

        Assert.Equal(3, hits.Count);
    }

    private static async Task<PolicySearch> CreateSearchAsync()
    {
        var store = new InMemoryVectorStore(new InMemoryVectorStoreOptions
        {
            EmbeddingGenerator = new FakeEmbeddingGenerator(PolicySection.Dimensions),
        });

        var search = new PolicySearch(store, "test_sections");
        await search.RecreateAsync(Ct);
        await search.IndexAsync(Sections(), Ct);
        return search;
    }

    private static IEnumerable<PolicySection> Sections() =>
    [
        .. Document("law/mk/working-time.md", "MK", "", "Overtime", "Each hour of overtime is paid with a supplement of 40 percent."),
        .. Document("law/rs/working-time.md", "RS", "", "Overtime", "Each hour of overtime is paid with a supplement of 30 percent."),
        .. Document("policies/acme/remote-work.md", "", "acme", "Remote days", "Employees may work from home two days a week."),
    ];

    private static IReadOnlyList<PolicySection> Document(string file, string country, string tenant, string heading, string body) =>
        CorpusReader.ParseDocument(file, $"""
            ---
            title: Test document
            country: {country}
            tenant: {tenant}
            type: law
            effective_from: 2026-01-01
            effective_to:
            ---

            # Test document

            ## {heading}

            {body}
            """);
}
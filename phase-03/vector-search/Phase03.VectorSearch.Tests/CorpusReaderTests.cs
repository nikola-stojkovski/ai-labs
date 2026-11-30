using Labs.Common;
using Phase03.VectorSearch.Core;
using Xunit;

namespace Phase03.VectorSearch.Tests;

public class CorpusReaderTests
{
    private const string Sample = """
        ---
        title: Working time
        country: MK
        tenant:
        type: law
        effective_from: 2026-01-01
        effective_to:
        ---

        # Working time

        Intro under the title.

        ## Overtime

        Overtime is paid with a supplement of 40 percent.

        ## Night work

        Hours in this window carry a supplement of 35 percent.
        """;

    [Fact]
    public void Splits_a_document_into_its_sections_with_the_front_matter()
    {
        var sections = CorpusReader.ParseDocument("law/mk/working-time.md", Sample);

        Assert.Equal(new[] { "Overtime", "Night work" }, sections.Select(section => section.Section));

        var night = sections[1];
        Assert.Equal("MK", night.Country);
        Assert.Equal("", night.Tenant);
        Assert.Equal("law", night.Type);
        Assert.Equal(new DateOnly(2026, 1, 1), night.EffectiveFrom);
        Assert.Null(night.EffectiveTo);
        Assert.StartsWith("Working time\nNight work\n\n", night.Text);
        Assert.DoesNotContain("Intro under the title", string.Concat(sections.Select(section => section.Text)));
    }

    [Fact]
    public void A_section_gets_the_same_key_every_time()
    {
        var first = CorpusReader.ParseDocument("law/mk/working-time.md", Sample);
        var second = CorpusReader.ParseDocument("law/mk/working-time.md", Sample);
        var otherFile = CorpusReader.ParseDocument("law/rs/working-time.md", Sample);

        Assert.Equal(first.Select(section => section.Id), second.Select(section => section.Id));
        Assert.Empty(first.Select(section => section.Id).Intersect(otherFile.Select(section => section.Id)));
    }

    [Fact]
    public void Every_question_points_to_a_section_in_the_corpus()
    {
        var corpusRoot = LabPaths.FromRepoRoot("phase-03", "corpus");
        var sections = CorpusReader.Read(corpusRoot);
        var questions = QuestionSet.Load(Path.Combine(corpusRoot, "questions.json"));

        Assert.Equal(48, sections.Select(section => section.File).Distinct().Count());
        Assert.Equal(30, questions.Count);
        Assert.All(questions, question => Assert.Contains(sections, section =>
            section.File == question.Expected.File && section.Section == question.Expected.Section));
    }
}
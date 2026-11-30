using CommunityToolkit.VectorData.InMemory;
using CommunityToolkit.VectorData.PgVector;
using CommunityToolkit.VectorData.Qdrant;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.VectorData;
using OllamaSharp;
using OpenAI;
using Qdrant.Client;
using System.ClientModel;

namespace Labs.Common;

public static class ServiceRegistration
{
    public static IHostApplicationBuilder AddLabAi(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(LabAiOptions.SectionName).Get<LabAiOptions>()
                      ?? new LabAiOptions();

        switch (options.Provider)
        {
            case AiProvider.Ollama:
                AddOllama(builder.Services, options);
                break;
            case AiProvider.OpenAI:
                AddOpenAi(builder.Services, options);
                break;
            case AiProvider.Fake:
                builder.Services.AddChatClient(new FakeChatClient());
                break;
            default:
                throw new InvalidOperationException($"Unknown AI provider '{options.Provider}'.");
        }

        return builder;
    }

    public static IHostApplicationBuilder AddLabVectorStore(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(LabVectorStoreOptions.SectionName).Get<LabVectorStoreOptions>()
                      ?? new LabVectorStoreOptions();

        // Every store embeds with the generator registered by AddLabAi,
        // so stored sections and questions are always embedded by the same model.
        static IEmbeddingGenerator Embedder(IServiceProvider services) =>
            services.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();

        switch (options.Provider)
        {
            case VectorStoreProvider.InMemory:
                builder.Services.AddSingleton<VectorStore>(services =>
                    new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = Embedder(services) }));
                break;
            case VectorStoreProvider.Postgres:
                builder.Services.AddPostgresVectorStore(
                    _ => options.PostgresConnectionString,
                    services => new PostgresVectorStoreOptions { EmbeddingGenerator = Embedder(services) });
                break;
            case VectorStoreProvider.Qdrant:
                builder.Services.AddQdrantVectorStore(
                    _ => new QdrantClient(options.QdrantHost, options.QdrantPort),
                    services => new QdrantVectorStoreOptions { EmbeddingGenerator = Embedder(services) });
                break;
            default:
                throw new InvalidOperationException($"Unknown vector store '{options.Provider}'.");
        }

        return builder;
    }

    private static void AddOllama(IServiceCollection services, LabAiOptions options)
    {
        // One HttpClient for both models; long timeout because Ollama runs on the CPU
        var http = new HttpClient
        {
            BaseAddress = new Uri(options.Endpoint),
            Timeout = TimeSpan.FromMinutes(10),
        };

        services.AddChatClient(new OllamaApiClient(http, options.ChatModel));
        services.AddEmbeddingGenerator<string, Embedding<float>>(new OllamaApiClient(http, options.EmbeddingModel));
    }

    private static void AddOpenAi(IServiceCollection services, LabAiOptions options)
    {
        // The OpenAI SDK has its own timeout (NetworkTimeout, 100 s by default), separate from HttpClient.Timeout.
        // Same lesson as the Aspire resilience handler in Phase 0: every layer has its own timeout.
        var client = new OpenAIClient(
            new ApiKeyCredential(options.ApiKey),
            new OpenAIClientOptions
            {
                Endpoint = new Uri(options.OpenAiEndpoint),
                NetworkTimeout = TimeSpan.FromMinutes(10),
            });

        services.AddChatClient(client.GetChatClient(options.ChatModel).AsIChatClient());
        services.AddEmbeddingGenerator(client.GetEmbeddingClient(options.EmbeddingModel).AsIEmbeddingGenerator());
    }
}
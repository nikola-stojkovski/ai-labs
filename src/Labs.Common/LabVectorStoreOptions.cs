namespace Labs.Common;

public enum VectorStoreProvider
{
    InMemory,
    Postgres,
    Qdrant,
}

public sealed class LabVectorStoreOptions
{
    public const string SectionName = "VectorStore";

    public VectorStoreProvider Provider { get; set; } = VectorStoreProvider.InMemory;

    // Local throwaway container from the lab instructions (port 5433, so it doesn't clash with PayPilot's Postgres)
    public string PostgresConnectionString { get; set; } =
        "Host=localhost;Port=5433;Database=ailabs;Username=postgres;Password=labs";

    public string QdrantHost { get; set; } = "localhost";

    // Qdrant's gRPC port; 6333 is the REST API and the dashboard
    public int QdrantPort { get; set; } = 6334;
}
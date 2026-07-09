using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel.Embeddings;
using ProductSemanticSearch.Models;

namespace ProductSemanticSearch.Services;

/// <summary>
/// Servizio di ricerca semantica sui prodotti indicizzati.
/// </summary>
public class SearchService
{
    private readonly ITextEmbeddingGenerationService _embeddingService;
    private readonly IVectorSearchable<ProductChunk> _vectorSearch;

    public record SearchResultItem(
        string ProductName,
        string FilePath,
        string Content,
        double Score
    );

    public SearchService(
        ITextEmbeddingGenerationService embeddingService,
        IVectorSearchable<ProductChunk> vectorSearch)
    {
        _embeddingService = embeddingService;
        _vectorSearch = vectorSearch;
    }

    /// <summary>
    /// Esegue una ricerca semantica.
    /// </summary>
    public async Task<List<SearchResultItem>> SearchAsync(
        string query,
        int topResults = 10,
        double minScore = 0.0)
    {
        var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(query);

        var searchOptions = new VectorSearchOptions<ProductChunk>
        {
            ScoreThreshold = null,
            IncludeVectors = false,
        };

        var results = _vectorSearch.SearchAsync(
            queryEmbedding,
            topResults,
            searchOptions,
            CancellationToken.None);

        var items = new List<SearchResultItem>();

        await foreach (var result in results)
        {
            if (result.Score.HasValue && result.Score.Value < minScore)
                continue;

            var record = (ProductChunk)result.Record;

            items.Add(new SearchResultItem(
                ProductName: record.ProductName,
                FilePath: record.FilePath,
                Content: TruncateContent(record.Content, 300),
                Score: result.Score ?? 0.0
            ));
        }

        return items;
    }

    private static string TruncateContent(string content, int maxLength)
    {
        if (content.Length <= maxLength) return content;
        var truncated = content[..maxLength];
        var lastSpace = truncated.LastIndexOf(' ');
        return lastSpace > maxLength * 0.8
            ? truncated[..lastSpace] + "..."
            : truncated + "...";
    }
}
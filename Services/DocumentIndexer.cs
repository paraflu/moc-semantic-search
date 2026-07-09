using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel.Embeddings;
using ProductSemanticSearch.Models;
using ProductSemanticSearch.Services;

namespace ProductSemanticSearch.Services;

/// <summary>
/// Servizio che indicizza i documenti dei prodotti in un Vector Store
/// generando gli embeddings tramite un servizio di text embedding.
/// </summary>
public class DocumentIndexer
{
    private readonly ITextEmbeddingGenerationService _embeddingService;
    private readonly VectorStoreCollection<string, ProductChunk> _collection;

    private const int ChunkSize = 2000;
    private const int NoChunkThreshold = 2000;
    private const int BatchSize = 20;
    private const int MaxEmbeddingInputLength = 32000;

    /// <summary>
    /// Crea un DocumentIndexer.
    /// </summary>
    public DocumentIndexer(
        ITextEmbeddingGenerationService embeddingService,
        VectorStoreCollection<string, ProductChunk> collection)
    {
        _embeddingService = embeddingService;
        _collection = collection;
    }

    /// <summary>
    /// Collezione per accesso diretto (search).
    /// </summary>
    public VectorStoreCollection<string, ProductChunk> Collection => _collection;

    /// <summary>
    /// Indicizza tutti i prodotti.
    /// </summary>
    public async Task<int> IndexProductsAsync(List<DirectoryScanner.ScannedProduct> products)
    {
        await _collection.EnsureCollectionExistsAsync(CancellationToken.None);

        var totalChunks = 0;
        var chunkBatch = new List<ProductChunk>();

        foreach (var product in products)
        {
            Console.WriteLine($"  Indicizzazione: {product.Name}...");

            foreach (var file in product.Files)
            {
                var chunks = ChunkContent(file.Content);

                for (int i = 0; i < chunks.Count; i++)
                {
                    var text = chunks[i].Length > MaxEmbeddingInputLength
                        ? chunks[i][..MaxEmbeddingInputLength]
                        : chunks[i];

                    chunkBatch.Add(new ProductChunk
                    {
                        Id = $"{file.RelativePath}#{i}",
                        ProductName = file.ProductName,
                        FilePath = file.RelativePath,
                        Content = text,
                    });

                    totalChunks++;

                    if (chunkBatch.Count >= BatchSize)
                    {
                        await GenerateAndUpsertBatchAsync(chunkBatch);
                        chunkBatch.Clear();
                        Console.Write(".");
                    }
                }
            }
        }

        if (chunkBatch.Count > 0)
        {
            await GenerateAndUpsertBatchAsync(chunkBatch);
            Console.Write(".");
        }

        Console.WriteLine($"\n  Indicizzazione completata: {totalChunks} chunk.\n");
        return totalChunks;
    }

    private async Task GenerateAndUpsertBatchAsync(List<ProductChunk> chunks)
    {
        var texts = chunks.Select(c => c.Content).ToList();

        try
        {
            var embeddings = await _embeddingService.GenerateEmbeddingsAsync(texts);

            for (int i = 0; i < chunks.Count; i++)
                chunks[i].Embedding = embeddings[i];

            foreach (var chunk in chunks)
                await _collection.UpsertAsync(chunk, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n  ERRORE embedding/upsert: {ex.Message}");
            throw;
        }
    }

    internal static List<string> ChunkContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new List<string>();

        if (content.Length <= NoChunkThreshold)
            return new List<string> { content.Trim() };

        var paragraphs = content
            .Split(["\r\n\r\n", "\n\n"], StringSplitOptions.None)
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToList();

        var chunks = new List<string>();
        var currentChunk = new List<string>();
        var currentLength = 0;

        foreach (var para in paragraphs)
        {
            if (currentLength + para.Length + 2 > ChunkSize && currentChunk.Count > 0)
            {
                chunks.Add(string.Join("\n\n", currentChunk));
                currentChunk.Clear();
                currentLength = 0;
            }

            currentChunk.Add(para);
            currentLength += para.Length + 2;
        }

        if (currentChunk.Count > 0)
            chunks.Add(string.Join("\n\n", currentChunk));

        return chunks;
    }
}
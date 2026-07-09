using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Embeddings;
using Microsoft.SemanticKernel.Connectors.InMemory;
using ProductSemanticSearch.Models;
using ProductSemanticSearch.Services;

// ════════════════════════════════════════════════════════════════
// ProductSemanticSearch — Ricerca semantica su directory prodotti
//
// Utilizzo: dotnet run -- <directory_prodotti>
// ════════════════════════════════════════════════════════════════

// ───── 1. PARSE ARGOMENTI ─────

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

var productsDir = args[0];

string? apiKey = null;
for (int i = 1; i < args.Length; i++)
{
    if (args[i] == "--apikey" && i + 1 < args.Length)
        apiKey = args[++i];
}

apiKey ??= Environment.GetEnvironmentVariable("OPENAI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine("ERRORE: OPENAI_API_KEY non impostata. Usa --apikey <chiave> o variabile d'ambiente.");
    return 1;
}

// ───── 2. CONFIGURAZIONE SEMANTIC KERNEL ─────

Console.WriteLine("\nConfigurazione Semantic Kernel...");

var kernel = Kernel.CreateBuilder()
    .AddOpenAITextEmbeddingGeneration(
        modelId: "text-embedding-3-small",
        apiKey: apiKey)
    .Build();

// Vector Store in memoria + collezione
var vectorStore = new InMemoryVectorStore();
var collection = vectorStore.GetCollection<string, ProductChunk>("products");

// ───── 3. SCANSIONE E INDICIZZAZIONE ─────

var scanner = new DirectoryScanner();
var embeddingService = kernel.GetRequiredService<ITextEmbeddingGenerationService>();

var indexer = new DocumentIndexer(embeddingService, collection);

List<DirectoryScanner.ScannedProduct>? products = null;

async Task IndexAllAsync()
{
    products = scanner.ScanProducts(productsDir);
    if (products.Count == 0)
    {
        Console.WriteLine("Nessun prodotto trovato. Verifica la directory.");
        return;
    }
    Console.WriteLine("Generazione embeddings e indicizzazione...");
    await indexer.IndexProductsAsync(products);
}

await IndexAllAsync();

// ───── 4. SERVIZIO DI RICERCA ─────

var searchService = new SearchService(embeddingService, collection);

// ───── 5. CLI INTERATTIVA ─────

Console.WriteLine("""
╔════════════════════════════════════════════════╗
║  Ricerca semantica pronta!                     ║
║  Scrivi una query o /help per i comandi.       ║
╚════════════════════════════════════════════════╝
""");

while (true)
{
    Console.Write("\n❯ ");
    var input = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(input))
        continue;

    switch (input.ToLowerInvariant())
    {
        case "/quit":
        case "/exit":
        case "/q":
            Console.WriteLine("Arrivederci!");
            return 0;

        case "/help":
        case "/h":
            PrintHelp();
            continue;

        case "/info":
        case "/i":
            PrintInfo(products);
            continue;

        case "/reset":
        case "/r":
            Console.WriteLine("Re-indicizzazione in corso...");
            vectorStore.Dispose();
            vectorStore = new InMemoryVectorStore();
            collection = vectorStore.GetCollection<string, ProductChunk>("products");
            indexer = new DocumentIndexer(embeddingService, collection);
            await IndexAllAsync();
            searchService = new SearchService(embeddingService, collection);
            continue;
    }

    try
    {
        var results = await searchService.SearchAsync(input, topResults: 8);

        if (results.Count == 0)
        {
            Console.WriteLine("  Nessun risultato trovato. Prova con altri termini.");
            continue;
        }

        Console.WriteLine($"\n  Trovati {results.Count} risultati per: \"{input}\"");
        Console.WriteLine(new string('─', 70));

        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            Console.WriteLine($"\n  [{i + 1}] {r.ProductName}  (similarit\u00e0: {r.Score * 100:F1}%)");
            Console.WriteLine($"       File: {r.FilePath}");
            Console.WriteLine($"       {r.Content}");
        }

        Console.WriteLine(new string('─', 70));
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  ERRORE: {ex.Message}");
    }
}

// ───── FUNZIONI DI SUPPORTO ─────

static void PrintUsage()
{
    Console.WriteLine("""
╔══════════════════════════════════════════════════════════╗
║        Product Semantic Search — CLI                    ║
╠══════════════════════════════════════════════════════════╣
║                                                         ║
║   Utilizzo:                                             ║
║     dotnet run -- <directory_prodotti>                  ║
║                                                         ║
║   Esempio:                                              ║
║     dotnet run -- ./sample_products                     ║
║                                                         ║
║   Comandi interattivi:                                  ║
║     <query>          Cerca prodotti semanticamente      ║
║     /help            Mostra questo help                 ║
║     /info            Mostra statistiche indici          ║
║     /reset           Re-indicizza da capo               ║
║     /quit o /exit    Esci                               ║
║                                                         ║
╚══════════════════════════════════════════════════════════╝
""");
}
static void PrintHelp()   { Console.WriteLine("Comandi: <query> | /help | /info | /reset | /quit"); }
static void PrintInfo(List<DirectoryScanner.ScannedProduct>? products)
{
    if (products == null || products.Count == 0)
    {
        Console.WriteLine("  Nessun prodotto indicizzato.");
        return;
    }

    var totalFiles = products.Sum(p => p.Files.Count);
    var totalChars = products.Sum(p => p.Files.Sum(f => f.Content.Length));

    Console.WriteLine($"\n  Statistiche indice:");
    Console.WriteLine($"  Prodotti:      {products.Count}");
    Console.WriteLine($"  File totali:   {totalFiles}");
    Console.WriteLine($"  Caratteri:     {totalChars:N0}");

    Console.WriteLine($"\n  Prodotti:");
    foreach (var p in products.OrderBy(p => p.Name))
    {
        var fc = p.Files.Count;
        var cc = p.Files.Sum(f => f.Content.Length);
        Console.WriteLine($"    - {p.Name,-20} {fc,3} file  {cc,7:N0} caratteri");
    }
}

public partial class Program { }
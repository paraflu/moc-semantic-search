namespace ProductSemanticSearch.Services;

/// <summary>
/// Scansiona una directory radice e scopre la struttura dei prodotti.
///
/// La convenzione è:
///   <radice>/
///     NomeProdotto1/
///       file1.md
///       file2.txt
///       sottocartella/
///         file3.md
///     NomeProdotto2/
///       ...
///
/// Ogni sottodirectory di primo livello e' considerata un prodotto.
/// Vengono letti tutti i file di testo con estensione supportata,
/// inclusi quelli in sottodirectory annidate.
/// </summary>
public class DirectoryScanner
{
    /// <summary>Estensioni file supportate per l'indicizzazione.</summary>
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".rst", ".adoc",
        ".cs", ".py", ".js", ".ts", ".html", ".css", ".scss", ".less",
        ".json", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf",
        ".sh", ".bat", ".ps1", ".sql", ".rb", ".go", ".java", ".kt", ".swift", ".rs",
        ".dockerfile", ".csproj", ".sln", ".props", ".targets",
        ".csv", ".tsv",
        ".log",
    };

    // ──────────────────────────────────────────────
    // Record di output
    // ──────────────────────────────────────────────

    /// <summary>Un singolo file di un prodotto.</summary>
    /// <param name="ProductName">Nome del prodotto padre.</param>
    /// <param name="RelativePath">Percorso relativo rispetto alla radice.</param>
    /// <param name="Content">Contenuto testuale del file.</param>
    public record ProductFile(string ProductName, string RelativePath, string Content);

    /// <summary>Un prodotto con tutti i suoi file.</summary>
    /// <param name="Name">Nome del prodotto (nome della cartella).</param>
    /// <param name="DirectoryPath">Percorso assoluto della cartella prodotto.</param>
    /// <param name="Files">Lista dei file trovati.</param>
    public record ScannedProduct(string Name, string DirectoryPath, List<ProductFile> Files);

    // ──────────────────────────────────────────────
    // Costanti
    // ──────────────────────────────────────────────

    /// <summary>Dimensione massima in byte per file (10 MB).</summary>
    private const long MaxFileSize = 10 * 1024 * 1024;

    /// <summary>Estensioni ignorate esplicitamente (binari, immagini, etc.).</summary>
    private static readonly HashSet<string> IgnoredExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".so", ".dylib", ".bin", ".dat",
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".svg", ".ico", ".webp",
        ".mp3", ".mp4", ".avi", ".mov", ".wav", ".flac", ".ogg",
        ".zip", ".tar", ".gz", ".rar", ".7z",
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".woff", ".woff2", ".ttf", ".eot",
        ".o", ".a", ".lib", ".obj",
        ".pdb", ".ds_store", ".gitkeep",
    };

    // ──────────────────────────────────────────────
    // Metodi pubblici
    // ──────────────────────────────────────────────

    /// <summary>
    /// Scansiona la directory radice e restituisce la lista dei prodotti trovati.
    /// </summary>
    /// <param name="rootDir">Percorso assoluto o relativo della directory radice.</param>
    /// <returns>Lista di prodotti con i loro file.</returns>
    public List<ScannedProduct> ScanProducts(string rootDir)
    {
        if (!Directory.Exists(rootDir))
            throw new DirectoryNotFoundException($"Directory non trovata: {rootDir}");

        var resolvedRoot = Path.GetFullPath(rootDir);
        Console.WriteLine($"\nScansione directory: {resolvedRoot}");

        var products = new List<ScannedProduct>();

        // Ogni sottodirectory di primo livello = un prodotto
        foreach (var productDir in Directory.GetDirectories(resolvedRoot))
        {
            var productName = Path.GetFileName(productDir);

            // Salta directory nascoste / di sistema
            if (productName.StartsWith('.') || productName.StartsWith('_'))
                continue;

            var files = ScanFiles(productDir, resolvedRoot, productName);

            if (files.Count > 0)
            {
                products.Add(new ScannedProduct(productName, productDir, files));
                Console.WriteLine($"  Trovato prodotto '{productName}' — {files.Count} file");
            }
            else
            {
                Console.WriteLine($"  Prodotto '{productName}' — nessun file indicizzabile");
            }
        }

        Console.WriteLine($"\nTotale: {products.Count} prodotti trovati.\n");
        return products;
    }

    // ──────────────────────────────────────────────
    // Metodi privati
    // ──────────────────────────────────────────────

    /// <summary>
    /// Scansiona ricorsivamente una directory prodotto e raccoglie i file di testo.
    /// </summary>
    private List<ProductFile> ScanFiles(string dir, string rootDir, string productName)
    {
        var files = new List<ProductFile>();

        try
        {
            foreach (var filePath in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(filePath);

                // Salta formati non supportati
                if (!SupportedExtensions.Contains(ext))
                    continue;

                // Salta file troppo grandi
                var fileInfo = new FileInfo(filePath);
                if (fileInfo.Length > MaxFileSize)
                {
                    Console.WriteLine($"    SKIP (troppo grande): {GetRelativePath(filePath, rootDir)} ({fileInfo.Length / 1024 / 1024} MB)");
                    continue;
                }

                // Salta file binari
                if (IsBinary(filePath))
                    continue;

                try
                {
                    var content = File.ReadAllText(filePath);
                    if (string.IsNullOrWhiteSpace(content))
                        continue;

                    var relativePath = GetRelativePath(filePath, rootDir);
                    files.Add(new ProductFile(productName, relativePath, content));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"    ERRORE lettura: {filePath} — {ex.Message}");
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            Console.WriteLine($"    ACCESSO NEGATO: {dir}");
        }

        return files;
    }

    /// <summary>
    /// Verifica se un file e' probabilmente binario controllando
    /// i primi byte per caratteri null.
    /// </summary>
    private static bool IsBinary(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            var buffer = new byte[Math.Min(stream.Length, 8192)];
            var read = stream.Read(buffer, 0, buffer.Length);

            for (int i = 0; i < read; i++)
            {
                // Carattere null -> probabile binario
                if (buffer[i] == 0)
                    return true;
            }
        }
        catch { /* se non possiamo leggere, trattiamo come non binario */ }

        return false;
    }

    /// <summary>
    /// Calcola il percorso relativo di un file rispetto alla radice.
    /// </summary>
    private static string GetRelativePath(string fullPath, string rootDir)
    {
        var root = rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? fullPath[root.Length..]
            : fullPath;
    }
}

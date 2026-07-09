using Microsoft.Extensions.VectorData;

namespace ProductSemanticSearch.Models;

/// <summary>
/// Modello dati per un chunk di documento indicizzato nel Vector Store.
///
/// Ogni chunk rappresenta una porzione (tipicamente un file o parte di esso)
/// appartenente a un prodotto specifico, con il relativo embedding vettoriale
/// che permette la ricerca semantica.
///
/// Gli attributi [VectorStore*] definiscono il mapping con il
/// schema del Vector Store (InMemory in questo caso):
///   - [VectorStoreKey]    -> chiave primaria univoca
///   - [VectorStoreData]   -> metadati testuali (nome prodotto, path, contenuto)
///   - [VectorStoreVector] -> embedding vettoriale a 1536 dimensioni
/// </summary>
public class ProductChunk
{
    /// <summary>ID univoco del chunk (es. "Laptop/description.md#0").</summary>
    [VectorStoreKey]
    public string Id { get; set; } = string.Empty;

    /// <summary>Nome del prodotto a cui appartiene questo chunk.</summary>
    [VectorStoreData]
    public string ProductName { get; set; } = string.Empty;

    /// <summary>Percorso relativo del file originale (es. "Laptop/specifiche/prezzo.md").</summary>
    [VectorStoreData]
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Contenuto testuale del chunk (usato per la generazione dell'embedding).</summary>
    [VectorStoreData]
    public string Content { get; set; } = string.Empty;

    /// <summary>Vettore embedding a 1536 dimensioni generato dal modello.</summary>
    [VectorStoreVector(1536)]
    public ReadOnlyMemory<float> Embedding { get; set; }
}

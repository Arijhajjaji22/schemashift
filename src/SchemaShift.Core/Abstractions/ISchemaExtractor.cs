using SchemaShift.Core.Model;

namespace SchemaShift.Core.Abstractions;

/// <summary>Lit les métadonnées (jamais les données) d'un SGBD et les convertit en modèle canonique.</summary>
public interface ISchemaExtractor
{
    string Dialect { get; }
    Task<DatabaseSchema> ExtractAsync(string connectionString, CancellationToken ct = default);
}
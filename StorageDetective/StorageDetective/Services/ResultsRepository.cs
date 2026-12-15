using Microsoft.Data.Sqlite;
using StorageDetective.Models;

namespace StorageDetective.Services;

public sealed class ResultsRepository
{
    private readonly string _connectionString;
    public ResultsRepository(string databasePath) =>
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();

    public async Task<List<ScanEntry>> SearchAsync(string scope, string kind, string searchText, int limit = 5000)
    {
        var rows = new List<ScanEntry>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var filters = new List<string>();
        if (scope != "Both") filters.Add("root_name = $scope");
        if (kind != "All") filters.Add("kind = $kind");
        if (!string.IsNullOrWhiteSpace(searchText)) filters.Add("(name LIKE $search OR path LIKE $search)");
        string where = filters.Count == 0 ? "" : "WHERE " + string.Join(" AND ", filters);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT id,root_name,name,kind,size_bytes,modified_unix,path
            FROM entries {where} ORDER BY size_bytes DESC LIMIT $limit;
            """;
        if (scope != "Both") command.Parameters.AddWithValue("$scope", scope);
        if (kind != "All") command.Parameters.AddWithValue("$kind", kind);
        if (!string.IsNullOrWhiteSpace(searchText)) command.Parameters.AddWithValue("$search", $"%{searchText}%");
        command.Parameters.AddWithValue("$limit", limit);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ScanEntry
            {
                Id = reader.GetInt64(0), RootName = reader.GetString(1), Name = reader.GetString(2),
                Kind = reader.GetString(3), SizeBytes = reader.GetInt64(4),
                ModifiedUnix = reader.GetDouble(5), Path = reader.GetString(6)
            });
        }
        return rows;
    }
}

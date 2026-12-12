using System.IO;
using System.Security.Cryptography;
using System.Text;
using ClipMind2.Models;
using Microsoft.Data.Sqlite;

namespace ClipMind2.Services;

/// <summary>
/// SQLite を用いてクリップボード履歴を永続化・検索・管理するサービス。
/// </summary>
public class DatabaseService : IDisposable
{
    private readonly string _connectionString;
    private readonly SqliteConnection? _keepAliveConnection;

    public DatabaseService(string? dbPath = null)
    {
        if (string.IsNullOrEmpty(dbPath))
        {
            var appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClipMind2");
            Directory.CreateDirectory(appDataDir);
            dbPath = Path.Combine(appDataDir, "history.db");
        }

        _connectionString = $"Data Source={dbPath}";

        // インメモリDBの場合は接続を維持しないとテーブルが消えるため保持する
        if (dbPath == ":memory:" || dbPath.Contains("mode=memory", StringComparison.OrdinalIgnoreCase))
        {
            _keepAliveConnection = new SqliteConnection(_connectionString);
            _keepAliveConnection.Open();
        }

        InitializeDatabase();
    }

    private SqliteConnection CreateConnection()
    {
        if (_keepAliveConnection != null) return _keepAliveConnection;
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private void ReleaseConnection(SqliteConnection conn)
    {
        if (_keepAliveConnection == null)
        {
            conn.Dispose();
        }
    }

    private void InitializeDatabase()
    {
        var conn = CreateConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS clipboard_history (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Content TEXT NOT NULL,
                    ContentHash TEXT NOT NULL,
                    SourceApp TEXT NOT NULL DEFAULT '',
                    IsPinned INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL,
                    UpdatedAt TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS idx_clipboard_hash ON clipboard_history(ContentHash);
                CREATE INDEX IF NOT EXISTS idx_clipboard_updated ON clipboard_history(IsPinned DESC, UpdatedAt DESC);
                """;
            cmd.ExecuteNonQuery();
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    /// <summary>
    /// クリップボードのテキストを履歴に追加または重複更新し、上限を超えた非ピン留め履歴を削除します。
    /// </summary>
    public void AddOrUpdate(string content, string sourceApp, int maxHistoryCount = 500)
    {
        if (string.IsNullOrEmpty(content)) return;

        var hash = ComputeSha256(content);
        var now = DateTime.UtcNow.ToString("O");
        var conn = CreateConnection();
        try
        {
            using var tx = conn.BeginTransaction();

            // 重複チェック
            long? existingId = null;
            using (var checkCmd = conn.CreateCommand())
            {
                checkCmd.Transaction = tx;
                checkCmd.CommandText = "SELECT Id FROM clipboard_history WHERE ContentHash = @hash LIMIT 1";
                checkCmd.Parameters.AddWithValue("@hash", hash);
                var result = checkCmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                {
                    existingId = Convert.ToInt64(result);
                }
            }

            if (existingId.HasValue)
            {
                using var updateCmd = conn.CreateCommand();
                updateCmd.Transaction = tx;
                updateCmd.CommandText = """
                    UPDATE clipboard_history
                    SET UpdatedAt = @now, SourceApp = @sourceApp
                    WHERE Id = @id
                    """;
                updateCmd.Parameters.AddWithValue("@now", now);
                updateCmd.Parameters.AddWithValue("@sourceApp", sourceApp ?? string.Empty);
                updateCmd.Parameters.AddWithValue("@id", existingId.Value);
                updateCmd.ExecuteNonQuery();
            }
            else
            {
                using var insertCmd = conn.CreateCommand();
                insertCmd.Transaction = tx;
                insertCmd.CommandText = """
                    INSERT INTO clipboard_history (Content, ContentHash, SourceApp, IsPinned, CreatedAt, UpdatedAt)
                    VALUES (@content, @hash, @sourceApp, 0, @now, @now)
                    """;
                insertCmd.Parameters.AddWithValue("@content", content);
                insertCmd.Parameters.AddWithValue("@hash", hash);
                insertCmd.Parameters.AddWithValue("@sourceApp", sourceApp ?? string.Empty);
                insertCmd.Parameters.AddWithValue("@now", now);
                insertCmd.ExecuteNonQuery();
            }

            // 上限を超えた非ピン留めレコードを削除
            if (maxHistoryCount > 0)
            {
                using var trimCmd = conn.CreateCommand();
                trimCmd.Transaction = tx;
                trimCmd.CommandText = """
                    DELETE FROM clipboard_history
                    WHERE IsPinned = 0 AND Id NOT IN (
                        SELECT Id FROM clipboard_history
                        WHERE IsPinned = 0
                        ORDER BY UpdatedAt DESC
                        LIMIT @limit
                    )
                    """;
                trimCmd.Parameters.AddWithValue("@limit", maxHistoryCount);
                trimCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    /// <summary>
    /// 検索キーワード（スペース区切りAND検索）に一致する履歴をピン留め優先・更新日時降順で取得します。
    /// </summary>
    public List<ClipboardItem> Search(string? query = null, int limit = 200)
    {
        var conn = CreateConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            var sql = new StringBuilder("SELECT Id, Content, ContentHash, SourceApp, IsPinned, CreatedAt, UpdatedAt FROM clipboard_history");

            var terms = string.IsNullOrWhiteSpace(query)
                ? []
                : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (terms.Length > 0)
            {
                sql.Append(" WHERE ");
                for (int i = 0; i < terms.Length; i++)
                {
                    if (i > 0) sql.Append(" AND ");
                    sql.Append($"Content LIKE @term{i} ESCAPE '\\'");
                    var escaped = terms[i].Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
                    cmd.Parameters.AddWithValue($"@term{i}", $"%{escaped}%");
                }
            }

            sql.Append(" ORDER BY IsPinned DESC, UpdatedAt DESC LIMIT @limit");
            cmd.Parameters.AddWithValue("@limit", limit);
            cmd.CommandText = sql.ToString();

            var items = new List<ClipboardItem>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new ClipboardItem
                {
                    Id = reader.GetInt64(0),
                    Content = reader.GetString(1),
                    ContentHash = reader.GetString(2),
                    SourceApp = reader.GetString(3),
                    IsPinned = reader.GetInt64(4) == 1,
                    CreatedAt = DateTime.Parse(reader.GetString(5)).ToLocalTime(),
                    UpdatedAt = DateTime.Parse(reader.GetString(6)).ToLocalTime()
                });
            }
            return items;
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    /// <summary>
    /// 指定された履歴のピン留め状態を切り替えます。
    /// </summary>
    public void TogglePin(long id)
    {
        var conn = CreateConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE clipboard_history SET IsPinned = CASE WHEN IsPinned = 1 THEN 0 ELSE 1 END WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    /// <summary>
    /// 指定された履歴を1件削除します。
    /// </summary>
    public void Delete(long id)
    {
        var conn = CreateConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM clipboard_history WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    /// <summary>
    /// ピン留めされていない履歴をすべて削除します。
    /// </summary>
    public void ClearUnpinned()
    {
        var conn = CreateConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM clipboard_history WHERE IsPinned = 0";
            cmd.ExecuteNonQuery();
        }
        finally
        {
            ReleaseConnection(conn);
        }
    }

    private static string ComputeSha256(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes);
    }

    public void Dispose()
    {
        _keepAliveConnection?.Dispose();
    }
}

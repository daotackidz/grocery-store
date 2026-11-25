using System.Net;
using System.Threading.Channels;
using GroceryStore.Api.Domain;
using Npgsql;
using NpgsqlTypes;

namespace GroceryStore.Api.Infrastructure.Audit;

public class AuditEntry
{
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public long? UserId { get; init; }
    public string? Username { get; init; }
    public string? UserRole { get; init; }
    public long? StoreId { get; init; }
    public AuditSource Source { get; init; }
    public IPAddress? Ip { get; init; }
    public string? UserAgent { get; init; }
    public string Action { get; init; } = "";
    public AuditGroup Group { get; init; }
    public string ActionText { get; init; } = "";
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
    public AuditResult Result { get; init; }
    public AuditLevel Level { get; init; }
    public int? HttpStatus { get; init; }
    public string? ErrorCode { get; init; }
    public string? Message { get; init; }
    public string? ChangesJson { get; init; }
    public string CorrelationId { get; init; } = "";
    public string? HttpMethod { get; init; }
    public string? Path { get; init; }
    public int? DurationMs { get; init; }
}

public interface IAuditWriter
{
    /// <summary>Đẩy vào hàng đợi, không bao giờ ném lỗi (BR-51).</summary>
    void Write(AuditEntry entry);
}

public class AuditWriter(ILogger<AuditWriter> logger) : IAuditWriter
{
    private readonly Channel<AuditEntry> _channel = Channel.CreateBounded<AuditEntry>(
        new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });
    private long _enqueued;
    private long _written;

    internal ChannelReader<AuditEntry> Reader => _channel.Reader;
    internal void Complete() => _channel.Writer.TryComplete();
    internal void MarkWritten(int count) => Interlocked.Add(ref _written, count);

    public void Write(AuditEntry entry)
    {
        try
        {
            if (_channel.Writer.TryWrite(entry)) Interlocked.Increment(ref _enqueued);
            else logger.LogWarning("Hàng đợi audit đầy, bỏ dòng {Action}", entry.Action);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không đưa được dòng audit vào hàng đợi");
        }
    }

    /// <summary>Chờ ghi xong các dòng đã xếp hàng (dùng trong test).</summary>
    public async Task FlushAsync()
    {
        while (Interlocked.Read(ref _written) < Interlocked.Read(ref _enqueued)) await Task.Delay(10);
    }
}

/// <summary>Ghi theo lô bằng kết nối riêng, tách khỏi DbContext/transaction nghiệp vụ.</summary>
public class AuditBackgroundService(AuditWriter writer, NpgsqlDataSource dataSource, ILogger<AuditBackgroundService> logger) : BackgroundService
{
    private const string Sql = """
        insert into audit_logs (created_at, user_id, username, user_role, store_id, source, ip, user_agent, action, action_group,
          action_text, entity_type, entity_id, result, level, http_status, error_code, message, changes, correlation_id,
          http_method, path, duration_ms)
        values (@created_at, @user_id, @username, @user_role, @store_id, @source, @ip, @user_agent, @action, @action_group,
          @action_text, @entity_type, @entity_id, @result, @level, @http_status, @error_code, @message, @changes, @correlation_id,
          @http_method, @path, @duration_ms)
        """;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = writer.Reader;
        var batch = new List<AuditEntry>(200);
        while (await reader.WaitToReadAsync(CancellationToken.None))
        {
            batch.Clear();
            while (batch.Count < 200 && reader.TryRead(out var entry)) batch.Add(entry);
            if (batch.Count == 0) continue;
            try
            {
                await InsertAsync(batch);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Không ghi được {Count} dòng audit", batch.Count);
            }
            finally
            {
                writer.MarkWritten(batch.Count);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        writer.Complete();
        await base.StopAsync(cancellationToken);
    }

    private async Task InsertAsync(List<AuditEntry> entries)
    {
        await using var batch = dataSource.CreateBatch();
        foreach (var e in entries)
        {
            var cmd = new NpgsqlBatchCommand(Sql);
            void P(string name, NpgsqlDbType type, object? value) =>
                cmd.Parameters.Add(new NpgsqlParameter(name, type) { Value = value ?? DBNull.Value });
            P("created_at", NpgsqlDbType.TimestampTz, e.CreatedAt);
            P("user_id", NpgsqlDbType.Bigint, e.UserId);
            P("username", NpgsqlDbType.Varchar, e.Username);
            P("user_role", NpgsqlDbType.Varchar, e.UserRole);
            P("store_id", NpgsqlDbType.Bigint, e.StoreId);
            P("source", NpgsqlDbType.Varchar, e.Source.ToString());
            P("ip", NpgsqlDbType.Inet, e.Ip);
            P("user_agent", NpgsqlDbType.Varchar, e.UserAgent);
            P("action", NpgsqlDbType.Varchar, e.Action);
            P("action_group", NpgsqlDbType.Varchar, e.Group.ToString());
            P("action_text", NpgsqlDbType.Varchar, e.ActionText);
            P("entity_type", NpgsqlDbType.Varchar, e.EntityType);
            P("entity_id", NpgsqlDbType.Varchar, e.EntityId);
            P("result", NpgsqlDbType.Varchar, e.Result.ToString());
            P("level", NpgsqlDbType.Varchar, e.Level.ToString());
            P("http_status", NpgsqlDbType.Smallint, e.HttpStatus is { } s ? (short)s : null);
            P("error_code", NpgsqlDbType.Varchar, e.ErrorCode);
            P("message", NpgsqlDbType.Varchar, e.Message);
            P("changes", NpgsqlDbType.Jsonb, e.ChangesJson);
            P("correlation_id", NpgsqlDbType.Varchar, e.CorrelationId);
            P("http_method", NpgsqlDbType.Varchar, e.HttpMethod);
            P("path", NpgsqlDbType.Varchar, e.Path);
            P("duration_ms", NpgsqlDbType.Integer, e.DurationMs);
            batch.BatchCommands.Add(cmd);
        }
        await batch.ExecuteNonQueryAsync();
    }
}

/// <summary>Tạo partition audit_logs cho tháng hiện tại và 2 tháng tới (02 mục 8b); dòng của tháng đó đã nằm ở default thì chuyển ra.</summary>
public class AuditPartitionService(NpgsqlDataSource dataSource, ILogger<AuditPartitionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromHours(24);
            try
            {
                await EnsurePartitionsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Không tạo được partition audit_logs");
                delay = TimeSpan.FromMinutes(1);
            }
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    public async Task EnsurePartitionsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i <= 2; i++)
        {
            var from = firstOfMonth.AddMonths(i);
            var to = from.AddMonths(1);
            var name = $"audit_logs_{from:yyyy_MM}";
            var lo = $"'{from:yyyy-MM-dd} 00:00:00+00'";
            var hi = $"'{to:yyyy-MM-dd} 00:00:00+00'";
            await using var conn = await dataSource.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);
            async Task<object?> Run(string sql)
            {
                await using var cmd = new NpgsqlCommand(sql, conn, tx);
                return await cmd.ExecuteScalarAsync(ct);
            }

            await Run("lock table audit_logs in access exclusive mode");
            if ((bool)(await Run($"select to_regclass('{name}') is not null"))!) continue;
            var inDefault = (bool)(await Run(
                $"select exists (select 1 from audit_logs_default where created_at >= {lo} and created_at < {hi})"))!;
            if (!inDefault)
            {
                await Run($"create table {name} partition of audit_logs for values from ({lo}) to ({hi})");
            }
            else
            {
                // Default đã có dòng của tháng này nên không tạo partition trực tiếp được; bảng audit chặn delete (append-only)
                // nên tách default cũ ra, tạo partition + default mới rồi nạp lại dòng cũ, tất cả trong một transaction.
                await Run("alter table audit_logs detach partition audit_logs_default");
                await Run("alter table audit_logs_default rename to audit_logs_default_old");
                await Run("create table audit_logs_default partition of audit_logs default");
                await Run($"create table {name} partition of audit_logs for values from ({lo}) to ({hi})");
                await Run("insert into audit_logs overriding system value select * from audit_logs_default_old");
                await Run("drop table audit_logs_default_old");
            }
            await tx.CommitAsync(ct);
        }
    }
}

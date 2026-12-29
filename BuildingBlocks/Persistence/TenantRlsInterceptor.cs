using System.Data;
using System.Data.Common;
using EduCore.BuildingBlocks.Domain.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EduCore.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Enforces transaction-local PostgreSQL RLS session variables (`set_config(..., true)`)
/// on every transaction started via EF Core (SEC-TEN-002 / SRS §10.4).
///
/// Using `is_local = true` guarantees pooled connections NEVER leak a prior request's
/// tenant_id after COMMIT/ROLLBACK. When ITenantContext is unresolved, app.tenant_id is
/// explicitly cleared to '' so PostgreSQL policies written with
/// `NULLIF(current_setting('app.tenant_id', true), '')::uuid` FAIL CLOSED.
/// </summary>
public sealed class TenantRlsInterceptor(ITenantContext tenantContext, ICurrentActor currentActor)
    : DbTransactionInterceptor
{
    public override DbTransaction TransactionStarted(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result)
    {
        ApplySessionVariables(connection, result);
        return base.TransactionStarted(connection, eventData, result);
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        await ApplySessionVariablesAsync(connection, result, cancellationToken);
        return await base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
    }

    private void ApplySessionVariables(DbConnection connection, DbTransaction transaction)
    {
        if (connection.State != ConnectionState.Open)
        {
            return;
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        ConfigureCommand(command);
        command.ExecuteNonQuery();
    }

    private async Task ApplySessionVariablesAsync(
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        if (connection.State != ConnectionState.Open)
        {
            return;
        }

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        ConfigureCommand(command);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private void ConfigureCommand(DbCommand command)
    {
        string tenantValue = tenantContext.IsResolved && tenantContext.TenantId.HasValue
            ? tenantContext.TenantId.Value.ToString("D")
            : string.Empty;

        string branchValue = tenantContext.IsResolved && tenantContext.BranchId.HasValue
            ? tenantContext.BranchId.Value.ToString("D")
            : string.Empty;

        string actorValue = currentActor.UserId?.ToString("D") ?? currentActor.ActorType;
        string userIdValue = currentActor.UserId?.ToString("D") ?? string.Empty;
        string platformScope = tenantContext.IsResolved && tenantContext.IsPlatformScope ? "true" : "false";

        command.CommandText = """
            SELECT
                set_config('app.tenant_id', @tenant_id, true),
                set_config('app.branch_id', @branch_id, true),
                set_config('app.actor_id', @actor_id, true),
                set_config('app.user_id', @user_id, true),
                set_config('app.platform_scope', @platform_scope, true);
            """;

        AddParameter(command, "tenant_id", tenantValue);
        AddParameter(command, "branch_id", branchValue);
        AddParameter(command, "actor_id", actorValue);
        AddParameter(command, "user_id", userIdValue);
        AddParameter(command, "platform_scope", platformScope);
    }

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = DbType.String;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

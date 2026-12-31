using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Communications.Contracts;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Notification.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.DomainIntegrationEventHandlers;

/// <summary>
/// Centralized idempotent Outbox consumer turning cross-module domain events into
/// preference-aware in-app notifications, SignalR real-time alerts, and durable external dispatch jobs.
/// </summary>
public abstract class NotificationDomainEventHandlerBase(
    CommunicationsDbContext commsDb,
    IRecipientDirectoryPort recipients,
    NotificationRealtimePublisher realtime,
    ScopedTenantContext tenantContext,
    IClock clock,
    ILogger logger) : IOutboxMessageHandler
{
    public abstract string EventType { get; }
    protected abstract string Category { get; }
    protected abstract string ActionUrl { get; }
    protected abstract string BuildTitle(JsonElement root);
    protected abstract string BuildBody(JsonElement root);

    protected virtual async Task<IReadOnlyList<RecipientContactPortDto>> ResolveTargetsAsync(Guid tenantId, JsonElement root, CancellationToken ct)
    {
        if (TryGetGuid(root, "studentId", out Guid studentId))
        {
            return await recipients.ResolveStudentAndGuardiansAsync(tenantId, studentId, ct);
        }
        if (TryGetGuid(root, "employeeId", out Guid employeeId))
        {
            var emp = await recipients.ResolveEmployeeUserAsync(tenantId, employeeId, ct);
            return emp is null ? [] : [emp];
        }
        if (TryGetGuid(root, "borrowerUserId", out Guid borrowerUserId))
        {
            return await recipients.ResolveContactsByUserIdsAsync(tenantId, [borrowerUserId], ct);
        }
        if (TryGetGuid(root, "hostUserId", out Guid hostUserId))
        {
            return await recipients.ResolveContactsByUserIdsAsync(tenantId, [hostUserId], ct);
        }
        return await recipients.ResolveAudienceAsync(tenantId, TryGetGuid(root, "branchId", out Guid bid) ? bid : null, "role", ["TenantAdmin", "Principal"], ct);
    }

    public async Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(envelope.PayloadJson) ? "{}" : envelope.PayloadJson);
        var root = doc.RootElement;
        Guid tenantId = envelope.TenantId ?? (TryGetGuid(root, "tenantId", out Guid t) ? t : Guid.Empty);
        if (tenantId == Guid.Empty)
        {
            logger.LogWarning("Skipping {EventType} without tenantId (Correlation {CorrelationId}).", EventType, envelope.CorrelationId);
            return;
        }

        string sourceId = TryGetString(root, "eventId") ?? envelope.EventId.ToString("D");
        tenantContext.SetVerifiedTenant(tenantId, TryGetGuid(root, "branchId", out Guid bid) ? bid : null);

        var targets = await ResolveTargetsAsync(tenantId, root, cancellationToken);
        if (targets.Count == 0) { return; }

        string title = BuildTitle(root);
        string body = BuildBody(root);
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await commsDb.Database.BeginTransactionAsync(cancellationToken);
        var userIds = targets.Select(x => x.UserId).ToList();
        var prefs = await commsDb.UserNotificationPreferences.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && p.Category == Category)
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var pushed = new List<(Guid UserId, InAppNotification Notification)>();
        foreach (var r in targets)
        {
            string idemKey = NotificationDomainRules.BuildEventIdempotencyKey(EventType, sourceId, r.UserId, NotificationChannel.InApp);
            bool dup = await commsDb.NotificationIdempotencyRecords.AnyAsync(i => i.IdempotencyKey == idemKey, cancellationToken);
            if (dup) { continue; }

            commsDb.NotificationIdempotencyRecords.Add(new NotificationIdempotencyRecord
            {
                TenantId = tenantId,
                IdempotencyKey = idemKey,
                EventKey = EventType,
                CreatedAtUtc = now
            });

            prefs.TryGetValue(r.UserId, out var pref);
            if (pref is not null && !pref.InAppEnabled) { continue; }

            var n = new InAppNotification
            {
                TenantId = tenantId,
                RecipientUserId = r.UserId,
                Category = Category,
                Title = title.Length > 160 ? title[..160] : title,
                Body = body,
                ActionUrl = ActionUrl,
                Priority = "Normal",
                CreatedAtUtc = now
            };
            commsDb.InAppNotifications.Add(n);
            pushed.Add((r.UserId, n));
        }

        await commsDb.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        foreach (var (uid, n) in pushed)
        {
            await realtime.ReceiveNotificationAsync(tenantId, uid, new { n.Id, n.Category, n.Title, n.Body, n.ActionUrl, n.CreatedAtUtc }, cancellationToken);
        }
    }

    protected static bool TryGetGuid(JsonElement root, string name, out Guid value)
    {
        value = Guid.Empty;
        if (!root.TryGetProperty(name, out var prop)) { return false; }
        return prop.ValueKind == JsonValueKind.String && Guid.TryParse(prop.GetString(), out value);
    }

    protected static string? TryGetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
}

public sealed class StudentAbsentNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<StudentAbsentNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "StudentAbsentDetected";
    protected override string Category => "Attendance";
    protected override string ActionUrl => "/attendance";
    protected override string BuildTitle(JsonElement root) => "Attendance Alert: Student Marked Absent";
    protected override string BuildBody(JsonElement root) => $"Student absence recorded on {TryGetString(root, "attendanceDate") ?? "today"}. Please contact the institution if unexpected.";
}

public sealed class ExamResultsPublishedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<ExamResultsPublishedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "ExamResultsPublished";
    protected override string Category => "Exams";
    protected override string ActionUrl => "/learning";
    protected override string BuildTitle(JsonElement root) => "Exam Results Published";
    protected override string BuildBody(JsonElement root) => $"Results are now available for {TryGetString(root, "examTitle") ?? "your recent examination"}.";
}

public sealed class AssignmentPublishedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<AssignmentPublishedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "AssignmentPublished";
    protected override string Category => "LMS";
    protected override string ActionUrl => "/learning";
    protected override string BuildTitle(JsonElement root) => "New Assignment Published";
    protected override string BuildBody(JsonElement root) => $"A new assignment '{TryGetString(root, "title") ?? "Coursework"}' has been posted.";
}

public sealed class FeeInvoiceGeneratedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<FeeInvoiceGeneratedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "finance.invoice.generated";
    protected override string Category => "Fees";
    protected override string ActionUrl => "/finance";
    protected override string BuildTitle(JsonElement root) => "New Fee Invoice Generated";
    protected override string BuildBody(JsonElement root) => $"Invoice {TryGetString(root, "invoiceNumber") ?? ""} has been issued. View details securely inside the Finance portal.";
}

public sealed class FeeInvoiceGeneratedLegacyHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<FeeInvoiceGeneratedLegacyHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "FeeInvoiceGenerated";
    protected override string Category => "Fees";
    protected override string ActionUrl => "/finance";
    protected override string BuildTitle(JsonElement root) => "New Fee Invoice Generated";
    protected override string BuildBody(JsonElement root) => $"Invoice {TryGetString(root, "invoiceNumber") ?? ""} has been issued. View details securely inside the Finance portal.";
}

public sealed class EmployeeLeaveApprovedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<EmployeeLeaveApprovedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "EmployeeLeaveApproved";
    protected override string Category => "HR";
    protected override string ActionUrl => "/hr";
    protected override string BuildTitle(JsonElement root) => "Leave Request Approved";
    protected override string BuildBody(JsonElement root) => "Your leave request has been approved by HR management.";
}

public sealed class PayrollExecutedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<PayrollExecutedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "PayrollExecutedIntegrationEvent";
    protected override string Category => "HR";
    protected override string ActionUrl => "/payroll";
    protected override string BuildTitle(JsonElement root) => "Monthly Payroll Executed";
    protected override string BuildBody(JsonElement root) => "Payroll execution completed. No salary details are included here — view your payslip securely inside Payroll.";
}

public sealed class LibraryFineAssessedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<LibraryFineAssessedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "LibraryFineAssessed";
    protected override string Category => "Campus";
    protected override string ActionUrl => "/campus";
    protected override string BuildTitle(JsonElement root) => "Library Overdue Fine Assessed";
    protected override string BuildBody(JsonElement root) => $"An overdue fine was assessed for '{TryGetString(root, "itemTitle") ?? "a returned library copy"}'.";
}

public sealed class TransportAssignedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<TransportAssignedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "TransportAssigned";
    protected override string Category => "Campus";
    protected override string ActionUrl => "/campus";
    protected override string BuildTitle(JsonElement root) => "School Transport Assigned";
    protected override string BuildBody(JsonElement root) => "A transport route and pickup stop have been assigned. Track live updates in Campus Ops.";
}

public sealed class HostelAllocatedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<HostelAllocatedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "HostelAllocated";
    protected override string Category => "Campus";
    protected override string ActionUrl => "/campus";
    protected override string BuildTitle(JsonElement root) => "Hostel Bed Allocated";
    protected override string BuildBody(JsonElement root) => "Hostel accommodation has been allocated. Check Campus Ops for room and mess details.";
}

public sealed class GatePassIssuedNotificationHandler(CommunicationsDbContext db, IRecipientDirectoryPort r, NotificationRealtimePublisher rt, ScopedTenantContext tc, IClock c, ILogger<GatePassIssuedNotificationHandler> l)
    : NotificationDomainEventHandlerBase(db, r, rt, tc, c, l)
{
    public override string EventType => "GatePassIssued";
    protected override string Category => "Campus";
    protected override string ActionUrl => "/campus";
    protected override string BuildTitle(JsonElement root) => "Campus Gate Pass Issued";
    protected override string BuildBody(JsonElement root) => $"Gate pass {TryGetString(root, "passNumber") ?? TryGetString(root, "PassCode") ?? ""} has been issued and logged.";
}

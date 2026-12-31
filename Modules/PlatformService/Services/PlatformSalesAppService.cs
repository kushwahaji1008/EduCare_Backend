using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Platform.Services;

/// <summary>
/// Manages SaaS sales demo/trial prospects, conversion funnels, reseller/partner attribution,
/// approval separation of duties (Sales cannot self-approve resellers), and append-only
/// immutable partner commission ledger entries. Zero access to live customer ERP data.
/// </summary>
public sealed class PlatformSalesAppService(
    PlatformDbContext db,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static readonly string[] ValidPartnerTypes = ["Reseller", "Franchise", "Referral"];
    private static readonly string[] ValidStages = ["Lead", "DemoScheduled", "TrialActive", "Converted", "Lost"];

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(params string[] anyOfPermissions)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before continuing.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!anyOfPermissions.Any(authz.HasPermission))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission ({string.Join(" or ", anyOfPermissions)})."));
        }

        return (session, null);
    }

    public async Task<ServiceOutcome> ListTrialsAsync(CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformSalesTrialsManage);
        if (err is not null || session is null) { return err!; }

        bool canSeeAll = authz.HasPermission(PermissionCodes.PlatformTenantsManage);
        var query = db.PlatformTrialLeads.AsNoTracking();
        if (!canSeeAll) { query = query.Where(l => l.AssignedSalesUserId == session.UserId); }

        var leads = await query.OrderByDescending(l => l.UpdatedAtUtc).Take(100).ToListAsync(cancellationToken);
        var partnerIds = leads.Where(l => l.PartnerId.HasValue).Select(l => l.PartnerId!.Value).Distinct().ToList();
        var partners = await db.PlatformPartners.AsNoTracking()
            .Where(p => partnerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var funnel = ValidStages.Select(stage => new { stage, count = leads.Count(l => l.Stage == stage) }).ToList();
        return ServiceOutcome.Ok(new
        {
            funnel,
            pipelineMrr = leads.Where(l => l.Stage != "Lost").Sum(l => l.EstimatedMonthlyValue),
            items = leads.Select(l => new
            {
                l.Id,
                l.InstitutionName,
                l.ContactName,
                l.ContactEmail,
                l.Phone,
                l.DesiredPlanCode,
                l.Stage,
                l.AssignedSalesUserId,
                l.PartnerId,
                partnerName = l.PartnerId.HasValue ? partners.GetValueOrDefault(l.PartnerId.Value) : null,
                l.LinkedTenantId,
                l.TrialEndsAtUtc,
                l.EstimatedMonthlyValue,
                l.Notes,
                l.CreatedAtUtc,
                l.UpdatedAtUtc
            })
        });
    }

    public async Task<ServiceOutcome> CreateTrialAsync(CreateTrialLeadRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformSalesTrialsManage);
        if (err is not null || session is null) { return err!; }

        string instName = (request.InstitutionName ?? string.Empty).Trim();
        string contactName = (request.ContactName ?? string.Empty).Trim();
        string email = (request.ContactEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (instName.Length < 2 || contactName.Length < 2 || !email.Contains('@', StringComparison.Ordinal))
        {
            return ServiceOutcome.Fail(400, "INVALID_LEAD", "Invalid prospect", "Institution name, contact name, and valid email are required.");
        }

        if (request.EstimatedMonthlyValue < 0m)
        {
            return ServiceOutcome.Fail(400, "INVALID_VALUE", "Invalid value", "Estimated monthly value must be zero or positive.");
        }

        if (request.PartnerId.HasValue && !await db.PlatformPartners.AnyAsync(p => p.Id == request.PartnerId.Value, cancellationToken))
        {
            return ServiceOutcome.Fail(404, "PARTNER_NOT_FOUND", "Not found", "Selected partner does not exist.");
        }

        DateTimeOffset now = clock.UtcNow;
        var lead = new PlatformTrialLead
        {
            InstitutionName = instName,
            ContactName = contactName,
            ContactEmail = email,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            DesiredPlanCode = string.IsNullOrWhiteSpace(request.DesiredPlanCode) ? "STARTER" : request.DesiredPlanCode.Trim().ToUpperInvariant(),
            Stage = "TrialActive",
            AssignedSalesUserId = session.UserId,
            PartnerId = request.PartnerId,
            TrialEndsAtUtc = now.AddDays(Math.Clamp(request.TrialDays, 1, 90)),
            EstimatedMonthlyValue = decimal.Round(request.EstimatedMonthlyValue, 2, MidpointRounding.AwayFromZero),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.PlatformTrialLeads.Add(lead);
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.sales_trial_created", "trial_lead", lead.Id.ToString("D"),
            "succeeded", lead.DesiredPlanCode, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/sales/trials/{lead.Id}", lead);
    }

    public async Task<ServiceOutcome> UpdateTrialAsync(Guid leadId, UpdateTrialLeadRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformSalesTrialsManage);
        if (err is not null || session is null) { return err!; }

        var lead = await db.PlatformTrialLeads.FirstOrDefaultAsync(l => l.Id == leadId, cancellationToken);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Trial lead not found."); }
        if (!authz.HasPermission(PermissionCodes.PlatformTenantsManage) && lead.AssignedSalesUserId != session.UserId)
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You can only update prospects assigned to you.");
        }

        if (!string.IsNullOrWhiteSpace(request.Stage))
        {
            if (!ValidStages.Contains(request.Stage.Trim(), StringComparer.Ordinal))
            {
                return ServiceOutcome.Fail(400, "INVALID_STAGE", "Invalid stage", $"Allowed stages: {string.Join(", ", ValidStages)}.");
            }
            lead.Stage = request.Stage.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.DesiredPlanCode)) { lead.DesiredPlanCode = request.DesiredPlanCode.Trim().ToUpperInvariant(); }
        if (request.PartnerId.HasValue) { lead.PartnerId = request.PartnerId; }
        if (request.LinkedTenantId.HasValue) { lead.LinkedTenantId = request.LinkedTenantId; }
        if (request.EstimatedMonthlyValue.HasValue && request.EstimatedMonthlyValue.Value >= 0m)
        {
            lead.EstimatedMonthlyValue = decimal.Round(request.EstimatedMonthlyValue.Value, 2, MidpointRounding.AwayFromZero);
        }
        if (request.Notes is not null) { lead.Notes = request.Notes.Trim(); }
        lead.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.sales_trial_updated", "trial_lead", lead.Id.ToString("D"),
            "succeeded", lead.Stage, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(lead);
    }

    public async Task<ServiceOutcome> ListPartnersAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformSalesPartnersManage, PermissionCodes.PlatformResellersApprove);
        if (err is not null) { return err; }

        var partners = await db.PlatformPartners.AsNoTracking().OrderBy(p => p.Name).ToListAsync(cancellationToken);
        var comms = await db.PlatformPartnerCommissions.AsNoTracking().ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(partners.Select(p =>
        {
            decimal accrued = comms.Where(c => c.PartnerId == p.Id && c.EntryType == "Accrual").Sum(c => c.CommissionAmount);
            decimal paid = comms.Where(c => c.PartnerId == p.Id && c.EntryType == "Payout").Sum(c => c.CommissionAmount);
            return new
            {
                p.Id,
                p.Code,
                p.Name,
                p.PartnerType,
                p.ContactName,
                p.ContactEmail,
                p.CommissionRatePercent,
                p.Status,
                accruedCommission = accrued,
                paidCommission = paid,
                balancePayable = Math.Max(0m, accrued - paid),
                p.ApprovedByUserId,
                p.ApprovedAtUtc,
                p.CreatedByUserId,
                p.CreatedAtUtc
            };
        }));
    }

    public async Task<ServiceOutcome> CreatePartnerAsync(CreatePartnerRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformSalesPartnersManage);
        if (err is not null || session is null) { return err!; }

        string code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        string name = (request.Name ?? string.Empty).Trim();
        string contactName = (request.ContactName ?? string.Empty).Trim();
        string contactEmail = (request.ContactEmail ?? string.Empty).Trim().ToLowerInvariant();
        string type = string.IsNullOrWhiteSpace(request.PartnerType) ? "Referral" : request.PartnerType.Trim();
        if (code.Length is < 2 or > 40) { return ServiceOutcome.Fail(400, "INVALID_CODE", "Invalid code", "Partner code must be 2-40 characters."); }
        if (name.Length < 2 || contactName.Length < 2 || !contactEmail.Contains('@', StringComparison.Ordinal))
        {
            return ServiceOutcome.Fail(400, "INVALID_PARTNER", "Invalid partner details", "Partner name, contact name, and valid contact email are required.");
        }
        if (!ValidPartnerTypes.Contains(type, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_TYPE", "Invalid partner type", $"Allowed types: {string.Join(", ", ValidPartnerTypes)}."); }
        if (request.CommissionRatePercent is < 0m or > 50m) { return ServiceOutcome.Fail(400, "INVALID_RATE", "Invalid rate", "Commission rate must be 0-50%."); }
        if (await db.PlatformPartners.AnyAsync(p => p.Code == code, cancellationToken)) { return ServiceOutcome.Fail(409, "CODE_EXISTS", "Already exists", $"Partner code '{code}' already exists."); }

        DateTimeOffset now = clock.UtcNow;
        var partner = new PlatformPartner
        {
            Code = code,
            Name = name,
            PartnerType = type,
            ContactName = contactName,
            ContactEmail = contactEmail,
            CommissionRatePercent = decimal.Round(request.CommissionRatePercent, 2, MidpointRounding.AwayFromZero),
            Status = "PendingApproval", // Requires Operations Manager / Super Admin approval.
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.PlatformPartners.Add(partner);
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.partner_created", "platform_partner", partner.Id.ToString("D"),
            "succeeded", partner.Code, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/sales/partners/{partner.Id}", partner);
    }

    public async Task<ServiceOutcome> DecidePartnerStatusAsync(Guid partnerId, DecidePartnerStatusRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformResellersApprove);
        if (err is not null || session is null) { return err!; }

        string status = (request.Status ?? string.Empty).Trim();
        if (status is not ("Active" or "Suspended")) { return ServiceOutcome.Fail(400, "INVALID_STATUS", "Invalid status", "Status must be Active or Suspended."); }

        var partner = await db.PlatformPartners.FirstOrDefaultAsync(p => p.Id == partnerId, cancellationToken);
        if (partner is null) { return ServiceOutcome.Fail(404, "PARTNER_NOT_FOUND", "Not found", "Partner not found."); }
        if (status == "Active" && partner.CreatedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_REQUIRED", "Separate approver required", "The creator cannot self-approve a reseller/partner.");
        }

        DateTimeOffset now = clock.UtcNow;
        partner.Status = status;
        partner.ApprovedByUserId = session.UserId;
        partner.ApprovedAtUtc = now;
        partner.UpdatedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            status == "Active" ? "platform.partner_approved" : "platform.partner_suspended",
            "platform_partner", partner.Id.ToString("D"), "succeeded", partner.Code, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(partner);
    }

    public async Task<ServiceOutcome> ListCommissionsAsync(Guid? partnerId, CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformSalesPartnersManage, PermissionCodes.PlatformBillingReportsRead, PermissionCodes.PlatformResellersApprove);
        if (err is not null) { return err; }

        var query = db.PlatformPartnerCommissions.AsNoTracking();
        if (partnerId.HasValue) { query = query.Where(c => c.PartnerId == partnerId.Value); }
        var items = await query.OrderByDescending(c => c.CreatedAtUtc).Take(100).ToListAsync(cancellationToken);
        var pIds = items.Select(i => i.PartnerId).Distinct().ToList();
        var partnerNames = await db.PlatformPartners.AsNoTracking().Where(p => pIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        return ServiceOutcome.Ok(items.Select(c => new
        {
            c.Id,
            c.PartnerId,
            partnerName = partnerNames.GetValueOrDefault(c.PartnerId, "Unknown"),
            c.TrialLeadId,
            c.EntryType,
            c.PeriodLabel,
            c.BasisAmount,
            c.RatePercent,
            c.CommissionAmount,
            c.Currency,
            c.Reference,
            c.RecordedByUserId,
            c.CreatedAtUtc
        }));
    }

    public async Task<ServiceOutcome> RecordCommissionAsync(RecordPartnerCommissionRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformSalesPartnersManage);
        if (err is not null || session is null) { return err!; }

        string entryType = (request.EntryType ?? "Accrual").Trim();
        if (entryType is not ("Accrual" or "Payout")) { return ServiceOutcome.Fail(400, "INVALID_ENTRY_TYPE", "Invalid entry type", "EntryType must be Accrual or Payout."); }
        string period = (request.PeriodLabel ?? string.Empty).Trim();
        if (period.Length is < 4 or > 32) { return ServiceOutcome.Fail(400, "INVALID_PERIOD", "Period required", "Provide a valid period label (e.g. 2026-12)."); }

        var partner = await db.PlatformPartners.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken);
        if (partner is null) { return ServiceOutcome.Fail(404, "PARTNER_NOT_FOUND", "Not found", "Partner not found."); }
        if (partner.Status != "Active") { return ServiceOutcome.Fail(409, "PARTNER_NOT_ACTIVE", "Partner inactive", "Commissions can only be posted for Active approved partners."); }

        decimal commissionAmount;
        decimal basisAmount = decimal.Round(Math.Max(0m, request.BasisAmount), 2, MidpointRounding.AwayFromZero);

        if (entryType == "Accrual")
        {
            if (basisAmount <= 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid basis amount", "Basis amount must be positive."); }
            commissionAmount = decimal.Round(basisAmount * (partner.CommissionRatePercent / 100m), 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            decimal payout = decimal.Round(request.PayoutAmount ?? 0m, 2, MidpointRounding.AwayFromZero);
            if (payout <= 0m) { return ServiceOutcome.Fail(400, "INVALID_PAYOUT", "Invalid payout", "Payout amount must be positive."); }
            var existing = await db.PlatformPartnerCommissions.AsNoTracking().Where(c => c.PartnerId == partner.Id).ToListAsync(cancellationToken);
            decimal balance = existing.Where(c => c.EntryType == "Accrual").Sum(c => c.CommissionAmount)
                - existing.Where(c => c.EntryType == "Payout").Sum(c => c.CommissionAmount);
            if (payout > balance) { return ServiceOutcome.Fail(409, "EXCEEDS_BALANCE", "Exceeds balance", $"Payout ({payout:F2}) exceeds accrued balance ({balance:F2})."); }
            commissionAmount = payout;
        }

        var entry = new PlatformPartnerCommission
        {
            PartnerId = partner.Id,
            TrialLeadId = request.TrialLeadId,
            EntryType = entryType,
            PeriodLabel = period,
            BasisAmount = basisAmount,
            RatePercent = partner.CommissionRatePercent,
            CommissionAmount = commissionAmount,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "INR" : request.Currency.Trim().ToUpperInvariant(),
            Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
            RecordedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        db.PlatformPartnerCommissions.Add(entry);
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            entryType == "Accrual" ? "platform.commission_accrued" : "platform.commission_paid",
            "partner_commission", entry.Id.ToString("D"), "succeeded", period, correlationId, null,
            JsonSerializer.Serialize(new { partnerId = partner.Id, entry.CommissionAmount, entry.Currency }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/sales/commissions", entry);
    }
}

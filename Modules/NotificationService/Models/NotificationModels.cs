using EduCore.Modules.Notification.Contracts;
using System.Text.Json;
using EduCore.Api.Hubs;
using EduCore.BuildingBlocks.Application.Messaging;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Communications.Contracts;
using EduCore.Modules.Communications.Domain;
using EduCore.Modules.Communications.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace EduCore.Modules.Notification.Models;

public sealed record CreateTemplateRequest(string Code, NotificationChannel Channel, string Locale, string? SubjectTemplate, string BodyTemplate);

public sealed record PublishNoticeRequest(Guid? BranchId, string AudienceScope, string Category, string Title, string Body, DateTimeOffset? ExpiresAtUtc, IReadOnlyList<Guid>? RecipientUserIds);

public sealed record UpdatePreferenceRequest(NotificationChannel Channel, string Category, bool IsOptedOut);

public sealed record DispatchNotificationRequest(Guid? RecipientUserId, NotificationChannel Channel, string Category, string RecipientAddress, string? TemplateCode, string Locale, string? Subject, string? Body, IReadOnlyDictionary<string, string>? Variables);

public sealed record SendSafeguardedMessageRequest(Guid RecipientUserId, Guid? StudentContextId, bool RecipientIsStudent, string Subject, string Body);

public sealed record RegisterPushDeviceRequest(string Platform, string DeviceToken);

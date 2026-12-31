using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Infrastructure.Messaging;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Communications.Adapters;
using EduCare.Modules.Communications.Contracts;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Notification.Services;
using EduCare.Modules.Notification.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Communications;

public static class CommunicationsModule
{
    public static IServiceCollection AddCommunicationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<CommunicationsDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_communications"));

        var smtpOptions = new SmtpOptions();
        configuration.GetSection(SmtpOptions.SectionName).Bind(smtpOptions);
        services.AddSingleton(smtpOptions);
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        var smsOptions = new SmsOptions();
        configuration.GetSection(SmsOptions.SectionName).Bind(smsOptions);
        services.AddSingleton(smsOptions);
        services.AddHttpClient<ISmsSender, TwilioSmsSender>();

        var msg91Options = new Msg91Options();
        configuration.GetSection(Msg91Options.SectionName).Bind(msg91Options);
        services.AddSingleton(msg91Options);
        services.AddHttpClient<Msg91SmsProvider>();

        var waOptions = new WhatsAppOptions();
        configuration.GetSection(WhatsAppOptions.SectionName).Bind(waOptions);
        services.AddSingleton(waOptions);
        services.AddHttpClient<IWhatsAppSender, MetaWhatsAppSender>();

        var pushOptions = new PushOptions();
        configuration.GetSection(PushOptions.SectionName).Bind(pushOptions);
        services.AddSingleton(pushOptions);
        services.AddHttpClient<IPushSender, FcmPushSender>();

        services.AddScoped<MessageCreditService>();
        services.AddSingleton<NotificationRealtimePublisher>();
        services.AddHostedService<RedisSignalRBackplaneService>();
        services.AddScoped<NotificationsAppService>();
        services.AddScoped<NotificationEnterpriseService>();
        return services;
    }
}

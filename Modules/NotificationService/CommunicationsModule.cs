using EduCore.BuildingBlocks.Application.Messaging;
using EduCore.BuildingBlocks.Infrastructure.Messaging;
using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Communications.Adapters;
using EduCore.Modules.Communications.Contracts;
using EduCore.Modules.Communications.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Communications;

public static class CommunicationsModule
{
    public static IServiceCollection AddCommunicationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<CommunicationsDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_communications"));

        var smtpOptions = new SmtpOptions();
        configuration.GetSection(SmtpOptions.SectionName).Bind(smtpOptions);
        services.AddSingleton(smtpOptions);
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        var smsOptions = new SmsOptions();
        configuration.GetSection(SmsOptions.SectionName).Bind(smsOptions);
        services.AddSingleton(smsOptions);
        services.AddHttpClient<ISmsSender, TwilioSmsSender>();

        var waOptions = new WhatsAppOptions();
        configuration.GetSection(WhatsAppOptions.SectionName).Bind(waOptions);
        services.AddSingleton(waOptions);
        services.AddHttpClient<IWhatsAppSender, MetaWhatsAppSender>();

        var pushOptions = new PushOptions();
        configuration.GetSection(PushOptions.SectionName).Bind(pushOptions);
        services.AddSingleton(pushOptions);
        services.AddHttpClient<IPushSender, FcmPushSender>();

        services.AddScoped<EduCore.Modules.Notification.Services.NotificationsAppService>();
        return services;
    }
}

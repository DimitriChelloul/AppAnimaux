using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Messaging.Abstractions;
using Shared.Messaging.Outbox;
using Shared.Messaging.RabbitMq;
using Shared.Messaging.Routing;

namespace Shared.Messaging.Extensions;

public static class OutboxMessagingExtensions
{
    public static IServiceCollection AddOutboxMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection("RabbitMq"))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Password), "RabbitMq:Password must be injected at startup.")
            .ValidateOnStart();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddSingleton<IRabbitMqConnection, RabbitMqConnection>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddSingleton<IEventRoutingMapper, DefaultEventRoutingMapper>();
        services.AddHostedService<OutboxPublisherHostedService>();
        services.AddSingleton<MessagingMaintenance>();
        services.AddHostedService<MessagingMaintenanceHostedService>();
        return services;
    }

}

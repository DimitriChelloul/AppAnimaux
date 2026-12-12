using Microsoft.OpenApi;
using PrivateMessagingService.BLL.Services;
using PrivateMessagingService.DAL.Repositories;
using Shared.Messaging.Abstractions;
using Shared.Messaging.Outbox;
using Shared.Messaging.RabbitMq;
using Shared.Messaging.Routing;
using Shared.Messaging.Extensions;
using Shared.Persistence.Extensions;
using Shared.Persistence.Transactions;
using Shared.Contracts.Events.Abstractions;
using Shared.Contracts.Events.HelpRequests;
using Shared.Contracts.Messaging;
using Shared.Messaging.Consuming;
using Shared.Messaging.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new OpenApiInfo { Title = "PrivateMessagingService", Version = "v1" }));
builder.Services.AddPostgresPersistence(builder.Configuration);
builder.Services.AddOutboxMessaging(builder.Configuration);

builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
builder.Services.AddScoped<IPrivateMessagingAppService, PrivateMessagingAppService>();
builder.Services.AddScoped<HelpOfferConversationHandler>();
builder.Services.AddSingleton<IEventHandlerRegistry>(sp =>
{
    var registry = new EventHandlerRegistry();
    registry.Register(EventTypes.HelpRequests.HelpOfferCreated, async (json, ct) =>
    {
        var envelope = System.Text.Json.JsonSerializer.Deserialize<EventEnvelope<HelpOfferCreatedEvent>>(json, JsonDefaults.Options)
                       ?? throw new InvalidOperationException("Envelope null");
        using var scope = sp.CreateScope();
        await scope.ServiceProvider.GetRequiredService<HelpOfferConversationHandler>().HandleCreatedAsync(envelope.Data, ct);
    });
    registry.Register(EventTypes.HelpRequests.HelpOfferAccepted, async (json, ct) =>
    {
        var envelope = System.Text.Json.JsonSerializer.Deserialize<EventEnvelope<HelpOfferAcceptedEvent>>(json, JsonDefaults.Options)
                       ?? throw new InvalidOperationException("Envelope null");
        using var scope = sp.CreateScope();
        await scope.ServiceProvider.GetRequiredService<HelpOfferConversationHandler>().HandleAcceptedAsync(envelope.Data, ct);
    });
    return registry;
});
builder.Services.AddHostedService<RabbitMqConsumerHostedService>();


var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseHttpsRedirection();
app.UseTransactionalOutbox();
app.MapControllers();

app.Run();

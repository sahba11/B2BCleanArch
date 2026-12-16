using B2B.Application.Abstractions;
using B2B.Application.CardOrders;
using B2B.Infrastructure.BackgroundJobs;
using B2B.Infrastructure.Messaging;
using B2B.Infrastructure.Persistence;
using B2B.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace B2B.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

        services.AddDbContext<B2BDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<B2BDbContext>());
        services.AddScoped<ICardOrderRepository, CardOrderRepository>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<CreateCardOrderHandler>();

        services.AddSingleton<IConnection>(sp =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var rabbitSection = cfg.GetSection("RabbitMq");
            var factory = new ConnectionFactory
            {
                HostName = rabbitSection["HostName"] ?? cfg["RabbitMQ:HostName"] ?? "localhost",
                Port = rabbitSection.GetValue("Port", 5672),
                UserName = rabbitSection["UserName"] ?? "guest",
                Password = rabbitSection["Password"] ?? "guest"
            };

            return factory.CreateConnectionAsync().GetAwaiter().GetResult();
        });

        services.AddScoped<IEventPublisher, RabbitMqEventPublisher>();

        services.AddHostedService<OutboxProcessorJob>();
        services.AddHostedService<CardOrderCreatedConsumerJob>();

        return services;
    }
}
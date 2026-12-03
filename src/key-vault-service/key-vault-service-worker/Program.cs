using Azure.Core;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using key_vault_service_worker;
using key_vault_service_worker.Clients;
using Messaging;
using Messaging.Contracts;
using Messaging.ServiceBusUtils;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(_ =>
  new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));

builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
builder.Services.AddScoped<KeyVaultHandler>();
builder.Services.AddHostedService<KeyVaultMessageConsumer>();
builder.Services.AddSingleton<IKeyVaultClient, KeyVaultClient>();

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
builder.Services.Configure<KeyVaultOptions>(builder.Configuration.GetSection(KeyVaultOptions.SectionName));

builder.Services.AddSingleton<TokenCredential>(
  builder.Environment.IsDevelopment()
    ? new AzureCliCredential()
    : new DefaultAzureCredential());

var host = builder.Build();
host.Run();

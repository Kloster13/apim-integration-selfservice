using apim_service;
using apim_service.Clients;
using Azure.Core;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Contracts;
using Messaging.ServiceBusUtils;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(_ =>
  new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));

builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
builder.Services.AddScoped<SubscriptionHandler>();
builder.Services.AddHostedService<ApimMessageConsumer>();

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
builder.Services.Configure<ApimOptions>(builder.Configuration.GetSection(ApimOptions.SectionName));

builder.Services.AddSingleton<TokenCredential>(
  builder.Environment.IsDevelopment()
    ? new AzureCliCredential()
    : new DefaultAzureCredential());
builder.Services.AddHttpClient<IAzureManagementClient, AzureManagementClient>(client =>
{
  client.BaseAddress = new Uri("https://management.azure.com/");
});

builder.Services.AddSingleton<IKeyVaultClient, KeyVaultClient>();


var host = builder.Build();
host.Run();

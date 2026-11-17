using apim_service;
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

builder.Services.Configure<ServiceBusOptions>(
  builder.Configuration.GetSection("ServiceBus"));

var host = builder.Build();
host.Run();

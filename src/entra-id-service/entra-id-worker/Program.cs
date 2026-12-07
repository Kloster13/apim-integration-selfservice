
using Azure.Messaging.ServiceBus;
using entra_id_worker;
using Messaging;
using Messaging.Contracts;
using Messaging.ServiceBusUtils;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(_ =>
  new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));
builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
builder.Services.AddScoped<EntraIdHandler>();
builder.Services.AddHostedService<EntraIdMessageConsumer>();

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));


var host = builder.Build();
host.Run();

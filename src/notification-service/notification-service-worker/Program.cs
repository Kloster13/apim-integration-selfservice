using Azure.Messaging.ServiceBus;
using Messaging.ServiceBusUtils;
using notification_service_worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(_ =>
  new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));

builder.Services.AddScoped<OrderCompletedHandler>();
builder.Services.AddScoped<OrderFailedHandler>();
builder.Services.AddHostedService<OrderEndedConsumer>();

builder.Services.Configure<ServiceBusOptions>(
  builder.Configuration.GetSection("ServiceBus"));

var host = builder.Build();
host.Run();

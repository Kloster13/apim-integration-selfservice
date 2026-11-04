using Azure.Messaging.ServiceBus;
using Contracts.ServiceBusContracts;
using DatabaseRepositories;
using DatabaseRepositories.Data;
using MessagePublishers;
using Messaging.ServiceBusUtils;
using Microsoft.EntityFrameworkCore;
using PortalWebApi;
using Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDatabase(builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is missing."));

builder.Services.AddSingleton(sp =>
{
  var config = sp.GetRequiredService<IConfiguration>();
  return new ServiceBusClient(config["ServiceBus:ConnectionString"]);
});

builder.Services.Configure<ServiceBusOptions>(
  builder.Configuration.GetSection("ServiceBus"));

builder.Services.AddSingleton<IOrderMessagesPublisher, ServiceBusPublisher>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<IntegrationService>();


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
  app.MapOpenApi();  
  app.UseSwaggerUI(options =>
  {
    options.SwaggerEndpoint("/openapi/v1.json", "v1");
  });
  using var scope = app.Services.CreateScope();
  var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
  await context.Database.MigrateAsync();
  await DatabaseSeeder.SeedAsync(context);
}
app.UseMiddleware<ExceptionHandlingMiddleware>();
//app.UseHttpsRedirection();
app.MapControllers();
app.Run();

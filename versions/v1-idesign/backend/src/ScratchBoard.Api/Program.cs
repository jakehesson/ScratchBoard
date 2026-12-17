using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using ScratchBoard.Api.Infrastructure;
using ScratchBoard.Managers;
using ScratchBoard.Utilities.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScratchBoardManagers(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("LocalDev", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        options.JsonSerializerOptions.Converters.Add(new ItemStatusJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new ItemPriorityJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeOffsetJsonConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ApiProblemDetailsMapper.FromModelState;
    });

var app = builder.Build();

await app.Services.InitializeScratchBoardDatabaseAsync();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseCors("LocalDev");
}

app.MapControllers();

app.Run();

public partial class Program;

using System.IdentityModel.Tokens.Jwt;
using System.Text.Json.Serialization;

using Api.Infrastructure;
using Api.Options;
using Api.Services;

using Application;
using Application.Common.Interfaces;
using Application.Infrastructure;

using Carter;

using FluentValidation;

using Infrastructure;
using Infrastructure.Infrastructure;

using Microsoft.AspNetCore.Authentication.JwtBearer;

using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration));

// Apply migrations BEFORE registering services that depend on the database (like Quartz)
builder.ApplyMigrations();

builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);
builder.Services.AddOptionsWithFluentValidation<JwtOptions>(JwtOptions.SectionName);

builder.AddApplication();
builder.AddInfrastructure();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGenWithAuth();

builder.Services.AddHttpContextAccessor();

builder.Services.AddCarter();

builder.Services.AddAuthorization();
builder.Services
    .ConfigureOptions<ConfigurationsJwtBearerOptions>()
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapCarter();

app.UseHttpsRedirection();

app.UseMiddleware<RequestLogContextMiddleware>();

app.UseSerilogRequestLogging();

JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();
app.UseAuthentication();
app.UseAuthorization();

app.Run();
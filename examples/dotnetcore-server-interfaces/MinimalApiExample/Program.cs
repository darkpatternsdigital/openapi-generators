using DarkPatterns.MinimalApiExample;
using DarkPatterns.MinimalApiExample.Api;
using DarkPatterns.MinimalApiExample.Handlers;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<PetStore>();

// begin-snippet: minimal-api-registration
builder.Services.AddScoped<IFindPetsHandler, FindPetsHandler>();
builder.Services.AddScoped<IAddPetHandler, AddPetHandler>();
builder.Services.AddScoped<IFindPetByIdHandler, FindPetByIdHandler>();
builder.Services.AddScoped<IDeletePetHandler, DeletePetHandler>();
builder.Services.AddOpenApiValidation();

var app = builder.Build();
app.MapSwaggerPetstoreApi();
app.RequireSwaggerPetstoreApiHandlers();
// end-snippet

app.Run();

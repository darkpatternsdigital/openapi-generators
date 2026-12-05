using DarkPatterns.MinimalApiExample;
using DarkPatterns.MinimalApiExample.Api;
using DarkPatterns.MinimalApiExample.Handlers;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<PetStore>();

// begin-snippet: minimal-api-registration
builder.Services.AddTransient<IFindPetsHandler, FindPetsHandler>();
builder.Services.AddTransient<IAddPetHandler, AddPetHandler>();
builder.Services.AddTransient<IFindPetByIdHandler, FindPetByIdHandler>();
builder.Services.AddTransient<IDeletePetHandler, DeletePetHandler>();
builder.Services.AddOpenApiValidation();

var app = builder.Build();
app.MapSwaggerPetstoreApi();
app.RequireSwaggerPetstoreApiHandlers();
// end-snippet

app.Run();

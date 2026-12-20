using System.Reflection;
using Bicep.Extension.AzureAISearch.Handlers;
using Bicep.Local.Extension.Host.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var assembly = typeof(Program).Assembly;
var assemblyName = assembly.GetName().Name ?? "bicep-ext-azureaisearch";
var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
    ?? assembly.GetName().Version?.ToString()
    ?? "0.0.0";

var builder = WebApplication.CreateBuilder();

builder.AddBicepExtensionHost(args);
builder.Services.AddSingleton(new SearchClientFactory());
builder.Services
    .AddBicepExtension()
    .WithDefaults(
        name: assemblyName.Split('-')[^1],
        version: informationalVersion.Split('+')[0],
        isSingleton: true)
    .WithTypeAssembly(typeof(Program).Assembly)
    .WithConfigurationType(typeof(Configuration))
    .WithResourceHandler<AliasHandler>()
    .WithResourceHandler<DataSourceHandler>()
    .WithResourceHandler<IndexHandler>()
    .WithResourceHandler<IndexerHandler>()
    .WithResourceHandler<SkillsetHandler>()
    .WithResourceHandler<SynonymMapHandler>();

var app = builder.Build();
app.MapBicepExtension();

await app.RunAsync();

using GraphQL.Client.Http;
using GraphQL.Client.Serializer.SystemTextJson;
using NelsMcpProject.Services;

var builder = WebApplication.CreateBuilder(args);

var gqlUrl = builder.Configuration.GetSection("Nels")["GraphQlUrl"] ?? throw new InvalidOperationException("NELS_GRAPHQL_URL environment variable is not set");

builder.Services.AddRequestTimeouts(o =>
    o.DefaultPolicy = new Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutPolicy
    {
        Timeout = TimeSpan.FromMinutes(10)
    });

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddSingleton(_ => new GraphQLHttpClient(gqlUrl, new SystemTextJsonSerializer()));
builder.Services.AddSingleton<ProjectGraphQlClient>();

builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();
app.UseCors();
app.UseRequestTimeouts();
app.MapMcp();
app.Run();
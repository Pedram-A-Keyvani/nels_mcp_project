using System.Text.Json;
using GraphQL;
using GraphQL.Client.Http;
using NelsMcpProject.Models;

namespace NelsMcpProject.Services;

public sealed class ProjectGraphQlClient(GraphQLHttpClient gql, ILogger<ProjectGraphQlClient> logger)
{
    private sealed record ProjectWrap(GqlProject? Project);
    private sealed record ProjectsWrap(ProjectsConn? Projects);
    private sealed record ProjectsConn(List<GqlProject>? Nodes, PageInfoDto PageInfo);
    private sealed record DeleteWrap(DeleteProjectPayload DeleteProject);

    public sealed record PageInfoDto(bool HasNextPage, bool HasPreviousPage, string? StartCursor, string? EndCursor);
    public sealed record ProjectsPage(List<GqlProject> Nodes, PageInfoDto PageInfo);

    public async Task<GqlProject?> GetProjectAsync(long id, CancellationToken ct)
    {
        var req = new GraphQLRequest
        {
            Query = """
                query($id: Long!) {
                  project(id: $id) { id name description memberCount diskUsage }
                }
                """,
            Variables = new { id }
        };
        Log(req);
        var resp = await gql.SendQueryAsync<ProjectWrap>(req, ct);
        ThrowIfErrors(resp.Errors);
        return resp.Data?.Project;
    }

    public async Task<ProjectsPage> QueryProjectsAsync(int? first, string? after, object? where, CancellationToken ct)
    {
        var req = new GraphQLRequest
        {
            Query = """
                query($first: Int, $after: String, $where: ProjectFilterInput) {
                  projects(first: $first, after: $after, where: $where) {
                    nodes { id name description memberCount diskUsage }
                    pageInfo { hasNextPage hasPreviousPage startCursor endCursor }
                  }
                }
                """,
            Variables = new { first, after, where }
        };
        Log(req);
        var resp = await gql.SendQueryAsync<ProjectsWrap>(req, ct);
        ThrowIfErrors(resp.Errors);
        var c = resp.Data?.Projects ?? throw new InvalidOperationException("empty projects response");
        return new ProjectsPage(c.Nodes ?? [], c.PageInfo);
    }

    public async Task<string> CreateProjectAsync(CreateProjectInput input, CancellationToken ct)
    {
        var req = new GraphQLRequest
        {
            Query = """
                mutation($input: CreateProjectInput!) {
                  createProject(input: $input) { id }
                }
                """,
            Variables = new { input }
        };
        var resp = await gql.SendMutationAsync<JsonElement>(req, ct);
        ThrowIfErrors(resp.Errors);
        var id = resp.Data.GetProperty("createProject").GetProperty("id").GetInt64();
        return $"Created project id={id}";
    }

    public async Task<string> UpdateProjectAsync(long id, object patch, CancellationToken ct)
    {
        var req = new GraphQLRequest
        {
            Query = """
                mutation($id: Long!, $input: UpdateProjectInput!) {
                  updateProject(id: $id, input: $input) { id name description memberCount diskUsage }
                }
                """,
            Variables = new { id, input = patch }
        };
        var resp = await gql.SendMutationAsync<JsonElement>(req, ct);
        ThrowIfErrors(resp.Errors);
        return JsonSerializer.Serialize(resp.Data.GetProperty("updateProject"),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    }

    public async Task<DeleteProjectPayload> DeleteProjectAsync(long id, CancellationToken ct)
    {
        var req = new GraphQLRequest
        {
            Query = "mutation($id: Long!) { deleteProject(id: $id) { deleted id } }",
            Variables = new { id }
        };
        var resp = await gql.SendMutationAsync<DeleteWrap>(req, ct);
        ThrowIfErrors(resp.Errors);
        return resp.Data.DeleteProject;
    }

    private void Log(GraphQLRequest req) =>
        logger.LogInformation("GraphQL:\n{Q}\nVars: {V}", req.Query,
            JsonSerializer.Serialize(req.Variables, new JsonSerializerOptions { WriteIndented = true }));

    private static void ThrowIfErrors(GraphQLError[]? errors)
    {
        if (errors is { Length: > 0 })
            throw new InvalidOperationException(string.Join("; ", errors.Select(e => e.Message)));
    }
}
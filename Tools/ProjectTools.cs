using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using NelsMcpProject.Models;
using NelsMcpProject.Services;

namespace NelsMcpProject.Tools;

[McpServerToolType]
public sealed class ProjectTools(ProjectGraphQlClient gql)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [McpServerTool(Name = "get_project")]
    [Description("Fetch a single NeLS project by numeric ID.")]
    public async Task<string> GetProjectAsync(
        [Description("Numeric project ID.")] long id,
        CancellationToken ct = default)
    {
        var project = await gql.GetProjectAsync(id, ct);
        if (project is null) return $"No project with id {id}.";

        return JsonSerializer.Serialize(new
        {
            _render = "card",
            _config = new { title = project.Name, subtitle = project.Description },
            data    = project
        }, JsonOpts);
    }

    [McpServerTool(Name = "query_projects")]
    [Description("List NeLS projects with optional filtering by name or description.")]
    public async Task<string> QueryProjectsAsync(
        [Description("Max projects to return. Default 10.")] int first = 10,
        [Description("Cursor for next page.")] string after = "",
        [Description("Substring to match in name.")] string nameContains = "",
        [Description("Substring to match in description.")] string descriptionContains = "",
        CancellationToken ct = default)
    {
        var ands = new List<object>();
        if (!string.IsNullOrWhiteSpace(nameContains))
            ands.Add(new { name = new { contains = nameContains } });
        if (!string.IsNullOrWhiteSpace(descriptionContains))
            ands.Add(new { description = new { contains = descriptionContains } });

        object? where = ands.Count switch
        {
            0 => null,
            1 => ands[0],
            _ => new { and = ands }
        };

        var page = await gql.QueryProjectsAsync(
            first,
            string.IsNullOrEmpty(after) ? null : after,
            where, ct);

        return JsonSerializer.Serialize(new
        {
            _render = "table",
            _config = new { },
            data    = page.Nodes
        }, JsonOpts);
    }

    [McpServerTool(Name = "create_project")]
    [Description("Create a new NeLS project.")]
    public Task<string> CreateProjectAsync(
        [Description("Project name.")] string name,
        [Description("Project description.")] string? description,
        [Description("Number of members.")] int memberCount,
        [Description("Disk usage in bytes.")] double diskUsage,
        CancellationToken ct = default)
        => gql.CreateProjectAsync(
            new CreateProjectInput(name, description, memberCount, diskUsage), ct);

    [McpServerTool(Name = "update_project")]
    [Description("Update an existing NeLS project. Only provided fields are updated.")]
    public Task<string> UpdateProjectAsync(
        [Description("Numeric project ID.")] long id,
        [Description("New project name. Leave empty to keep current.")] string? name = null,
        [Description("New description. Leave empty to keep current.")] string? description = null,
        [Description("New member count. Use -1 to keep current.")] int memberCount = -1,
        [Description("New disk usage in bytes. Use -1 to keep current.")] double diskUsage = -1,
        CancellationToken ct = default)
    {
        var patch = new
        {
            name        = string.IsNullOrEmpty(name) ? null : name,
            description = string.IsNullOrEmpty(description) ? null : description,
            memberCount = memberCount >= 0 ? (int?)memberCount : null,
            diskUsage   = diskUsage >= 0 ? (double?)diskUsage : null
        };
        return gql.UpdateProjectAsync(id, patch, ct);
    }

    [McpServerTool(Name = "delete_project")]
    [Description("Delete a NeLS project by numeric ID.")]
    public async Task<string> DeleteProjectAsync(
        [Description("Numeric project ID.")] long id,
        CancellationToken ct = default)
    {
        var r = await gql.DeleteProjectAsync(id, ct);
        return JsonSerializer.Serialize(new
        {
            _render = "stats",
            _config = new
            {
                metrics = new[]
                {
                    new { label = "Status",     key = "status",    format = (string?)null },
                    new { label = "Project ID", key = "projectId", format = (string?)null }
                }
            },
            data = new { status = r.Deleted ? "Deleted" : "Failed", projectId = r.Id }
        }, JsonOpts);
    }

    [McpServerTool(Name = "project_stats")]
    [Description("Aggregate project statistics by any project field. " +
                 "Pass any field name: name, memberCount, diskUsage. " +
                 "Returns raw grouped counts for the agent to visualize.")]
    public async Task<string> ProjectStatsAsync(
        [Description("Field to group by, e.g. 'memberCount'.")] 
        string groupBy = "memberCount",
        CancellationToken ct = default)
    {
        var allProjects = new List<GqlProject>();
        string? cursor = null;
        do
        {
            var page = await gql.QueryProjectsAsync(50, cursor, null, ct);
            allProjects.AddRange(page.Nodes);
            cursor = page.PageInfo.HasNextPage ? page.PageInfo.EndCursor : null;
        }
        while (cursor != null);

        var grouped = allProjects
            .GroupBy(p =>
            {
                var prop = typeof(GqlProject).GetProperties()
                    .FirstOrDefault(pr => pr.Name.Equals(groupBy, StringComparison.OrdinalIgnoreCase));
                return prop?.GetValue(p)?.ToString() ?? "unknown";
            })
            .Select(g => new { group = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .Cast<object>()
            .ToList();

        return JsonSerializer.Serialize(new
        {
            groupBy,
            categoryCount = grouped.Count,
            data          = grouped
        }, JsonOpts);
    }
}
namespace NelsMcpProject.Models;

public sealed record GqlProject(
    long Id,
    string Name,
    string? Description,
    int MemberCount,
    double DiskUsage);

public sealed record CreateProjectInput(
    string Name,
    string? Description,
    int MemberCount,
    double DiskUsage);

public sealed record DeleteProjectPayload(bool Deleted, long Id);
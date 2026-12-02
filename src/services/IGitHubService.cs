namespace Alumni.Services;

/// <summary>
/// Outbound External Service contract for GitHub REST API v3 (https://docs.github.com/en/rest).
/// Fetches live public developer profiles and repositories for alumni portfolios.
/// </summary>
public interface IGitHubService
{
    Task<GitHubProfileResult?> GetUserProfileAsync(string username);
}

public record GitHubProfileResult(
    string Login,
    string Name,
    string AvatarUrl,
    string HtmlUrl,
    string Bio,
    string Location,
    int PublicRepos,
    int Followers,
    int Following,
    IReadOnlyList<GitHubRepoDto> Repositories
);

public record GitHubRepoDto(
    string Name,
    string HtmlUrl,
    string Description,
    string Language,
    int StargazersCount,
    int ForksCount,
    DateTime UpdatedAt
);

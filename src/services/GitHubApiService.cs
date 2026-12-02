using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Alumni.Services;

/// <summary>
/// Outbound HTTP adapter for GitHub REST API v3 (https://api.github.com).
/// Implements fault isolation so GitHub rate limits or network failures never break page loads.
/// </summary>
public class GitHubApiService : IGitHubService
{
    private readonly HttpClient _httpClient;
    private readonly string? _token;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public GitHubApiService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://api.github.com/");
        _httpClient.Timeout = TimeSpan.FromSeconds(6);
        _httpClient.DefaultRequestHeaders.UserAgent.Clear();
        _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("IstanbulUniversity-AlumniApp", "1.0"));
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        _token = configuration["GITHUB_TOKEN"] ?? Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        if (!string.IsNullOrWhiteSpace(_token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }
    }

    public async Task<GitHubProfileResult?> GetUserProfileAsync(string username)
    {
        var cleanUsername = NormalizeUsername(username);
        if (string.IsNullOrWhiteSpace(cleanUsername))
            return null;

        try
        {
            var userResponse = await _httpClient.GetAsync($"users/{Uri.EscapeDataString(cleanUsername)}");
            if (!userResponse.IsSuccessStatusCode)
            {
                Console.WriteLine($"[GitHubApiService] GitHub user lookup failed for '{cleanUsername}': HTTP {(int)userResponse.StatusCode}");
                return null;
            }

            var userJson = await userResponse.Content.ReadAsStringAsync();
            var ghUser = JsonSerializer.Deserialize<GitHubUserPayload>(userJson, JsonOptions);
            if (ghUser == null || string.IsNullOrWhiteSpace(ghUser.Login))
                return null;

            var repos = new List<GitHubRepoDto>();
            try
            {
                var reposResponse = await _httpClient.GetAsync($"users/{Uri.EscapeDataString(cleanUsername)}/repos?sort=updated&per_page=5");
                if (reposResponse.IsSuccessStatusCode)
                {
                    var reposJson = await reposResponse.Content.ReadAsStringAsync();
                    var ghRepos = JsonSerializer.Deserialize<List<GitHubRepoPayload>>(reposJson, JsonOptions);
                    if (ghRepos != null)
                    {
                        repos.AddRange(ghRepos.Select(r => new GitHubRepoDto(
                            r.Name ?? string.Empty,
                            r.HtmlUrl ?? string.Empty,
                            r.Description ?? string.Empty,
                            r.Language ?? "Other",
                            r.StargazersCount,
                            r.ForksCount,
                            r.UpdatedAt
                        )));
                    }
                }
            }
            catch (Exception repoEx)
            {
                Console.WriteLine($"[GitHubApiService] Repo fetch notice for '{cleanUsername}': {repoEx.Message}");
            }

            return new GitHubProfileResult(
                ghUser.Login,
                string.IsNullOrWhiteSpace(ghUser.Name) ? ghUser.Login : ghUser.Name,
                ghUser.AvatarUrl ?? string.Empty,
                ghUser.HtmlUrl ?? $"https://github.com/{ghUser.Login}",
                ghUser.Bio ?? string.Empty,
                ghUser.Location ?? string.Empty,
                ghUser.PublicRepos,
                ghUser.Followers,
                ghUser.Following,
                repos
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GitHubApiService] Outbound GitHub API error for '{cleanUsername}': {ex.Message}");
            FileErrorLogger.LogError(502, "GET", $"https://api.github.com/users/{cleanUsername}", $"GitHub API error: {ex.Message}", null, ex);
            return null;
        }
    }

    public static string NormalizeUsername(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var trimmed = input.Trim();
        trimmed = trimmed.Replace("https://github.com/", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("http://github.com/", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("github.com/", "", StringComparison.OrdinalIgnoreCase)
                         .TrimStart('@')
                         .Trim('/');
        // Strip any trailing path segments
        var slashIdx = trimmed.IndexOf('/');
        if (slashIdx > 0) trimmed = trimmed[..slashIdx];
        return trimmed;
    }

    private sealed class GitHubUserPayload
    {
        [JsonPropertyName("login")] public string? Login { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("avatar_url")] public string? AvatarUrl { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("bio")] public string? Bio { get; set; }
        [JsonPropertyName("location")] public string? Location { get; set; }
        [JsonPropertyName("public_repos")] public int PublicRepos { get; set; }
        [JsonPropertyName("followers")] public int Followers { get; set; }
        [JsonPropertyName("following")] public int Following { get; set; }
    }

    private sealed class GitHubRepoPayload
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("language")] public string? Language { get; set; }
        [JsonPropertyName("stargazers_count")] public int StargazersCount { get; set; }
        [JsonPropertyName("forks_count")] public int ForksCount { get; set; }
        [JsonPropertyName("updated_at")] public DateTime UpdatedAt { get; set; }
    }
}

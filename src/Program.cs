using Alumni.Data;
using Alumni.Middlewares;
using Alumni.Routes;
using Alumni.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllersWithViews();

// 🔐 Session support for auth
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".alumni.session";
});
builder.Services.AddHttpContextAccessor();

// 🗄️ Week 05: PostgreSQL Database & Entity Framework Core ORM
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=db;Port=5432;Database=alumni_db;Username=alumni_user;Password=alumni_password";

builder.Services.AddDbContext<AlumniDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

// 🛠️ Week 05 & 06: Register Database-backed CRUD Services
builder.Services.AddScoped<IUserService, DbUserService>();
builder.Services.AddScoped<IAnnouncementService, DbAnnouncementService>();
builder.Services.AddScoped<IJobPostingService, DbJobPostingService>();

// 📤 Outbound Services Layer: Mailtrap.io SMTP & GitHub REST API v3
builder.Services.AddScoped<IMailService, MailtrapMailService>();
builder.Services.AddHttpClient<IGitHubService, GitHubApiService>();

// Fallback In-Memory stores for development / testing without containers
builder.Services.AddSingleton<InMemoryUserService>();
builder.Services.AddSingleton<InMemoryAnnouncementService>();

// 📖 Week 03 Task 7: Swagger / OpenAPI Configuration
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Alumni Tracking System API",
        Version = "v1",
        Description = "Alumni Tracking System — MVC, PostgreSQL ORM & Persistent CRUD (Nazife Türk)",
        Contact = new OpenApiContact
        {
            Name = "Nazife Türk",
            Email = "nazife.turk@ogr.iu.edu.tr"
        }
    });
});

var app = builder.Build();

// 🗄️ Item ⑤ & ⑥: Automatically verify PostgreSQL schema and execute Factory Seeders
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AlumniDbContext>();
    try
    {
        db.Database.Migrate();
        DatabaseSeeder.Seed(db);
        Console.WriteLine("[Database] PostgreSQL connection established, migrations applied, and seed completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Database Notice] Migration notice ({ex.Message}). Trying EnsureCreated...");
        try
        {
            db.Database.EnsureCreated();
            DatabaseSeeder.Seed(db);
        }
        catch (Exception innerEx)
        {
            Console.WriteLine($"[Database Notice] PostgreSQL not reachable at startup ({innerEx.Message}). Will connect when containers are up.");
        }
    }
}

// Configure the HTTP request pipeline
// ⏱️ Middleware 1: Logging Middleware: Writes "time method route restype duration" to terminal in one line
app.UseRequestLogging();

// 🛡️ Middleware 2: 5xx Guardian Middleware: Catches all unhandled exceptions & 5xx server errors
app.UseServerErrorGuardian();

// 🛡️ Middleware 3: 404 Guardian Middleware: Intercepts all 404s and returns structured errors with reason
app.UseNotFoundGuardian();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// 🔐 Session & Auth Session Middleware
app.UseSession();
app.UseAuthSession();

// 📖 Expose Swagger at both /api/swagger and /swagger
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Alumni API v1");
    c.RoutePrefix = "api/swagger";
});

// Also support root /swagger redirect/view
app.MapGet("/swagger", () => Results.Redirect("/api/swagger"));

// 🧪 Simulation route for 5xx Guardian verification
app.MapGet("/api/test/500", () =>
{
    throw new InvalidOperationException("Simulation of an internal server exception for 5xx Guardian verification.");
});

// 📤 Outbound Mailing verification route (Mailtrap.io)
app.MapPost("/api/mail/test", async (HttpContext ctx, IMailService mailService) =>
{
    var to = ctx.Request.Query["to"].FirstOrDefault() ?? "nazife.turk@ogr.iu.edu.tr";
    var sent = await mailService.SendWelcomeEmailAsync(to, "Nazife Türk", "Bilgisayar Bilimleri", 2026);
    return sent
        ? Results.Ok(new { status = "sent", provider = "mailtrap.io", recipient = to })
        : Results.Json(new { status = "failed", provider = "mailtrap.io", recipient = to, hint = "Check SMTP_USER and SMTP_PASSWORD in .env" }, statusCode: 502);
});

// 🐙 Outbound External API: GitHub REST API v3 proxy/portfolio endpoint
app.MapGet("/api/github/{username}", async (string username, IGitHubService githubService) =>
{
    var profile = await githubService.GetUserProfileAsync(username);
    if (profile == null)
    {
        return Results.NotFound(new
        {
            status = "error",
            code = 404,
            provider = "api.github.com",
            message = $"GitHub user '{username}' could not be retrieved."
        });
    }

    return Results.Ok(new
    {
        status = "success",
        provider = "api.github.com",
        data = profile
    });
});

app.UseRouting();
app.UseAuthorization();

// 🚪 Week 02: Basic & Whiteboard Routes
app.MapBasicRoutes();

// 🔄 Week 03: Minimal User API Routes
app.MapUserApiRoutes();

// 🏛️ Week 04: MVC Controllers (UserController, ApiUserController, AnnouncementController, ApiAnnouncementController)
app.MapControllers();

// 🚫 Slide Section D & E: ANY /* -> 404 Not Found & Invalid Request Fallback Handler
app.MapFallback((HttpContext context) =>
{
    var path = context.Request.Path.Value ?? "/";

    // API routes return 404 JSON (intercepted and enriched by NotFoundGuardianMiddleware)
    if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Results.Json(new
        {
            status = "error",
            code = 404,
            message = $"Route '{context.Request.Path}' does not exist on this server.",
            method = context.Request.Method,
            hint = "Inspect available endpoints at /api/swagger or visit /home."
        });
    }

    // Invalid browser / web requests are logged and redirected (HTTP 302) to the generic 404 page
    FileErrorLogger.LogError(404, context.Request.Method, path, "Invalid web request redirected to generic 404 page", context.TraceIdentifier);
    var requestedPath = Uri.EscapeDataString(path);
    return Results.Redirect($"/404?requestedPath={requestedPath}");
});

app.Run();

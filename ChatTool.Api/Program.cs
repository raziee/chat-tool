using System.Security.Claims;
using System.Text;
using ChatTool.Core.Entities;
using ChatTool.Core.Models;
using ChatTool.Core.Options;
using ChatTool.Core.Services;
using ChatTool.Infrastructure;
using ChatTool.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

var isDev = builder.Environment.IsDevelopment();
if (isDev)
{
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
            policy.WithOrigins(
                    builder.Configuration["Cors:Origins"]?.Split(',') ??
                    ["http://localhost:5173"])
                .AllowAnyHeader()
                .AllowAnyMethod());
    });
}

var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "default-dev-secret-key-min-32-chars!!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

if (isDev)
    app.UseCors();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

// Auth endpoints
app.MapPost("/api/auth/register", async (RegisterRequest req, IAuthService auth) =>
{
    var (success, token, error) = await auth.RegisterAsync(req.Email, req.Password);
    return success
        ? Results.Ok(new AuthResponse(token!, req.Email))
        : Results.BadRequest(new ErrorResponse(error!));
});

app.MapPost("/api/auth/login", async (LoginRequest req, IAuthService auth) =>
{
    var (success, token, error) = await auth.LoginAsync(req.Email, req.Password);
    return success
        ? Results.Ok(new AuthResponse(token!, req.Email))
        : Results.Json(new ErrorResponse(error!), statusCode: 401);
});

app.MapGet("/api/auth/me", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = GetUserId(user);
    if (userId is null) return Results.Unauthorized();
    var u = await db.Users.FindAsync(userId.Value);
    return u is null ? Results.NotFound() : Results.Ok(new UserResponse(u.Id, u.Email));
}).RequireAuthorization();

// AI config (from appsettings — single active provider)
app.MapGet("/api/ai/config", (IOptions<AiOptions> ai, IAiProviderFactory factory) =>
{
    var opts = ai.Value;
    var info = factory.GetActiveProviderInfo();
    return Results.Ok(new AiConfigResponse(
        info.Id,
        info.Name,
        string.IsNullOrWhiteSpace(opts.Model) ? null : opts.Model,
        info.IsLocal,
        info.DefaultBaseUrl));
}).RequireAuthorization();

app.MapGet("/api/ai/models", async (IOptions<AiOptions> ai, IAiProviderFactory factory) =>
{
    var opts = ai.Value;
    var provider = factory.GetActiveProvider();
    var baseUrl = string.IsNullOrWhiteSpace(opts.BaseUrl) ? provider.DefaultBaseUrl : opts.BaseUrl;
    var apiKey = string.IsNullOrWhiteSpace(opts.ApiKey) ? null : opts.ApiKey;
    var models = await provider.GetAvailableModelsAsync(apiKey, baseUrl);
    return Results.Ok(models);
}).RequireAuthorization();

// Session endpoints
app.MapGet("/api/sessions", async (ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    var sessions = await chat.GetSessionsAsync(userId.Value);
    return Results.Ok(sessions.Select(s => new SessionResponse(s.Id, s.Title, s.Provider, s.Model, s.CreatedAt, s.UpdatedAt)));
}).RequireAuthorization();

app.MapPost("/api/sessions", async (
    CreateSessionRequest req, ClaimsPrincipal user, IChatService chat, IOptions<AiOptions> ai) =>
{
    var userId = GetUserId(user)!;
    var opts = ai.Value;
    var provider = opts.Provider;
    var model = string.IsNullOrWhiteSpace(req.Model)
        ? (string.IsNullOrWhiteSpace(opts.Model) ? "default" : opts.Model)
        : req.Model!;

    var session = await chat.CreateSessionAsync(userId.Value, req.Title, req.SystemPrompt, provider, model);
    return Results.Created($"/api/sessions/{session.Id}",
        new SessionDetailResponse(session.Id, session.Title, session.SystemPrompt, session.Provider, session.Model, session.CreatedAt));
}).RequireAuthorization();

app.MapGet("/api/sessions/{id:guid}", async (Guid id, ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    var session = await chat.GetSessionAsync(userId.Value, id);
    return session is null
        ? Results.NotFound(new ErrorResponse("جلسه یافت نشد."))
        : Results.Ok(new SessionDetailResponse(session.Id, session.Title, session.SystemPrompt, session.Provider, session.Model, session.CreatedAt));
}).RequireAuthorization();

app.MapPatch("/api/sessions/{id:guid}", async (Guid id, UpdateSessionRequest req, ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    var session = await chat.UpdateSessionAsync(userId.Value, id, req.Title, req.SystemPrompt);
    return session is null
        ? Results.NotFound(new ErrorResponse("جلسه یافت نشد."))
        : Results.Ok(new SessionDetailResponse(session.Id, session.Title, session.SystemPrompt, session.Provider, session.Model, session.CreatedAt));
}).RequireAuthorization();

app.MapDelete("/api/sessions/{id:guid}", async (Guid id, ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    var deleted = await chat.DeleteSessionAsync(userId.Value, id);
    return deleted ? Results.NoContent() : Results.NotFound(new ErrorResponse("جلسه یافت نشد."));
}).RequireAuthorization();

// Message endpoints
app.MapGet("/api/sessions/{id:guid}/messages", async (Guid id, ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    var messages = await chat.GetMessagesAsync(userId.Value, id);
    return Results.Ok(messages.Select(m => new MessageResponse(m.Id, m.Role.ToString().ToLowerInvariant(), m.Content, m.CreatedAt)));
}).RequireAuthorization();

app.MapPost("/api/sessions/{id:guid}/messages", async (
    Guid id, SendMessageRequest req, ClaimsPrincipal user,
    IChatService chat, IAiProviderFactory providerFactory, IOptions<AiOptions> aiOptions, HttpContext httpContext) =>
{
    var userId = GetUserId(user)!;
    var session = await chat.GetSessionAsync(userId.Value, id);
    if (session is null)
    {
        httpContext.Response.StatusCode = 404;
        await httpContext.Response.WriteAsJsonAsync(new ErrorResponse("جلسه یافت نشد."));
        return;
    }

    await chat.AddUserMessageAsync(userId.Value, id, req.Content);

    var history = await chat.GetMessagesAsync(userId.Value, id);
    var messages = new List<ChatMessageDto>();
    if (!string.IsNullOrWhiteSpace(session.SystemPrompt))
        messages.Add(new ChatMessageDto(ChatMessageRole.System, session.SystemPrompt));

    foreach (var msg in history)
    {
        var role = msg.Role switch
        {
            MessageRole.System => ChatMessageRole.System,
            MessageRole.User => ChatMessageRole.User,
            _ => ChatMessageRole.Assistant
        };
        messages.Add(new ChatMessageDto(role, msg.Content));
    }

    var opts = aiOptions.Value;
    var provider = providerFactory.GetActiveProvider();
    var apiKey = string.IsNullOrWhiteSpace(opts.ApiKey) ? null : opts.ApiKey;
    var baseUrl = string.IsNullOrWhiteSpace(opts.BaseUrl) ? provider.DefaultBaseUrl : opts.BaseUrl;

    if (provider.RequiresApiKey && string.IsNullOrEmpty(apiKey))
    {
        httpContext.Response.StatusCode = 400;
        await httpContext.Response.WriteAsJsonAsync(new ErrorResponse("کلید API در appsettings.json (Ai:ApiKey) تنظیم نشده است."));
        return;
    }

    httpContext.Response.StatusCode = 200;
    httpContext.Response.ContentType = "text/event-stream";
    httpContext.Response.Headers.CacheControl = "no-cache";
    httpContext.Response.Headers.Connection = "keep-alive";

    var fullResponse = new StringBuilder();
    try
    {
        await foreach (var token in provider.StreamChatAsync(
            new ChatRequest(provider.ProviderName, session.Model, messages, apiKey, baseUrl),
            httpContext.RequestAborted))
        {
            fullResponse.Append(token);
            await httpContext.Response.WriteAsync($"event: token\ndata: {{\"content\":{System.Text.Json.JsonSerializer.Serialize(token)}}}\n\n");
            await httpContext.Response.Body.FlushAsync();
        }
    }
    catch (Exception ex)
    {
        await httpContext.Response.WriteAsync($"event: error\ndata: {{\"detail\":{System.Text.Json.JsonSerializer.Serialize(ex.Message)}}}\n\n");
        await httpContext.Response.Body.FlushAsync();
        return;
    }

    if (fullResponse.Length == 0)
    {
        await httpContext.Response.WriteAsync($"event: error\ndata: {{\"detail\":\"پاسخی از مدل دریافت نشد. تنظیمات Ai و سرویس محلی را بررسی کنید.\"}}\n\n");
        await httpContext.Response.Body.FlushAsync();
        return;
    }

    var saved = await chat.SaveAssistantMessageAsync(id, fullResponse.ToString());
    await httpContext.Response.WriteAsync($"event: done\ndata: {{\"messageId\":\"{saved.Id}\"}}\n\n");
    await httpContext.Response.Body.FlushAsync();
}).RequireAuthorization();

app.MapPost("/api/sessions/{id:guid}/messages/upload", async (
    Guid id, IFormFile file, ClaimsPrincipal user, IChatService chat) =>
{
    var userId = GetUserId(user)!;
    if (file.Length > 10 * 1024 * 1024)
        return Results.BadRequest(new ErrorResponse("حداکثر حجم فایل ۱۰ مگابایت است."));

    var allowedTypes = new[] { "text/plain", "application/pdf", "image/jpeg", "image/png", "image/webp" };
    if (!allowedTypes.Contains(file.ContentType))
        return Results.BadRequest(new ErrorResponse("نوع فایل پشتیبانی نمی‌شود."));

    await using var stream = file.OpenReadStream();
    var attachment = await chat.AddAttachmentAsync(userId.Value, id, file.FileName, file.ContentType, stream);
    return Results.Ok(new { attachment.Id, attachment.FileName, attachment.ContentType });
}).RequireAuthorization().DisableAntiforgery();

// SPA fallback — serve index.html for non-API routes
app.MapFallbackToFile("index.html");

app.Run();

static Guid? GetUserId(ClaimsPrincipal user)
{
    var sub = user.FindFirstValue(ClaimTypes.NameIdentifier);
    return Guid.TryParse(sub, out var id) ? id : null;
}

// DTOs
record RegisterRequest(string Email, string Password);
record LoginRequest(string Email, string Password);
record AuthResponse(string Token, string Email);
record UserResponse(Guid Id, string Email);
record ErrorResponse(string Detail);
record CreateSessionRequest(string? Model, string? Title, string? SystemPrompt);
record UpdateSessionRequest(string? Title, string? SystemPrompt);
record SessionResponse(Guid Id, string Title, string Provider, string Model, DateTime CreatedAt, DateTime UpdatedAt);
record SessionDetailResponse(Guid Id, string Title, string? SystemPrompt, string Provider, string Model, DateTime CreatedAt);
record SendMessageRequest(string Content);
record MessageResponse(Guid Id, string Role, string Content, DateTime CreatedAt);
record AiConfigResponse(string Provider, string ProviderName, string? Model, bool IsLocal, string? DefaultBaseUrl);

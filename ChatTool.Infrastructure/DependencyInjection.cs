using ChatTool.Core.Models;
using ChatTool.Core.Options;
using ChatTool.Core.Services;
using ChatTool.Infrastructure.Data;
using ChatTool.Infrastructure.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ChatTool.Infrastructure;

public sealed class AiProviderFactory(
    IEnumerable<IAiProvider> providers,
    IOptions<AiOptions> aiOptions) : IAiProviderFactory
{
    private readonly Dictionary<string, IAiProvider> _providers =
        providers.ToDictionary(p => p.ProviderName, StringComparer.OrdinalIgnoreCase);

    public IAiProvider GetActiveProvider()
    {
        var name = aiOptions.Value.Provider;
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("ارائه‌دهنده AI در appsettings.json (Ai:Provider) تنظیم نشده است.");

        return _providers.TryGetValue(name.Trim(), out var provider)
            ? provider
            : throw new KeyNotFoundException($"ارائه‌دهنده '{name}' پشتیبانی نمی‌شود. مقادیر مجاز: openai, anthropic, openrouter, ollama, lmstudio");
    }

    public IAiProvider GetProvider(string providerName) =>
        _providers.TryGetValue(providerName, out var provider)
            ? provider
            : throw new KeyNotFoundException($"ارائه‌دهنده '{providerName}' پشتیبانی نمی‌شود.");

    public ProviderInfo GetActiveProviderInfo()
    {
        var p = GetActiveProvider();
        return ToInfo(p);
    }

    private static ProviderInfo ToInfo(IAiProvider p) => new(
        p.ProviderName,
        p.ProviderName switch
        {
            "openai" => "OpenAI",
            "anthropic" => "Anthropic",
            "openrouter" => "OpenRouter",
            "ollama" => "Ollama",
            "lmstudio" => "LM Studio",
            _ => p.ProviderName
        },
        p.RequiresApiKey,
        p.IsLocal,
        p.DefaultBaseUrl);
}

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(configuration.GetConnectionString("Default") ?? "Data Source=chattool.db"));

        services.AddHttpClient();
        services.AddScoped<IAuthService, Services.AuthService>();
        services.AddScoped<IChatService, Services.ChatService>();
        services.AddScoped<IAiProviderFactory, AiProviderFactory>();

        services.AddScoped<IAiProvider, OpenAiProvider>();
        services.AddScoped<IAiProvider, AnthropicProvider>();
        services.AddScoped<IAiProvider, OpenRouterProvider>();
        services.AddScoped<IAiProvider, OllamaProvider>();
        services.AddScoped<IAiProvider, LmStudioProvider>();

        return services;
    }
}

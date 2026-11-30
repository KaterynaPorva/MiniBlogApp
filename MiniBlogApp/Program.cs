using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using MiniBlogApp.Services;
using MiniBlogApp.Builders;
using MiniBlogApp.Facades;
using MiniBlogApp.Observers;
using MiniBlogApp.Proxies;
using MiniBlogApp.Moderation;
using MiniBlogApp.Mcp;
using Anthropic;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

var builder = WebApplication.CreateBuilder(args);

// Razor Pages + Toast
builder.Services.AddMvc().AddNToastNotifyToastr();
builder.Services.AddRazorPages();

// Session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// =======================
// 🔹 DEPENDENCY INJECTION
// =======================

// Базові сервіси
builder.Services.AddSingleton<UserService>();
builder.Services.AddSingleton<IActivityLogger, LoggerService>();

// ✅ 1. Реєструємо НОВЕ ПОТОКОБЕЗПЕЧНЕ базове сховище
builder.Services.AddSingleton<ConcurrentBlogStorage>();

// ✅ 2. Proxy + Decorator (Збираємо "матрьошку" патернів)
builder.Services.AddSingleton<IBlogStorage>(provider =>
{
    // Крок 1: Отримуємо наше потокобезпечне сховище
    var baseStorage = provider.GetRequiredService<ConcurrentBlogStorage>();

    // Крок 2: Обгортаємо його в КЕШУЮЧИЙ PROXY (Замісник)
    var cachedStorage = new CachedBlogStorageProxy(baseStorage);

    // Крок 3: Обгортаємо Proxy у ДЕКОРАТОР для логування
    var logger = provider.GetRequiredService<IActivityLogger>();
    var loggingStorage = new LoggingBlogStorageDecorator(cachedStorage, logger);

    // Крок 4: Зовнішній ДЕКОРАТОР — нові й відредаговані пости йдуть на AI-модерацію
    return new ModeratingBlogStorageDecorator(loggingStorage, provider.GetRequiredService<ModerationQueue>());
});

// =======================
// 🤖 AI-МОДЕРАЦІЯ (LLM + fallback на правила)
// =======================
builder.Services.Configure<ModerationOptions>(builder.Configuration.GetSection("Ai:Moderation"));
builder.Services.AddSingleton<ModerationQueue>();
builder.Services.AddSingleton<KeywordContentModerator>();
builder.Services.AddSingleton<IContentModerator>(provider =>
{
    var options = provider.GetRequiredService<IOptions<ModerationOptions>>().Value;
    var keywords = provider.GetRequiredService<KeywordContentModerator>();
    var log = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Moderation");

    // Ключ: dotnet user-secrets set "Anthropic:ApiKey" "..." або змінна середовища ANTHROPIC_API_KEY
    var apiKey = builder.Configuration["Anthropic:ApiKey"] ?? Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    if (!options.UseLlm || string.IsNullOrWhiteSpace(apiKey))
    {
        log.LogWarning("LLM-модерацію вимкнено або немає API-ключа — працює модерація за правилами");
        return keywords;
    }

    var client = new AnthropicClient
    {
        ApiKey = apiKey,
        MaxRetries = options.MaxRetries,
        Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
    };
    log.LogInformation("LLM-модерація увімкнена, модель {Model}", options.Model);

    return new ResilientContentModerator(
        new ClaudeContentModerator(client, options.Model),
        keywords,
        TimeSpan.FromSeconds(options.TimeoutSeconds),
        provider.GetRequiredService<ILogger<ResilientContentModerator>>());
});
builder.Services.AddSingleton<PostModerationProcessor>();
builder.Services.AddHostedService<ModerationBackgroundService>();

// =======================
// 🔌 MCP-СЕРВЕР (дані блогу для AI-асистентів: Claude Desktop, Claude Code, ...)
// =======================
builder.Services
    .AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    // Кирилиця без \uXXXX-екранування: відповіді коротші й дешевші в токенах для асистента
    .WithTools<BlogMcpTools>(new JsonSerializerOptions(McpJsonUtilities.DefaultOptions)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    });

// ✅ НОВИЙ СЕРВІС: Експорт та імпорт даних (бекапи)
builder.Services.AddTransient<BackupService>();

// Адаптер (Adapter Pattern)
builder.Services.AddSingleton<IMarkdownParser, MarkdigAdapter>();

// Будівельник (Builder Pattern)
builder.Services.AddTransient<IPostBuilder, PostBuilder>();

// Фасад + Observer (Facade + Observer Pattern)
builder.Services.AddScoped<IBlogFacade>(provider =>
{
    var storage = provider.GetRequiredService<IBlogStorage>();
    var parser = provider.GetRequiredService<IMarkdownParser>();

    var facade = new BlogFacade(storage, parser);

    // Підписка на події
    facade.Subscribe(new CommentNotificationObserver());

    return facade;
});

// ✅ 3. ДОДАНО: Фоновий симулятор активності (запускається в окремому потоці)
builder.Services.AddHostedService<BotSimulationService>();

// =======================
// 🔹 BUILD APP
// =======================
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();
app.UseNToastNotify();

app.MapRazorPages();

// MCP-ендпоінт. Якщо задано Mcp:AuthToken — вимагаємо заголовок "Authorization: Bearer <token>".
var mcpToken = app.Configuration["Mcp:AuthToken"];
if (string.IsNullOrEmpty(mcpToken) && !app.Environment.IsDevelopment())
{
    app.Logger.LogWarning("Mcp:AuthToken не задано — MCP-ендпоінт /mcp відкритий без авторизації");
}
app.MapMcp("/mcp").AddEndpointFilter(async (context, next) =>
{
    if (!string.IsNullOrEmpty(mcpToken) &&
        !McpAuth.IsAuthorized(context.HttpContext.Request.Headers.Authorization.ToString(), mcpToken))
    {
        return Results.Unauthorized();
    }
    return await next(context);
});

app.Run();
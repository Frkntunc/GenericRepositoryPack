using ApplicationService.Extensions;
using Infrastructure.Extensions;
using Microsoft.AspNetCore.Authorization;
using Infrastructure.Seed;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Persistence.Contracts;
using RedisRateLimiting;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;
using Shared.Constants;
using Shared.Exceptions;
using Shared.Options;
using StackExchange.Redis;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using WebAPI.HealthChecks;
using WebAPI.Auth;
using WebAPI.Extensions;
using WebAPI.Filters;
using WebAPI.Helper;
using WebAPI.Middleware;
using Workify.WebAPI.Middleware;

var builder = WebApplication.CreateBuilder(args);

// -------------------------------------------------
// Logging
// -------------------------------------------------
var serviceName = (builder.Configuration["OTEL_SERVICE_NAME"] ?? "generic-repository-pack").ToLower();
var otelEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? "http://localhost:4317";

// Serilog Yapılandırması
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.OpenTelemetry(options =>
    {
        options.Endpoint = otelEndpoint;
        options.Protocol = OtlpProtocol.Grpc;
        options.ResourceAttributes = new Dictionary<string, object>
        {
            ["service.name"] = serviceName
        };
    })
    .WriteTo.Logger(l => l
        .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Information)
        .WriteTo.File("Logs/Info/log-.txt", rollingInterval: RollingInterval.Day))
    .WriteTo.Logger(l => l
        .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Warning)
        .WriteTo.File("Logs/Warning/log-.txt", rollingInterval: RollingInterval.Day))
    .WriteTo.Logger(l => l
        .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Error || e.Level == LogEventLevel.Fatal)
        .WriteTo.File("Logs/Error/log-.txt", rollingInterval: RollingInterval.Day))
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(serviceName))
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation(options =>
            {
                // Probe istekleri trace üretmesin.
                options.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health");
            })
            .AddHttpClientInstrumentation()
            .AddEntityFrameworkCoreInstrumentation() // DB takibi
            .AddRedisInstrumentation()
            // MassTransit publish/send/consume span'leri; trace context mesaj header'larıyla servisler arası taşınır.
            .AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)
            .AddOtlpExporter() // Veriyi 4317 portundaki Collector'a basar
            .SetSampler(new TraceIdRatioBasedSampler(1.0)); // Sistem prodda oturmaya başladığında zamanla düşür. 0.8 => 0.5 => 0.1
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation() // CPU/RAM gibi sistem metrikleri
            .AddMeter(MassTransit.Monitoring.InstrumentationOptions.MeterName) // Mesaj sayıları, süreler, hatalar
            .AddOtlpExporter();
    });

// -------------------------------------------------
// Services
// -------------------------------------------------
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);
builder.Services.AddLocalization();

// Altyapı adresleri appsettings.json'da tutulmaz (yanlışlıkla prod'da localhost'a bağlanmamak için):
// geliştirmede appsettings.Development.json, diğer ortamlarda ortam değişkenleri (Cache__RedisConfiguration vb.).
var redisConnString = builder.Configuration["Cache:RedisConfiguration"];
if (string.IsNullOrWhiteSpace(redisConnString))
    throw new InvalidOperationException("Cache:RedisConfiguration is not configured.");
var redisOptions = ConfigurationOptions.Parse(redisConnString);
redisOptions.AbortOnConnectFail = false;

var redisConnection = ConnectionMultiplexer.Connect(redisOptions);
builder.Services.AddSingleton<IConnectionMultiplexer>(redisConnection);

// Health checks (/health/live, /health/ready)
builder.Services.AddAppHealthChecks();

// Config binding
// Secret'lar appsettings.json'da tutulmaz: geliştirmede appsettings.Development.json / user-secrets,
// diğer ortamlarda ortam değişkenleri (Jwt__SecretKey, Csrf__SecretKey) ile verilir.
// Eksik veya kısa secret ile uygulama açılışta hata verir.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
        "Jwt:Issuer and Jwt:Audience must be configured.")
    .Validate(o => !string.IsNullOrEmpty(o.SecretKey) && System.Text.Encoding.UTF8.GetByteCount(o.SecretKey) >= 32,
        "Jwt:SecretKey must be configured and at least 32 bytes long.")
    .ValidateOnStart();
builder.Services.AddOptions<CsrfOptions>()
    .Bind(builder.Configuration.GetSection("Csrf"))
    .Validate(o => !string.IsNullOrEmpty(o.SecretKey) && System.Text.Encoding.UTF8.GetByteCount(o.SecretKey) >= 32,
        "Csrf:SecretKey must be configured and at least 32 bytes long.")
    .ValidateOnStart();
builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection("Cache"));
builder.Services.AddOptions<ConnectionStringsOptions>()
    .Bind(builder.Configuration.GetSection("ConnectionStrings"))
    .Validate(o => !string.IsNullOrWhiteSpace(o.SqlServerConnectionString),
        "ConnectionStrings:SqlServerConnectionString must be configured.")
    .ValidateOnStart();
builder.Services.AddOptions<QueueOptions>()
    .Bind(builder.Configuration.GetSection("Queue"))
    .Validate(o => !string.IsNullOrWhiteSpace(o.RabbitMqHost), "Queue:RabbitMqHost must be configured.")
    .ValidateOnStart();
builder.Services.Configure<CookieTokenOptions>(builder.Configuration.GetSection("CookieToken"));
builder.Services.Configure<FileLoggingOptions>(builder.Configuration.GetSection("FileLogging"));
builder.Services.Configure<AuthMiddlewareOptions>(builder.Configuration.GetSection("AuthMiddleware"));
builder.Services.Configure<SecurityHeaderOptions>(builder.Configuration.GetSection("SecurityHeader"));
builder.Services.Configure<AppLocalizationOptions>(builder.Configuration.GetSection("Localization"));
builder.Services.Configure<WebClientOptions>(builder.Configuration.GetSection("WebClient"));
builder.Services.Configure<LockoutOptions>(builder.Configuration.GetSection("Lockout"));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection("Seed"));

// Rate limiting (Redis yoksa bellek içi limiter'a düşer)
var rateLimitingOptions = builder.Configuration.GetSection("RateLimiting").Get<RateLimitingOptions>() ?? new RateLimitingOptions();
builder.Services.AddAppRateLimiting(redisConnection, rateLimitingOptions);

// Proxy arkasında gerçek istemci IP'si ve şeması: sadece güvenilen proxy'lerden gelen X-Forwarded-* başlıkları dikkate alınır.
// Varsayılan olarak sadece loopback güvenilir; reverse proxy / load balancer adresleri ForwardedHeaders:KnownProxies
// veya ForwardedHeaders:KnownNetworks (CIDR) ile tanımlanmalıdır.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        options.KnownProxies.Add(IPAddress.Parse(proxy));
    }

    foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

// CORS: sadece güvenilen web istemcisi originleri, cookie (credentials) ile.
const string WebClientCorsPolicy = "WebClient";
var trustedOrigins = builder.Configuration.GetSection("WebClient:TrustedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy(WebClientCorsPolicy, policy => policy
        .WithOrigins(trustedOrigins)
        .AllowCredentials()
        .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
        .WithHeaders("Content-Type", "Authorization", "Accept-Language", "X-Client-Type", "Idempotency-Key",
            builder.Configuration["Csrf:HeaderName"] ?? "X-CSRF-TOKEN"));
});

// Katman bağımlılıkları
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddPersistenceServices(builder.Configuration);

// Swagger + JWT (.NET 10 Classic Style)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opt =>
{
    opt.SwaggerDoc("v1", new OpenApiInfo { Title = "My API", Version = "v1" });

    // JWT Tanımlaması
    opt.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Bearer token kullanın. Örn: Bearer {token}"
    });

    opt.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddAuthorization();

// İzin handler'ı scoped: izinleri IUserPermissionService ile (cache, yoksa DB) okur.
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
// Yetkisiz isteklere ApiResponse formatında 401/403 döner.
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationResultHandler>();

// Cookie ayarları
builder.Services.Configure<CookiePolicyOptions>(opt =>
{
    opt.Secure = CookieSecurePolicy.Always;
    opt.MinimumSameSitePolicy = SameSiteMode.Strict;
    // HttpOnly cookie bazında belirlenir (CookieHelper): access/refresh token HttpOnly'dir; CSRF cookie ise
    // double-submit için JavaScript tarafından okunabilmelidir. "Always" CSRF cookie'sini de HttpOnly yapıp
    // tarayıcı istemcilerinde tüm POST/PUT/DELETE isteklerini kırıyordu.
    opt.HttpOnly = HttpOnlyPolicy.None;
});

// Controllers + Filters
builder.Services
    .AddControllers(o =>
    {
        o.Filters.Add<UnitOfWorkSaveChangesFilter>();
    })
    .PartManager.ApplicationParts.Add(new AssemblyPart(typeof(WebAPI.Controllers.UserController).Assembly));

builder.Services.Configure<ApiBehaviorOptions>(opt =>
{
    opt.InvalidModelStateResponseFactory = context =>
    {
        throw new ValidationException(ResponseCodes.ValidationError);
    };
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UnitOfWorkSaveChangesFilter>();

var app = builder.Build();

// -------------------------------------------------
// Middleware pipeline
// -------------------------------------------------

// Gerçek istemci IP'si her şeyden önce çözülmeli (log, rate limit, login IP kaydı bunu kullanır).
app.UseForwardedHeaders();

var supportedCultures = new[] { "en", "tr" };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures.Select(c => new CultureInfo(c)).ToList(),
    SupportedUICultures = supportedCultures.Select(c => new CultureInfo(c)).ToList()
};

// Accept-Language header’ını dikkate al
localizationOptions.RequestCultureProviders.Insert(0, new AcceptLanguageHeaderRequestCultureProvider());

// Localization, exception handler'dan ÖNCE çalışmalı; aksi halde exception'lardan üretilen mesajlar
// her zaman varsayılan dilde döner (kültür, iç middleware'den dönüşte geri alınır).
app.UseRequestLocalization(localizationOptions);
app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseRouting();
// CORS preflight (OPTIONS) istekleri kimlik doğrulamadan önce yanıtlanmalı.
app.UseCors(WebClientCorsPolicy);
app.UseCookiePolicy();
app.UseMiddleware<JwtCookieMiddleware>();
app.UseMiddleware<AuthMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<IdempotencyMiddleware>();
app.UseXssProtection(options => { options.SanitizeRequests = true; });
app.UseMiddleware<CsrfMiddleware>();

// Secret/ayar doğrulaması veritabanına dokunmadan ÖNCE yapılır (ValidateOnStart ancak host başlarken çalışır).
_ = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<CsrfOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<ConnectionStringsOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<QueueOptions>>().Value;

// Database migration + seed
using (var scope = app.Services.CreateScope())
{
    var tracker = scope.ServiceProvider.GetRequiredService<MigrationTracker>();
    await tracker.ApplyMigrationsAsync();

    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync();
}

// Gereksiz headerları kaldır
app.Use(async (ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers.Remove("Server");
        ctx.Response.Headers.Remove("X-Powered-By");
        return Task.CompletedTask;
    });
    await next();
});

// Swagger (sadece dev)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", () => Results.Redirect("/swagger"));
}

// Rate limit politikaları controller/action attribute'larıyla uygulanır (BaseController: UserPolicy, login: StrictLoginPolicy).
app.MapAppHealthChecks();
app.MapControllers();

app.Run();

// WebApplicationFactory (entegrasyon testleri) için Program sınıfını erişilebilir kılar.
public partial class Program { }

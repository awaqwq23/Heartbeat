using Heartbeat.Server.Authentication;
using Heartbeat.Server.Data;
using Heartbeat.Server.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var singleUser = builder.Configuration
    .GetSection(SingleUserOptions.SectionName)
    .Get<SingleUserOptions>() ?? new SingleUserOptions();
var localAccess = builder.Configuration
    .GetSection(LocalAccessOptions.SectionName)
    .Get<LocalAccessOptions>() ?? new LocalAccessOptions();

builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddAuthorization();
builder.Services.Configure<SingleUserOptions>(
    builder.Configuration.GetSection(SingleUserOptions.SectionName));
builder.Services.Configure<LocalAccessOptions>(
    builder.Configuration.GetSection(LocalAccessOptions.SectionName));
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
);

builder.Services.AddScoped<UsageService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<DeviceService>();
builder.Services.AddScoped<AppService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<InputEventService>();
builder.Services.AddScoped<RecapService>();
builder.Services.AddScoped<KnowledgeService>();
builder.Services.AddScoped<DigestAssembler>();
builder.Services.AddScoped<QuestionService>();
builder.Services.AddScoped<MoodReflectionService>();
builder.Services.Configure<MoodOptions>(builder.Configuration.GetSection(MoodOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<MoodReflectionWorker>();
builder.Services.Configure<RecapOptions>(builder.Configuration.GetSection(RecapOptions.Section));
// LLM 传输一处实现（ADR-029 issue 03）：叙事与发问共享 ChatCompletionClient，generator 退成 prompt+解析。
builder.Services.AddHttpClient<ChatCompletionClient>();
builder.Services.AddScoped<IRecapGenerator, OpenAiCompatibleRecapGenerator>();
builder.Services.AddScoped<IAskingGenerator, OpenAiCompatibleAskingGenerator>();
builder.Services.AddHttpClient("AuthService", client =>
{
    if (Uri.TryCreate(builder.Configuration["AuthService:Authority"], UriKind.Absolute, out var authority))
        client.BaseAddress = authority;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddHealthChecks();

// 上游 AuthService 签发两种令牌（同一 RSA 密钥/JWKS）：
//   - OIDC access token（Web 用户，authorization code + PKCE）：typ=at+jwt，issuer 带尾斜杠
//   - 会话 JWT（桌面 Agent 经 /api/v1/apikeys/exchange）：typ=JWT，issuer/audience 不带斜杠
// 按 JWT header 的 typ 路由到各自的 scheme，分别精确校验。
const string OidcScheme = "OidcBearer";
const string SessionScheme = "SessionBearer";

if (localAccess.Enabled)
{
    builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = "LocalSelector";
            options.DefaultChallengeScheme = "LocalSelector";
        })
        .AddPolicyScheme("LocalSelector", "Local browser or desktop Agent", options =>
        {
            options.ForwardDefaultSelector = context =>
                LocalAgentAuthenticationHandler.IsIngestionRequest(context.Request)
                    ? LocalAgentAuthenticationHandler.SchemeName
                    : CookieAuthenticationDefaults.AuthenticationScheme;
        })
        .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
        {
            options.Cookie.Name = localAccess.CookieName;
            options.Cookie.Path = localAccess.CookiePath;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.SlidingExpiration = true;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
        })
        .AddScheme<AuthenticationSchemeOptions, LocalAgentAuthenticationHandler>(
            LocalAgentAuthenticationHandler.SchemeName, _ => { });

}
else if (singleUser.Enabled)
{
    builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = SingleUserAuthenticationHandler.SchemeName;
            options.DefaultChallengeScheme = SingleUserAuthenticationHandler.SchemeName;
        })
        .AddScheme<AuthenticationSchemeOptions, SingleUserAuthenticationHandler>(
            SingleUserAuthenticationHandler.SchemeName, _ => { });
}
else
{
    var authSection = builder.Configuration.GetSection("AuthService");
    builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "TokenSelector";
        options.DefaultChallengeScheme = "TokenSelector";
    })
    .AddPolicyScheme("TokenSelector", "Selects bearer scheme by JWT typ", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            var header = context.Request.Headers.Authorization.ToString();
            var token = header.StartsWith("Bearer ") ? header["Bearer ".Length..] : null;
            return JwtTypeSniffer.IsOidcAccessToken(token) ? OidcScheme : SessionScheme;
        };
    })
    .AddJwtBearer(OidcScheme, options =>
    {
        options.Authority = authSection["Authority"];
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;

        // 上游未注册任何 resource，OIDC access token 不带 aud；留配置项以便上游补上后开启
        var oidcAudience = authSection["OidcAudience"];
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = !string.IsNullOrEmpty(oidcAudience),
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = authSection["OidcIssuer"],
            ValidAudience = oidcAudience,
            ValidTypes = ["at+jwt"],
            NameClaimType = "preferred_username",
            RoleClaimType = "role",
        };

        // aud 缺席的补偿：只接受签发给本应用客户端的令牌，
        // 拒绝同一 IdP 签给其他下游应用的 access token
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var expected = authSection["OidcClientId"];
                var actual = context.Principal?.FindFirst("client_id")?.Value;
                if (!string.IsNullOrEmpty(expected) && actual != expected)
                    context.Fail("Access token was issued to a different client.");
                return Task.CompletedTask;
            },
        };
    })
    .AddJwtBearer(SessionScheme, options =>
    {
        options.Authority = authSection["Authority"];
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = authSection["Issuer"],
            ValidAudience = authSection["Audience"],
            NameClaimType = "preferred_username",
            RoleClaimType = "role",
        };
    });
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// 全环境启动时自动应用迁移（见 ADR-013，取代 ADR-007）
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    // NormalizeMatcherIdentity 迁移的 C# 半边：StepsJson canonical 字节只有
    // System.Text.Json 能产（见 KnowledgeIdentityBackfill 注释）。幂等，干净库空转。
    await KnowledgeIdentityBackfill.RunAsync(db);
    // AddCollectorDeclarations 的种子半边（同理走 C#）：system/browser v1 幂等补插（ADR-030 §4）。
    await SeedDeclarations.SeedAsync(db);
    if (localAccess.Enabled)
    {
        var users = scope.ServiceProvider.GetRequiredService<UserService>();
        await users.ProvisionAsync(localAccess.OwnerId, localAccess.Username);
        if (localAccess.PublicDashboard)
            await users.UpdateVisibilityAsync(localAccess.OwnerId, true);
    }
    else if (singleUser.Enabled)
    {
        var users = scope.ServiceProvider.GetRequiredService<UserService>();
        await users.ProvisionAsync(singleUser.OwnerId, singleUser.Username);
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

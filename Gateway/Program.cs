
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Common.Exceptions;

namespace Gateway;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServiceDefaults();

        // Add services to the container.
        // 1. 读取配置
        var keycloakConfig = builder.Configuration.GetSection("Keycloak");
        var validIssuers = keycloakConfig.GetSection("ValidIssuers").Get<string[]>() ?? Array.Empty<string>();

        // 2. 配置认证
        builder.Services.AddAuthentication()
            .AddKeycloakJwtBearer(
                serviceName: "keycloak", // 对应 AppHost 中定义的 Keycloak 服务名
                realm: keycloakConfig["Realm"],
                options =>
                {
                    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment(); // 生产环境强制 HTTPS
                    options.Audience = keycloakConfig["Audience"];

                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuers = validIssuers,
                        ValidateAudience = true,
                        ValidateIssuer = true,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero
                    };

                    options.Events = new JwtBearerEvents
                    {
                        OnAuthenticationFailed = context =>
                        {
                            // 保持你原本严谨的异常映射
                            var exception = context.Exception switch
                            {
                                SecurityTokenExpiredException => new UnauthorizedException("Token 已过期"),
                                SecurityTokenInvalidAudienceException => new UnauthorizedException("Token audience 不匹配"),
                                SecurityTokenInvalidIssuerException => new UnauthorizedException("Token issuer 无效"),
                                _ => new UnauthorizedException($"Token 验证失败: {context.Exception.Message}")
                            };

                            context.HttpContext.Items["JwtException"] = exception;
                            return Task.CompletedTask;
                        }
                    };
                });

        // 3. 配置鉴权与策略
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("RequireCreator", policy => policy.RequireRole("creator", "admin"))
            .AddPolicy("RequireAdmin", policy => policy.RequireRole("admin"));

        // 4. 配置 YARP (反向代理)
        builder.Services.AddReverseProxy()
            .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();

        var app = builder.Build();

        app.MapDefaultEndpoints();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseAuthorization();

        app.Run();
    }
}

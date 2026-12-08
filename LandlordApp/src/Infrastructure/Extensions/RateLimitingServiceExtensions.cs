using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Lander.src.Infrastructure.Extensions;

public static class RateLimitingServiceExtensions
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            // LOGIN: max 5 pokušaja / 15 min po IP-u — nakon 5 zahtjeva lockout traje
            // do isteka prozora (do 15 minuta), što odgovara Security:LockoutMinutes u appsettings.
            options.AddPolicy<string>("login", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(15),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // REGISTER: max 3 registracije / sat po IP-u — sprječava masovno kreiranje lažnih naloga.
            options.AddPolicy<string>("register", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 3,
                        Window = TimeSpan.FromHours(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // CHANGE-PASSWORD: max 3 pokušaja / 10 min po korisniku (userId claim);
            // pada nazad na IP ako korisnik nije autentificiran.
            options.AddPolicy<string>("change-password", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"cp:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 3,
                        Window = TimeSpan.FromMinutes(10),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // MESSAGES-SEND: max 30 poruka / minuta po korisniku.
            options.AddPolicy<string>("messages-send", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"msg:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // CREATE-REVIEW: max 5 recenzija / dan po korisniku.
            options.AddPolicy<string>("create-review", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"rev:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromHours(24),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // REFRESH: every tab refreshes on page load and every ~15 minutes, and a household shares
            // one IP, so the strict "auth" limit signed people out. Guessing a 256-bit token is not
            // possible anyway; this only stops floods.
            options.AddPolicy<string>("refresh", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // AUTH (zadržan za ostale auth endpointe: forgot-password, reset-password, send-verification-email)
            options.AddPolicy<string>("auth", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromSeconds(30),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // ANALYTICS-TRACK: anonimni endpoint — max 60 događaja / minuta po IP-u
            // (sprječava botove da pumpaju analitičku tabelu i lažiraju "top viewed").
            options.AddPolicy<string>("analytics-track", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // CREATE-PAYMENT: each call creates a transaction through the Paddle API, so cap it
            // per user (IP fallback): 10 attempts / 5 min is generous for a real checkout.
            options.AddPolicy<string>("create-payment", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"pay:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(5),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // IMAGE-UPLOAD: 10 fajlova × 5 MB po requestu — max 10 requesta / 15 min po useru.
            options.AddPolicy<string>("image-upload", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"img:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(15),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // SEMANTIC-SEARCH: anonimni CPU-teški endpoint — max 20 zahtjeva / minuta po IP-u.
            options.AddPolicy<string>("semantic-search", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));

            // CHAT-UPLOAD: files sent in chat, per user. It used to share the strict "auth" limit
            // (5 / 30 s per IP) with forgot-password, so a few photos blocked password resets on
            // the same network and vice versa.
            options.AddPolicy<string>("chat-upload", httpContext =>
            {
                var userKey = httpContext.User?.FindFirst("userId")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"chatfile:{userKey}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(5),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            // SignalR: every HTTP request to the hubs (negotiate, and each long-polling round trip when
            // WebSockets are blocked). Per signed-in user, so people behind one IP (a company, mobile
            // carrier NAT) no longer share 20 requests a minute; anonymous requests stay per IP.
            options.AddPolicy<string>("signalr", httpContext =>
            {
                var userId = httpContext.User?.FindFirst("userId")?.Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: userId is not null
                        ? $"hub:user:{userId}"
                        : $"hub:ip:{httpContext.Connection.RemoteIpAddress}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = userId is not null ? 120 : 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.User?.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 200,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));
            options.RejectionStatusCode = 429;
        });

        return services;
    }
}

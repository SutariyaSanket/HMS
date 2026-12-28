using System.Text;
using System.Threading.RateLimiting;
using Hms.Api.Config;
using Hms.Api.Middleware;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Bson;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MongoSettings>(
    builder.Configuration.GetSection(MongoSettings.SectionName));
builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.Configure<ClinicSettings>(
    builder.Configuration.GetSection(ClinicSettings.SectionName));

builder.Services.AddSingleton<IMongoClient>(serviceProvider =>
{
    var settings = serviceProvider.GetRequiredService<IOptions<MongoSettings>>().Value;

    if (string.IsNullOrWhiteSpace(settings.ConnectionString))
    {
        throw new InvalidOperationException("Mongo:ConnectionString is not configured.");
    }

    return new MongoClient(settings.ConnectionString);
});

builder.Services.AddSingleton<IMongoDatabase>(serviceProvider =>
{
    var settings = serviceProvider.GetRequiredService<IOptions<MongoSettings>>().Value;
    var client = serviceProvider.GetRequiredService<IMongoClient>();

    return client.GetDatabase(settings.Database);
});

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? new JwtSettings();

if (string.IsNullOrWhiteSpace(jwtSettings.Key) || jwtSettings.Key.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "HmsAuth";
        options.DefaultChallengeScheme = "HmsAuth";
        options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddPolicyScheme("HmsAuth", "JWT for API, cookie for portal", options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Path.StartsWithSegments("/api") && context.Request.Headers.ContainsKey("Authorization")
                ? JwtBearerDefaults.AuthenticationScheme
                : CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "Hms.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
        options.LoginPath = "/";
        options.AccessDeniedPath = "/auth/denied";
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = 401;
            else
                context.Response.Redirect("/");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = 403;
            else
                context.Response.Redirect("/auth/denied");
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? Array.Empty<string>();
var singleOrigin = builder.Configuration["Cors:AllowedOrigin"];
var corsOrigins = allowedOrigins
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Concat(string.IsNullOrWhiteSpace(singleOrigin) ? Array.Empty<string>() : new[] { singleOrigin })
    .Select(origin => origin.Trim().TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("app", policy =>
    {
        if (corsOrigins.Length == 0)
        {
            policy.WithOrigins("http://localhost:5000", "https://localhost:5001");
        }
        else
        {
            policy.WithOrigins(corsOrigins);
        }

        policy.WithHeaders("Authorization", "Content-Type", "Accept")
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS");
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.PermitLimit = 10;
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.OnRejected = async (context, cancellationToken) =>
    {
        var http = context.HttpContext;

        if (http.Response.HasStarted)
        {
            return;
        }

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.ContentType = "application/problem+json";
        var message = HttpStatusProblemHelper.MessageFor(429);

        await http.Response.WriteAsJsonAsync(new Hms.Api.Dtos.ErrorResponse
        {
            Type = "about:blank",
            Title = HttpStatusProblemHelper.TitleFor(429),
            Status = 429,
            Detail = message,
            Error = message,
            Code = "RATE_LIMITED"
        }, cancellationToken);
    };
});

builder.Services.AddSingleton<IndexInitializer>();
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IUserRepository, MongoUserRepository>();
builder.Services.AddScoped<IPatientRepository, MongoPatientRepository>();
builder.Services.AddScoped<IDepartmentRepository, MongoDepartmentRepository>();
builder.Services.AddScoped<IDoctorRepository, MongoDoctorRepository>();
builder.Services.AddScoped<IAppointmentRepository, MongoAppointmentRepository>();
builder.Services.AddScoped<IMedicalRecordRepository, MongoMedicalRecordRepository>();
builder.Services.AddScoped<IPrescriptionRepository, MongoPrescriptionRepository>();
builder.Services.AddScoped<IInvoiceRepository, MongoInvoiceRepository>();
builder.Services.AddScoped<IDashboardRepository, MongoDashboardRepository>();
builder.Services.AddScoped<IDoctorScheduleRepository, MongoDoctorScheduleRepository>();
builder.Services.AddScoped<IHolidayRepository, MongoHolidayRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<HospitalSeeder>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<PatientVisitService>();
builder.Services.AddScoped<EarlierSlotService>();
builder.Services.AddScoped<PatientService>();
builder.Services.AddScoped<PatientLinkService>();
builder.Services.AddScoped<DepartmentService>();
builder.Services.AddScoped<SlotService>();
builder.Services.AddScoped<DoctorService>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<EmergencyService>();
builder.Services.AddScoped<MedicalRecordService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<ConsultationService>();
builder.Services.AddScoped<VisitBilling>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<SchedulingService>();
builder.Services.AddScoped<AdminSeeder>();
builder.Services.AddScoped<DbSeeder>();

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<AuditFilter>();
    options.Filters.Add<WorkflowWriteFilter>();
})
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors
                        .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? "Invalid value."
                            : error.ErrorMessage)
                        .ToArray());
            var message = errors
                .Select(entry => $"{entry.Key}: {entry.Value[0]}")
                .FirstOrDefault() ?? "Invalid request.";

            return new BadRequestObjectResult(new
            {
                type = "about:blank",
                title = HttpStatusProblemHelper.TitleFor(400),
                status = 400,
                detail = message,
                errors,
                error = message,
                code = "VALIDATION_ERROR"
            });
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<StatusCodeErrorMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
    context.Response.Headers.TryAdd(
        "Content-Security-Policy",
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'");
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseCors("app");
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PortalAccessMiddleware>();
app.UseAuthorization();

app.MapGet("/health", async (IMongoDatabase database) =>
{
    var mongoReachable = false;

    try
    {
        await database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
        mongoReachable = true;
    }
    catch (Exception)
    {
        mongoReachable = false;
    }

    return Results.Ok(new { status = "ok", mongo = mongoReachable });
}).AllowAnonymous();

app.MapControllers();

try
{
    await app.Services.GetRequiredService<IndexInitializer>().EnsureIndexesAsync();
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not ensure MongoDB indexes at startup.");
}

try
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not seed the default admin account.");
}

try
{
    await app.Services.GetRequiredService<HospitalSeeder>().SeedAsync();
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not seed hospital demo data.");
}

try
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not seed demo login accounts.");
}

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<VisitBilling>().RecoverAsync();
    await scope.ServiceProvider.GetRequiredService<ConsultationService>().RecoverAsync();
}

app.Run();

public partial class Program { }

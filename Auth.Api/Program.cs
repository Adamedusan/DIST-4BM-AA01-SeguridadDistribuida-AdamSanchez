using System.Text;
using Auth.Api.Data;
using Auth.Api.Entities;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Configuración de DbContext para AuthDB (SQL Server)
var connectionString = builder.Configuration.GetConnectionString("AuthConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=AuthDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Configuración de ASP.NET Core Identity (PBKDF2 seguro y bloqueo por intentos fallidos)
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    // Reglas de contraseñas robustas (PBKDF2 por defecto en Identity)
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;

    // Bloqueo de cuenta por intentos fallidos
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // Reglas de usuario
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<AuthDbContext>()
.AddDefaultTokenProviders();

// 3. Configuración de Autenticación JWT
var jwtKey = builder.Configuration["Jwt:Key"] ?? "ClaveSeguraSuperSecretaDeAutenticacionDistribuida2026!ComercialEcuador";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "https://auth.comercial.ec";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "https://api.comercial.ec";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

// 4. Inyección de servicios de aplicación
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();

// 5. Configuración de IHttpClientFactory con BaseAddress y Timeout explícitos
var usuariosBaseUrl = builder.Configuration["Services:UsuariosApi:BaseAddress"] ?? "https://localhost:7002";
var notificacionesBaseUrl = builder.Configuration["Services:NotificacionesApi:BaseAddress"] ?? "https://localhost:7003";
var internalApiKey = builder.Configuration["InternalSecurity:ApiKey"] ?? "SecretApiKey-Distribuido-Comercial-2026-X99";

builder.Services.AddHttpClient<IUsuariosClient, UsuariosClient>(client =>
{
    client.BaseAddress = new Uri(usuariosBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5); // Timeout explícito de 5 segundos
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
});

builder.Services.AddHttpClient<INotificacionesClient, NotificacionesClient>(client =>
{
    client.BaseAddress = new Uri(notificacionesBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5); // Timeout explícito de 5 segundos
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
});

// 6. Controladores y Swagger con versión válida 'v1' y autorización JWT Bearer
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Auth.Api - Módulo de Autenticación y Seguridad",
        Version = "v1",
        Description = "Microservicio de autenticación local, JWT, Google OIDC y administración de identidades para el Sistema Comercial Ecuador."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingrese el token JWT obtenido en /api/auth/login o /api/auth/google en el formato: Bearer {token}"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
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

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowLocalViews", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Manejo global de excepciones con respuesta JSON consistente (evita HTML en errores inesperados)
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Ocurrió un error interno inesperado en Auth.Api."
        });
    });
});

// Sembrado seguro de roles y administrador inicial
await DbInitializer.SeedAsync(app.Services, app.Configuration);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Auth.Api v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("AllowLocalViews");
app.UseDefaultFiles(); // Habilita que index.html se sirva automáticamente en la raíz '/'
app.UseStaticFiles();  // Sirve archivos estáticos desde wwwroot

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

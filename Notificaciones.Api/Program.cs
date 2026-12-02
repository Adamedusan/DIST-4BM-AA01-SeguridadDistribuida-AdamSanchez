using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Notificaciones.Api.Data;
using Notificaciones.Api.Security;
using Notificaciones.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. DbContext para NotificacionesDB
var connectionString = builder.Configuration.GetConnectionString("NotificacionesConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=NotificacionesDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

builder.Services.AddDbContext<NotificacionesDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Registro de servicios de correo real y notificaciones
builder.Services.AddScoped<IEmailSenderService, EmailSenderService>();
builder.Services.AddScoped<INotificacionService, NotificacionService>();

// 3. Autenticación JWT sincronizada con Auth.Api (para uso administrativo)
var jwtKey = builder.Configuration["Jwt:Key"] ?? "ClaveSeguraSuperSecretaDeAutenticacionDistribuida2026!ComercialEcuador";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "https://auth.comercial.ec";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "https://api.comercial.ec";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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

// 4. Controladores y Swagger con versión válida 'v1', JWT Bearer y X-Internal-Api-Key
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowLocalViews", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Notificaciones.Api - Despacho de Correos y Plantillas",
        Version = "v1",
        Description = "Microservicio para envío real de correos mediante SMTP y auditoría. Requiere X-Internal-Api-Key o JWT con rol Administrador."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Token JWT de Administrador emitido por Auth.Api: Bearer {token}"
    });

    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Name = "X-Internal-Api-Key",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Clave interna requerida en el encabezado 'X-Internal-Api-Key' para llamadas autorizadas entre microservicios."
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

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Ocurrió un error interno inesperado en Notificaciones.Api."
        });
    });
});

// Sembrado inicial de plantillas
await DbInitializer.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Notificaciones.Api v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("AllowLocalViews");
app.UseAuthentication();

// Middleware de seguridad: exige X-Internal-Api-Key válida o JWT de Administrador
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();

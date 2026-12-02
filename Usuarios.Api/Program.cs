using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Usuarios.Api.Data;
using Usuarios.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. DbContext para UsuariosDB (sin FK cruzada con AuthDB)
var connectionString = builder.Configuration.GetConnectionString("UsuariosConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=UsuariosDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

builder.Services.AddDbContext<UsuariosDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Inyección de servicio de negocio
builder.Services.AddScoped<IPerfilService, PerfilService>();

// 3. Autenticación JWT sincronizada con Auth.Api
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

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowLocalViews", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

// 4. Controladores y Swagger con versión válida 'v1' y autorización JWT Bearer
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Usuarios.Api - Módulo de Perfiles Comerciales",
        Version = "v1",
        Description = "Microservicio para consulta, creación y modificación auditada de perfiles de usuarios vinculados por UsuarioId."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingrese el token JWT en el formato: Bearer {token}"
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

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Ocurrió un error interno inesperado en Usuarios.Api."
        });
    });
});

// Sembrado inicial de perfiles
await DbInitializer.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Usuarios.Api v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("AllowLocalViews");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

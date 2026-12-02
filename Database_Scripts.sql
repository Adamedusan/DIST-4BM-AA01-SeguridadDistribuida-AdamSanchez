/* =========================================================================
   1. AuthDB - Esquema Identity con IDs Enteros Autoincrementables (INT IDENTITY)
   ========================================================================= */
IF DB_ID(N'AuthDB') IS NULL
    CREATE DATABASE AuthDB;
GO

USE AuthDB;
GO

-- Roles base: Cliente y Administrador
IF OBJECT_ID(N'dbo.AspNetRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetRoles (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Name NVARCHAR(256) NULL,
        NormalizedName NVARCHAR(256) NULL,
        ConcurrencyStamp NVARCHAR(MAX) NULL
    );
    CREATE UNIQUE INDEX RoleNameIndex ON dbo.AspNetRoles(NormalizedName) WHERE NormalizedName IS NOT NULL;
END
GO

-- Usuarios de identidad (Id entero autoincremental)
IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUsers (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserName NVARCHAR(256) NULL,
        NormalizedUserName NVARCHAR(256) NULL,
        Email NVARCHAR(256) NULL,
        NormalizedEmail NVARCHAR(256) NULL,
        EmailConfirmed BIT NOT NULL DEFAULT 0,
        PasswordHash NVARCHAR(MAX) NULL, -- Hash PBKDF2 de ASP.NET Core Identity
        SecurityStamp NVARCHAR(MAX) NULL,
        ConcurrencyStamp NVARCHAR(MAX) NULL,
        PhoneNumber NVARCHAR(256) NULL,
        PhoneNumberConfirmed BIT NOT NULL DEFAULT 0,
        TwoFactorEnabled BIT NOT NULL DEFAULT 0,
        LockoutEnd DATETIMEOFFSET NULL,
        LockoutEnabled BIT NOT NULL DEFAULT 1,
        AccessFailedCount INT NOT NULL DEFAULT 0,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAt DATETIME2 NULL
    );
    CREATE UNIQUE INDEX UserNameIndex ON dbo.AspNetUsers(NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
    CREATE INDEX EmailIndex ON dbo.AspNetUsers(NormalizedEmail);
END
GO

-- Asignación de roles (Cliente / Administrador)
IF OBJECT_ID(N'dbo.AspNetUserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserRoles (
        UserId INT NOT NULL,
        RoleId INT NOT NULL,
        PRIMARY KEY (UserId, RoleId),
        CONSTRAINT FK_AspNetUserRoles_Users FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AspNetUserRoles_Roles FOREIGN KEY (RoleId) REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE
    );
END
GO

-- Identidades externas (Google OpenID Connect usando ProviderKey = 'sub')
IF OBJECT_ID(N'dbo.AspNetUserLogins', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserLogins (
        LoginProvider NVARCHAR(450) NOT NULL,
        ProviderKey NVARCHAR(450) NOT NULL,
        ProviderDisplayName NVARCHAR(MAX) NULL,
        UserId INT NOT NULL,
        PRIMARY KEY (LoginProvider, ProviderKey),
        CONSTRAINT FK_AspNetUserLogins_Users FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.AspNetUserClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserClaims (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId INT NOT NULL,
        ClaimType NVARCHAR(MAX) NULL,
        ClaimValue NVARCHAR(MAX) NULL,
        CONSTRAINT FK_AspNetUserClaims_Users FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.AspNetUserTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserTokens (
        UserId INT NOT NULL,
        LoginProvider NVARCHAR(450) NOT NULL,
        Name NVARCHAR(450) NOT NULL,
        Value NVARCHAR(MAX) NULL,
        PRIMARY KEY (UserId, LoginProvider, Name),
        CONSTRAINT FK_AspNetUserTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.AspNetRoleClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetRoleClaims (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        RoleId INT NOT NULL,
        ClaimType NVARCHAR(MAX) NULL,
        ClaimValue NVARCHAR(MAX) NULL,
        CONSTRAINT FK_AspNetRoleClaims_Roles FOREIGN KEY (RoleId) REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE
    );
END
GO

-- Tokens de recuperación de contraseña de un solo uso
IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetTokens (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId INT NOT NULL,
        TokenHash NVARCHAR(256) NOT NULL,
        ExpiresAt DATETIME2 NOT NULL,
        UsedAt DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_PasswordResetTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_PasswordResetTokens_UserId ON dbo.PasswordResetTokens(UserId);
END
GO


/* =========================================================================
   2. UsuariosDB - Perfiles e Historial con IDs Enteros Autoincrementables
   ========================================================================= */
IF DB_ID(N'UsuariosDB') IS NULL
    CREATE DATABASE UsuariosDB;
GO

USE UsuariosDB;
GO

IF OBJECT_ID(N'dbo.Perfiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Perfiles (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UsuarioId INT NOT NULL UNIQUE, -- Identificador entero compartido con AuthDB (sin FK cross-database)
        NombreCompleto NVARCHAR(150) NOT NULL,
        Correo NVARCHAR(256) NOT NULL,
        Telefono NVARCHAR(30) NULL,
        Ciudad NVARCHAR(100) NULL,
        Direccion NVARCHAR(250) NULL,
        Activo BIT NOT NULL DEFAULT 1,
        FechaCreacion DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        FechaActualizacion DATETIME2 NULL
    );
    CREATE INDEX IX_Perfiles_Correo ON dbo.Perfiles(Correo);
END
GO

IF OBJECT_ID(N'dbo.HistorialCambiosPerfil', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HistorialCambiosPerfil (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UsuarioId INT NOT NULL,
        ModificadoPorUsuarioId INT NOT NULL,
        CampoModificado NVARCHAR(100) NOT NULL,
        ValorAnterior NVARCHAR(250) NULL,
        ValorNuevo NVARCHAR(250) NULL,
        FechaCambio DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_HistorialCambiosPerfil_UsuarioId ON dbo.HistorialCambiosPerfil(UsuarioId);
END
GO


/* =========================================================================
   3. NotificacionesDB - EnviosCorreo y Plantillas con IDs Enteros Autoincrementables
   ========================================================================= */
IF DB_ID(N'NotificacionesDB') IS NULL
    CREATE DATABASE NotificacionesDB;
GO

USE NotificacionesDB;
GO

IF OBJECT_ID(N'dbo.PlantillasCorreo', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PlantillasCorreo (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Codigo NVARCHAR(50) NOT NULL UNIQUE,
        Asunto NVARCHAR(200) NOT NULL,
        CuerpoHtml NVARCHAR(MAX) NOT NULL,
        Activa BIT NOT NULL DEFAULT 1,
        FechaCreacion DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
GO

IF OBJECT_ID(N'dbo.EnviosCorreo', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnviosCorreo (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UsuarioId INT NULL,
        Destinatario NVARCHAR(256) NOT NULL,
        TipoNotificacion NVARCHAR(50) NOT NULL,
        Asunto NVARCHAR(200) NOT NULL,
        EstadoEnvio NVARCHAR(30) NOT NULL,
        Proveedor NVARCHAR(50) NOT NULL DEFAULT N'SMTP',
        DetalleError NVARCHAR(500) NULL,
        FechaIntento DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        FechaEnvio DATETIME2 NULL
    );
    CREATE INDEX IX_EnviosCorreo_Destinatario ON dbo.EnviosCorreo(Destinatario);
    CREATE INDEX IX_EnviosCorreo_FechaIntento ON dbo.EnviosCorreo(FechaIntento);
END
GO

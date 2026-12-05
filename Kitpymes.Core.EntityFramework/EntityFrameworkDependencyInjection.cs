// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkDependencyInjection.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Linq;
using Kitpymes.Core.Shared.Extensions;
using Kitpymes.Core.Shared.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static System.Formats.Asn1.AsnWriter;

/*
    Clase de extensión EntityFrameworkDependencyInjection
    Contiene las extensiones de los servicios de entity framework
*/

/// <summary>
/// Clase de extensión <c>EntityFrameworkDependencyInjection</c>.
/// Contiene las extensiones de los servicios de entity framework.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las extensiones de los servicios para entity framework.</para>
/// </remarks>
public static class EntityFrameworkDependencyInjection
{
    /// <summary>
    /// Carga la configuración de la base de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TDbContext>(this IServiceCollection services)
        where TDbContext : EntityFrameworkDbContext
    {
        var databaseSettings = services.ToSettings<DatabaseSettings>().ToThrowIfNullOrEmpty();

        var dbProvider = databaseSettings.DbProvider.ToEnum<DbProvider>();

        switch (dbProvider)
        {
            case DbProvider.Memory:
                services.LoadInMemoryDatabase<TDbContext>();
                break;
            case DbProvider.SqlServer:
                services.LoadSqlServer<TDbContext>(databaseSettings.SqlServerSettings);
                break;
            case DbProvider.SQLite:
            default:
                Verify.ToThrowIf($"Unsupported database provider: {databaseSettings.DbProvider}", () => true);
                break;
        }

        return services;
    }

    /// <summary>
    /// Carga la configuración de la base de datos.
    /// </summary>
    /// <typeparam name="TIDbContext">Tipo de interfaz del contexto.</typeparam>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TIDbContext, TDbContext>(
        this IServiceCollection services)
      where TIDbContext : class
      where TDbContext : EntityFrameworkDbContext, TIDbContext
    {
        services.AddScoped<TIDbContext, TDbContext>();

        return services.LoadDatabase<TDbContext>();
    }

    #region SqlServer

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerSettings">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext>(
       this IServiceCollection services,
       SqlServerSettings? sqlServerSettings)
    where TDbContext : EntityFrameworkDbContext
    {
        sqlServerSettings.ToThrowIfNullOrEmpty();

        var entityFrameworkSettings = sqlServerSettings as EntityFrameworkSettings;

        var sensitiveData = services.ToSensitiveDataLogging(sqlServerSettings);

        entityFrameworkSettings.DbContextOptions = dbContextOptions => dbContextOptions
            .UseSqlServer(sqlServerSettings.Connection, sqlServerSettings.SqlServerOptions)
            .WithLogError(sqlServerSettings.LogErrors == true, sensitiveData);

        var context = services.LoadContext<TDbContext>(entityFrameworkSettings);

        return context;
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerOptions">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
    {
        var settings = sqlServerOptions.ToConfigureOrDefault().SqlServerSettings;

        return services.LoadSqlServer<TDbContext>(settings);
    }

    #endregion SqlServer

    #region SqlServerWithUnitOfWork

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <typeparam name="TUnitOfWork">Tipo de unidad de trabajo.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerOptions">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {
        var settings = sqlServerOptions.ToConfigureOrDefault().SqlServerSettings;

        return services.LoadSqlServer<TDbContext, TUnitOfWork>(settings);
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <typeparam name="TUnitOfWork">Tipo de unidad de trabajo.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerSettings">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        SqlServerSettings sqlServerSettings)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {
        var settings = sqlServerSettings.ToThrowIfNullOrEmpty();

        services
            .AddScoped<EntityFrameworkDbContext, TDbContext>()
            .AddScoped<IEntityFrameworkUnitOfWork, TUnitOfWork>();

        var sensitiveData = services.ToSensitiveDataLogging(settings);

        settings.DbContextOptions = dbContextOptions => dbContextOptions
                .UseSqlServer(settings.Connection, settings.SqlServerOptions)
                .WithLogError(settings.LogErrors == true, sensitiveData);

        return services.LoadContext<TDbContext>(settings);
    }

    #endregion SqlServerWithUnitOfWork

    #region Inmemory

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="inMemoryDbContextOptions">Configuración del contexto.</param>
    /// <param name="databaseName">Nombre de la base de datos.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadInMemoryDatabase<TDbContext>(
        this IServiceCollection services,
        Action<InMemoryDbContextOptionsBuilder>? inMemoryDbContextOptions = null,
        string? databaseName = null)
            where TDbContext : DbContext
    {
        databaseName ??= typeof(TDbContext).Name;

        void ContextOptions(EntityFrameworkOptions dbContextOptions) => dbContextOptions
            .WithOptions(options => options
                .UseInMemoryDatabase(databaseName, inMemoryDbContextOptions)
                .WithLogError());

        return services.LoadContext<TDbContext>(ContextOptions);
    }

    #endregion Inmemory

    #region DbContext

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="entityFrameworkOptions">Configuración de entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadContext<TDbContext>(
        this IServiceCollection services,
        Action<EntityFrameworkOptions> entityFrameworkOptions)
            where TDbContext : DbContext
    {
        var settings = entityFrameworkOptions.ToConfigureOrDefault().EntityFrameworkSettings;

        return services.LoadContext<TDbContext>(settings);
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="entityFrameworkSettings">Configuración de entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadContext<TDbContext>(
       this IServiceCollection services,
       EntityFrameworkSettings entityFrameworkSettings)
           where TDbContext : DbContext
    {
        var settings = entityFrameworkSettings.ToThrowIfNullOrEmpty();

        services.ToThrowIfUnsafeOutsideDevelopment(settings);

        var context = services
            .AddDbContextFactory<TDbContext>(settings.DbContextOptions, ServiceLifetime.Scoped)
                .ToService<TDbContext>()
                    .ToThrowIfNullOrEmpty();

        if (settings.Delete == true)
        {
            context.Database.EnsureDeleted();
        }

        if (settings.Create == true)
        {
            context.Database.EnsureCreated();
        }
        else if (settings.Migrate == true)
        {
            context.Database.Migrate();
        }

        return context;
    }

    #endregion DbContext

    #region Private

    // Hasta la 2.2.0, WithDelete, WithCreate y WithMigrate de SqlServerOptions no llegaban a la configuración y no
    // hacían nada. Desde la 2.3.0 se aplican, pero fuera de Development sólo con un permiso dado desde código: un
    // WithDelete() olvidado no puede borrar la base de producción. Antes de tocar la base y en todos los caminos (también
    // si la configuración de SqlServerOptions se pasa a mano). Lo que no viene de esos With (appsettings, la propiedad
    // asignada a mano) sigue como en la 2.2.0 hasta la 3.0.0.
    private static void ToThrowIfUnsafeOutsideDevelopment(this IServiceCollection services, EntityFrameworkSettings settings)
    {
        var delete = settings.Delete == true && settings.DeleteFromSqlServerOptions && !settings.AllowDeleteOutsideDevelopment;
        var createOrMigrate = (settings.Create == true || settings.Migrate == true) && settings.CreateOrMigrateFromSqlServerOptions && !settings.AllowCreateOrMigrateOutsideDevelopment;

        if (!delete && !createOrMigrate)
        {
            return;
        }

        var environment = services.ToEnvironmentName();

        if (string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Verify.ToThrowIf(
            $"WithDelete borra la base al arrancar y el entorno es '{environment}', no Development: no se ejecuta. Si de verdad hay que borrarla fuera de Development, WithAllowDeleteOutsideDevelopment().",
            () => delete);

        Verify.ToThrowIf(
            $"WithCreate o WithMigrate cambian la base al arrancar y el entorno es '{environment}', no Development: no se ejecutan. Para permitirlo fuera de Development, WithAllowCreateOrMigrateOutsideDevelopment().",
            () => createOrMigrate);
    }

    // WithLogErrors de SqlServerOptions, que hasta la 2.2.0 no hacía nada, no vuelca los valores de los parámetros
    // (datos personales) fuera de Development. LogErrors de appsettings sigue como en la 2.2.0.
    private static bool ToSensitiveDataLogging(this IServiceCollection services, EntityFrameworkSettings settings)
        => settings.LogErrors != true
            || !settings.LogErrorsFromSqlServerOptions
            || string.Equals(services.ToEnvironmentName(), Environments.Development, StringComparison.OrdinalIgnoreCase);

    // El entorno de la aplicación: el IHostEnvironment registrado (el que registran WebApplication y el host de .NET)
    // y, si no hay ninguno, ASPNETCORE_ENVIRONMENT o DOTNET_ENVIRONMENT. Sin nada, Production, como el host de .NET.
    private static string ToEnvironmentName(this IServiceCollection services)
    {
        var descriptor = services.LastOrDefault(x => x.ServiceType == typeof(IHostEnvironment) && !x.IsKeyedService);

        var registered = descriptor?.ImplementationInstance as IHostEnvironment
            ?? (descriptor is null ? null : services.ToService<IHostEnvironment>());

        var environment = registered is not null
            ? registered.EnvironmentName
            : System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                ?? System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        return string.IsNullOrWhiteSpace(environment) ? Environments.Production : environment;
    }

    #endregion Private
}

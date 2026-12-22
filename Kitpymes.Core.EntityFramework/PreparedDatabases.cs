// -----------------------------------------------------------------------
// <copyright file="PreparedDatabases.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

/// <summary>
/// Las bases ya borradas, creadas o migradas en este arranque. Con varios contextos en la misma base, el segundo no borra lo
/// que preparó el primero, y sus tablas se crean aunque la base ya no esté vacía.
/// </summary>
/// <remarks>
/// <para>La base se reconoce por el servidor y el nombre de la conexión: con dos nombres del mismo servidor
/// (<c>localhost</c> y <c>.</c>) son dos bases distintas.</para>
/// </remarks>
internal sealed class PreparedDatabases
{
    private readonly HashSet<(string Provider, string DataSource, string Database)> _deleted = new ();
    private readonly Dictionary<(string Provider, string DataSource, string Database), (bool Created, bool Migrated, HashSet<Type> Contexts)> _prepared = new ();

    /// <summary>
    /// Borra, crea y migra la base de un contexto, según sus ajustes.
    /// </summary>
    /// <param name="context">El contexto.</param>
    /// <param name="settings">Los ajustes.</param>
    internal void Prepare(DbContext context, EntityFrameworkSettings settings)
    {
        var delete = settings.Delete == true;
        var create = settings.Create == true;

        // Una base en memoria es de su contexto: no hay nada que compartir.
        if (!context.Database.IsRelational())
        {
            _ = delete && context.Database.EnsureDeleted();
            _ = create && context.Database.EnsureCreated();

            return;
        }

        var database = Identify(context);

        if (delete && !_deleted.Contains(database))
        {
            if (_prepared.ContainsKey(database))
            {
                throw new InvalidOperationException($"{context.GetType().Name} pide borrar una base que otro contexto ya ha creado o migrado en este arranque: no se borra. Pide el borrado en el primero que se registra.");
            }

            context.Database.EnsureDeleted();
            _deleted.Add(database);
        }

        if (create)
        {
            Create(context, database);
        }
        else if (settings.Migrate == true)
        {
            context.Database.Migrate();
            Register(context, database, false, true);
        }
    }

    private static (string Provider, string DataSource, string Database) Identify(DbContext context)
    {
        var connection = context.Database.GetDbConnection();
        var provider = context.Database.ProviderName ?? string.Empty;

        // El servidor y la base no distinguen mayúsculas; un fichero de SQLite, según el sistema.
        return provider.EndsWith("Sqlite", StringComparison.Ordinal)
            ? (provider, connection.DataSource, connection.Database)
            : (provider, connection.DataSource.ToUpperInvariant(), connection.Database.ToUpperInvariant());
    }

    private void Create(DbContext context, (string Provider, string DataSource, string Database) database)
    {
        if (context.Database.EnsureCreated())
        {
            Register(context, database, true);
        }
        else if (_prepared.TryGetValue(database, out var prepared) && prepared.Created && prepared.Contexts.Add(context.GetType()))
        {
            // EnsureCreated no hace nada si la base ya tiene alguna tabla, aunque sea de otro contexto.
            ((IRelationalDatabaseCreator)context.GetService<IDatabaseCreator>()).CreateTables();
        }
        else if (prepared.Contexts is not null && !prepared.Contexts.Contains(context.GetType()) && prepared.Migrated)
        {
            throw new InvalidOperationException($"{context.GetType().Name} pide crear sus tablas en una base que otro contexto ha migrado en este arranque, y no se crearían: usa Migrate también en éste.");
        }
        else
        {
            // Ya existía: se conserva, y tampoco la puede borrar otro.
            Register(context, database, false);
        }
    }

    private void Register(DbContext context, (string Provider, string DataSource, string Database) database, bool created, bool migrated = false)
        => _prepared.TryAdd(database, (created, migrated, new HashSet<Type> { context.GetType() }));
}

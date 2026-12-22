// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkSettings.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

/*
   Clase de configuración EntityFrameworkSettings
   Contiene las propiedades para la configuración de entity framework
*/

/// <summary>
/// Clase de configuración <c>EntityFrameworkSettings</c>.
/// Contiene las propiedades para la configuración de entity framework.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las propiedades para la configuración de entity framework.</para>
/// </remarks>
public class EntityFrameworkSettings
{
    /// <summary>
    /// Valor por defecto que indica si esta habilitado el servicio.
    /// </summary>
    public const bool DefaultEnabled = false;

    /// <summary>
    /// Si se habilita la eliminación de la base de datos si esta existe.
    /// </summary>
    public const bool DefaultCreate = false;

    /// <summary>
    /// Si se habilitan las migraciones.
    /// </summary>
    public const bool DefaultDelete = false;

    /// <summary>
    /// Si se habilita el log de errores.
    /// </summary>
    public const bool DefaultMigrate = false;

    /// <summary>
    /// Si se habilita el log de errores.
    /// </summary>
    public const bool DefaultLogErrors = false;

    private bool _enabled = DefaultEnabled;
    private bool _create = DefaultCreate;
    private bool _delete = DefaultDelete;
    private bool _migrate = DefaultMigrate;
    private bool _logErrors = DefaultLogErrors;

    /// <summary>
    /// Obtiene o establece un valor que indica el servicio esta habilitado.
    /// <para><strong>Default:</strong> <see cref="DefaultEnabled"/> = false.</para>
    /// </summary>
    public bool? Enabled
    {
        get => _enabled;
        set
        {
            if (value.HasValue)
            {
                _enabled = value.Value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si se habilita la creación de la base de datos si no existe.
    /// No utiliza migraciones para crear la base de datos y, por lo tanto, no se puede actualizar posteriormente mediante migraciones.
    /// </summary>
    public bool? Create
    {
        get => _create;
        set
        {
            if (value.HasValue)
            {
                _create = value.Value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si se habilitan las migraciones.
    /// Creará la base de datos si aún no existe.
    /// Es mutuamente excluyente con IsEnsuredDeletedEnabled.
    /// </summary>
    public bool? Migrate
    {
        get => _migrate;
        set
        {
            if (value.HasValue)
            {
                _migrate = value.Value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si se habilita la eliminación de la base de datos si esta existe.
    /// </summary>
    public bool? Delete
    {
        get => _delete;
        set
        {
            if (value.HasValue)
            {
                _delete = value.Value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si obtiene o establece un valor para habilitar el registro de errores del contexto.
    /// </summary>
    public bool? LogErrors
    {
        get => _logErrors;
        set
        {
            if (value.HasValue)
            {
                _logErrors = value.Value;
            }
        }
    }

    /// <summary>
    /// Obtiene un valor que indica si se puede borrar la base al arrancar en el entorno Development. Por defecto, no:
    /// lanza. Se activa sólo desde código, con <c>WithAllowDelete</c>.
    /// </summary>
    [JsonIgnore]
    public bool AllowDelete { get; internal set; }

    /// <summary>
    /// Obtiene un valor que indica si se puede borrar la base al arrancar en cualquier entorno. Por defecto, no: lanza. Se
    /// activa sólo desde código, con <c>WithAllowDeleteOutsideDevelopment</c>.
    /// </summary>
    [JsonIgnore]
    public bool AllowDeleteOutsideDevelopment { get; internal set; }

    /// <summary>
    /// Obtiene un valor que indica si se puede crear o migrar la base al arrancar fuera del entorno Development. Por
    /// defecto, no: lanza. Se activa sólo desde código, con <c>WithAllowCreateOrMigrateOutsideDevelopment</c>.
    /// </summary>
    [JsonIgnore]
    public bool AllowCreateOrMigrateOutsideDevelopment { get; internal set; }

    /// <summary>
    /// Obtiene la tabla del historial de migraciones de este contexto, o <c>null</c> para la de EF Core.
    /// </summary>
    [JsonIgnore]
    public string? MigrationsHistoryTable { get; internal set; }

    /// <summary>
    /// Obtiene el esquema de la tabla del historial de migraciones de este contexto.
    /// </summary>
    [JsonIgnore]
    public string? MigrationsHistorySchema { get; internal set; }

    /// <summary>
    /// Obtiene las vueltas que puede dar un guardado publicando eventos que levantan otros eventos.
    /// </summary>
    [JsonIgnore]
    public int DomainEventsMaxRounds { get; internal set; } = ContextOptionsExtension.DefaultDomainEventsMaxRounds;

    /// <summary>
    /// Obtiene o establece un valor de la configuración del contexto.
    /// </summary>
    [JsonIgnore]
    public Action<DbContextOptionsBuilder>? DbContextOptions { get; set; }
}

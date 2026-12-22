// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkOptions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework
{
    using System;
    using Kitpymes.Core.Shared.Extensions;
    using Microsoft.EntityFrameworkCore;

    /*
       Clase de configuración EntityFrameworkOptions
       Contiene las propiedades para la configuración de entity framework
    */

    /// <summary>
    /// Clase de configuración <c>EntityFrameworkOptions</c>.
    /// Contiene las propiedades para la configuración de entity framework.
    /// </summary>
    /// <remarks>
    /// <para>En esta clase se pueden agregar todas las propiedades para la configuración de entity framework.</para>
    /// </remarks>
    public class EntityFrameworkOptions
    {
        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="EntityFrameworkOptions"/>.
        /// </summary>
        public EntityFrameworkOptions()
            : this(new EntityFrameworkSettings())
        {
        }

        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="EntityFrameworkOptions"/> sobre una configuración
        /// derivada, para que las opciones de la clase base escriban en ella.
        /// </summary>
        /// <param name="entityFrameworkSettings">Configuración que rellenan las opciones.</param>
        protected EntityFrameworkOptions(EntityFrameworkSettings entityFrameworkSettings)
            => EntityFrameworkSettings = entityFrameworkSettings.ToThrowIfNullOrEmpty(nameof(entityFrameworkSettings));

        /// <summary>
        /// Obtiene la configuración de la entity framework.
        /// </summary>
        public EntityFrameworkSettings EntityFrameworkSettings { get; }

        /// <summary>
        /// Configuración del contexto.
        /// </summary>
        /// <param name="dbContextOptionsBuilder">Opciones del contexto.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public virtual EntityFrameworkOptions WithOptions(Action<DbContextOptionsBuilder> dbContextOptionsBuilder)
        {
            EntityFrameworkSettings.DbContextOptions = dbContextOptionsBuilder;

            return this;
        }

        /// <summary>
        /// Indica si se habilita la creación de la base de datos si no existe.
        /// No utiliza migraciones para crear la base de datos y, por lo tanto, no se puede actualizar posteriormente mediante migraciones.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public virtual EntityFrameworkOptions WithCreate(bool enabled = true)
        {
            EntityFrameworkSettings.Create = enabled;

            // Crear y migrar se excluyen: activar uno apaga el otro; desactivarlo no enciende nada.
            if (enabled)
            {
                EntityFrameworkSettings.Migrate = false;
            }

            return this;
        }

        /// <summary>
        /// Indica si se habilitan las migraciones.
        /// Creará la base de datos si aún no existe.
        /// Es mutuamente excluyente con IsEnsuredDeletedEnabled./// Indica si se habilita las transacciones.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public virtual EntityFrameworkOptions WithMigrate(bool enabled = true)
        {
            EntityFrameworkSettings.Migrate = enabled;

            // Crear y migrar se excluyen: activar uno apaga el otro; desactivarlo no enciende nada.
            if (enabled)
            {
                EntityFrameworkSettings.Create = false;
            }

            return this;
        }

        /// <summary>
        /// Indica si se habilita la eliminación de la base de datos si esta existe.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public virtual EntityFrameworkOptions WithDelete(bool enabled = true)
        {
            EntityFrameworkSettings.Delete = enabled;

            return this;
        }

        /// <summary>
        /// Indica si se habilita el log de errores.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public EntityFrameworkOptions WithLogErrors(bool enabled = EntityFrameworkSettings.DefaultLogErrors)
        {
            EntityFrameworkSettings.LogErrors = enabled;

            return this;
        }

        /// <summary>
        /// Permite borrar la base al arrancar (<c>WithDelete</c>, o <c>Delete</c> en la configuración) en el entorno
        /// Development. Sin esto, borrar lanza en cualquier entorno: borra los datos en cada arranque.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public EntityFrameworkOptions WithAllowDelete(bool enabled = true)
        {
            EntityFrameworkSettings.AllowDelete = enabled;

            return this;
        }

        /// <summary>
        /// Permite borrar la base al arrancar en cualquier entorno, también en producción. Peligroso: borra los datos en
        /// cada arranque.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public EntityFrameworkOptions WithAllowDeleteOutsideDevelopment(bool enabled = true)
        {
            EntityFrameworkSettings.AllowDeleteOutsideDevelopment = enabled;

            return this;
        }

        /// <summary>
        /// Permite crear o migrar la base al arrancar fuera del entorno Development. Sin esto, fuera de Development crear o
        /// migrar lanza.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public EntityFrameworkOptions WithAllowCreateOrMigrateOutsideDevelopment(bool enabled = true)
        {
            EntityFrameworkSettings.AllowCreateOrMigrateOutsideDevelopment = enabled;

            return this;
        }

        /// <summary>
        /// Pone la tabla del historial de migraciones de este contexto: con varios contextos en la misma base, cada uno
        /// necesita la suya. No vale para las factorías de diseño, que construyen sus opciones a mano.
        /// </summary>
        /// <param name="table">Nombre de la tabla.</param>
        /// <param name="schema">Esquema de la tabla.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public EntityFrameworkOptions WithMigrationsHistory(string table, string? schema = null)
        {
            EntityFrameworkSettings.MigrationsHistoryTable = table.ToThrowIfNullOrEmpty(nameof(table));
            EntityFrameworkSettings.MigrationsHistorySchema = schema;

            return this;
        }

        /// <summary>
        /// Pone el tope de vueltas de un guardado cuyos eventos de dominio levantan otros eventos (por defecto, 10).
        /// </summary>
        /// <param name="rounds">Las vueltas, al menos una.</param>
        /// <returns>EntityFrameworkOptions.</returns>
        public EntityFrameworkOptions WithDomainEventsMaxRounds(int rounds)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(rounds, 1);

            EntityFrameworkSettings.DomainEventsMaxRounds = rounds;

            return this;
        }
    }
}

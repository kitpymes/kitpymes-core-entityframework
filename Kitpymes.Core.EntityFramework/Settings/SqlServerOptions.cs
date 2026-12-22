// -----------------------------------------------------------------------
// <copyright file="SqlServerOptions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework
{
    using System;
    using Microsoft.EntityFrameworkCore.Infrastructure;

    /*
       Clase de configuración SqlServerOptions
       Contiene las propiedades para la configuración de sql server
    */

    /// <summary>
    /// Clase de configuración <c>SqlServerOptions</c>.
    /// Contiene las propiedades para la configuración de sql server.
    /// </summary>
    /// <remarks>
    /// <para>En esta clase se pueden agregar todas las propiedades para la configuración de sql server.</para>
    /// </remarks>
    public class SqlServerOptions : EntityFrameworkOptions
    {
        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="SqlServerOptions"/>. Las opciones heredadas
        /// (<c>WithCreate</c>, <c>WithMigrate</c>, <c>WithDelete</c>, <c>WithLogErrors</c>) escriben en
        /// <see cref="SqlServerSettings"/>, que es lo que usa <c>LoadSqlServer</c>.
        /// </summary>
        public SqlServerOptions()
            : base(new SqlServerSettings())
        {
        }

        /// <summary>
        /// Obtiene la configuración de sql server.
        /// </summary>
        public SqlServerSettings SqlServerSettings => (SqlServerSettings)EntityFrameworkSettings;

        /// <summary>
        /// Conexión de la base de datos.
        /// </summary>
        /// <param name="connectionString">String de conexión.</param>
        /// <returns>SqlServerOptions.</returns>
        public SqlServerOptions WithConnectionString(string connectionString)
        {
            SqlServerSettings.Connection = connectionString;

            return this;
        }

        /// <summary>
        /// Configuración del contexto de sql server.
        /// </summary>
        /// <param name="sqlServerDbContextOptions">Opciones de sql server.</param>
        /// <returns>SqlServerOptions.</returns>
        public SqlServerOptions WithSqlServerDbContextOptions(Action<SqlServerDbContextOptionsBuilder> sqlServerDbContextOptions)
        {
            SqlServerSettings.SqlServerOptions = sqlServerDbContextOptions;

            return this;
        }

        /// <summary>
        /// Indica si se habilita la creación de la base de datos si no existe.
        /// No utiliza migraciones para crear la base de datos y, por lo tanto, no se puede actualizar posteriormente mediante migraciones.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithCreate(bool enabled = true)
        {
            base.WithCreate(enabled);

            return this;
        }

        /// <summary>
        /// Indica si se habilitan las migraciones.
        /// Creará la base de datos si aún no existe.
        /// Es mutuamente excluyente con IsEnsuredDeletedEnabled./// Indica si se habilita las transacciones.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithMigrate(bool enabled = true)
        {
            base.WithMigrate(enabled);

            return this;
        }

        /// <summary>
        /// Indica si se habilita la eliminación de la base de datos si esta existe.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithDelete(bool enabled = true)
        {
            base.WithDelete(enabled);

            return this;
        }

        /// <summary>
        /// Permite borrar la base al arrancar (<c>WithDelete</c>, o <c>Delete</c> en la configuración) en el entorno
        /// Development. Sin esto, borrar lanza en cualquier entorno: borra los datos en cada arranque.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithAllowDelete(bool enabled = true)
        {
            base.WithAllowDelete(enabled);

            return this;
        }

        /// <summary>
        /// Permite borrar la base al arrancar en cualquier entorno, también en producción. Peligroso: borra los datos en
        /// cada arranque.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithAllowDeleteOutsideDevelopment(bool enabled = true)
        {
            base.WithAllowDeleteOutsideDevelopment(enabled);

            return this;
        }

        /// <summary>
        /// Permite crear o migrar la base al arrancar fuera del entorno Development. Sin esto, fuera de Development crear o
        /// migrar lanza.
        /// </summary>
        /// <param name="enabled">Si se permite o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithAllowCreateOrMigrateOutsideDevelopment(bool enabled = true)
        {
            base.WithAllowCreateOrMigrateOutsideDevelopment(enabled);

            return this;
        }

        /// <summary>
        /// Pone la tabla del historial de migraciones de este contexto: con varios contextos en la misma base, cada uno
        /// necesita la suya. No vale para las factorías de diseño, que construyen sus opciones a mano.
        /// </summary>
        /// <param name="table">Nombre de la tabla.</param>
        /// <param name="schema">Esquema de la tabla.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithMigrationsHistory(string table, string? schema = null)
        {
            base.WithMigrationsHistory(table, schema);

            return this;
        }

        /// <summary>
        /// Pone el tope de vueltas de un guardado cuyos eventos de dominio levantan otros eventos (por defecto, 10).
        /// </summary>
        /// <param name="rounds">Las vueltas, al menos una.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithDomainEventsMaxRounds(int rounds)
        {
            base.WithDomainEventsMaxRounds(rounds);

            return this;
        }

        /// <summary>
        /// Indica si se habilita el log de errores.
        /// </summary>
        /// <param name="enabled">Si se habilita o no.</param>
        /// <returns>SqlServerOptions.</returns>
        public new SqlServerOptions WithLogErrors(bool enabled = SqlServerSettings.DefaultLogErrors)
        {
            base.WithLogErrors(enabled);

            return this;
        }
    }
}

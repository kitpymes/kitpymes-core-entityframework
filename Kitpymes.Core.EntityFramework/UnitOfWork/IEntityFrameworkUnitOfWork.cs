// -----------------------------------------------------------------------
// <copyright file="IEntityFrameworkUnitOfWork.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework
{
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.EntityFrameworkCore.Storage;

    /// <summary>
    /// En esta interfaz se pueden agregar todas las acciones comunes al contexto.
    /// </summary>
    public interface IEntityFrameworkUnitOfWork
    {
        /// <summary>
        /// Obtiene la transacción abierta con <see cref="OpenTransaction"/> o <see cref="OpenTransactionAsync"/>.
        /// </summary>
        /// <remarks>
        /// <para>Es null fuera de una transacción: antes de abrirla y después de cada Save o SaveAsync, que la confirman y la liberan (o la deshacen si fallan).</para>
        /// </remarks>
        IDbContextTransaction Transaction { get; }

        /// <summary>
        /// Abrir una conexión a una base de datos.
        /// </summary>
        /// <param name="isolationLevel">Especifica el comportamiento de bloqueo de transacciones para la conexión.</param>
        void OpenTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

        /// <summary>
        /// Abrir una conexión a una base de datos.
        /// </summary>
        /// <param name="isolationLevel">Especifica el comportamiento de bloqueo de transacciones para la conexión.</param>
        /// <returns>Task.</returns>
        Task OpenTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

        /// <summary>
        /// Guarda los cambios y confirma la transacción abierta, si la hay.
        /// </summary>
        void Save();

        /// <summary>
        /// Guarda los cambios y confirma la transacción abierta, si la hay.
        /// </summary>
        /// <param name="options">Opciones de este guardado.</param>
        void Save(SaveOptions options);

        /// <summary>
        /// Guarda los cambios y confirma la transacción abierta, si la hay.
        /// </summary>
        /// <param name="cancellationToken">Para cancelar.</param>
        /// <returns>Task.</returns>
        Task SaveAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Guarda los cambios y confirma la transacción abierta, si la hay.
        /// </summary>
        /// <param name="options">Opciones de este guardado.</param>
        /// <param name="cancellationToken">Para cancelar.</param>
        /// <returns>Task.</returns>
        Task SaveAsync(SaveOptions options, CancellationToken cancellationToken);
    }
}

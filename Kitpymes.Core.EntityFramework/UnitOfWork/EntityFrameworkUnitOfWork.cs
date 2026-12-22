// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkUnitOfWork.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

/// <inheritdoc/>
public abstract class EntityFrameworkUnitOfWork<TDbContext> : IEntityFrameworkUnitOfWork
    where TDbContext : EntityFrameworkDbContext
{
    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="EntityFrameworkUnitOfWork{TDbContext}"/>.
    /// </summary>
    /// <param name="context">Contexto de datos.</param>
    protected EntityFrameworkUnitOfWork(TDbContext context)
    => Context = context.ToThrowIfNullOrEmpty(nameof(context));

    /// <inheritdoc/>
    public IDbContextTransaction Transaction { get; private set; } = null!;

    private TDbContext Context { get; }

    #region Transaction

    /// <inheritdoc/>
    public virtual void OpenTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
    {
        Transaction?.Dispose();

        Transaction = Context.Database.BeginTransaction(isolationLevel);
        Context.UnitOfWorkTransaction = Transaction;
    }

    /// <inheritdoc/>
    public virtual async Task OpenTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
    {
        if (Transaction is not null)
        {
            await Transaction.DisposeAsync().ConfigureAwait(false);
        }

        Transaction = await Context.Database.BeginTransactionAsync(isolationLevel).ConfigureAwait(false);
        Context.UnitOfWorkTransaction = Transaction;
    }

    #endregion Transaction

    #region Save

    /// <inheritdoc/>
    public virtual void Save() => Save(SaveOptions.Default);

    /// <inheritdoc/>
    public virtual void Save(SaveOptions options)
    {
        try
        {
            Context.SaveChanges(options);

            // Una transacción confirmada se libera: el siguiente Save, sin OpenTransaction, no la vuelve a confirmar.
            if (Transaction is not null)
            {
                Transaction.Commit();
                Context.ConfirmUnitOfWorkTransaction();

                var confirmada = Transaction;
                Transaction = null!;
                Release(confirmada);
            }
        }
        catch
        {
            CloseTransaction();

            throw;
        }
    }

    /// <inheritdoc/>
    public virtual Task SaveAsync(CancellationToken cancellationToken = default) => SaveAsync(SaveOptions.Default, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task SaveAsync(SaveOptions options, CancellationToken cancellationToken)
    {
        try
        {
            await Context.SaveChangesAsync(options, cancellationToken).ConfigureAwait(false);

            // Una transacción confirmada se libera: el siguiente Save, sin OpenTransaction, no la vuelve a confirmar.
            if (Transaction is not null)
            {
                await Transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                Context.ConfirmUnitOfWorkTransaction();

                var confirmada = Transaction;
                Transaction = null!;
                await ReleaseAsync(confirmada).ConfigureAwait(false);
            }
        }
        catch
        {
            await CloseTransactionAsync().ConfigureAwait(false);

            throw;
        }
    }

    #endregion Save

    #region Private

    // Libera una transacción ya confirmada. Si liberarla falla, los datos ya están guardados: no se informa de un
    // error que haría creer al llamador que no se guardó (y quizá reintentar y duplicar).
    private static void Release(IDbContextTransaction transaction)
    {
        try
        {
            transaction.Dispose();
        }
        catch (Exception)
        {
            // Se ignora a propósito: la transacción ya está confirmada.
        }
    }

    private static async Task ReleaseAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Se ignora a propósito: la transacción ya está confirmada.
        }
    }

    // Deshace la transacción y cierra la conexión. Un error al cerrar no puede tapar el error original, que es el
    // que se relanza, y el contexto no se libera: es de quien lo creó (normalmente, el contenedor de dependencias).
    private void CloseTransaction()
    {
        try
        {
            Transaction?.Dispose();

            // Cerrar la conexión sólo existe en los proveedores relacionales.
            if (Context.Database.IsRelational())
            {
                Context.Database.CloseConnection();
            }
        }
        catch (Exception)
        {
            // Se ignora a propósito: sale el error original.
        }
        finally
        {
            Transaction = null!;
            Context.UnitOfWorkTransaction = null;
        }
    }

    private async Task CloseTransactionAsync()
    {
        try
        {
            if (Transaction is not null)
            {
                await Transaction.DisposeAsync().ConfigureAwait(false);
            }

            // Cerrar la conexión sólo existe en los proveedores relacionales.
            if (Context.Database.IsRelational())
            {
                await Context.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Se ignora a propósito: sale el error original.
        }
        finally
        {
            Transaction = null!;
            Context.UnitOfWorkTransaction = null;
        }
    }

    #endregion Private
}

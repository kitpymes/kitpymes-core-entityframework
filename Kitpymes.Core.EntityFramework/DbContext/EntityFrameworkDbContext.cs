// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkDbContext.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Mediator.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

/*
   Clase de extensión EntityFrameworkDbContext
   Contiene el contexto base para entity framework
*/

/// <summary>
/// El contexto base. Todos sus guardados, también los de <see cref="DbContext"/>, pasan por el mismo camino: eventos de
/// dominio, borrado lógico, inquilino, auditoría y versión. La aplicación decide lo suyo sobrescribiendo los métodos
/// protegidos, no los guardados.
/// </summary>
/// <remarks>
/// <para><c>ExecuteUpdate</c> y <c>ExecuteDelete</c> van directos a la base: no pasan por aquí.</para>
/// <para>No admite el pool de contextos: guarda estado entre un guardado y el siguiente.</para>
/// <para>Un <c>SaveChangesInterceptor</c> va después de todo esto: lo que cambie no se comprueba ni se firma.</para>
/// </remarks>
public abstract class EntityFrameworkDbContext : DbContext, IEntityFrameworkDbContext
{
    private readonly DomainEventQueue _domainEvents = new ();
    private readonly ChangePreparer _changes;
    private readonly int _domainEventsMaxRounds;
    private bool _saving;

    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="EntityFrameworkDbContext"/>.
    /// </summary>
    /// <param name="options">Configuración del contexto.</param>
    /// <exception cref="InvalidOperationException">Si el contexto se ha registrado con un pool.</exception>
    protected EntityFrameworkDbContext(DbContextOptions options)
        : base(options)
    {
        if (options.FindExtension<CoreOptionsExtension>()?.MaxPoolSize is not null)
        {
            throw new InvalidOperationException($"{GetType().Name} no admite el pool de contextos (AddDbContextPool, AddPooledDbContextFactory): regístralo con LoadContext, LoadDatabase o AddDbContext.");
        }

        _domainEventsMaxRounds = options.FindExtension<ContextOptionsExtension>()?.DomainEventsMaxRounds ?? ContextOptionsExtension.DefaultDomainEventsMaxRounds;
        _changes = new ChangePreparer(this, new ChangeHooks
        {
            CurrentUserId = () => CurrentUserId,
            CurrentTenantId = () => CurrentTenantId,
            TenantIdOf = TenantIdOf,
            IsActiveOnCreate = IsActiveOnCreate,
        });
    }

    /// <summary>
    /// Obtiene o establece la transacción de la unidad de trabajo: mientras sea la del contexto, los eventos se quitan de
    /// sus entidades cuando ella confirma y no en cada guardado.
    /// </summary>
    internal IDbContextTransaction? UnitOfWorkTransaction { get; set; }

    /// <summary>
    /// Obtiene el usuario que firma la auditoría, del mismo tipo que la columna. <see cref="SaveOptions.UserId"/> le gana.
    /// </summary>
    protected virtual object? CurrentUserId => null;

    /// <summary>
    /// Obtiene el inquilino de la sesión, del mismo tipo que la columna. Sin él, guardar algo de un inquilino lanza, salvo
    /// con <see cref="SaveOptions.ForTenants{TId}(TId[])"/>.
    /// </summary>
    protected virtual object? CurrentTenantId => null;

    #region Save

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Si falla, lanza la excepción que lanza EF Core, sin cambiarla, salvo que <see cref="TranslateException"/> dé otra.</para>
    /// </remarks>
    public new virtual void SaveChanges() => SaveCore(true, SaveOptions.Default, null);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Con <paramref name="acceptAllChangesOnSuccess"/> a false no se aceptan los cambios ni se quitan los eventos ya publicados: lo hace el siguiente guardado que sí los acepte. Con <c>IRowVersion</c>, guardar otra vez sin llamar antes a <c>AcceptAllChanges</c> lanza <see cref="DbUpdateConcurrencyException"/>.</para>
    /// </remarks>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => SaveCore(acceptAllChangesOnSuccess, SaveOptions.Default, null);

    /// <inheritdoc/>
    public virtual void SaveChanges(SaveOptions options) => SaveCore(true, options, null);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Si falla, lanza la excepción que lanza EF Core, sin cambiarla, salvo que <see cref="TranslateException"/> dé otra.</para>
    /// </remarks>
    public new virtual async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => await SaveCoreAsync(true, SaveOptions.Default, null, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Con <paramref name="acceptAllChangesOnSuccess"/> a false no se aceptan los cambios ni se quitan los eventos ya publicados: lo hace el siguiente guardado que sí los acepte. Con <c>IRowVersion</c>, guardar otra vez sin llamar antes a <c>AcceptAllChanges</c> lanza <see cref="DbUpdateConcurrencyException"/>.</para>
    /// </remarks>
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        => SaveCoreAsync(acceptAllChangesOnSuccess, SaveOptions.Default, null, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task SaveChangesAsync(SaveOptions options, CancellationToken cancellationToken)
        => await SaveCoreAsync(true, options, null, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Si falla, deshace la transacción, cierra la conexión y lanza la excepción que lanza EF Core, sin cambiarla, salvo que <see cref="TranslateException"/> dé otra. El contexto no se libera.</para>
    /// </remarks>
    public virtual void SaveChangesWithTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        => SaveCore(true, SaveOptions.Default, isolationLevel);

    /// <inheritdoc/>
    public virtual void SaveChangesWithTransaction(SaveOptions options, IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        => SaveCore(true, options, isolationLevel);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Si falla, deshace la transacción, cierra la conexión y lanza la excepción que lanza EF Core, sin cambiarla, salvo que <see cref="TranslateException"/> dé otra. El contexto no se libera.</para>
    /// </remarks>
    public virtual async Task SaveChangesWithTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default)
        => await SaveCoreAsync(true, SaveOptions.Default, isolationLevel, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public virtual async Task SaveChangesWithTransactionAsync(SaveOptions options, IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default)
        => await SaveCoreAsync(true, options, isolationLevel, cancellationToken).ConfigureAwait(false);

    #endregion Save

    /// <summary>
    /// La unidad de trabajo ha confirmado su transacción: se quitan los eventos publicados en sus guardados.
    /// </summary>
    internal void ConfirmUnitOfWorkTransaction()
    {
        UnitOfWorkTransaction = null;
        _domainEvents.Confirm();
    }

    #region Hooks

    /// <summary>
    /// Se llama al empezar cada guardado asíncrono, antes de abrir la transacción y de publicar los eventos. El guardado
    /// síncrono no lo llama. No puede guardar este mismo contexto.
    /// </summary>
    /// <param name="cancellationToken">Para cancelar.</param>
    /// <returns>Task.</returns>
    protected virtual Task OnSavingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Publica un evento de dominio de una entidad seguida, antes de guardar. Tiene que lanzar si la publicación falla: si
    /// no lanza, el evento se da por publicado.
    /// </summary>
    /// <param name="domainEvent">El evento.</param>
    /// <param name="cancellationToken">Para cancelar.</param>
    /// <returns>Task.</returns>
    /// <exception cref="InvalidOperationException">Por defecto, siempre: hay eventos y el contexto no dice cómo publicarlos.</exception>
    protected virtual Task PublishDomainEventAsync(INotification domainEvent, CancellationToken cancellationToken)
        => throw new InvalidOperationException($"Hay eventos de dominio ({domainEvent?.GetType().Name}) y {GetType().Name} no dice cómo publicarlos: sobrescribe {nameof(PublishDomainEventAsync)}. Si se ignoran, que devuelva Task.CompletedTask.");

    /// <summary>
    /// Cambia el error de la base por uno de la aplicación (por ejemplo, un valor repetido).
    /// </summary>
    /// <param name="exception">El error, también si es de concurrencia (<see cref="DbUpdateConcurrencyException"/>).</param>
    /// <returns>La excepción que se lanza en su lugar, o <c>null</c> para lanzar la original sin tocarla.</returns>
    protected virtual Exception? TranslateException(DbUpdateException exception) => null;

    /// <summary>
    /// Da el inquilino de una entrada: por defecto, el <c>TenantId</c> de las entidades <see cref="ITenant"/>. Sólo se
    /// llama si el modelo tiene inquilinos. Una entidad <see cref="ITenant"/> se comprueba siempre también por su columna.
    /// </summary>
    /// <param name="entry">La entrada.</param>
    /// <returns>El inquilino, o <c>null</c> si la entidad no es de ninguno (no se comprueba). De una entidad que no es <see cref="ITenant"/> sólo se ve el valor actual: tiene que salir de algo que no cambie, como su clave.</returns>
    protected virtual object? TenantIdOf(EntityEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry.Entity is ITenant ? entry.Property(ITenant.TenantId).CurrentValue : null;
    }

    /// <summary>
    /// Indica si una entidad <see cref="IActive"/> nace activa. Con false no se pone a falso: se queda el valor que le dio
    /// quien la creó (sin asignar, inactiva).
    /// </summary>
    /// <param name="entry">La entrada que se añade.</param>
    /// <returns><c>true</c> por defecto.</returns>
    protected virtual bool IsActiveOnCreate(EntityEntry entry) => true;

    #endregion Hooks

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Deja la cascada para el guardado: quien lo sobrescriba tiene que llamar a <c>base</c>.</para>
    /// </remarks>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        base.OnConfiguring(optionsBuilder);

#pragma warning disable EF1001 // Ver CascadeOnSaveStateManager.
        optionsBuilder.ReplaceService<IStateManager, CascadeOnSaveStateManager>();
#pragma warning restore EF1001
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>Añade las comprobaciones del modelo: quien lo sobrescriba tiene que llamar a <c>base</c>.</para>
    /// </remarks>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Conventions.Add(_ => new ModelRulesConvention());
    }

    #region Private

    // Libera la transacción propia: si no está confirmada, la deshace. Un error aquí no puede tapar el original ni hacer
    // creer que no se guardó lo que ya está confirmado.
    private static void Release(IDbContextTransaction? transaction)
    {
        try
        {
            transaction?.Dispose();
        }
        catch (Exception)
        {
            // Se ignora a propósito.
        }
    }

    private static async Task ReleaseAsync(IDbContextTransaction? transaction)
    {
        try
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Se ignora a propósito.
        }
    }

    private int SaveCore(bool acceptAllChangesOnSuccess, SaveOptions options, IsolationLevel? isolationLevel)
    {
        ArgumentNullException.ThrowIfNull(options);

        BeginSave();

        try
        {
            if (_domainEvents.GetPending(ChangeTracker) is { Count: > 0 } pending)
            {
                throw new InvalidOperationException($"Hay eventos de dominio sin publicar ({pending[0].DomainEvent.GetType().Name}) y el guardado síncrono no los publica: guarda con un método Async y sobrescribe {nameof(PublishDomainEventAsync)} o, si se ignoran, llama antes a {nameof(IEntityBase.ClearDomainEvents)} en la entidad.");
            }

            var transaction = OpensTransaction(isolationLevel) ? Database.BeginTransaction(isolationLevel!.Value) : null;

            try
            {
                _changes.Prepare(options);

                var rows = base.SaveChanges(false);

                transaction?.Commit();
                Release(transaction);
                EndSave(acceptAllChangesOnSuccess);

                return rows;
            }
            catch (Exception exception)
            {
                Release(transaction);
                CloseConnection(transaction);

                if (exception is DbUpdateException update && TranslateException(update) is { } translated)
                {
                    throw translated;
                }

                throw;
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task<int> SaveCoreAsync(bool acceptAllChangesOnSuccess, SaveOptions options, IsolationLevel? isolationLevel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        BeginSave();

        try
        {
            await OnSavingAsync(cancellationToken).ConfigureAwait(false);

            var transaction = OpensTransaction(isolationLevel) ? await Database.BeginTransactionAsync(isolationLevel!.Value, cancellationToken).ConfigureAwait(false) : null;

            // Un error de otro contexto, en un manejador, no es de este guardado: no se traduce.
            var published = false;

            try
            {
                await PublishDomainEventsAsync(cancellationToken).ConfigureAwait(false);
                published = true;

                await _changes.PrepareAsync(options, cancellationToken).ConfigureAwait(false);

                var rows = await base.SaveChangesAsync(false, cancellationToken).ConfigureAwait(false);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                    await ReleaseAsync(transaction).ConfigureAwait(false);
                }

                EndSave(acceptAllChangesOnSuccess);

                return rows;
            }
            catch (Exception exception)
            {
                await ReleaseAsync(transaction).ConfigureAwait(false);
                await CloseConnectionAsync(transaction).ConfigureAwait(false);

                if (published && exception is DbUpdateException update && TranslateException(update) is { } translated)
                {
                    throw translated;
                }

                throw;
            }
        }
        finally
        {
            _saving = false;
        }
    }

    // Un manejador puede levantar eventos nuevos en otras entidades: se repite hasta que no quede ninguno.
    private async Task PublishDomainEventsAsync(CancellationToken cancellationToken)
    {
        string? last = null;

        for (var round = 0; _domainEvents.GetPending(ChangeTracker) is { Count: > 0 } pending; round++)
        {
            if (round == _domainEventsMaxRounds)
            {
                throw new InvalidOperationException($"Los eventos de dominio siguen levantando eventos después de {_domainEventsMaxRounds} vueltas (el último, {last}). Si es lo esperado, sube el tope con WithDomainEventsMaxRounds.");
            }

            foreach (var pair in pending)
            {
                await PublishDomainEventAsync(pair.DomainEvent, cancellationToken).ConfigureAwait(false);

                _domainEvents.MarkAsPublished(pair);
                last = pair.DomainEvent.GetType().Name;
            }
        }
    }

    // Si falla un guardado con transacción propia, no queda la conexión abierta, tampoco si la abrió quien llama. Un error al
    // cerrar no puede tapar el original. Cerrar la conexión sólo existe en los proveedores relacionales.
    private void CloseConnection(IDbContextTransaction? transaction)
    {
        try
        {
            if (transaction is not null && Database.IsRelational())
            {
                Database.CloseConnection();
            }
        }
        catch (Exception)
        {
            // Se ignora a propósito: sale el error original.
        }
    }

    private async Task CloseConnectionAsync(IDbContextTransaction? transaction)
    {
        try
        {
            if (transaction is not null && Database.IsRelational())
            {
                await Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Se ignora a propósito: sale el error original.
        }
    }

    // Con una transacción ya abierta (de la unidad de trabajo o de quien llama) se usa esa, y la confirma su dueño.
    private bool OpensTransaction(IsolationLevel? isolationLevel) => isolationLevel is not null && Database.CurrentTransaction is null;

    private void BeginSave()
    {
        if (_saving)
        {
            throw new InvalidOperationException($"{GetType().Name} ya se está guardando: un manejador de eventos u {nameof(OnSavingAsync)} cambian las entidades y dejan que las guarde el guardado en marcha.");
        }

        _saving = true;
    }

    private void EndSave(bool acceptAllChangesOnSuccess)
    {
        if (!acceptAllChangesOnSuccess)
        {
            return;
        }

        if (UnitOfWorkTransaction is null || UnitOfWorkTransaction != Database.CurrentTransaction)
        {
            _domainEvents.Confirm();
        }

        _changes.Accept();
        ChangeTracker.AcceptAllChanges();
    }

    #endregion Private
}

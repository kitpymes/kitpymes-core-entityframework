// -----------------------------------------------------------------------
// <copyright file="CascadeOnSaveStateManager.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

/// <summary>
/// Deja la cascada para el guardado. Por defecto, EF Core borra los dependientes cargados y vacía sus claves en el propio
/// <c>Remove</c>, antes de saber si el borrado va a ser lógico, y entonces ya no se distingue lo que quitó EF de lo que
/// quitó la aplicación.
/// </summary>
/// <remarks>
/// <para>Es la única vía que cubre también las propiedades <c>DbSet</c>: hacerlo desde el constructor del contexto construiría
/// el modelo antes de que la clase derivada tenga sus campos.</para>
/// </remarks>
#pragma warning disable EF1001 // API interna de EF Core: sólo el constructor y una propiedad que ChangeTracker expone tal cual.
internal sealed class CascadeOnSaveStateManager : StateManager
{
    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="CascadeOnSaveStateManager"/>.
    /// </summary>
    /// <param name="dependencies">Las dependencias de EF Core.</param>
    public CascadeOnSaveStateManager(StateManagerDependencies dependencies)
        : base(dependencies) => CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
}
#pragma warning restore EF1001

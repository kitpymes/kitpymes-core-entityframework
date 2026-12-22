// -----------------------------------------------------------------------
// <copyright file="SaveOptions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

/// <summary>
/// Opciones de un solo guardado. No queda nada de ellas en el contexto.
/// </summary>
public sealed record SaveOptions
{
    /// <summary>
    /// Obtiene el usuario que firma la auditoría de este guardado. Sin él, firma <c>CurrentUserId</c> del contexto.
    /// </summary>
    public object? UserId { get; init; }

    /// <summary>
    /// Obtiene los inquilinos en los que este guardado puede escribir, o <c>null</c> si sólo puede en el de la sesión.
    /// </summary>
    public IReadOnlyCollection<object>? TenantIds { get; private init; }

    /// <summary>
    /// Obtiene las opciones de un guardado normal.
    /// </summary>
    internal static SaveOptions Default { get; } = new ();

    /// <summary>
    /// Permite que este guardado escriba en esos inquilinos y sólo en ellos, aunque la sesión no tenga inquilino o tenga
    /// otro. Los ids salen de una decisión de quien guarda (el inquilino que se registra, los de la siembra), nunca de la
    /// entidad que se guarda.
    /// </summary>
    /// <typeparam name="TId">Tipo del id del inquilino, el mismo de la columna.</typeparam>
    /// <param name="tenantIds">Los inquilinos.</param>
    /// <returns>Las opciones con el permiso.</returns>
    /// <exception cref="ArgumentException">Si no hay ningún id o alguno está vacío.</exception>
    public static SaveOptions ForTenants<TId>(params TId[] tenantIds)
        where TId : IEquatable<TId>
        => ForTenants((IEnumerable<TId>)tenantIds);

    /// <inheritdoc cref="ForTenants{TId}(TId[])"/>
    public static SaveOptions ForTenants<TId>(IEnumerable<TId> tenantIds)
        where TId : IEquatable<TId>
    {
        ArgumentNullException.ThrowIfNull(tenantIds);

        var ids = tenantIds.Select(id => (object?)id).ToList();

        if (ids.Count == 0 || ids.Any(TenantId.IsEmpty))
        {
            throw new ArgumentException("Falta el inquilino, o hay alguno vacío.", nameof(tenantIds));
        }

        return new SaveOptions { TenantIds = new ReadOnlyCollection<object>(ids!) };
    }
}

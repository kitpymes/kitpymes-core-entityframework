// -----------------------------------------------------------------------
// <copyright file="DeletionRules.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using Kitpymes.Core.Entities.ShadowProperties;

/// <summary>
/// Qué se borra de verdad y qué sólo se marca.
/// </summary>
internal static class DeletionRules
{
    /// <summary>
    /// Indica si el borrado de una entidad es lógico: tiene dónde apuntarlo (<see cref="IDelete"/> o
    /// <see cref="IAuditedDeletion"/>). <see cref="IActive"/> no basta: inactiva no es borrada.
    /// </summary>
    /// <param name="entity">El tipo de la entidad.</param>
    /// <returns><c>true</c> si el borrado es lógico.</returns>
    internal static bool IsLogical(Type entity)
        => !typeof(INotMapped).IsAssignableFrom(entity)
            && (typeof(IDelete).IsAssignableFrom(entity) || typeof(IAuditedDeletion).IsAssignableFrom(entity));
}

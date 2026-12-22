// -----------------------------------------------------------------------
// <copyright file="TenantId.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;

/// <summary>
/// El id de un inquilino, sea cual sea su tipo.
/// </summary>
internal static class TenantId
{
    /// <summary>
    /// Indica si el id está vacío: nulo, un texto en blanco o el valor por defecto de su tipo (<c>Guid.Empty</c>, 0).
    /// </summary>
    /// <param name="id">El id.</param>
    /// <returns><c>true</c> si está vacío.</returns>
    internal static bool IsEmpty(object? id) => id switch
    {
        null => true,
        string text => string.IsNullOrWhiteSpace(text),
        _ => id.GetType().IsValueType && id.Equals(Activator.CreateInstance(id.GetType())),
    };
}

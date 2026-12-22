// -----------------------------------------------------------------------
// <copyright file="ContextOptionsExtension.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Las opciones de la librería que viajan con las de EF Core hasta el contexto.
/// </summary>
internal sealed class ContextOptionsExtension : IDbContextOptionsExtension
{
    /// <summary>
    /// Vueltas del bucle de eventos si no se dice otra cosa.
    /// </summary>
    internal const int DefaultDomainEventsMaxRounds = 10;

    private DbContextOptionsExtensionInfo? _info;

    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="ContextOptionsExtension"/>.
    /// </summary>
    /// <param name="domainEventsMaxRounds">Vueltas del bucle de eventos.</param>
    internal ContextOptionsExtension(int domainEventsMaxRounds) => DomainEventsMaxRounds = domainEventsMaxRounds;

    /// <inheritdoc/>
    public DbContextOptionsExtensionInfo Info => _info ??= new ExtensionInfo(this);

    /// <summary>
    /// Obtiene las vueltas que puede dar el bucle de eventos en un guardado.
    /// </summary>
    internal int DomainEventsMaxRounds { get; }

    /// <inheritdoc/>
    public void ApplyServices(IServiceCollection services)
    {
        // No cambia los servicios de EF Core.
    }

    /// <inheritdoc/>
    public void Validate(IDbContextOptions options)
    {
        // El valor se comprueba al configurarlo.
    }

    private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
    {
        private readonly ContextOptionsExtension _extension;

        internal ExtensionInfo(ContextOptionsExtension extension)
            : base(extension) => _extension = extension;

        public override bool IsDatabaseProvider => false;

        public override string LogFragment => $"DomainEventsMaxRounds={Rounds} ";

        private string Rounds => _extension.DomainEventsMaxRounds.ToString(CultureInfo.InvariantCulture);

        // No cambia los servicios: todos los contextos comparten los de EF Core.
        public override int GetServiceProviderHashCode() => 0;

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
            => debugInfo["Kitpymes:DomainEventsMaxRounds"] = Rounds;
    }
}
